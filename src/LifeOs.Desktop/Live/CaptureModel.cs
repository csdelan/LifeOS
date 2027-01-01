using System.ComponentModel;

namespace LifeOs.Desktop.Live;

/// <summary>A finished recording.</summary>
internal sealed record VoiceRecording(byte[] Bytes, string ContentType, string Filename);

/// <summary>The microphone. SelfCheck and the tests stand in for it.</summary>
internal interface IRecorder
{
    /// <summary>
    /// Records, and tells <paramref name="heard"/> all the words so far each time there are more.
    /// <paramref name="deaf"/> is told when no more words will come, and whether that's because
    /// Windows' online speech recognition is off; the recording goes on. Throws a
    /// <see cref="LifeOsException"/> when the microphone won't start.
    /// </summary>
    Task StartAsync(Action<string> heard, Action<bool> deaf);

    /// <summary>Stops once the last words are in. Null when nothing was recorded.</summary>
    Task<VoiceRecording?> StopAsync();

    /// <summary>Plays the finished recording from its start.</summary>
    void Play();

    /// <summary>Stops whatever it's doing and deletes the recording from this computer.</summary>
    void Discard();
}

/// <summary>
/// The Spark box: a typed or spoken thought on its way to the Inbox, by the web's rules (CAP-1 and
/// CAP-2). The draft lives here, so closing the panel or signing in again doesn't lose it.
/// </summary>
internal sealed class CaptureModel(ILifeOs api, IRecorder recorder, TimeProvider clock, Action<string> signedOut) : INotifyPropertyChanged
{
    private const string Spark = "Spark";
    private const string Idea = "Idea";
    private const string Problem = "Problem";

    /// <summary>The largest file LifeOS keeps.</summary>
    internal const int MaxAudioBytes = 25 * 1024 * 1024;

    private static readonly TimeSpan SavedShows = TimeSpan.FromSeconds(5);

    private string _text = "";
    private bool _keepAudio;
    private VoiceRecording? _audio;
    private (string Key, Guid Id)? _request;
    private DateTimeOffset _since;
    private DateTimeOffset _savedAt;
    private int _take;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Text
    {
        get => _text;
        set
        {
            if (_text != value)
            {
                _text = value;
                Saved = null;
                Changed();
            }
        }
    }

    public string Kind { get; private set; } = Spark;

    public bool IsSpark { get => Kind == Spark; set => Pick(value, Spark); }

    public bool IsIdea { get => Kind == Idea; set => Pick(value, Idea); }

    public bool IsProblem { get => Kind == Problem; set => Pick(value, Problem); }

    public bool Busy { get; private set; }

    /// <summary>The microphone is starting, or stopping.</summary>
    public bool Waiting { get; private set; }

    public bool Recording { get; private set; }

    /// <summary>A recording is done and its words wait to be checked.</summary>
    public bool Reviewing { get; private set; }

    /// <summary>It's only a typed draft, so the microphone is free.</summary>
    public bool Typing => !Recording && !Reviewing;

    public bool Locked => Recording || Busy;

    public bool Ready => !Busy && !Waiting;

    public bool CanSave => Ready && !Recording && (HasWords || _audio is not null);

    public bool HasWords => !string.IsNullOrWhiteSpace(_text);

    /// <summary>There's something to lose.</summary>
    public bool HasDraft => HasWords || Recording || Reviewing;

    public bool HasAudio => _audio is not null;

    /// <summary>The words may be missing, so the recording is kept whatever the box says.</summary>
    public bool MustKeep { get; private set; }

    public bool MayChooseKeep => !MustKeep && Ready;

    public bool KeepAudio
    {
        get => MustKeep || _keepAudio;
        set
        {
            _keepAudio = value;
            Changed();
        }
    }

    /// <summary>Windows' online speech recognition is off, which the panel offers to open.</summary>
    public bool SpeechIsOff { get; private set; }

    public string Elapsed => Recording ? TodayModel.FormatClock((long)(clock.GetUtcNow() - _since).TotalSeconds) : "";

    public string? Error { get; private set; }

    public bool HasError => Error is not null;

    public string? Saved { get; private set; }

    /// <summary>What the empty box says.</summary>
    public string Hint => Saved ?? (Recording ? MustKeep ? "Recording…" : "Listening…"
        : Reviewing ? "Transcript…"
        : Kind switch { Idea => "An idea…", Problem => "A problem…", _ => "A Spark…" });

    /// <summary>What happens to the recording, when it isn't the usual.</summary>
    public string? AudioNote => SpeechIsOff ? "Windows' online speech recognition is off, so only the audio will be kept."
        : MustKeep ? "No live transcript, so the audio will be kept."
        : Reviewing && !HasWords ? "No words came through, so only the audio will be kept." : null;

