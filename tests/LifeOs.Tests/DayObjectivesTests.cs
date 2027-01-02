using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Focus;
using LifeOs.Application.Subjects;
using LifeOs.Domain;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// Today's objectives (TODAY-1, D6): up to three Tasks picked for the day, kept as note events of
/// which the newest per day wins. A new day starts with none, and the Tasks are never changed.
/// </summary>
public sealed class DayObjectivesTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<Guid> TaskAsync(DomainTestDatabase db, string title, string attributes = "{}")
        => (await db.Get<SubjectService>().CreateAsync(SubjectTypes.Task, title, attributes, cancellationToken: Ct)).Id;

    private static async Task<string[]> TitlesAsync(FocusService focus)
        => [.. (await focus.TodayAsync(Ct)).Tasks.Select(t => t.Title)];

    private static async Task<long> EventsAsync(DomainTestDatabase db)
    {
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM bsk.event WHERE kind = 'note' AND payload ? 'day_objectives';", cancellationToken: Ct));
    }

    [Fact]
    public async Task Three_are_picked_in_order_a_fourth_is_refused_and_one_can_be_dropped()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var focus = db.Get<FocusService>();
        Assert.Empty(await TitlesAsync(focus));
        var (run, shed, call, sweep) = (await TaskAsync(db, "Easy run"), await TaskAsync(db, "Paint the shed"), await TaskAsync(db, "Call Sam"), await TaskAsync(db, "Sweep"));

        foreach (var task in new[] { run, shed, call, run })
        {
            await focus.PickAsync(task, picked: true, Ct);
        }

        Assert.Equal(["Easy run", "Paint the shed", "Call Sam"], await TitlesAsync(focus));
        Assert.Equal(3, await EventsAsync(db)); // the same one again wrote nothing
        var refusal = await Assert.ThrowsAsync<ArgumentException>(() => focus.PickAsync(sweep, picked: true, Ct));
        Assert.Equal("Today has 3 objectives already: Easy run, Paint the shed, Call Sam. Take one off first.", refusal.Message);

        await focus.PickAsync(shed, picked: false, Ct);
        await focus.PickAsync(sweep, picked: true, Ct);
        Assert.Equal(["Easy run", "Call Sam", "Sweep"], await TitlesAsync(focus));
    }

    [Fact]
    public async Task A_finished_one_stays_done_and_one_parked_cancelled_or_archived_makes_room()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var focus = db.Get<FocusService>();
        var (run, shed, call) = (await TaskAsync(db, "Easy run"), await TaskAsync(db, "Paint the shed"), await TaskAsync(db, "Call Sam"));
        foreach (var task in new[] { run, shed, call })
        {
            await focus.PickAsync(task, picked: true, Ct);
        }

        await db.Get<StatusService>().ChangeStatusAsync(run.ToString(), "Completed", Ct);
        await db.Get<StatusService>().ChangeStatusAsync(shed.ToString(), "Cancelled", Ct);
        await db.Get<TriageService>().ParkAsync(call.ToString(), (await db.TodayAsync()).AddDays(2), Ct);
        Assert.Equal([("Easy run", true)], (await focus.TodayAsync(Ct)).Tasks.Select(t => (t.Title, t.Done)));

        foreach (var (task, why) in new[] { (shed, "Cancelled already"), (call, "is parked") })
        {
            Assert.Contains(why, (await Assert.ThrowsAsync<ArgumentException>(() => focus.PickAsync(task, picked: true, Ct))).Message);
        }

        var goal = (await db.Get<SubjectService>().CreateAsync(SubjectTypes.Goal, "Run a 10K", cancellationToken: Ct)).Id;
        Assert.Contains("is a Goal", (await Assert.ThrowsAsync<ArgumentException>(() => focus.PickAsync(goal, picked: true, Ct))).Message);
    }

    [Fact]
    public async Task A_new_day_starts_with_none_and_yesterdays_choice_is_kept()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var run = await TaskAsync(db, "Easy run");
        await using (var yesterday = db.Services().AddSingleton<IClock>(TestClock.Ticking(DateTimeOffset.UtcNow.AddDays(-1))).BuildServiceProvider())
        {
            var then = yesterday.GetRequiredService<FocusService>();
            await then.PickAsync(run, picked: true, Ct);
            Assert.Equal(["Easy run"], await TitlesAsync(then));
        }

        var focus = db.Get<FocusService>();
        Assert.Empty(await TitlesAsync(focus));
        await focus.PickAsync(run, picked: true, Ct);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(2, await connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT count(*) FROM bsk.v_day_objectives;", cancellationToken: Ct)));
    }

    [Fact]
    public async Task The_api_answers_todays_after_a_pick_and_refuses_in_words()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var run = await TaskAsync(db, "Easy run", """{"due": "2027-01-02"}""");
        var picked = await host.Client.PostAsJsonAsync("/api/focus/today", new { taskId = run, picked = true }, Ct);
        Assert.Equal(HttpStatusCode.OK, picked.StatusCode);
        foreach (var answer in new[] { await picked.Content.ReadFromJsonAsync<JsonElement>(Ct), await host.Client.GetFromJsonAsync<JsonElement>("/api/focus/today", Ct) })
        {
            Assert.Equal((await db.TodayAsync()).ToString("yyyy-MM-dd"), answer.GetProperty("day").GetString());
            var task = Assert.Single(answer.GetProperty("tasks").EnumerateArray().ToList());
            Assert.Equal((run, "2027-01-02", false), (task.GetProperty("id").GetGuid(), task.GetProperty("due").GetString(), task.GetProperty("done").GetBoolean()));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.PostAsJsonAsync("/api/focus/today", new { taskId = Guid.NewGuid(), picked = true }, Ct)).StatusCode);
    }
}
