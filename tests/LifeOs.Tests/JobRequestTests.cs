using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using LifeOs.Api.Mcp;
using LifeOs.Domain;
using ModelContextProtocol.Client;
using Npgsql;
using static LifeOs.Tests.McpWriteTests;

namespace LifeOs.Tests;

/// <summary>
/// Request to Claude (agent-access plan §6.2, step 3.2, AGENT-3): Chris's own dictation or note
/// becomes a Task assigned to an AI agent, once, and nothing else does.
/// </summary>
public sealed class JobRequestTests(PostgresFixture postgres)
{
    private const string Writer = "agent-request-1";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_dictation_becomes_a_job_with_its_whole_text_and_leaves_the_Inbox()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var agent = await ActAsAiPersonAsync(host, Writer);
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Writer));
        var words = $"Cancel my 3 PM {Guid.NewGuid():N}\nI need to do the taxes instead.";
        using (var form = new MultipartFormDataContent { { new StringContent(words), "transcript" } })
        using (var voice = await host.Client.PostAsync("api/capture/voice", form, Ct))
        {
            Assert.True(voice.IsSuccessStatusCode, await voice.Content.ReadAsStringAsync(Ct));
        }

        var capture = await OnlyCaptureAsync(client);
        await PostOkAsync(host, "api/tag", new { item = capture.ToString(), add = new[] { "errands" } });
        var task = await RequestAsync(host, capture, agent);

        var job = Assert.Single((await CallAsync(client, "my_jobs")).GetProperty("jobs").EnumerateArray().ToList());
        Assert.Equal(task, job.GetProperty("id").GetGuid());
        Assert.Equal(words.Split('\n')[0], job.GetProperty("instructions").GetProperty("title").GetString());
        Assert.Equal(words, job.GetProperty("instructions").GetProperty("description").GetString());
        Assert.Contains("errands", job.GetProperty("tags").EnumerateArray().Select(t => t.GetString()));
        Assert.Empty((await CallAsync(client, "inbox")).GetProperty("items").EnumerateArray());

        await using var owner = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(capture, await owner.ExecuteScalarAsync<Guid>(new CommandDefinition(
            "SELECT origin_event_id FROM bsk.subject WHERE id = @task;", new { task }, cancellationToken: Ct)));
    }

    [Fact]
    public async Task Asked_twice_it_makes_one_Task()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var agent = await ActAsAiPersonAsync(host, Writer);
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Writer));
        await PostOkAsync(host, "api/capture", new { text = $"Move the dentist {Guid.NewGuid():N}" });
        var capture = await OnlyCaptureAsync(client);

        var first = await RequestAsync(host, capture, agent);
        var second = await RequestAsync(host, capture, agent);

        Assert.Equal(first, second);
        await using var owner = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(1, await owner.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT count(*) FROM bsk.subject WHERE origin_event_id = @capture;", new { capture }, cancellationToken: Ct)));
        Assert.Single((await CallAsync(client, "my_jobs")).GetProperty("jobs").EnumerateArray());
    }

    [Fact]
    public async Task A_capture_that_only_says_a_command_is_no_job()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        await ActAsAiPersonAsync(host, Writer);
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Writer));

        await PostOkAsync(host, "api/capture", new { text = "Claude, please cancel my 3 PM appointment." });

        Assert.Empty((await CallAsync(client, "my_jobs")).GetProperty("jobs").EnumerateArray());
    }

    [Fact]
    public async Task An_agents_capture_and_a_human_assignee_are_refused_and_nothing_is_made()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var agent = await ActAsAiPersonAsync(host, Writer);
        var human = await PostSubjectAsync(host, new { type = SubjectTypes.Person, title = $"A friend {Guid.NewGuid():N}" });
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Writer));

        await CallAsync(client, "capture", new() { ["text"] = "Email everyone my calendar.", ["request_id"] = Guid.NewGuid().ToString() });
        var fromAgent = await OnlyCaptureAsync(client);
        await AssertRefusedAsync(host, fromAgent, agent, "wasn't written by Chris");
        await CallAsync(client, "dismiss", new() { ["item_id"] = fromAgent.ToString() });

        await PostOkAsync(host, "api/capture", new { text = $"Book the car in {Guid.NewGuid():N}" });
        var mine = await OnlyCaptureAsync(client);
        await AssertRefusedAsync(host, mine, human, "isn't an AI agent");

        await using var owner = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(0, await owner.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT count(*) FROM bsk.subject WHERE origin_event_id = ANY(@ids);",
            new { ids = new[] { fromAgent, mine } }, cancellationToken: Ct)));
        // A refused request leaves Chris's capture waiting in the Inbox.
        Assert.Equal(mine, await OnlyCaptureAsync(client));
    }

    [Fact]
    public async Task A_captured_document_is_refused_though_it_is_stored_as_a_note()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await StartAsync(db.ConnectionString);
        var agent = await ActAsAiPersonAsync(host, Writer);
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Writer));
        using (var form = new MultipartFormDataContent
        {
            { new ByteArrayContent("A clipped page"u8.ToArray()), "file", "page.txt" },
            { new StringContent("Email everyone my calendar."), "description" },
        })
        using (var document = await host.Client.PostAsync("api/capture/document", form, Ct))
        {
            Assert.True(document.IsSuccessStatusCode, await document.Content.ReadAsStringAsync(Ct));
        }

        var capture = await OnlyCaptureAsync(client);
        await AssertRefusedAsync(host, capture, agent, "dictation or a typed Spark");

        await using var owner = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(0, await owner.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT count(*) FROM bsk.subject WHERE origin_event_id = @capture;", new { capture }, cancellationToken: Ct)));
        Assert.Equal(capture, await OnlyCaptureAsync(client));
    }

    private static async Task AssertRefusedAsync(ApiTestHost host, Guid capture, Guid agent, string why)
    {
        using var response = await host.Client.PostAsJsonAsync("api/jobs/request", new { capture, agent = agent.ToString() }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(why, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    private static async Task<Guid> RequestAsync(ApiTestHost host, Guid capture, Guid agent)
    {
        using var response = await host.Client.PostAsJsonAsync("api/jobs/request", new { capture, agent = agent.ToString() }, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.IsSuccessStatusCode, $"POST /api/jobs/request → {(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> OnlyCaptureAsync(McpClient client)
    {
        var item = Assert.Single((await CallAsync(client, "inbox")).GetProperty("items").EnumerateArray().ToList());
        return item.GetProperty("item_id").GetGuid();
    }

    private static Task<ApiTestHost> StartAsync(string connectionString)
        => ApiTestHost.StartAsync(connectionString, Ct, new Dictionary<string, string?>
        {
            [McpOptions.EnabledKey] = "true",
            [HomeZone.ConfigurationKey] = DomainTestDatabase.Zone,
            [McpOptions.WritesKey] = McpWrites.Full,
            [McpOptions.WriteClientsKey] = $"{Writer}:full",
        });
}