    public bool HasAudioNote => AudioNote is not null;

    public string SaveText => Busy ? "Capturing…" : "Capture";

    public async Task RecordAsync()
    {
        if (!Ready || !Typing)
        {
            return;
        }

        int take = ++_take;
        string before = HasWords ? _text.TrimEnd() + " " : "";
        (Waiting, Error, Saved, MustKeep, SpeechIsOff, _keepAudio) = (true, null, null, false, false, false);
        Changed();
        try
        {
            await recorder.StartAsync(
                words =>
                {
                    if (take == _take && (Recording || Waiting))
                    {
                        _text = before + words;
                        Changed();
                    }
                },
                off =>
                {
                    if (take == _take)
                    {
                        (MustKeep, SpeechIsOff) = (true, off);
                        Changed();
                    }
                });
            if (take == _take)
            {
                (Recording, _since) = (true, clock.GetUtcNow());
            }
        }
        catch (LifeOsException ex)
        {
            if (take == _take)
            {
                (Error, MustKeep, SpeechIsOff) = (ex.Message, false, false);
            }
        }

        if (take == _take)
        {
            Waiting = false;
            Changed();
        }
    }

    public async Task StopAsync()
    {
        if (!Recording || Waiting)
        {
            return;
        }

        int take = _take;
        Waiting = true;
        Changed();
        VoiceRecording? audio = null;
        try
        {
            audio = await recorder.StopAsync();
        }
        catch (LifeOsException ex)
        {
            Error = ex.Message;
        }

        if (take != _take)
        {
            return;
        }

        (Recording, Waiting, _audio) = (false, false, audio);
        Reviewing = audio is not null;
        if (audio is null)
        {
            (MustKeep, SpeechIsOff) = (false, false);
            Error ??= HasWords ? null : "Nothing was recorded. Try again.";
        }

        Changed();
    }

    public void Play() => recorder.Play();

    /// <summary>Lets go of the draft: its words, its recording and its kind.</summary>
    public void Discard()
    {
        if (!Busy)
        {
            Clear();
            Changed();
        }
    }

    /// <summary>Sends it to the Inbox. Answers whether it got there; a failure keeps the draft and says why.</summary>
    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!Ready || Recording)
        {
            return false;
        }

        string words = _text.Trim();
        if (words.Length == 0 && _audio is null)
        {
            return Fail("Write something first.");
        }

        bool keep = _audio is not null && (KeepAudio || words.Length == 0);
        if (keep && _audio!.Bytes.Length > MaxAudioBytes)
        {
            return Fail(words.Length > 0 && !MustKeep
                ? "That recording is larger than 25 MB. Turn off Keep audio to save its words."
                : "That recording is larger than 25 MB, which is more than LifeOS keeps.");
        }

        (Busy, Error) = (true, null);
        Changed();
        try
        {
            if (Reviewing)
            {
                await api.CaptureVoiceAsync(words, Kind, keep ? _audio : null, cancellationToken);
            }
            else
            {
                // The same id for the same words, so a retry after a lost answer doesn't capture twice.
                string key = $"{Kind}\n{words}";
                if (_request?.Key != key)
                {
                    _request = (key, Guid.NewGuid());
                }

                await api.CaptureAsync(words, Kind, _request.Value.Id, cancellationToken);
            }

            Busy = false;
            Clear();
            (Saved, _savedAt) = ("Captured to Inbox", clock.GetUtcNow());
            Changed();
            return true;
        }
        catch (LifeOsException ex)
        {
            Busy = false;
            if (ex is SignedOutException)
            {
                signedOut(ex.Message);
            }

            return Fail(ex.Message);
        }
    }

    /// <summary>A second passed.</summary>
    public void Tick()
    {
        if (Saved is not null && clock.GetUtcNow() - _savedAt > SavedShows)
        {
            Saved = null;
            Changed();
        }
        else if (Recording)
        {
            Changed();
        }
    }

    private bool Fail(string why)
    {
        Error = why;
        Changed();
        return false;
    }

    private void Clear()
    {
        _take++;
        recorder.Discard();
        (_text, Kind, _audio, _request, _keepAudio) = ("", Spark, null, null, false);
        (Recording, Reviewing, Waiting, MustKeep, SpeechIsOff, Error, Saved) = (false, false, false, false, false, null, null);
    }

    private void Pick(bool picked, string kind)
    {
        if (picked && Kind != kind)
        {
            Kind = kind;
            Changed();
        }
    }

    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
