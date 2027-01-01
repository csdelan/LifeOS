using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LifeOs.Desktop.Live;
using Whisper.net;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

namespace LifeOs.Desktop;

/// <summary>
/// Speech to words on this computer, with the Whisper speech models: no account, no Windows setting,
/// and the audio goes nowhere. A small model keeps up with someone talking, and a larger one, which
/// makes fewer mistakes, writes down the whole recording once it stops. Each is downloaded once, the
/// first time it's needed.
/// </summary>
internal static partial class SpeechToText
{
    private static readonly Model Quick = new("ggml-base.en-q5_1.bin", "4baf70dd0d7c4247ba2b81fafd9c01005ac77c2f9ef064e00dcf195d0e2fdd2f");
    private static readonly Model Careful = new("ggml-small.en-q5_1.bin", "bfdff4894dcb76bbf647d56263ea2a96645423f1669176f4844a1bf8e478ad30");

    private static int Threads => Math.Clamp(Environment.ProcessorCount / 2, 2, 8);

    /// <summary>Downloads the model for live words, if it isn't here yet.</summary>
    public static Task GetReadyAsync() => Quick.GetAsync(_ => { }, CancellationToken.None);

    /// <summary>Tells <paramref name="heard"/> the words of <paramref name="sound"/>'s recording as they're said, until it's cancelled.</summary>
    /// <param name="sound">Is given the transcript to add its sound to.</param>
    public static async Task FollowAsync(Action<LiveTranscript> sound, Action<string> heard, CancellationToken cancellationToken)
    {
        WhisperFactory? model = null;
        LiveTranscript live = new((samples, stop) => ListenAsync(model!, samples, stop), heard);
        sound(live);
        await Quick.GetAsync(_ => { }, cancellationToken);
        using WhisperFactory loaded = await Task.Run(Quick.Load, cancellationToken);
        model = loaded;
        await Task.Run(() => live.RunAsync(cancellationToken), cancellationToken);
    }

    private static async Task<IReadOnlyList<Heard>> ListenAsync(WhisperFactory model, ReadOnlyMemory<float> samples, CancellationToken cancellationToken)
    {
        // The model reads 30 seconds however short the sound is, unless it's told to read less: 50 a second, and some room.
        int context = Math.Clamp(samples.Length * 50 / LiveTranscript.Rate + 64, 256, 1500);
        await using WhisperProcessor ears = model.CreateBuilder().WithLanguage("en").WithThreads(Threads).WithAudioContextSize(context).Build();
        List<Heard> pieces = [];
        await foreach (SegmentData piece in ears.ProcessAsync(samples, cancellationToken))
        {
            pieces.Add(new Heard(Clean(piece.Text), piece.Start.TotalSeconds));
        }

        return pieces;
    }

