using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using LifeOs.Api.Mcp;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Subjects;
using LifeOs.Cli;
using LifeOs.Domain;
using LifeOs.Infrastructure;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// CAP-7: logging something Chris did that was never a Task, on its day and about its items, and
/// reading it back with the Tasks he completed, through each door.
/// </summary>
public sealed class DoneTests(PostgresFixture postgres)
{
    private const string Agent = McpWriteTests.Writer;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task What_was_logged_and_the_Tasks_completed_are_read_together_by_day()
    {
        // Pacific, so a day's edges aren't UTC's.
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct, HomeZone.Default);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct);
        var (subjects, status) = (db.Get<SubjectService>(), db.Get<StatusService>());
        var today = await db.TodayAsync();
        var yesterday = today.AddDays(-1);
        var goal = await subjects.CreateAsync(SubjectTypes.Goal, $"Tidy house {Guid.NewGuid():N}", "{}", cancellationToken: Ct);
        var finished = await subjects.CreateAsync(SubjectTypes.Task, $"Finished {Guid.NewGuid():N}", "{}", cancellationToken: Ct);
        var reopened = await subjects.CreateAsync(SubjectTypes.Task, $"Reopened {Guid.NewGuid():N}", "{}", cancellationToken: Ct);
        await status.ChangeStatusAsync(finished.Urn, "Completed", Ct);
        await status.ChangeStatusAsync(reopened.Urn, "Completed", Ct);
        await status.ChangeStatusAsync(reopened.Urn, "In progress", Ct);

        Assert.Equal(HttpStatusCode.OK, await PostAsync(host, new { text = " Fixed the gate latch ", about = new[] { goal.Urn, goal.Id.ToString() } }));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(host, new { text = "Helped a neighbour move", on = Iso(yesterday) }));
        // A breach of a Commitment isn't an accomplishment.
        var commitment = await subjects.CreateAsync(SubjectTypes.Commitment, $"Lights out {Guid.NewGuid():N}", "{}", cancellationToken: Ct);
        await db.Get<ActivityService>().LogAsync(new ActivityInput("Stayed up late", Violates: [commitment.Urn]), Ct);

        var now = await ListAsync(host, "");
        Assert.Equal(
            [("logged", "Fixed the gate latch", Iso(today)), ("task", finished.Title, Iso(today))],
            now.Select(Row).OrderBy(r => r.Item1));
        var logged = now.Single(d => d.GetProperty("kind").GetString() == "logged");
        Assert.Equal(goal.Id, Assert.Single(logged.GetProperty("about").EnumerateArray()).GetProperty("id").GetGuid());

        Assert.Equal([("logged", "Helped a neighbour move", Iso(yesterday))], (await ListAsync(host, $"?from={Iso(yesterday)}&to={Iso(yesterday)}")).Select(Row));
        Assert.Equal(3, (await ListAsync(host, $"?from={Iso(yesterday)}&to={Iso(today)}")).Count);

        // It's a record: nothing waits in the Inbox for it.
        Assert.Equal("[]", await host.Client.GetStringAsync("api/inbox", Ct));
    }

    [Fact]
    public async Task A_retry_logs_once_and_a_bad_entry_logs_nothing()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct);
        var today = await db.TodayAsync();
        var requestId = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.OK, await PostAsync(host, new { text = "Called the bank", requestId }));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(host, new { text = "Called the bank", requestId }));
        foreach (var bad in new object[]
        {
            new { text = " " },
            new { text = "Tomorrow's work", on = Iso(today.AddDays(1)) },
            new { text = "Someday", on = "soon" },
            new { text = "Twice", requestId = "one" },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(host, bad));
        }

        Assert.NotEqual(HttpStatusCode.OK, await PostAsync(host, new { text = "About nothing", about = new[] { Guid.NewGuid().ToString() } }));
        Assert.Equal("Called the bank", Assert.Single(await ListAsync(host, "")).GetProperty("title").GetString());

        foreach (var query in new[] { "?from=soon", $"?from={Iso(today)}&to={Iso(today.AddDays(-1))}", $"?from={Iso(today.AddDays(-400))}" })
        {
            using var response = await host.Client.GetAsync($"api/done{query}", Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Logging_earns_nothing()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await db.OpenWalletAsync(daysAgo: 2);
        await db.Get<ActivityService>().LogAsync(new ActivityInput("Swept the porch"), Ct);

        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM bsk.event e WHERE e.kind <> 'activity' AND e.payload::text LIKE '%' || (SELECT id::text FROM bsk.event WHERE payload->>'text' = 'Swept the porch') || '%';"));
    }

    [Fact]
    public async Task An_agent_at_capture_logs_once_as_itself()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, McpWriteTests.Settings(McpWrites.Capture));
        await McpWriteTests.ActAsAiPersonAsync(host, Agent);
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Agent));
        var goal = await db.Get<SubjectService>().CreateAsync(SubjectTypes.Goal, $"Garden {Guid.NewGuid():N}", "{}", cancellationToken: Ct);
        var yesterday = Iso((await db.TodayAsync()).AddDays(-1));
        Dictionary<string, object?> entry = new()
        {
            ["text"] = "Planted the beans", ["on"] = yesterday, ["about"] = new[] { goal.Urn }, ["request_id"] = Guid.NewGuid().ToString(),
        };

        var first = await McpWriteTests.CallAsync(client, "log_done", entry);
        var again = await McpWriteTests.CallAsync(client, "log_done", entry);

        Assert.Equal(first.GetProperty("entry_id").GetGuid(), again.GetProperty("entry_id").GetGuid());
        Assert.True(again.GetProperty("already_done").GetBoolean());
        var item = Assert.Single(await ListAsync(host, $"?from={yesterday}&to={yesterday}"));
        Assert.Equal(JsonValueKind.Object, item.GetProperty("via").ValueKind);
        Assert.Equal(goal.Id, Assert.Single(item.GetProperty("about").EnumerateArray()).GetProperty("id").GetGuid());

        // recent_changes reads a new activity as it does any other.
        Assert.Contains("Planted the beans", (await McpWriteTests.CallAsync(client, "recent_changes", new() { ["days"] = 3 })).GetRawText(), StringComparison.Ordinal);

        foreach (var bad in new Dictionary<string, object?>[] { new() { ["text"] = "" }, new() { ["text"] = "x", ["on"] = "soon" }, new() { ["text"] = "x", ["about"] = new[] { "nothing" } } })
        {
            Assert.True((await client.CallToolAsync("log_done", bad, cancellationToken: Ct)).IsError);
        }
    }

    [Fact]
    public async Task Bsk_logs_what_was_done_on_its_day()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct, HomeZone.Default);
        var bsk = BskRoot.Create();
        var (exit, _, error) = await ConsoleCapture.RunAsync(() => bsk.Command
            .Parse(["log", "activity", "Cleaned the grill", "--on", "yesterday", "--json", "--connection", db.ConnectionString])
            .InvokeAsync(cancellationToken: Ct));
        Assert.True(exit == 0, error);

        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(
            $"{Iso((await db.TodayAsync()).AddDays(-1))} 12:00",
            await connection.ExecuteScalarAsync<string>(
                "SELECT to_char(occurred_at AT TIME ZONE bsk.home_zone(), 'YYYY-MM-DD HH24:MI') FROM bsk.event WHERE payload->>'text' = 'Cleaned the grill';"));
    }

    private static (string, string, string) Row(JsonElement d)
        => (d.GetProperty("kind").GetString()!, d.GetProperty("title").GetString()!, d.GetProperty("day").GetString()!);

    private static async Task<List<JsonElement>> ListAsync(ApiTestHost host, string query)
        => [.. JsonDocument.Parse(await host.Client.GetStringAsync($"api/done{query}", Ct)).RootElement.Clone().EnumerateArray()];

    private static async Task<HttpStatusCode> PostAsync(ApiTestHost host, object body)
    {
        using var response = await host.Client.PostAsJsonAsync("api/done", body, Ct);
        return response.StatusCode;
    }
}
