using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Capture;
using LifeOs.Application.Subjects;
using LifeOs.Desktop.Live;
using LifeOs.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOs.Tests;

/// <summary>
/// The desktop strip's today list and timer against the real API: what it reads, and that its timer
/// changes a Task's status only where the web's does (TASKS-2).
/// </summary>
public sealed class DesktopTodayTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<Guid> TaskAsync(ApiTestHost host, string title, string key, DateOnly day)
    {
        var response = await host.Client.PostAsJsonAsync(
            "/api/subjects",
            new { type = SubjectTypes.Task, title, attrs = new Dictionary<string, string> { [key] = day.ToString("yyyy-MM-dd") } },
            Ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    private static async Task<string?> StatusAsync(ApiTestHost host, Guid id)
        => (await host.Client.GetFromJsonAsync<JsonElement>($"/api/subjects/{id}/list-item", Ct)).GetProperty("status").GetString();

    private static TodayModel Model(ApiTestHost host)
    {
        var model = new TodayModel(Client(host), TimeProvider.System);
        model.SetSignedIn(true);
        return model;
    }

    private static LifeOsClient Client(ApiTestHost host, TimeProvider? clock = null)
    {
        // The host's client carries the owner's token already; the strip sends the same one itself.
        string token = host.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        return new LifeOsClient(
            new HttpClient { BaseAddress = host.Client.BaseAddress },
            (_, _) => Task.FromResult(token),
            _ => Task.FromResult(new PublicConfig("https://x.supabase.co", "key", DomainTestDatabase.ApiZone[HomeZone.ConfigurationKey]!)),
            clock ?? TimeProvider.System);
    }

    [Fact]
    public async Task It_lists_what_is_due_or_planned_by_today_and_runs_one_timer_at_a_time()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var today = await db.TodayAsync();
        var late = await TaskAsync(host, "Buy lumber", "due", today.AddDays(-2));
        var planned = await TaskAsync(host, "Pour footings", "scheduled", today);
        await TaskAsync(host, "Paint the shed", "due", today.AddDays(5));
        var model = Model(host);

        await model.RefreshAsync(Ct);

        Assert.Null(model.Message);
        Assert.Equal([late, planned], model.Tasks.Select(t => t.Id));
        Assert.True(model.Tasks[0].Late);
        Assert.Equal("Planned today", model.Tasks[1].When);
        Assert.Equal("2 today", model.Count);

        // Start asks before it moves a Not started Task, as the web does; leaving it changes nothing.
        await model.TimeAsync(late, "start", Ct);
        Assert.True(model.Running);
        Assert.Contains("In progress", model.Question);
        Assert.Equal("Not started", await StatusAsync(host, late) ?? "Not started");
        await model.AnswerAsync(false, Ct);
        Assert.Null(model.Question);
        Assert.Equal("Not started", await StatusAsync(host, late) ?? "Not started");

        // Another start pauses the first and says so; saying yes moves the Task.
        await model.TimeAsync(planned, "start", Ct);
        Assert.Equal("Paused the timer on Buy lumber.", model.Message);
        Assert.Equal(["paused", "running"], model.Tasks.Select(t => t.State));
        await model.AnswerAsync(true, Ct);
        Assert.Equal("In progress", await StatusAsync(host, planned));
        Assert.True(model.Running);

        await model.PauseOrResumeAsync(Ct);
        Assert.False(model.Running);
        await model.PauseOrResumeAsync(Ct);
        Assert.Equal("Pour footings", model.TimerTitle);
        Assert.Null(model.Question);

        // Stop leaves the status alone, and the paused timer shows again.
        await model.StopAsync(Ct);
        Assert.Equal("In progress", await StatusAsync(host, planned));
        Assert.Equal("Buy lumber", model.TimerTitle);

        // Complete asks, then closes the Task, which leaves the list.
        await model.CompleteAsync(Ct);
        Assert.Contains("Complete Buy lumber?", model.Question);
        Assert.Equal("paused", model.Tasks[0].State);
        await model.AnswerAsync(true, Ct);
        Assert.Equal("Completed", await StatusAsync(host, late));
        Assert.Equal([planned], model.Tasks.Select(t => t.Id));
        Assert.False(model.HasTimer);
    }

    [Fact]
    public async Task A_refused_timer_says_the_kernels_reason_and_shows_what_is_true_now()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var task = await TaskAsync(host, "Buy lumber", "due", await db.TodayAsync());
        var model = Model(host);
        await model.RefreshAsync(Ct);

        // The web started it meanwhile.
        (await host.Client.PostAsJsonAsync("/api/timer", new { task = task.ToString(), action = "start" }, Ct)).EnsureSuccessStatusCode();
        await model.TimeAsync(task, "start", Ct);

        Assert.Contains("already running", model.Message);
        Assert.True(model.Running);
        Assert.Null(model.Question);
    }

    [Fact]
    public async Task A_parked_task_leaves_today_and_what_comes_back_waits_on_a_card()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var today = await db.TodayAsync();
        await using var before = db.Services().AddSingleton<IClock>(TestClock.Ticking(DateTimeOffset.UtcNow.AddDays(-10))).BuildServiceProvider();
        var then = await before.GetRequiredService<IHomeCalendar>().TodayAsync(Ct);
        var spark = (await before.GetRequiredService<CaptureService>().CaptureNoteAsync("See if the chair helps\nafter a week", Ct)).EventId;
        await before.GetRequiredService<TriageService>().FlagAsync(spark.ToString(), Ct);
        await before.GetRequiredService<TriageService>().ParkAsync(spark.ToString(), then.AddDays(2), Ct);
        var gate = await TaskAsync(host, "Fix the gate", "due", today);
        var shoes = await TaskAsync(host, "Order shoes", "due", today);
        var model = Model(host);
        await model.RefreshAsync(Ct);
        Assert.Equal((2, true, false), (model.Tasks.Count, model.HasBack, model.HasDone));

        // The choices open under the one asked for, and close when asked again.
        model.AskToPark(gate);
        Assert.Equal([gate], model.Tasks.Where(t => t.Park is not null).Select(t => t.Id));
        model.AskToPark(gate);
        Assert.All(model.Tasks, t => Assert.Null(t.Park));

        model.AskToPark(gate);
        var choices = model.Tasks.Single(t => t.Id == gate).Park!;
        Assert.Equal(today.AddDays(1), choices.Days[0].Day);
        await model.ParkAsync(choices.Days[0].Day, Ct);
        Assert.Equal($"Parked Fix the gate until {Days.Say(today.AddDays(1))}.", model.Message);
        Assert.Equal([shoes], model.Tasks.Select(t => t.Id));

        // A day from the month, which offers none before tomorrow.
        model.AskToPark(shoes);
        model.PickParkDay();
        var month = model.Tasks[0].Park!.Month!;
        Assert.All(month.Cells, c => Assert.Equal(c.Day > today, c.Allowed));
        month.Turn(1);
        await month.Cells.First(c => c.InMonth && c.Allowed).PickAsync();
        Assert.Empty(model.Tasks);

        // What was parked ten days ago until eight ago waits on a card, by its first line.
        var back = Assert.Single(model.Back);
        Assert.Equal(("See if the chair helps", "1 back"), (back.Title, model.BackCount));
        Assert.Equal($"Back since {Days.Say(then.AddDays(2))}, parked {Days.Say(then)}", back.When);

        // It can be parked again, or dismissed.
        model.AskToPark(spark);
        Assert.NotNull(model.Back[0].Park);
        await model.DismissAsync(spark, Ct);
        Assert.False(model.HasBack);

        (await host.Client.PostAsJsonAsync("/api/done", new { text = "Swept the garage" }, Ct)).EnsureSuccessStatusCode();
        await model.RefreshAsync(Ct);
        Assert.Equal("Done today, 1", model.DoneCount);
        Assert.Equal(("Swept the garage", false), (model.DoneToday[0].Title, model.DoneToday[0].IsTask));
    }

    [Fact]
    public async Task What_was_just_captured_waits_in_the_Inbox_to_be_parked_made_a_task_or_dismissed()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var today = await db.TodayAsync();
        async Task CaptureAsync(string text, string type)
            => (await host.Client.PostAsJsonAsync("/api/capture", new { text, type }, Ct)).EnsureSuccessStatusCode();
        await CaptureAsync("See if the chair helps", "Spark");
        await CaptureAsync("A bench under the window", "Idea");
        await CaptureAsync("Fix the latch\nbefore the windy weekend", "Spark");
        var model = Model(host);
        await model.RefreshAsync(Ct);

        // Newest first, beside the focus list, which none of it is in.
        Assert.True(model is { ShowsFocus: true, HasBack: false, Tasks.Count: 0 });
        model.ShowsInbox = true;
        Assert.Equal("Inbox, 3", model.InboxTab);
        Assert.Equal(["Fix the latch", "A bench under the window", "See if the chair helps"], model.Inbox.Select(i => i.Title));
        Assert.StartsWith("Spark, today ", model.Inbox[0].When);
        Assert.StartsWith("Idea, today ", model.Inbox[1].When);
        var (latch, bench, chair) = (model.Inbox[0].Item, model.Inbox[1].Item, model.Inbox[2].Item);

        // Opened, it shows the rest of its words. Parking takes it out, and Undo brings it back.
        model.OpenItem(latch);
        Assert.Equal((true, "before the windy weekend"), (model.Inbox[0].HasMore, model.Inbox[0].More));
        model.AskToPark(chair);
        await model.ParkAsync(model.Inbox[2].Park!.Days[0].Day, Ct);
        Assert.Equal(($"Parked See if the chair helps until {Days.Say(today.AddDays(1))}.", true, 2), (model.Message, model.CanUndo, model.Inbox.Count));
        await model.UndoAsync(Ct);
        Assert.Equal((false, 3), (model.CanUndo, model.Inbox.Count));
        await model.DismissAsync(chair, Ct);
        Assert.Equal(("Dismissed See if the chair helps.", true), (model.Message, model.CanUndo));

        // A Task by its title, which can be changed first; reading again doesn't disturb it.
        model.DraftTask();
        var writing = model.Inbox;
        writing[0].Draft!.Title = " ";
        await model.MakeTaskAsync(cancellationToken: Ct);
        Assert.Contains("title", model.Message);
        writing[0].Draft!.Title = "Fix the gate latch ";
        await model.RefreshAsync(Ct);
        Assert.Same(writing, model.Inbox);
        await model.MakeTaskAsync(cancellationToken: Ct);
        Assert.Equal(("Made the task Fix the gate latch.", false), (model.Message, model.CanUndo));
        Assert.Equal([bench], model.Inbox.Select(i => i.Item));
        var tasks = await host.Client.GetFromJsonAsync<JsonElement>("/api/subjects?type=Task", Ct);
        Assert.Equal("Fix the gate latch", Assert.Single(tasks.EnumerateArray().ToList()).GetProperty("title").GetString());
        Assert.Empty(model.Tasks);

        // Do it today: the same, and it's planned for today, so it's in the focus list.
        model.OpenItem(bench);
        model.DraftTask();
        await model.MakeTaskAsync(forToday: true, Ct);
        Assert.Equal(("A bench under the window is in today's list.", 0), (model.Message, model.Inbox.Count));
        Assert.Equal([("A bench under the window", "Planned today")], model.Tasks.Select(t => (t.Title, t.When)));
    }

    /// <summary>A timer left running is asked about once it has run long, then again as long after; never one that's over.</summary>
    [Fact]
    public async Task A_timer_left_running_is_asked_about()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var run = await TaskAsync(host, "Easy run", "due", await db.TodayAsync());
        var clock = new Later();
        var model = new TodayModel(Client(host), clock);
        model.SetSignedIn(true);
        await model.RefreshAsync(Ct);
        var after = TimeSpan.FromMinutes(90);
        Assert.Null(await model.NudgeAsync(after, Ct));
        await model.TimeAsync(run, "start", Ct);

        clock.By = TimeSpan.FromMinutes(89);
        Assert.Null(await model.NudgeAsync(after, Ct));
        clock.By = TimeSpan.FromMinutes(91);
        var nudge = await model.NudgeAsync(after, Ct);
        Assert.Equal((run, "Easy run", "The timer has been running for 1h 31m. Still on it?"), (nudge!.Task, nudge.Title, nudge.Says));

        // "Still on it" needs no answer: it asks again 90 minutes later, not before.
        clock.By = TimeSpan.FromMinutes(180);
        Assert.Null(await model.NudgeAsync(after, Ct));
        clock.By = TimeSpan.FromMinutes(182);
        Assert.NotNull(await model.NudgeAsync(after, Ct));

        // Stopped on the web meanwhile: it finds that out instead of asking.
        clock.By = TimeSpan.FromMinutes(300);
        (await host.Client.PostAsJsonAsync("/api/timer", new { task = run, action = "stop" }, Ct)).EnsureSuccessStatusCode();
        Assert.True(model.Running);
        Assert.Null(await model.NudgeAsync(after, Ct));
        Assert.False(model.HasTimer);
    }

    /// <summary>Today's objectives (TODAY-1): starred in the focus list, found, or named, three at most.</summary>
    [Fact]
    public async Task Objectives_are_starred_found_or_named_and_leave_the_focus_list()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var today = await db.TodayAsync();
        var run = await TaskAsync(host, "Easy run", "due", today);
        var sweep = await TaskAsync(host, "Sweep the garage", "due", today);
        var shed = await TaskAsync(host, "Paint the shed", "due", today.AddDays(30));
        var model = Model(host);
        await model.RefreshAsync(Ct);
        Assert.Equal((true, true, false, "2 today"), (model.NoObjectives, model.CanAdd, model.ShowsList, model.Count));

        await model.PickAsync(run, true, Ct);
        Assert.Equal([sweep], model.Tasks.Select(t => t.Id));

        // One that isn't due is found by its words, and its own dates don't change.
        model.Adding = true;
        await model.FindAsync("shed paint", Ct);
        Assert.Equal([shed], model.Found.Select(t => t.Id));
        await model.PickAsync(shed, true, Ct);
        Assert.False(model.Adding);
        Assert.Equal([("Easy run", "Due today · Not started"), ("Paint the shed", $"Due {Days.Say(today.AddDays(30))} · Not started")],
            model.Objectives.Select(t => (t.Title, t.About)));

        // A name with no task makes one, planned for today; the same name again picks that one.
        foreach (var attempt in new[] { 1, 2 })
        {
            model.Adding = true;
            await model.FindAsync("Call Sam", Ct);
            await model.PickNamedAsync(Ct);
            Assert.Equal(["Easy run", "Paint the shed", "Call Sam"], model.Objectives.Select(t => t.Title));
            Assert.Equal((false, "Planned today"), (model.CanAdd, model.Objectives[2].When));
            if (attempt == 1)
            {
                await model.PickAsync(model.Objectives[2].Id, false, Ct);
                Assert.Equal(["Call Sam", "Sweep the garage"], model.Tasks.Select(t => t.Title).Order());
            }
        }

        await model.PickAsync(sweep, true, Ct);
        Assert.Contains("Take one off first", model.Message);

        // It's timed, and finished, where it is: on the objectives, not among the rest of what's done.
        await model.TimeAsync(shed, "start", Ct);
        Assert.Contains("Move Paint the shed", model.Question);
        await model.CompleteAsync(Ct);
        await model.AnswerAsync(true, Ct);
        Assert.Equal((true, false, "1 of 3"), (model.Objectives[1].Done, model.HasDone, model.Count));
    }

    /// <summary>Asked once, by mid-morning, while nothing is picked.</summary>
    [Fact]
    public async Task The_day_is_asked_for_its_objectives_once()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var run = await TaskAsync(host, "Easy run", "due", await db.TodayAsync());
        var clock = new Later();
        var api = Client(host, clock);
        clock.By = TimeSpan.FromHours(10 - await api.HourAsync(Ct)); // ten in the morning, today
        var model = new TodayModel(api, clock);
        model.SetSignedIn(true);
        await model.RefreshAsync(Ct);

        Assert.False(await model.PickNudgeAsync(11, Ct)); // not yet
        clock.By += TimeSpan.FromMinutes(2);
        Assert.True(await model.PickNudgeAsync(10, Ct));
        clock.By += TimeSpan.FromMinutes(2);
        Assert.False(await model.PickNudgeAsync(10, Ct)); // once a day

        // Nor when the day is mostly over.
        var late = new TodayModel(api, clock);
        late.SetSignedIn(true);
        await late.RefreshAsync(Ct);
        clock.By += TimeSpan.FromHours(7);
        Assert.False(await late.PickNudgeAsync(10, Ct));
        clock.By -= TimeSpan.FromHours(7);

        // Picked on another computer: it finds that out instead of asking.
        var other = new TodayModel(api, clock);
        other.SetSignedIn(true);
        await other.RefreshAsync(Ct);
        (await host.Client.PostAsJsonAsync("/api/focus/today", new { taskId = run, picked = true }, Ct)).EnsureSuccessStatusCode();
        Assert.True(other.NoObjectives);
        Assert.False(await other.PickNudgeAsync(10, Ct));
    }

    private sealed class Later : TimeProvider
    {
        public TimeSpan By { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + By;
    }

    /// <summary>Do it (CAP-8): from words to a running timer in one go, and done in one click.</summary>
    [Fact]
    public async Task Do_it_makes_a_task_in_progress_times_it_and_completes_without_asking()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var run = await TaskAsync(host, "Easy run", "due", await db.TodayAsync());
        var model = Model(host);
        var capture = new CaptureModel(Client(host), new NoMicrophone(), TimeProvider.System, _ => { });
        capture.Started += model.Started;
        await model.RefreshAsync(Ct);
        await model.TimeAsync(run, "start", Ct);
        Assert.True(model.HasQuestion);

        capture.IsDoIt = true;
        Assert.Equal(("What are you doing now?", "Start", false), (capture.Hint, capture.SaveText, capture.CanSave));
        Assert.False(await capture.SaveAsync(Ct));
        capture.Text = "Water the plants\nand the ferns upstairs";
        Assert.True(await capture.SaveAsync(Ct), capture.Error);
        Assert.Equal(("Started, and paused Easy run", true), (capture.Hint, capture.IsSpark));
        await model.RefreshAsync(Ct);

        // Running, in today's list, and the question about the paused one is gone.
        Assert.Equal(("Water the plants", true, false), (model.Headline, model.Running, model.HasQuestion));
        var line = model.Tasks.Single(t => t.Title == "Water the plants");
        Assert.Equal(("In progress", "Planned today"), (line.Status, line.When));
        Assert.Empty(model.Inbox);

        await model.CompleteAsync(Ct);
        Assert.False(model.HasQuestion);
        Assert.Equal("Completed", await StatusAsync(host, line.Id));
        Assert.Equal([("Water the plants", true)], model.DoneToday.Select(d => (d.Title, d.IsTask)));

        // What it paused is back, and that one still asks.
        Assert.Equal(("Easy run", false), (model.TimerTitle, model.Running));
        await model.CompleteAsync(Ct);
        Assert.Contains("Complete Easy run?", model.Question);
    }

    /// <summary>Whichever step of a Do it fails or loses its answer, trying again finishes the same Task.</summary>
    [Theory]
    [InlineData("api/subjects", true)]
    [InlineData("api/status", false)]
    [InlineData("api/timer", false)]
    [InlineData("api/timer", true)]
    public async Task A_Do_it_tried_again_makes_no_second_task(string path, bool reached)
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var line = new BadLine(path, reached);
        string token = host.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        var api = new LifeOsClient(
            new HttpClient(line) { BaseAddress = host.Client.BaseAddress },
            (_, _) => Task.FromResult(token),
            _ => Task.FromResult(new PublicConfig("https://x.supabase.co", "key", DomainTestDatabase.ApiZone[HomeZone.ConfigurationKey]!)),
            TimeProvider.System);
        var capture = new CaptureModel(api, new NoMicrophone(), TimeProvider.System, _ => { }) { IsDoIt = true, Text = "Water the plants" };

        Assert.False(await capture.SaveAsync(Ct));
        Assert.Equal(("Water the plants", true), (capture.Text, capture.HasError));
        Assert.True(await capture.SaveAsync(Ct), capture.Error);

        var model = Model(host);
        await model.RefreshAsync(Ct);
        Assert.Equal(("In progress", "running"), (Assert.Single(model.Tasks).Status, model.Tasks[0].State));
    }

    /// <summary>A connection that fails once on a path, before or after the API has done what it asked.</summary>
    private sealed class BadLine(string path, bool reached) : DelegatingHandler(new HttpClientHandler())
    {
        private bool _failed;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            bool fail = !_failed && request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath.EndsWith(path, StringComparison.Ordinal);
            _failed |= fail;
            if (fail && !reached)
            {
                throw new HttpRequestException("down");
            }

            var answer = await base.SendAsync(request, cancellationToken);
            if (!fail)
            {
                return answer;
            }

            answer.Dispose();
            throw new HttpRequestException("lost");
        }
    }

    private sealed class NoMicrophone : IRecorder
    {
        public Task StartAsync(Action<string> heard, Action deaf) => throw new NotSupportedException();

        public Task<VoiceRecording?> StopAsync() => throw new NotSupportedException();

        public Task<string> WriteDownAsync(Action<int> downloading, CancellationToken cancellationToken) => throw new NotSupportedException();

        public void Play() => throw new NotSupportedException();

        public void Discard()
        {
        }
    }

    [Fact]
    public void A_month_runs_Monday_to_Sunday()
    {
        var month = new MonthModel(new DateOnly(2027, 2, 10), null, null, _ => Task.CompletedTask);
        Assert.Equal(("February 2027", 28, new DateOnly(2027, 2, 1)), (month.Title, month.Cells.Count, month.Cells[0].Day));
        month.Turn(-1);
        Assert.Equal(("January 2027", 35, new DateOnly(2026, 12, 28)), (month.Title, month.Cells.Count, month.Cells[0].Day));
        month.Turn(4);
        Assert.Equal(("May 2027", 42), (month.Title, month.Cells.Count));
    }

    [Fact]
    public void Time_reads_as_the_web_shows_it()
    {
        Assert.Equal(["0:05", "12:34", "1:02:03"], new long[] { 5, 754, 3723 }.Select(TodayModel.FormatClock));
        Assert.Equal(["45s", "25m", "1h 20m", "3h"], new long[] { 45, 1500, 4800, 10800 }.Select(TodayModel.FormatTracked));
    }
}

