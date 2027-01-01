using LifeOs.Desktop.Live;

namespace LifeOs.Tests;

/// <summary>The strip's live words (CAP-2): what's settled, what may still change, and what's silence.</summary>
public sealed class LiveTranscriptTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static float[] Talk(double seconds) => [.. Enumerable.Repeat(0.1f, (int)(seconds * LiveTranscript.Rate))];

    private static float[] Silence(double seconds) => new float[(int)(seconds * LiveTranscript.Rate)];

    [Fact]
    public async Task Words_settle_at_a_pause_and_silence_is_never_listened_to()
    {
        var model = new Model();
        var box = new List<string>();
        var live = new LiveTranscript(model.ListenAsync, box.Add);

        // Silence is dropped but for its end, where a word may be starting.
        Assert.Equal(LiveTranscript.Rate * 3 / 10, await live.ListenAsync(Silence(2), Ct));
        Assert.Equal(0, model.Passes);

        // Still talking: the next pass hears it all again and may change it.
        model.Hears = [new Heard(" Fix the", 0)];
        Assert.Equal(LiveTranscript.Rate, await live.ListenAsync(Talk(1), Ct));
        model.Hears = [new Heard(" Fix the latch.", 0)];
        Assert.Equal(0, await live.ListenAsync([.. Talk(2), .. Silence(1.5)], Ct));
        Assert.Equal(LiveTranscript.Rate * 23 / 10, model.Longest);
        model.Hears = [new Heard(" Then sweep.", 0)];
        await live.ListenAsync(Talk(1), Ct);

        Assert.Equal(["Fix the", "Fix the latch.", "Fix the latch. Then sweep."], box);
    }

    [Fact]
    public async Task A_long_stretch_settles_all_but_its_last_sentence()
    {
        var model = new Model { Hears = [new Heard("One.", 0), new Heard("Two.", 4), new Heard("Three and", 9)] };
        var box = new List<string>();
        var live = new LiveTranscript(model.ListenAsync, box.Add);

        Assert.Equal(4 * LiveTranscript.Rate, await live.ListenAsync(Talk(13), Ct));
        model.Hears = [new Heard("Three and four.", 0)];
        await live.ListenAsync(Talk(6), Ct);
        Assert.Equal(["One. Two. Three and", "One. Two. Three and four."], box);

        // With no sentence to break at, it still settles in the end.
        Assert.Equal(0, await live.ListenAsync(Talk(20), Ct));
    }

    [Fact]
    public async Task It_keeps_listening_as_sound_comes_in_until_stopped()
    {
        var first = new TaskCompletionSource();
        var second = new TaskCompletionSource();
        var model = new Model { Hears = [new Heard("words", 0)] };
        var live = new LiveTranscript(model.ListenAsync, _ => (first.Task.IsCompleted ? second : first).TrySetResult());
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        Task running = live.RunAsync(stop.Token);
        live.Add(Talk(1));
        await first.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        live.Add(Talk(1));
        await second.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        Assert.Equal(2 * LiveTranscript.Rate, model.Longest);

        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
    }

    private sealed class Model
    {
        public IReadOnlyList<Heard> Hears { get; set; } = [];

        public int Passes { get; private set; }

        public int Longest { get; private set; }

        public Task<IReadOnlyList<Heard>> ListenAsync(ReadOnlyMemory<float> sound, CancellationToken cancellationToken)
        {
            Passes++;
            Longest = Math.Max(Longest, sound.Length);
            return Task.FromResult(Hears);
        }
    }
}
