using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using LifeOs.Desktop.Live;
using NAudio.Wave;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage;

namespace LifeOs.Desktop;

/// <summary>
/// The microphone, recorded to an .m4a while a speech model on this computer writes the words as
/// they're said (CAP-2). The recording never waits for those: once it stops, a better model writes
/// down the whole of it (<see cref="SpeechToText"/>). Windows' own dictation isn't used: it heard
/// nothing on Chris's PC, and it sends the audio to Microsoft.
/// </summary>
internal sealed class WindowsRecorder(Dispatcher ui) : IRecorder
{
    private const int NoMicrophone = unchecked((int)0xC00DABE0);

    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "LifeOs.Strip");

    private MediaCapture? _microphone;
    private Ears? _ears;
    private MediaPlayer? _player;
    private string? _file;
    private int _take;

    /// <summary>What a recording is kept as: about 0.7 MB a minute.</summary>
    internal static MediaEncodingProfile Format()
    {
        MediaEncodingProfile profile = MediaEncodingProfile.CreateM4a(AudioEncodingQuality.Low);
        profile.Audio = AudioEncodingProperties.CreateAac(44100, 1, 96000);
        return profile;
    }

    public async Task StartAsync(Action<string> heard, Action deaf)
    {
        Discard();
        int take = _take;
        MediaCapture microphone = new();
        try
        {
            await microphone.InitializeAsync(new MediaCaptureInitializationSettings
            {
                StreamingCaptureMode = StreamingCaptureMode.Audio,
                MediaCategory = MediaCategory.Speech,
            });
            Directory.CreateDirectory(Folder);
            StorageFolder folder = await StorageFolder.GetFolderFromPathAsync(Folder);
            StorageFile file = await folder.CreateFileAsync("voice.m4a", CreationCollisionOption.GenerateUniqueName);
            await microphone.StartRecordToStorageFileAsync(Format(), file);
            if (take != _take)
            {
                // Discarded while it was starting.
                await microphone.StopRecordAsync();
                microphone.Dispose();
                Delete(file.Path);
                return;
            }

            (_microphone, _file) = (microphone, file.Path);
        }
        catch (Exception ex)
        {
            microphone.Dispose();
            throw new LifeOsException(
                ex is UnauthorizedAccessException ? "Microphone access is off. Let desktop apps use it in Windows Settings, under Privacy & security, Microphone."
                    : ex.HResult == NoMicrophone ? "No microphone was found."
                    : "Could not start the microphone.",
                ex);
        }

        _ears = new Ears(ui, heard, deaf);
        _ears.Start();
    }

    public async Task<VoiceRecording?> StopAsync()
    {
        if (_microphone is not { } microphone || _file is not { } file)
        {
            return null;
        }

        Ears? ears = _ears;
        (_microphone, _ears) = (null, null);
        await Task.Delay(250); // stopping at once cuts off the last word
        try
        {
            await microphone.StopRecordAsync();
            await (ears?.StopAsync() ?? Task.CompletedTask);
            byte[] bytes = await File.ReadAllBytesAsync(file);
            return bytes.Length == 0 ? null : new VoiceRecording(bytes, "audio/mp4", "voice.m4a");
        }
        catch (Exception ex)
        {
            throw new LifeOsException("The recording couldn't be finished.", ex);
        }
        finally
        {
            _ = ears?.StopAsync();
            microphone.Dispose();
        }
    }

    public Task<string> WriteDownAsync(Action<int> downloading, CancellationToken cancellationToken)
        => _file is { } file ? SpeechToText.WriteDownAsync(file, downloading, cancellationToken) : Task.FromResult("");

    public void Play()
    {
        if (_file is null)
        {
            return;
        }

        _player ??= new MediaPlayer();
        _player.Open(new Uri(_file));
        _player.Play();
    }

    public void Discard()
    {
        _take++;
        _ = _ears?.StopAsync();
        _ears = null;
        _player?.Close();
        _player = null;
        MediaCapture? microphone = _microphone;
        _microphone = null;
        string? file = _file;
        _file = null;
        if (microphone is not null)
        {
            // Dispose ends the recording and lets go of its file.
            microphone.Dispose();
        }

        if (file is not null)
        {
            Delete(file);
        }

        // Whatever a crash or a file still closing left behind.
        if (Directory.Exists(Folder))
        {
            foreach (string left in Directory.GetFiles(Folder))
            {
                Delete(left);
            }
        }
    }

    private static void Delete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still closing: the next recording clears it.
        }
    }

    /// <summary>
    /// The live words of one recording. It listens through a second opening of the microphone, since
    /// Windows gives the recording's own sound only once it's finished.
    /// </summary>
    private sealed class Ears(Dispatcher ui, Action<string> heard, Action deaf)
    {
        private readonly CancellationTokenSource _stop = new();
        private WaveInEvent? _microphone;
        private Task _listening = Task.CompletedTask;

        public void Start() => _listening = ListenAsync();

        private async Task ListenAsync()
        {
            try
            {
                await SpeechToText.FollowAsync(Open, words => ui.BeginInvoke(() => heard(words)), _stop.Token);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                // The recording stopped.
            }
            catch (Exception ex)
            {
                // Any failure here only costs the live words; the recording goes on.
                Trace.TraceWarning(ex.ToString());
                deaf();
            }
            finally
            {
                if (_microphone is { } microphone)
                {
                    // It closes on its own thread, which must be done with it before it's let go.
                    TaskCompletionSource closed = new();
                    microphone.RecordingStopped += (_, _) => closed.TrySetResult();
                    microphone.StopRecording();
                    await Task.WhenAny(closed.Task, Task.Delay(1000));
                    microphone.Dispose();
                }
            }
        }

        private void Open(LiveTranscript live)
        {
            WaveInEvent microphone = new()
            {
                DeviceNumber = -1, // the one Windows uses by default
                WaveFormat = new WaveFormat(LiveTranscript.Rate, 16, 1),
                BufferMilliseconds = 100,
            };
            microphone.DataAvailable += (_, e) => live.Add(LiveTranscript.FromPcm(e.Buffer.AsSpan(0, e.BytesRecorded)));
            microphone.StartRecording();
            _microphone = microphone;
        }

        /// <summary>Stops, and waits until the processor is free for the whole recording.</summary>
        public Task StopAsync()
        {
            _stop.Cancel();
            return _listening;
        }
    }
}
