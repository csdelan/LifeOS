using System.Runtime.InteropServices;

namespace LifeOs.Desktop.Live;

/// <summary>Some words and where they were said, in seconds from the start of what was listened to.</summary>
internal readonly record struct Heard(string Text, double Start);

/// <summary>
/// The words of a recording while it runs. A speech model takes a stretch of sound at a time, so this
/// has it listen again and again to what was said since the last settled words: those still change as
/// more is said, and settle at a pause or once the stretch is long. <paramref name="listen"/> is the
/// model; <paramref name="heard"/> is told all the words so far.
/// </summary>
internal sealed class LiveTranscript(Func<ReadOnlyMemory<float>, CancellationToken, Task<IReadOnlyList<Heard>>> listen, Action<string> heard)
{
    /// <summary>Samples a second, mono, which is what the model takes.</summary>
    public const int Rate = 16000;

    private const int Frame = Rate / 10;
    private const int Pause = Rate * 12 / 10;
    private const int Long = Rate * 12;
    private const int TooLong = Rate * 20;

    /// <summary>Below this (-50 dB) a tenth of a second is silence. The model makes up words for silence.</summary>
    private const float Quiet = 0.003f;

    private readonly Lock _lock = new();
    private readonly List<float> _sound = [];
    private string _settled = "";

    /// <summary>More sound, from any thread.</summary>
    public void Add(ReadOnlySpan<float> samples)
    {
        lock (_lock)
        {
            _sound.AddRange(samples);
        }
    }

    /// <summary>Listens until it's cancelled.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        int listened = 0;
        TimeSpan took = TimeSpan.Zero;
        while (true)
        {
            // Rests as long as the last pass took, so a slow PC isn't kept busy the whole time.
            await Task.Delay(took > TimeSpan.FromMilliseconds(300) ? took : TimeSpan.FromMilliseconds(300), cancellationToken);
            float[] sound;
            lock (_lock)
            {
                sound = [.. _sound];
            }

            if (sound.Length - listened < Rate / 2)
            {
                continue;
            }

            long started = TimeProvider.System.GetTimestamp();
            listened = await ListenAsync(sound, cancellationToken);
            took = TimeProvider.System.GetElapsedTime(started);
        }
    }

    /// <summary>One pass over what isn't settled. Answers how much of what's left it has listened to.</summary>
    internal async Task<int> ListenAsync(float[] sound, CancellationToken cancellationToken)
    {
        int spoke = LastSound(sound);
        if (spoke == 0)
        {
            // Silence: keeps the last of it, where a word may be starting.
            return Forget(sound.Length, sound.Length - Frame * 3);
        }

        // Without the silence after the last word, for which it would make up more.
        IReadOnlyList<Heard> pieces = await listen(sound.AsMemory(0, Math.Min(sound.Length, spoke + Frame * 3)), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        string words = Join(pieces);
        if (words.Length > 0)
        {
            heard(Join(_settled, words));
        }

        if (sound.Length - spoke >= Pause || sound.Length >= TooLong)
        {
            _settled = Join(_settled, words);
            return Forget(sound.Length, sound.Length);
        }

        if (sound.Length >= Long && pieces.Count > 1)
        {
            // All but the last sentence, which may still be going on.
            _settled = Join(_settled, Join([.. pieces.SkipLast(1)]));
            return Forget(sound.Length, (int)(pieces[^1].Start * Rate));
        }

        return sound.Length;
    }

    private int Forget(int length, int samples)
    {
        samples = Math.Clamp(samples, 0, length);
        lock (_lock)
        {
            _sound.RemoveRange(0, Math.Min(samples, _sound.Count));
        }

        return length - samples;
    }

    /// <summary>Where the last sound ends, or 0 when it's all silence.</summary>
    private static int LastSound(ReadOnlySpan<float> sound)
    {
        for (int end = sound.Length; end > 0; end -= Frame)
        {
            ReadOnlySpan<float> frame = sound[Math.Max(0, end - Frame)..end];
            float sum = 0;
            foreach (float sample in frame)
            {
                sum += sample * sample;
            }

            if (sum > Quiet * Quiet * frame.Length)
            {
                return end;
            }
        }

        return 0;
    }

    private static string Join(IReadOnlyList<Heard> pieces) => pieces.Aggregate("", (all, piece) => Join(all, piece.Text));

    private static string Join(string first, string then)
        => first.Length == 0 ? then.Trim() : then.Trim() is { Length: > 0 } more ? $"{first} {more}" : first;

    /// <summary>16-bit sound, as a microphone or a WAV file has it, as the model takes it.</summary>
    public static float[] FromPcm(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(bytes);
        float[] samples = new float[pcm.Length];
        for (int i = 0; i < pcm.Length; i++)
        {
            samples[i] = pcm[i] / 32768f;
        }

        return samples;
    }
}