/// <summary>The desktop strip's sign-in: what it sends Supabase, and when it keeps or drops a session.</summary>
public sealed class DesktopSessionTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly PublicConfig Site = PublicConfig.Parse(
        """window.__LIFEOS_PUBLIC_CONFIG__={"apiBaseUrl":"/","supabaseUrl":"https://x.supabase.co","supabaseAnonKey":"anon","homeTimeZone":"America/Los_Angeles"};""");

    private sealed class Store(string? token) : ITokenStore
    {
        public string? Token { get; private set; } = token;

        public string? Read() => Token;

        public void Write(string? refreshToken) => Token = refreshToken;
    }

    private sealed class Supabase(Func<string, string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Url, string Body)> Asked { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("anon", request.Headers.GetValues("apikey").Single());
            Asked.Add((request.RequestUri!.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken)));
            return answer(Asked[^1].Url, Asked[^1].Body);
        }
    }

    private static HttpResponseMessage Tokens(int n, int seconds = 3600) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { access_token = $"access-{n}", refresh_token = $"refresh-{n}", expires_in = seconds }),
    };

    private static Session Of(Supabase supabase, Store store) => new(new HttpClient(supabase), _ => Task.FromResult(Site), store, TimeProvider.System);

    [Fact]
    public async Task Signing_in_trades_the_browsers_code_with_the_verifier_it_was_asked_for_with()
    {
        var supabase = new Supabase((_, _) => Tokens(1));
        var store = new Store(null);
        var session = Of(supabase, store);
        Uri? page = null;

        await session.SignInAsync((start, _) => { page = start; return Task.FromResult("the-code"); }, Ct);

        var query = System.Web.HttpUtility.ParseQueryString(page!.Query);
        Assert.Equal("http://localhost:5173", query["redirect_to"]);
        var sent = JsonDocument.Parse(supabase.Asked.Single().Body).RootElement;
        Assert.Equal("the-code", sent.GetProperty("auth_code").GetString());
        var challenge = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(sent.GetProperty("code_verifier").GetString()!));
        Assert.Equal(query["code_challenge"], Convert.ToBase64String(challenge).TrimEnd('=').Replace('+', '-').Replace('/', '_'));
        Assert.Equal("refresh-1", store.Token);
        Assert.Equal("access-1", await session.TokenAsync(false, Ct));
    }

    [Fact]
    public async Task A_token_is_renewed_once_for_all_who_ask_and_the_new_refresh_token_is_kept()
    {
        var n = 1;
        var supabase = new Supabase((_, _) => Tokens(++n));
        var store = new Store("refresh-1");
        var session = Of(supabase, store);

        var tokens = await Task.WhenAll(session.TokenAsync(false, Ct), session.TokenAsync(false, Ct));

        Assert.Equal(["access-2", "access-2"], tokens);
        Assert.Contains("refresh-1", supabase.Asked.Single().Body);
        Assert.Equal("refresh-2", store.Token);
        Assert.Equal("access-3", await session.TokenAsync(true, Ct));
    }

    [Fact]
    public async Task A_refused_session_is_dropped_and_a_failing_service_keeps_it()
    {
        var store = new Store("refresh-1");
        var down = Of(new Supabase((_, _) => new(HttpStatusCode.ServiceUnavailable)), store);
        Assert.IsNotType<SignedOutException>(await Assert.ThrowsAsync<LifeOsException>(() => down.TokenAsync(false, Ct)));
        Assert.Equal("refresh-1", store.Token);

        var ended = Of(new Supabase((_, _) => new(HttpStatusCode.BadRequest)), store);
        await Assert.ThrowsAsync<SignedOutException>(() => ended.TokenAsync(false, Ct));
        Assert.Null(store.Token);
        Assert.False(ended.SignedIn);
    }

    [Fact]
    public async Task Signing_out_ends_this_computers_session_only()
    {
        var supabase = new Supabase((url, _) => url.Contains("logout", StringComparison.Ordinal) ? new(HttpStatusCode.NoContent) : Tokens(2));
        var store = new Store("refresh-1");

        await Of(supabase, store).SignOutAsync(Ct);

        Assert.EndsWith("/logout?scope=local", supabase.Asked[^1].Url);
        Assert.Null(store.Token);
    }

    [Fact]
    public async Task The_browser_brings_the_code_back_past_its_other_requests()
    {
        const int port = 51739;
        using var browser = new HttpClient();

        var code = await SignInReturn.WaitAsync(
            new Uri("https://x.supabase.co/auth"),
            page => Task.Run(async () =>
            {
                using var icon = await browser.GetAsync($"http://127.0.0.1:{port}/favicon.ico", Ct);
                Assert.Equal(HttpStatusCode.NotFound, icon.StatusCode);
                (await browser.GetAsync($"http://127.0.0.1:{port}/?code=a%2Bb", Ct)).Dispose();
            }, Ct),
            Ct,
            port);

        Assert.Equal("a+b", code);

        var refused = await Assert.ThrowsAsync<LifeOsException>(() => SignInReturn.WaitAsync(
            new Uri("https://x.supabase.co/auth"),
            page => browser.GetAsync($"http://127.0.0.1:{port}/?error=access_denied&error_description=Not+you", Ct),
            Ct,
            port));
        Assert.Contains("Not you", refused.Message);
    }
}