    /// <summary>Writes down a finished recording. <paramref name="downloading"/> is told the percentage while the model downloads.</summary>
    public static async Task<string> WriteDownAsync(string audioFile, Action<int> downloading, CancellationToken cancellationToken)
    {
        try
        {
            await Careful.GetAsync(downloading, cancellationToken);
            using MemoryStream wav = await ToWavAsync(audioFile, cancellationToken);
            return await Task.Run(() => ListenAsync(wav, cancellationToken), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Trace.TraceWarning(ex.ToString());
            throw new LifeOsException(
                ex is HttpRequestException or OperationCanceledException ? "Couldn't download the speech model. Check your connection."
                    : ex is DllNotFoundException || (ex is FileNotFoundException && File.Exists(audioFile))
                        ? "Speech recognition needs Microsoft's Visual C++ Redistributable (x64). Install it, then try again."
                    : $"Couldn't write down the recording: {ex.Message}",
                ex);
        }
    }

    /// <summary>Any audio Windows plays, as the 16 kHz mono WAV the model takes.</summary>
    internal static async Task<MemoryStream> ToWavAsync(string audioFile, CancellationToken cancellationToken)
    {
        MediaEncodingProfile profile = MediaEncodingProfile.CreateWav(AudioEncodingQuality.Low);
        profile.Audio = AudioEncodingProperties.CreatePcm(16000, 1, 16);
        StorageFile file = await StorageFile.GetFileFromPathAsync(audioFile);
        using IRandomAccessStream from = await file.OpenReadAsync();
        using InMemoryRandomAccessStream to = new();
        PrepareTranscodeResult ready = await new MediaTranscoder().PrepareStreamTranscodeAsync(from, to, profile);
        if (!ready.CanTranscode)
        {
            throw new InvalidDataException($"Windows can't read the audio ({ready.FailureReason}).");
        }

        await ready.TranscodeAsync().AsTask(cancellationToken);
        MemoryStream wav = new();
        to.Seek(0);
        await to.AsStreamForRead().CopyToAsync(wav, cancellationToken);
        wav.Position = 0;
        return wav;
    }

    private static async Task<string> ListenAsync(Stream wav, CancellationToken cancellationToken)
    {
        // Loaded for each recording: it holds a few hundred MB, which the strip shouldn't keep all day.
        using WhisperFactory model = Careful.Load();
        await using WhisperProcessor ears = model.CreateBuilder()
            .WithLanguage("en")
            .WithThreads(Threads)
            .Build();
        StringBuilder words = new();
        await foreach (SegmentData piece in ears.ProcessAsync(wav, cancellationToken))
        {
            words.Append(piece.Text);
        }

        return Clean(words.ToString());
    }

    private static string Clean(string words) => Spaces().Replace(NotWords().Replace(words, " "), " ").Trim();

    /// <summary>What it writes for a sound that isn't speech, such as [BLANK_AUDIO] or (wind).</summary>
    [GeneratedRegex(@"\[[^\]]*\]|\([^)]*\)")]
    private static partial Regex NotWords();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    private sealed class Model(string name, string sha256)
    {
        private readonly string _file = Path.Combine(Path.GetDirectoryName(StripSettings.DefaultPath)!, "models", name);
        private readonly Uri _source = new($"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/{name}");
        private readonly SemaphoreSlim _one = new(1);

        public WhisperFactory Load() => WhisperFactory.FromPath(_file);

        /// <summary>Downloads it if it isn't here, one download at a time.</summary>
        public async Task GetAsync(Action<int> downloading, CancellationToken cancellationToken)
        {
            await _one.WaitAsync(cancellationToken);
            try
            {
                if (!File.Exists(_file))
                {
                    await DownloadAsync(downloading, cancellationToken);
                }
            }
            finally
            {
                _one.Release();
            }
        }

        private async Task DownloadAsync(Action<int> downloading, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            string part = _file + ".part";
            using (HttpClient http = new() { Timeout = Timeout.InfiniteTimeSpan })
            using (HttpResponseMessage answer = await http.GetAsync(_source, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
            {
                answer.EnsureSuccessStatusCode();
                long size = answer.Content.Headers.ContentLength ?? 0;
                using Stream from = await answer.Content.ReadAsStreamAsync(cancellationToken);
                using FileStream to = File.Create(part);
                byte[] buffer = new byte[1 << 17];
                long done = 0;
                int said = -1;
                while (true)
                {
                    // A connection that goes quiet is a failure to say, not a wait for ever.
                    using CancellationTokenSource quiet = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    quiet.CancelAfter(TimeSpan.FromSeconds(30));
                    int read = await from.ReadAsync(buffer, quiet.Token);
                    if (read == 0)
                    {
                        break;
                    }

                    await to.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    done += read;
                    int percent = size > 0 ? (int)(done * 100 / size) : 0;
                    if (percent != said)
                    {
                        said = percent;
                        downloading(percent);
                    }
                }
            }

            string hash;
            using (FileStream file = File.OpenRead(part))
            {
                hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken));
            }

            if (hash != sha256)
            {
                File.Delete(part);
                throw new InvalidDataException($"the speech model isn't the one expected ({hash}).");
            }

            File.Move(part, _file, overwrite: true);
        }
    }
}
