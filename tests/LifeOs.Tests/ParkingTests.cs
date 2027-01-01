using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using LifeOs.Api.Mcp;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Capture;
using LifeOs.Application.Reviews;
using LifeOs.Application.Subjects;
using LifeOs.Cli;
using LifeOs.Domain;
using LifeOs.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// INBOX-5 (migration 0080): parking an item until a day. It leaves the Inbox and Focus until then
/// and is in the Inbox again from that day with nothing written, through each door.
/// </summary>
public sealed class ParkingTests(PostgresFixture postgres)
{
    private const string Agent = McpWriteTests.Writer;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task A_parked_item_is_away_until_its_day_and_then_back_with_nothing_written()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        // Ten days ago by the kernel's clock, so a day it parks until can already have come by the database's.
        var clock = TestClock.Ticking(DateTimeOffset.UtcNow.AddDays(-10));
        await using var kernel = db.Services().AddSingleton<IClock>(clock).BuildServiceProvider();
        var triage = kernel.GetRequiredService<TriageService>();
        var then = await kernel.GetRequiredService<IHomeCalendar>().TodayAsync(Ct);
        var today = await db.TodayAsync();

        var idea = await IdeaAsync(kernel);
        var later = await IdeaAsync(kernel);
        await triage.FlagAsync(idea.Urn, Ct);
        await triage.ParkAsync(idea.Urn, then.AddDays(1), Ct);
        await triage.ParkAsync(later.Urn, today.AddDays(30), Ct);

        Assert.Equal([(idea.Id, Iso(then.AddDays(1)))], await InboxAsync(db));
        Assert.Equal([(later.Id, Iso(today.AddDays(30)))], await ParkedAsync(db));

        // Parked again from the Inbox, then dismissed: neither brings it back.
        await triage.ParkAsync(idea.Urn, today.AddDays(3), Ct);
        Assert.Empty(await InboxAsync(db));
        Assert.Equal([idea.Id, later.Id], (await ParkedAsync(db)).Select(p => p.Id));
        await triage.DismissAsync(idea.Urn, Ct);
        Assert.Equal([later.Id], (await ParkedAsync(db)).Select(p => p.Id));

