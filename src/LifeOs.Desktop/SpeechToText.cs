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
/// Writes down a finished recording on this computer, with the Whisper speech model: no account, no
/// Windows setting, and the audio goes nowhere. The model is downloaded once, the first time.
/// </summary>
internal static partial class SpeechToText
{
    // whisper.cpp's small English model, compressed. A changed file fails the hash below.
    private const string Name = "ggml-small.en-q5_1.bin";
    private const string Sha256 = "bfdff4894dcb76bbf647d56263ea2a96645423f1669176f4844a1bf8e478ad30";
    private static readonly Uri Source = new($"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/{Name}");
    private static readonly string ModelFile = Path.Combine(Path.GetDirectoryName(StripSettings.DefaultPath)!, "models", Name);

    /// <summary><paramref name="downloading"/> is told the percentage while the model downloads.</summary>
    public static async Task<string> WriteDownAsync(string audioFile, Action<int> downloading, CancellationToken cancellationToken)
    {
        try
        {
            if (!File.Exists(ModelFile))
            {
                await DownloadAsync(downloading, cancellationToken);
            }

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

    private static async Task DownloadAsync(Action<int> downloading, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ModelFile)!);
        string part = ModelFile + ".part";
        using (HttpClient http = new() { Timeout = Timeout.InfiniteTimeSpan })
        using (HttpResponseMessage answer = await http.GetAsync(Source, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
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

        if (hash != Sha256)
        {
            File.Delete(part);
            throw new InvalidDataException($"the speech model isn't the one expected ({hash}).");
        }

        File.Move(part, ModelFile, overwrite: true);
    }

    /// <summary>Any audio Windows plays, as the 16 kHz mono WAV the model takes.</summary>
    private static async Task<MemoryStream> ToWavAsync(string audioFile, CancellationToken cancellationToken)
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
        using WhisperFactory model = WhisperFactory.FromPath(ModelFile);
        await using WhisperProcessor ears = model.CreateBuilder()
            .WithLanguage("en")
            .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 8))
            .Build();
        StringBuilder words = new();
        await foreach (SegmentData piece in ears.ProcessAsync(wav, cancellationToken))
        {
            words.Append(piece.Text);
        }

        return Spaces().Replace(NotWords().Replace(words.ToString(), " "), " ").Trim();
    }

    /// <summary>What it writes for a sound that isn't speech, such as [BLANK_AUDIO] or (wind).</summary>
    [GeneratedRegex(@"\[[^\]]*\]|\([^)]*\)")]
    private static partial Regex NotWords();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
