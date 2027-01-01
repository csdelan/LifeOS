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

        // Dictation off: the audio is kept, and the box can't say otherwise.
        mic.Says = [];
        mic.Off = true;
        await model.RecordAsync();
        Assert.True(model.SpeechIsOff);
        await model.StopAsync();
        Assert.True(model is { KeepAudio: true, MayChooseKeep: false });
        await model.SaveAsync(Ct);
        Assert.Equal(("", true), api.Voice);

        // It heard, but made out no words.
        mic.Off = false;
        await model.RecordAsync();
        await model.StopAsync();
        Assert.Contains("only the audio", model.AudioNote);
        await model.SaveAsync(Ct);
        Assert.Equal(("", true), api.Voice);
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

    private sealed class Microphone : IRecorder
    {
        public string[] Says { get; set; } = [];

        public bool Off { get; set; }

        public string? Broken { get; set; }

        public TaskCompletionSource? Starting { get; set; }

        public async Task StartAsync(Action<string> heard, Action<bool> deaf)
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
                deaf(true);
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

        public Task<FocusRead> FocusAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task SettleAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
