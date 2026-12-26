using LifeOs.Application.Abstractions;
using LifeOs.Application.Capture;
using LifeOs.Application.Subjects;
using LifeOs.Domain;
using LifeOs.Infrastructure;
using LifeOs.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using PilotSubjectReader = LifeOs.Pilot.Reader.SubjectReader;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR110 (fifth review R3): the Pilot reads a status the moment any door sets it. It
/// read <c>bsk.v_subject_current</c>, which read the table only <c>bsk rebuild</c> writes, so a
/// status set on the web, by an agent or by a timer's Complete didn't show in its Browse, Tasks or
/// detail, and Flag to Inbox offered to re-open an item it wrongly thought was Completed. The view
/// now reads the live fold, and the Pilot no longer runs a rebuild after its own writes.
/// </summary>
public sealed class PilotReaderTests(PostgresFixture postgres, ClassDatabase classDb) : IClassFixture<ClassDatabase>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_status_set_through_the_kernel_reads_back_in_the_Pilot_with_no_rebuild()
    {
        DapperConventions.Apply();
        var provider = classDb.Services()
            .AddSingleton<IClock>(TestClock.Ticking(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero)))
            .BuildServiceProvider();
        var subjects = provider.GetRequiredService<SubjectService>();
        var status = provider.GetRequiredService<StatusService>();
        var ns = Guid.NewGuid().ToString("N");

        var task = await subjects.CreateAsync(SubjectTypes.Task, $"fix the gate {ns}", cancellationToken: Ct);
        await status.ChangeStatusAsync(task.Urn, "In progress", Ct);
        await status.ChangeStatusAsync(task.Urn, "Completed", Ct);

        // As the Pilot reads: the bsk_reader role, and nothing has run bsk rebuild.
        var pilot = new PilotSubjectReader(BskReader.ConnectionStringFrom(classDb.ConnectionString));

        Assert.Equal("Completed", pilot.GetSubject(task.Id)?.Status);
        Assert.Equal("Completed", pilot.GetSubjectByUrn(task.Urn)?.Status);
        var listed = Assert.Single(pilot.QuerySubjects(SubjectTypes.Task), s => s.Id == task.Id);
        Assert.Equal("Completed", listed.Status);
    }

    /// <summary>
    /// Code review CR152: the Pilot reads one Task's timer by its key as text, so the lookup goes
    /// below the view's window (EventIndexTests plans the same SQL); here it still finds the timer.
    /// </summary>
    [Fact]
    public async Task The_Pilot_reads_one_tasks_running_timer_and_none_for_a_task_never_timed()
    {
        DapperConventions.Apply();
        var provider = classDb.Services().BuildServiceProvider();
        var subjects = provider.GetRequiredService<SubjectService>();
        var ns = Guid.NewGuid().ToString("N");
        var timed = await subjects.CreateAsync(SubjectTypes.Task, $"paint the fence {ns}", cancellationToken: Ct);
        var untimed = await subjects.CreateAsync(SubjectTypes.Task, $"oil the hinge {ns}", cancellationToken: Ct);
        await provider.GetRequiredService<TimerService>().ApplyAsync(timed.Urn, "start", Ct);

        var pilot = new PilotSubjectReader(BskReader.ConnectionStringFrom(classDb.ConnectionString));

        var timer = pilot.GetTimer(timed.Id);
        Assert.Equal((timed.Id, "running"), (timer?.SubjectId, timer?.State));
        Assert.Null(pilot.GetTimer(untimed.Id));
    }

    /// <summary>
    /// Code review CR199 (R28): the Pilot's today is the home zone's, read from the database, so a
    /// check-off it writes lands on the home day whatever zone the PC is in. A home zone 14 hours
    /// ahead of UTC is a different day from the PC's for most of every day.
    /// </summary>
    [Fact]
    public async Task The_Pilots_today_is_the_home_zones_not_the_PCs()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct, zone: "Pacific/Kiritimati");
        var pilot = new PilotSubjectReader(BskReader.ConnectionStringFrom(db.ConnectionString));

        var before = await db.TodayAsync();
        var today = pilot.GetHomeToday();
        var after = await db.TodayAsync();

        Assert.True(today == before || today == after, $"the Pilot read {today}; the home day is {before}");
    }

    /// <summary>
    /// Code review CR231 (R28): the Pilot's times are the home zone's. It showed the UTC ones it was
    /// given, so a status set in the evening showed on the next day and a journal entry hours off.
    /// </summary>
    [Fact]
    public async Task The_Pilot_reads_its_times_in_the_home_zone()
    {
        DapperConventions.Apply();
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct, zone: "America/Los_Angeles");
        // 6:30 PM on the 9th in Los Angeles, already the 10th in UTC.
        var evening = new DateTime(2026, 1, 9, 18, 30, 0);
        await using var provider = db.Services()
            .AddSingleton<IClock>(new TestClock(new DateTimeOffset(evening, TimeSpan.FromHours(-8))))
            .BuildServiceProvider();
        var task = await provider.GetRequiredService<SubjectService>().CreateAsync(SubjectTypes.Task, "Fix the gate", cancellationToken: Ct);
        await provider.GetRequiredService<StatusService>().ChangeStatusAsync(task.Urn, "In progress", Ct);
        await provider.GetRequiredService<JournalService>().AppendAsync(task.Urn, "Hinge is bent.", cancellationToken: Ct);
        var pilot = new PilotSubjectReader(BskReader.ConnectionStringFrom(db.ConnectionString));

        Assert.All(pilot.GetStatusHistory(task.Id), h => Assert.Equal(evening, h.OccurredAt));
        Assert.Equal(evening, Assert.Single(pilot.GetJournal(task.Id)).OccurredAt);
        Assert.Contains(pilot.GetConcerningEvents(task.Id), e => e.Kind == "journal" && e.OccurredAt == evening);
    }

    /// <summary>
    /// The class (code review CR231): every time the Pilot's reader selects is turned into the home
    /// zone's, but the ones listed here.
    /// </summary>
    [Fact]
    public void Every_time_the_Pilot_selects_is_the_home_zones()
    {
        var instants = new Dictionary<string, string>
        {
            ["running_since"] = "counted from DateTime.UtcNow, never shown",
            ["last_changed_at"] = "only sorts the timers",
            ["next_review_at"] = "no view shows it",
        };
        var source = File.ReadAllText(Path.Combine(RepoRoot.Path, "src", "LifeOs.Pilot", "Reader", "SubjectReader.cs"));
        var bare = System.Text.RegularExpressions.Regex.Matches(source, @"SELECT(?<list>.*?)\bFROM\b", System.Text.RegularExpressions.RegexOptions.Singleline)
            .SelectMany(m => System.Text.RegularExpressions.Regex.Matches(m.Groups["list"].Value, @"\b\w+_(at|since)\b(?! AT TIME ZONE bsk\.home_zone\(\))(?<!AS \w+)"))
            .Select(m => m.Value)
            .ToHashSet();

        Assert.Equal(instants.Keys.Order(), bare.Order());
    }
}