        // A flag brings one back sooner.
        await triage.FlagAsync(later.Urn, Ct);
        Assert.Equal([(later.Id, (string?)null)], await InboxAsync(db));
        Assert.Empty(await ParkedAsync(db));
    }

    [Fact]
    public async Task The_day_it_is_parked_until_is_the_day_it_is_back()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var clock = TestClock.Ticking(DateTimeOffset.UtcNow.AddDays(-10));
        await using var kernel = db.Services().AddSingleton<IClock>(clock).BuildServiceProvider();
        var idea = await IdeaAsync(kernel);

        var today = await db.TodayAsync();
        await kernel.GetRequiredService<TriageService>().ParkAsync(idea.Urn, today, Ct);

        Assert.Equal([(idea.Id, Iso(today))], await InboxAsync(db));
        Assert.Empty(await ParkedAsync(db));
    }

    [Fact]
    public async Task Parking_until_the_same_day_again_writes_nothing()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var triage = db.Get<TriageService>();
        var idea = await IdeaAsync(db.Kernel);
        var until = (await db.TodayAsync()).AddDays(7);

        var first = await triage.ParkAsync(idea.Urn, until, Ct);
        var again = await triage.ParkAsync(idea.Urn, until, Ct);
        var moved = await triage.ParkAsync(idea.Urn, until.AddDays(1), Ct);

        Assert.NotNull(first.EventId);
        Assert.Null(again.EventId);
        Assert.NotNull(moved.EventId);
        Assert.Equal([(idea.Id, Iso(until.AddDays(1)))], await ParkedAsync(db));
    }

    [Fact]
    public async Task What_would_not_come_back_is_refused_and_nothing_is_written()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var (subjects, triage) = (db.Get<SubjectService>(), db.Get<TriageService>());
        var today = await db.TodayAsync();
        var open = await IdeaAsync(db.Kernel);
        var rejected = await IdeaAsync(db.Kernel);
        await db.Get<StatusService>().ChangeStatusAsync(rejected.Urn, "Rejected", Ct);
        var archived = await IdeaAsync(db.Kernel);
        await db.Get<ArchiveService>().ArchiveAsync(archived.Urn, Ct);
        var series = await subjects.CreateAsync(SubjectTypes.Task, $"park series {Guid.NewGuid():N}", "{}", cancellationToken: Ct);
        await db.Get<RecurrenceService>().SetAsync(series.Urn, Recurrence.Daily(), today, Ct);
        var status = await db.Get<StatusService>().ChangeStatusAsync(open.Urn, "New", Ct);

        foreach (var (item, until, why) in new (string Item, DateOnly Until, string Why)[]
        {
            (open.Urn, today, "after today"),
            (open.Urn, today.AddDays(-1), "after today"),
            (rejected.Urn, today.AddDays(1), "Rejected"),
            (archived.Urn, today.AddDays(1), "archived"),
            (series.Urn, today.AddDays(1), "repeats"),
        })
        {
            var refused = await Assert.ThrowsAsync<ArgumentException>(() => triage.ParkAsync(item, until, Ct));
            Assert.Contains(why, refused.Message, StringComparison.Ordinal);
        }

        // An event that was never in the Inbox, such as a journal entry.
        var journal = await db.Get<JournalService>().AppendAsync(open.Urn, "A thought", cancellationToken: Ct);
        await Assert.ThrowsAsync<ArgumentException>(() => triage.ParkAsync(journal.EventId.ToString(), today.AddDays(1), Ct));

        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM bsk.event WHERE kind = 'triage' AND payload->>'state' = 'parked';"));
    }

    [Fact]
    public async Task A_parked_item_closed_meanwhile_does_not_come_back()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var clock = TestClock.Ticking(DateTimeOffset.UtcNow.AddDays(-10));
        await using var kernel = db.Services().AddSingleton<IClock>(clock).BuildServiceProvider();
        var idea = await IdeaAsync(kernel);
        var then = await kernel.GetRequiredService<IHomeCalendar>().TodayAsync(Ct);
        await kernel.GetRequiredService<TriageService>().ParkAsync(idea.Urn, then.AddDays(2), Ct);
        await kernel.GetRequiredService<StatusService>().ChangeStatusAsync(idea.Urn, "Rejected", Ct);

        Assert.Empty(await InboxAsync(db));
        Assert.Empty(await ParkedAsync(db));
    }

    [Fact]
    public async Task The_database_refuses_a_parked_marker_without_a_day()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        foreach (var until in new[] { "", """, "until": "soon" """, """, "until": null """ })
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => connection.ExecuteAsync($$"""
                INSERT INTO bsk.event (kind, provenance, occurred_at, recorded_at, source_id, payload)
                VALUES ('triage', 'declared', now(), now(), 'cli',
                        '{"item_kind": "subject", "item_id": "{{Guid.NewGuid()}}", "state": "parked"{{until}}}');
                """));
            Assert.Equal("event_triage_parked_until_check", refused.ConstraintName);
        }
    }

    [Fact]
    public async Task The_api_parks_a_due_Task_out_of_Focus_and_a_capture_out_of_the_Inbox()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct);
        var today = await db.TodayAsync();
        var until = Iso(today.AddDays(5));
        var task = await db.Get<SubjectService>().CreateAsync(
            SubjectTypes.Task, $"park task {Guid.NewGuid():N}", $$"""{"due":"{{Iso(today)}}"}""", cancellationToken: Ct);
        using (var sent = await host.Client.PostAsJsonAsync("api/capture", new { text = "Look at the gutters" }, Ct))
        {
            sent.EnsureSuccessStatusCode();
        }

        var capture = Assert.Single((await GetAsync(host, "api/inbox")).EnumerateArray()).GetProperty("itemId").GetString()!;
        Assert.Contains(task.Id.ToString(), (await GetAsync(host, "api/focus")).GetRawText(), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.OK, await PostAsync(host, "api/park", new { item = task.Urn, until }));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(host, "api/park", new { item = capture, until = Iso(today.AddDays(2)) }));

        Assert.DoesNotContain(task.Id.ToString(), (await GetAsync(host, "api/focus")).GetRawText(), StringComparison.Ordinal);
        Assert.Empty((await GetAsync(host, "api/inbox")).EnumerateArray());
        Assert.Equal(0, (await GetAsync(host, "api/inbox/count")).GetProperty("count").GetInt32());
        Assert.Empty((await GetAsync(host, "api/inbox/resolved")).EnumerateArray());
        Assert.Equal(
            [(capture, Iso(today.AddDays(2))), (task.Id.ToString(), until)],
            (await GetAsync(host, "api/inbox/parked")).EnumerateArray()
                .Select(p => (p.GetProperty("itemId").GetString()!, p.GetProperty("parkedUntil").GetString()!)));

        // Its dates and status are as they were, and a flag brings it back to both.
        var detail = (await GetAsync(host, $"api/subjects/{task.Id}")).GetRawText();
        Assert.Contains(Iso(today), detail, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, await PostAsync(host, "api/flag", new { item = task.Urn }));
        Assert.Contains(task.Id.ToString(), (await GetAsync(host, "api/focus")).GetRawText(), StringComparison.Ordinal);

        foreach (var bad in new object[] { new { item = task.Urn }, new { item = task.Urn, until = "soon" }, new { until }, new { item = task.Urn, until = Iso(today) } })
        {
            Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(host, "api/park", bad));
        }
    }

    [Fact]
    public async Task An_agent_at_full_parks_and_brings_back_and_sees_what_is_parked()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, new Dictionary<string, string?>(McpWriteTests.Settings(McpWrites.Full))
        {
            [McpOptions.WriteClientsKey] = $"{Agent}:full",
        });
        await McpWriteTests.ActAsAiPersonAsync(host, Agent);
        await using var client = await McpServerTests.ConnectAsync(host, ApiTestHost.TokenFor(clientId: Agent));
        var until = Iso((await db.TodayAsync()).AddDays(4));
        var idea = await IdeaAsync(db.Kernel);
        await db.Get<TriageService>().FlagAsync(idea.Urn, Ct);

        async Task<IReadOnlyList<JsonElement>> Listed(bool parked)
            => [.. (await McpWriteTests.CallAsync(client, "inbox", new() { ["parked"] = parked })).GetProperty("items").EnumerateArray()];

        var done = await McpWriteTests.CallAsync(client, "park", new() { ["item"] = idea.Urn, ["until"] = until });
        var again = await McpWriteTests.CallAsync(client, "park", new() { ["item"] = idea.Id.ToString(), ["until"] = until });
        Assert.True(done.GetProperty("written").GetBoolean());
        Assert.False(again.GetProperty("written").GetBoolean());
        Assert.Empty(await Listed(parked: false));
        Assert.Equal(until, Assert.Single(await Listed(parked: true)).GetProperty("parked_until").GetString());

        Assert.True((await McpWriteTests.CallAsync(client, "park", new() { ["item"] = idea.Urn, ["until"] = "" })).GetProperty("written").GetBoolean());
        Assert.False((await McpWriteTests.CallAsync(client, "park", new() { ["item"] = idea.Urn, ["until"] = "" })).GetProperty("written").GetBoolean());
        Assert.Empty(await Listed(parked: true));
        Assert.Equal(idea.Id, Assert.Single(await Listed(parked: false)).GetProperty("item_id").GetGuid());

        var review = (await db.Get<ReviewService>().OpenAsync(ReviewKinds.Daily, cancellationToken: Ct)).Review;
        foreach (var (item, day) in new[] { ($"{review.Id}", until), (idea.Urn, "soon"), (idea.Urn, "2020-01-01"), ($"{Guid.NewGuid()}", until) })
        {
            var refused = await client.CallToolAsync("park", new Dictionary<string, object?> { ["item"] = item, ["until"] = day }, cancellationToken: Ct);
            Assert.True(refused.IsError, $"{item} until {day} was parked");
        }
    }

    [Fact]
    public async Task Bsk_parks_until_a_day()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct, HomeZone.Default);
        var idea = await IdeaAsync(db.Kernel);
        var until = Iso((await db.TodayAsync()).AddDays(3));

        var bsk = BskRoot.Create();
        var (exit, output, error) = await ConsoleCapture.RunAsync(() => bsk.Command
            .Parse(["park", idea.Urn, "--until", until, "--json", "--connection", db.ConnectionString])
            .InvokeAsync(cancellationToken: Ct));

        Assert.True(exit == 0, error);
        Assert.Equal(until, JsonDocument.Parse(output).RootElement.GetProperty("until").GetString());
        Assert.Equal([(idea.Id, until)], await ParkedAsync(db));
    }

    private static Task<SubjectRef> IdeaAsync(IServiceProvider kernel)
        => kernel.GetRequiredService<SubjectService>().CreateAsync(SubjectTypes.Idea, $"park idea {Guid.NewGuid():N}", "{}", cancellationToken: Ct);

    private static Task<List<(Guid Id, string? Day)>> InboxAsync(DomainTestDatabase db)
        => RowsAsync(db, "SELECT item_id, to_char(came_back_on, 'YYYY-MM-DD') FROM bsk.v_inbox ORDER BY triaged_at;");

    private static Task<List<(Guid Id, string? Day)>> ParkedAsync(DomainTestDatabase db)
        => RowsAsync(db, "SELECT item_id, to_char(parked_until, 'YYYY-MM-DD') FROM bsk.v_parked ORDER BY parked_until;");

    private static async Task<List<(Guid Id, string? Day)>> RowsAsync(DomainTestDatabase db, string sql)
    {
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        return (await connection.QueryAsync<(Guid, string?)>(new CommandDefinition(sql, cancellationToken: Ct))).AsList();
    }

    private static async Task<JsonElement> GetAsync(ApiTestHost host, string path)
        => JsonDocument.Parse(await host.Client.GetStringAsync(path, Ct)).RootElement.Clone();

    private static async Task<HttpStatusCode> PostAsync(ApiTestHost host, string path, object body)
    {
        using var response = await host.Client.PostAsJsonAsync(path, body, Ct);
        return response.StatusCode;
    }
}
