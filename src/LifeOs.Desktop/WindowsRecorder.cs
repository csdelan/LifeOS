using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using LifeOs.Desktop.Live;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Media.SpeechRecognition;
using Windows.Storage;

namespace LifeOs.Desktop;

/// <summary>
/// The microphone, recorded to an .m4a while Windows' dictation writes the words (CAP-2). The two
/// listen side by side, and the recording never waits for the words: dictation needs the network and
/// a Windows setting, and gives nothing on some PCs without saying why. Then the words come from the
/// recording once it stops (<see cref="SpeechToText"/>).
/// </summary>
internal sealed class WindowsRecorder(Dispatcher ui) : IRecorder
{
    private const int NoMicrophone = unchecked((int)0xC00DABE0);
    private const int SpeechPrivacyOff = unchecked((int)0x80045509);

    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "LifeOs.Strip");

    private MediaCapture? _microphone;
    private Dictation? _dictation;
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

    public async Task StartAsync(Action<string> heard, Action<bool> deaf)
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

        Dictation dictation = new(ui, heard, deaf);
        _dictation = dictation;
        await dictation.StartAsync();
    }

    public async Task<VoiceRecording?> StopAsync()
    {
        if (_microphone is not { } microphone || _file is not { } file)
        {
            return null;
        }

        if (_dictation is { } dictation)
        {
            _dictation = null;
            await dictation.FinishAsync();
        }

        _microphone = null;
        try
        {
            await microphone.StopRecordAsync();
            byte[] bytes = await File.ReadAllBytesAsync(file);
            return bytes.Length == 0 ? null : new VoiceRecording(bytes, "audio/mp4", "voice.m4a");
        }
        catch (Exception ex)
        {
            throw new LifeOsException("The recording couldn't be finished.", ex);
        }
        finally
        {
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
        _dictation?.Cancel();
        _dictation = null;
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

    /// <summary>Windows' continuous dictation for one recording. Its events come on other threads.</summary>
    private sealed class Dictation(Dispatcher ui, Action<string> heard, Action<bool> deaf)
    {
        private SpeechRecognizer? _ears;
        private string _words = "";
        private long _started;
        private bool _finishing;
        private bool _over;

        public async Task StartAsync()
        {
            try
            {
                SpeechRecognizer ears = new();
                _ears = ears;
                ears.Constraints.Add(new SpeechRecognitionTopicConstraint(SpeechRecognitionScenario.Dictation, "dictation"));
                SpeechRecognitionCompilationResult compiled = await ears.CompileConstraintsAsync();
                if (compiled.Status != SpeechRecognitionResultStatus.Success)
                {
                    GiveUp(settingOff: false);
                    return;
                }

                ears.HypothesisGenerated += (_, e) => Say(e.Hypothesis.Text, final: false);
                ears.ContinuousRecognitionSession.ResultGenerated += (_, e) => Say(e.Result.Text, final: true);
                ears.ContinuousRecognitionSession.Completed += (_, e) => ui.BeginInvoke(() => OnCompleted(e.Status));
                if (!_over)
                {
                    await ListenAsync(ears);
                }
            }
            catch (Exception ex)
            {
                // Any failure here only costs the live words; the recording goes on.
                GiveUp(ex.HResult == SpeechPrivacyOff);
            }
        }

        /// <summary>Waits for the last words, but not for long.</summary>
        public async Task FinishAsync()
        {
            if (_ears is not { } ears || _over)
            {
                return;
            }

            _finishing = true;
            try
            {
                await Task.Delay(250); // stopping at once cuts off the last word
                if (ears.State != SpeechRecognizerState.Idle)
                {
                    await ears.ContinuousRecognitionSession.StopAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(4));
                }

                await ui.InvokeAsync(() => { }, DispatcherPriority.Background);
            }
            catch (Exception)
            {
                // What was heard so far stands.
            }

            Close();
        }

        public void Cancel() => Close();

        private async Task ListenAsync(SpeechRecognizer ears)
        {
            _started = Stopwatch.GetTimestamp();
            ears.ContinuousRecognitionSession.AutoStopSilenceTimeout = TimeSpan.FromMinutes(5);
            await ears.ContinuousRecognitionSession.StartAsync();
        }

        /// <summary>Windows ends a session after a silence, or when it likes: listen again while the recording runs.</summary>
        private async void OnCompleted(SpeechRecognitionResultStatus status)
        {
            if (_over || _finishing || _ears is not { } ears)
            {
                return;
            }

            bool again = status is SpeechRecognitionResultStatus.Success or SpeechRecognitionResultStatus.TimeoutExceeded
                or SpeechRecognitionResultStatus.PauseLimitExceeded or SpeechRecognitionResultStatus.UserCanceled;
            if (!again || Stopwatch.GetElapsedTime(_started) < TimeSpan.FromSeconds(2))
            {
                GiveUp(settingOff: false);
                return;
            }

            try
            {
                await ListenAsync(ears);
            }
            catch (Exception ex)
            {
                GiveUp(ex.HResult == SpeechPrivacyOff);
            }
        }

        private void Say(string text, bool final) => ui.BeginInvoke(() =>
        {
            if (_over || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            string all = _words.Length == 0 ? text.Trim() : $"{_words} {text.Trim()}";
            if (final)
            {
                _words = all;
            }

            heard(all);
        });

        private void GiveUp(bool settingOff)
        {
            if (!_over)
            {
                Close();
                deaf(settingOff);
            }
        }

        private void Close()
        {
            _over = true;
            SpeechRecognizer? ears = _ears;
            _ears = null;
            try
            {
                ears?.Dispose();
            }
            catch (Exception)
            {
                // It was already failing.
            }
        }
    }
}
