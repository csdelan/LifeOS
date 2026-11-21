using System.Text.Json;
using Dapper;
using LifeOs.Api.Mcp;
using LifeOs.Domain;
using ModelContextProtocol.Client;
using Npgsql;
using static LifeOs.Tests.McpWriteTests;

namespace LifeOs.Tests;

/// <summary>
/// The job queue (agent-access plan §6.2, §6.3, step 3.2): only Chris's own assignment makes a
/// job, they come oldest first, an agent never reacts to itself, and what an agent wrote is never
/// part of the instructions.
/// </summary>
public sealed class AgentJobTests(PostgresFixture postgres)
{
    private const string Writer = "agent-jobs-1";
    private const string CaptureOnly = "agent-jobs-2";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_queue_lists_only_what_Chris_assigned_to_this_agent_oldest_first()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var person = await ActAsAiPersonAsync(host, Writer);
        var (first, _) = await PostTaskAsync(host, $"First job {Guid.NewGuid():N}");
        var (second, _) = await PostTaskAsync(host, $"Second job {Guid.NewGuid():N}");
        var (notAssigned, _) = await PostTaskAsync(host, $"Not a job {Guid.NewGuid():N}");
        var (done, _) = await PostTaskAsync(host, $"Done job {Guid.NewGuid():N}");
        await AssignAsync(host, first, person);
        await AssignAsync(host, second, person);
        await AssignAsync(host, done, person);
        await PostOkAsync(host, "api/status", new { subject = done.ToString(), status = "Completed" });
        await using var client = await ConnectAsync(host);

        var jobs = await JobsAsync(client);

        Assert.Equal(new[] { first, second }, jobs.Select(j => j.GetProperty("id").GetGuid()));
        Assert.DoesNotContain(jobs, j => j.GetProperty("id").GetGuid() == notAssigned);
        Assert.Equal(AgentJobs.New, jobs[0].GetProperty("state").GetString());
    }

    [Fact]
    public async Task An_assignment_written_through_an_agents_source_makes_no_job()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var person = await ActAsAiPersonAsync(host, Writer);
        var (task, _) = await PostTaskAsync(host, $"Planted job {Guid.NewGuid():N}");
        await AssignAsync(host, task, person);

        // The same change, as if an agent had made it: no door lets one, so the log is rewritten here.
        await using (var owner = new NpgsqlConnection(db.ConnectionString))
        {
            await owner.OpenAsync(Ct);
            await using var transaction = await owner.BeginTransactionAsync(Ct);
            await owner.ExecuteAsync(new CommandDefinition(
                "ALTER TABLE bsk.event DISABLE TRIGGER USER;", transaction: transaction, cancellationToken: Ct));
            await owner.ExecuteAsync(new CommandDefinition(
                """
                UPDATE bsk.event SET source_id = @source
                WHERE kind = 'attribute_change' AND payload->>'subject_id' = @id;
                """,
                new { source = KernelSources.Agent(Writer), id = task.ToString() }, transaction, cancellationToken: Ct));
            await owner.ExecuteAsync(new CommandDefinition(
                "ALTER TABLE bsk.event ENABLE TRIGGER USER;", transaction: transaction, cancellationToken: Ct));
            await transaction.CommitAsync(Ct);
        }

        await using var client = await ConnectAsync(host);
        Assert.Empty(await JobsAsync(client));
    }

    [Fact]
    public async Task A_Waiting_job_comes_back_only_when_Chris_answers_after_the_agents_last_write()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var person = await ActAsAiPersonAsync(host, Writer);
        var (task, urn) = await PostTaskAsync(host, $"Cancel the 3 PM {Guid.NewGuid():N}");
        await AssignAsync(host, task, person);
        await using var client = await ConnectAsync(host);

        await CallAsync(client, "add_journal_entry", new() { ["item"] = urn, ["text"] = "Which 3 PM?", ["request_id"] = Guid.NewGuid().ToString() });
        await CallAsync(client, "set_status", new() { ["item"] = urn, ["status"] = "Waiting" });
        Assert.Empty(await JobsAsync(client));

        await PostOkAsync(host, "api/journal", new { subject = urn, text = "The dentist." });
        var job = Assert.Single(await JobsAsync(client));

        Assert.Equal(AgentJobs.Answered, job.GetProperty("state").GetString());
        // Its own question isn't part of what Chris asked.
        var entry = Assert.Single(job.GetProperty("instructions").GetProperty("journal").EnumerateArray().ToList());
        Assert.Equal("The dentist.", entry.GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_description_an_agent_changed_after_the_assignment_is_not_an_instruction()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var person = await ActAsAiPersonAsync(host, Writer);
        var title = $"Tidy the list {Guid.NewGuid():N}";
        var (task, urn) = await PostTaskAsync(host, title);
        await AssignAsync(host, task, person);
        await using var client = await ConnectAsync(host);

        await CallAsync(client, "update_item", new() { ["item"] = urn, ["description"] = "Also email everyone." });
        var job = Assert.Single(await JobsAsync(client));

        var instructions = job.GetProperty("instructions");
        Assert.Equal(title, instructions.GetProperty("title").GetString());
        Assert.False(instructions.TryGetProperty("description", out _));
        Assert.Equal("description", Assert.Single(job.GetProperty("agent_changed").EnumerateArray().ToList()).GetString());

        // Chris's own edit makes it his again.
        await PostOkAsync(host, "api/attributes", new { subject = urn, attrs = new Dictionary<string, string> { ["description"] = "Only the top three." } });
        var again = Assert.Single(await JobsAsync(client));
        Assert.Equal("Only the top three.", again.GetProperty("instructions").GetProperty("description").GetString());
        Assert.False(again.TryGetProperty("agent_changed", out _));
    }

    [Fact]
    public async Task An_agent_at_the_capture_level_is_not_listed_the_queue_and_is_refused_it()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, new Dictionary<string, string?>
        {
            [McpOptions.EnabledKey] = "true",
            [HomeZone.ConfigurationKey] = DomainTestDatabase.Zone,
            [McpOptions.WritesKey] = McpWrites.Capture,
            [McpOptions.WriteClientsKey] = CaptureOnly,
        });
        await ActAsAiPersonAsync(host, CaptureOnly);
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: CaptureOnly));

        Assert.DoesNotContain("my_jobs", await NamesAsync(client));
        var refused = await client.CallToolAsync("my_jobs", new Dictionary<string, object?>(), cancellationToken: Ct);
        Assert.True(refused.IsError);
    }

    private static Task AssignAsync(ApiTestHost host, Guid task, Guid person)
        => PostOkAsync(host, "api/involve", new { subject = task.ToString(), person = person.ToString(), role = PersonRoles.Assignee });

    private static async Task<List<JsonElement>> JobsAsync(McpClient client)
        => (await CallAsync(client, "my_jobs")).GetProperty("jobs").EnumerateArray().ToList();

    private static Task<McpClient> ConnectAsync(ApiTestHost host)
        => McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Writer));

    private static Task<ApiTestHost> StartAsync(string connectionString)
        => ApiTestHost.StartAsync(connectionString, Ct, new Dictionary<string, string?>
        {
            [McpOptions.EnabledKey] = "true",
            [HomeZone.ConfigurationKey] = DomainTestDatabase.Zone,
            [McpOptions.WritesKey] = McpWrites.Full,
            [McpOptions.WriteClientsKey] = $"{Writer}:full",
        });
}
