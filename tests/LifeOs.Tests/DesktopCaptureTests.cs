using System.Net.Http.Json;
using System.Text.Json;
using LifeOs.Application.Capture;
using LifeOs.Desktop.Live;
using LifeOs.Domain;

namespace LifeOs.Tests;

/// <summary>The desktop strip's Spark box against the real API: typed and spoken captures, kept or not, by the web's rules (CAP-1, CAP-2).</summary>
public sealed class DesktopCaptureTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static LifeOsClient Client(ApiTestHost host)
    {
        string token = host.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        return new LifeOsClient(
            new HttpClient { BaseAddress = host.Client.BaseAddress },
            (_, _) => Task.FromResult(token),
            _ => Task.FromResult(new PublicConfig("https://x.supabase.co", "key", DomainTestDatabase.ApiZone[HomeZone.ConfigurationKey]!)),
            TimeProvider.System);
    }

    private static async Task<List<JsonElement>> InboxAsync(ApiTestHost host)
        => [.. (await host.Client.GetFromJsonAsync<JsonElement>("/api/inbox", Ct)).EnumerateArray()];

    [Fact]
    public async Task A_typed_Spark_an_Idea_and_a_dictation_land_in_the_Inbox()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var mic = new Microphone { Says = ["ask about", "ask about the gate latch"] };
        var model = new CaptureModel(Client(host), mic, TimeProvider.System, _ => { });

        model.Text = "  Call the lumber yard\nbefore noon ";
        Assert.True(await model.SaveAsync(Ct), model.Error);
        Assert.Equal(("", "Captured to Inbox"), (model.Text, model.Hint));

        model.Text = "A bench under the window";
        model.IsIdea = true;
        Assert.True(await model.SaveAsync(Ct), model.Error);
        Assert.True(model.IsSpark);

        await model.RecordAsync();
        Assert.Equal("ask about the gate latch", model.Text);
        await model.StopAsync();
        Assert.True(model.Reviewing);
        model.Text += " today";
        Assert.True(await model.SaveAsync(Ct), model.Error);

        var inbox = await InboxAsync(host);
        Assert.Equal(3, inbox.Count);
        Assert.Contains(inbox, i => Text(i, "eventKind") == "note" && Text(i, "eventContent") == "Call the lumber yard\nbefore noon");
        Assert.Contains(inbox, i => Text(i, "subjectType") == "Idea" && Text(i, "subjectTitle") == "A bench under the window");
        // Its words alone: the recording is kept only when asked, or when there are none.
        Assert.Contains(inbox, i => Text(i, "eventKind") == "voice" && Text(i, "eventContent") == "ask about the gate latch today"
            && i.GetProperty("attachment").ValueKind == JsonValueKind.Null);

        static string? Text(JsonElement item, string name)
            => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    [Fact]
    public async Task The_recording_is_sent_when_kept_or_when_its_words_are_missing()
    {
        var api = new Sent();
        var mic = new Microphone { Says = ["the words"] };
        var model = new CaptureModel(api, mic, TimeProvider.System, _ => { });

        await model.RecordAsync();
        await model.StopAsync();
        Assert.False(model.KeepAudio);
        model.KeepAudio = true;
        await model.SaveAsync(Ct);
        Assert.Equal(("the words", true), api.Voice);

        // No words live or in the recording: the audio is kept, and the box can't say otherwise.
        mic.Says = [];
        mic.Off = true;
        await model.RecordAsync();
        Assert.Contains("after you stop", model.AudioNote);
        await model.StopAsync();
        Assert.True(model is { KeepAudio: true, MayChooseKeep: false });
        await model.SaveAsync(Ct);
        Assert.Equal(("", true), api.Voice);

        // Live words the recording doesn't bear out stay, and so does the audio.
        mic.Off = false;
        mic.Says = ["thank you"];
        mic.Written = "";
        await model.RecordAsync();
        await model.StopAsync();
        Assert.Contains("may be missing", model.AudioNote);
        await model.SaveAsync(Ct);
        Assert.Equal(("thank you", true), api.Voice);
    }

    [Fact]
    public async Task A_failure_keeps_the_draft_and_a_retry_is_the_same_capture()
    {
        var api = new Sent { Fails = new LifeOsException("Can't reach LifeOS.") };
        string? signedOut = null;
        var model = new CaptureModel(api, new Microphone(), TimeProvider.System, why => signedOut = why) { Text = "Buy screws", IsProblem = true };

        Assert.False(await model.SaveAsync(Ct));
        Assert.Equal(("Buy screws", "Problem", "Can't reach LifeOS."), (model.Text, model.Kind, model.Error));

        api.Fails = new SignedOutException("Your sign-in ended.");
        Assert.False(await model.SaveAsync(Ct));
        Assert.Equal(("Buy screws", "Your sign-in ended."), (model.Text, signedOut));

        api.Fails = null;
        Assert.True(await model.SaveAsync(Ct));
        Assert.Equal(3, api.Requests.Count);
        Assert.Single(api.Requests.Distinct());

        // The same words later are another capture.
        model.Text = "Buy screws";
        model.IsProblem = true;
        await model.SaveAsync(Ct);
        Assert.Equal(2, api.Requests.Distinct().Count());
    }

    [Fact]
    public async Task Did_it_logs_words_and_a_day_and_skips_the_Inbox()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var host = await ApiTestHost.StartAsync(db.ConnectionString, Ct, DomainTestDatabase.ApiZone);
        var today = await db.TodayAsync();
        var mic = new Microphone { Says = ["swept the garage"] };
        var api = Client(host);
        var model = new CaptureModel(api, mic, TimeProvider.System, _ => { });
        var logged = 0;
        model.Landed += () => logged++;

        // Spoken: the words go in, and no recording is offered or kept.
        model.IsDidIt = true;
        Assert.Equal(("What did you do?", "Log it", "Pick a day"), (model.Hint, model.SaveText, model.PickedDay));
        await model.RecordAsync();
        await model.StopAsync();
        Assert.True(model is { Reviewing: true, OffersAudio: false, AudioNote: null });
        Assert.True(await model.SaveAsync(Ct), model.Error);
        Assert.Equal(("Logged", true, true, 1), (model.Hint, model.IsSpark, model.DoneToday, logged));

        model.Text = "Helped a neighbor move a couch";
        model.IsDidIt = true;
        model.DoneYesterday = true;
        Assert.True(await model.SaveAsync(Ct), model.Error);

        // A day from the month: any up to today, and saving waits until one is picked.
        model.Text = "Fixed the side gate latch";
        model.IsDidIt = true;
        await model.PickDayAsync(Ct);
        Assert.False(await model.SaveAsync(Ct));
        Assert.Equal("Pick the day you did it first.", model.Error);
        Assert.False(model.Month!.CanGoOn);
        Assert.All(model.Month.Cells, c => Assert.Equal(c.Day <= today, c.Allowed));
        model.Month.Turn(-1);
        var day = today.AddMonths(-1);
        await model.Month.Cells.Single(c => c.Day == day && c.InMonth).PickAsync();
        Assert.Null(model.Month);
        Assert.Equal(Days.Say(day), model.PickedDay);
        Assert.True(await model.SaveAsync(Ct), model.Error);

        Assert.Equal("swept the garage", Assert.Single(await api.DoneAsync(today, Ct)).Title);
        Assert.Equal("Helped a neighbor move a couch", Assert.Single(await api.DoneAsync(today.AddDays(-1), Ct)).Title);
        Assert.Equal("Fixed the side gate latch", Assert.Single(await api.DoneAsync(day, Ct)).Title);
        Assert.Empty(await InboxAsync(host));
    }

    [Fact]
    public async Task Did_it_needs_words_and_a_retry_logs_it_once()
    {
        var api = new Sent { Fails = new LifeOsException("Can't reach LifeOS.") };
        var mic = new Microphone { Off = true };
        var model = new CaptureModel(api, mic, TimeProvider.System, _ => { }) { IsDidIt = true };

        await model.RecordAsync();
        await model.StopAsync();
        Assert.Contains("type what you did", model.AudioNote);
        Assert.False(model.CanSave);
        Assert.False(await model.SaveAsync(Ct));
        Assert.Equal("Say what you did first.", model.Error);

        model.Text = "Swept the garage";
        Assert.False(await model.SaveAsync(Ct));
        api.Fails = null;
        Assert.True(await model.SaveAsync(Ct));
        Assert.Equal(2, api.Requests.Count);
        Assert.Single(api.Requests.Distinct());
    }

    [Fact]
    public async Task Discarding_while_the_microphone_starts_or_runs_leaves_nothing()
    {
        var mic = new Microphone { Says = ["half a thought"], Starting = new TaskCompletionSource() };
        var model = new CaptureModel(new Sent(), mic, TimeProvider.System, _ => { });

        Task starting = model.RecordAsync();
        model.Discard();
        mic.Starting.SetResult();
        await starting;
        Assert.True(model is { Typing: true, Ready: true, HasDraft: false });

        mic.Starting = null;
        model.Text = "First,";
        await model.RecordAsync();
        Assert.Equal("First, half a thought", model.Text);
        model.Discard();
        Assert.True(model is { Typing: true, Text: "", HasDraft: false });
        Assert.False(await model.SaveAsync(Ct));
        Assert.Equal("Write something first.", model.Error);

        mic.Broken = "No microphone was found.";
        await model.RecordAsync();
        Assert.True(model is { Recording: false, Ready: true, Error: "No microphone was found." });
    }

    /// <summary>A capture's kind is Spark, and a client that still says Note means the same.</summary>
    [Theory]
    [InlineData(null, "Spark")]
    [InlineData("spark", "Spark")]
    [InlineData(" Note ", "Spark")]
    [InlineData("idea", "Idea")]
    [InlineData("Task", "")]
    public void A_note_is_a_Spark(string? said, string kind)
    {
        Assert.Equal(kind.Length > 0, InboxFilingService.TryKind(said, out var parsed));
        Assert.Equal(kind, parsed);
    }

    /// <summary>The live words are a first try: the whole recording's take their place, and do without them.</summary>
    [Fact]
    public async Task Stopping_takes_the_words_from_the_whole_recording()
    {
        var api = new Sent();
        var mic = new Microphone { Written = " Ask about the gate latch. " };
        var model = new CaptureModel(api, mic, TimeProvider.System, _ => { }) { Text = "Hardware store:" };

        await model.RecordAsync();
        await model.StopAsync();
        Assert.Equal("Hardware store: Ask about the gate latch.", model.Text);
        Assert.True(model is { KeepAudio: false, MayChooseKeep: true, AudioNote: null, CanSave: true });
        await model.SaveAsync(Ct);
        Assert.Equal(("Hardware store: Ask about the gate latch.", false), api.Voice);

        mic.Says = ["ask about", "ask about the great latch"];
        await model.RecordAsync();
        Assert.Equal(("ask about the great latch", null), (model.Text, model.AudioNote));
        await model.StopAsync();
        Assert.Equal("Ask about the gate latch.", model.Text);
        model.Discard();

        // A failure says so and keeps the audio.
        mic.Says = [];
        mic.CannotWrite = "Couldn't download the speech model.";
        await model.RecordAsync();
        await model.StopAsync();
        Assert.True(model is { Error: "Couldn't download the speech model.", KeepAudio: true, CanSave: true });
    }

    [Fact]
    public async Task Nothing_is_sent_while_the_words_are_being_written_down_and_discarding_stops_it()
    {
        var api = new Sent();
        var mic = new Microphone { Written = "too late", Writing = new TaskCompletionSource() };
        var model = new CaptureModel(api, mic, TimeProvider.System, _ => { });

        await model.RecordAsync();
        Task stopping = model.StopAsync();
        Assert.Contains("42%", model.Hint);
        Assert.Null(model.AudioNote);
        model.Text = "typed before";
        Assert.Equal(model.Hint, model.AudioNote);
        Assert.False(model.CanSave);
        Assert.False(await model.SaveAsync(Ct));

        model.Discard();
        Assert.True(mic.Stopped.IsCancellationRequested);
        mic.Writing.SetResult();
        await stopping;
        Assert.True(model is { Text: "", Ready: true, Typing: true, HasDraft: false });
    }

    private sealed class Microphone : IRecorder
    {
        /// <summary>What the whole recording comes to, or else the last live words.</summary>
        public string? Written { get; set; }

        public string? CannotWrite { get; set; }

        public TaskCompletionSource? Writing { get; set; }

        public CancellationToken Stopped { get; private set; }

        public async Task<string> WriteDownAsync(Action<int> downloading, CancellationToken cancellationToken)
        {
            Stopped = cancellationToken;
            if (Writing is not null)
            {
                downloading(42);
                await Writing.Task;
            }

            return CannotWrite is null ? Written ?? Says.LastOrDefault("") : throw new LifeOsException(CannotWrite);
        }

        public string[] Says { get; set; } = [];

        public bool Off { get; set; }

        public string? Broken { get; set; }

        public TaskCompletionSource? Starting { get; set; }

        public async Task StartAsync(Action<string> heard, Action deaf)
        {
            if (Broken is not null)
            {
                throw new LifeOsException(Broken);
            }

            if (Starting is not null)
            {
                await Starting.Task;
            }

            foreach (string words in Says)
            {
                heard(words);
            }

            if (Off)
            {
                deaf();
            }
        }

        public Task<VoiceRecording?> StopAsync() => Task.FromResult<VoiceRecording?>(new VoiceRecording([1, 2, 3], "audio/mp4", "voice.m4a"));

        public void Play()
        {
        }

        public void Discard()
        {
        }
    }

    private sealed class Sent : ILifeOs
    {
        public LifeOsException? Fails { get; set; }

        public List<Guid> Requests { get; } = [];

        public (string Transcript, bool Kept) Voice { get; private set; }

        public Task CaptureAsync(string text, string kind, Guid request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Fails is null ? Task.CompletedTask : Task.FromException(Fails);
        }

        public Task CaptureVoiceAsync(string transcript, string kind, VoiceRecording? keep, CancellationToken cancellationToken)
        {
            Voice = (transcript, keep is not null);
            return Task.CompletedTask;
        }

        public Task LogDoneAsync(string text, DateOnly on, Guid request, CancellationToken cancellationToken)
            => CaptureAsync(text, "Did it", request, cancellationToken);

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken) => Task.FromResult(new DateOnly(2027, 1, 1));

        public Task<IReadOnlyList<DoneRow>> DoneAsync(DateOnly day, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<InboxRow>> InboxAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task ParkAsync(Guid item, DateOnly until, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task DismissAsync(Guid item, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Guid> NewTaskAsync(string title, string? description, DateOnly planned, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Guid> MakeTaskAsync(Guid item, string title, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ObjectivesRead> ObjectivesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task PickAsync(Guid task, bool picked, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<TaskRow>> FindTasksAsync(string words, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<int> HourAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task PlanAsync(Guid task, DateOnly day, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task FlagAsync(Guid item, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<FocusRead> FocusAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task SettleAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
