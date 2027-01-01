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

    /// <summary>
    /// Writes down the finished recording on this computer, for when no live words came.
    /// <paramref name="downloading"/> is told the percentage while it first fetches what it needs.
    /// </summary>
    Task<string> WriteDownAsync(Action<int> downloading, CancellationToken cancellationToken);

    /// <summary>Plays the finished recording from its start.</summary>
    void Play();

    /// <summary>Stops whatever it's doing and deletes the recording from this computer.</summary>
    void Discard();
}

/// <summary>
/// The Spark box: a typed or spoken thought on its way to the Inbox, by the web's rules (CAP-1 and
/// CAP-2), or something done that was never a Task, on its way to the record (CAP-7). The draft lives here, so closing the panel or signing in again doesn't lose it.
/// </summary>
internal sealed class CaptureModel(ILifeOs api, IRecorder recorder, TimeProvider clock, Action<string> signedOut) : INotifyPropertyChanged
{
    private const string Spark = "Spark";
    private const string Idea = "Idea";
    private const string Problem = "Problem";
    private const string DidIt = "Did it";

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
    private string _before = "";
    private bool _heard;
    private int? _downloading;
    private CancellationTokenSource? _writing;
    private Done _done;
    private DateOnly? _doneOn;

    private enum Done
    {
        Today,
        Yesterday,
        Picked,
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Something done was logged, so today's list of it is out of date.</summary>
    public event Action? Logged;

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

    /// <summary>It's something done, which goes in the record as words with a day, and not in the Inbox.</summary>
    public bool IsDidIt { get => Kind == DidIt; set => Pick(value, DidIt); }

    public bool DoneToday { get => _done == Done.Today; set => PickDone(value, Done.Today); }

    public bool DoneYesterday { get => _done == Done.Yesterday; set => PickDone(value, Done.Yesterday); }

    public bool DoneOnPicked => _done == Done.Picked;

    public string PickedDay => _done == Done.Picked && _doneOn is { } day ? Days.Say(day) : "Pick a day";

    /// <summary>The month to pick the day from, while that's open.</summary>
    public MonthModel? Month { get; private set; }

    public bool Busy { get; private set; }

    /// <summary>The microphone is starting, or stopping.</summary>
    public bool Waiting { get; private set; }

    public bool Recording { get; private set; }

    /// <summary>A recording is done and its words wait to be checked.</summary>
    public bool Reviewing { get; private set; }

    /// <summary>It's only a typed draft, so the microphone is free.</summary>
    public bool Typing => !Recording && !Reviewing;

    /// <summary>The recording's words are being written down.</summary>
    public bool WritingDown => _writing is not null;

    public bool Locked => Recording || Busy || WritingDown;

    public bool Ready => !Busy && !Waiting && !WritingDown;

    public bool CanSave => Ready && !Recording && (HasWords || (_audio is not null && !IsDidIt));

    public bool HasWords => !string.IsNullOrWhiteSpace(_text);

    /// <summary>There's something to lose.</summary>
    public bool HasDraft => HasWords || Recording || Reviewing;

    public bool HasAudio => _audio is not null;

    /// <summary>The words may be missing, so the recording is kept whatever the box says.</summary>
    public bool MustKeep { get; private set; }

    /// <summary>A recording can go to the Inbox with its words; what was done is kept as words only.</summary>
    public bool OffersAudio => Reviewing && !IsDidIt;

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
    public string Hint => Saved ?? (Recording ? MustKeep || Silent ? "Recording…" : "Listening…"
        : _downloading is { } percent ? $"Getting the speech model, first time only: {percent}%"
        : WritingDown ? "Writing down your words…"
        : Reviewing ? "Transcript…"
        : Kind switch { Idea => "An idea…", Problem => "A problem…", DidIt => "What did you do?", _ => "A Spark…" });

    /// <summary>Windows' dictation can start, say nothing is wrong and never hear a word.</summary>
    private bool Silent => Recording && !_heard && clock.GetUtcNow() - _since > TimeSpan.FromSeconds(8);

    /// <summary>What happens to the recording, when it isn't the usual.</summary>
    public string? AudioNote => WritingDown ? HasWords ? Hint : null
        : Recording && (MustKeep || Silent) ? SpeechIsOff
            ? "Your words will show after you stop. To see them live, turn on Windows' online speech recognition."
            : "Your words will show after you stop."
        : IsDidIt ? Reviewing && (MustKeep || !HasWords) ? "No words came through, so type what you did." : null
        : Reviewing && !HasWords ? "No words came through, so only the audio will be kept."
        : Reviewing && MustKeep ? "Some words may be missing, so the audio will be kept." : null;

    public bool HasAudioNote => AudioNote is not null;

    public string SaveText => IsDidIt ? Busy ? "Logging…" : "Log it" : Busy ? "Capturing…" : "Capture";

    /// <summary>Opens a month to pick the day something was done: any up to today.</summary>
    public async Task PickDayAsync(CancellationToken cancellationToken = default)
    {
        if (!Ready)
        {
            return;
        }

        try
        {
            DateOnly today = await api.TodayAsync(cancellationToken);
            _done = Done.Picked;
            Month = new MonthModel(_doneOn ?? today, null, today, day =>
            {
                (_doneOn, Month) = (day, null);
                Changed();
                return Task.CompletedTask;
            });
            Changed();
        }
        catch (LifeOsException ex)
        {
            Fail(ex.Message);
        }
    }

    public async Task RecordAsync()
    {
        if (!Ready || !Typing)
        {
            return;
        }

        int take = ++_take;
        (_before, _heard) = (HasWords ? _text.TrimEnd() + " " : "", false);
        (Waiting, Error, Saved, MustKeep, SpeechIsOff, _keepAudio) = (true, null, null, false, false, false);
        Changed();
        try
        {
            await recorder.StartAsync(
                words =>
                {
                    if (take == _take && (Recording || Waiting))
                    {
                        (_text, _heard) = (_before + words, true);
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
        if (Reviewing && (MustKeep || !_heard))
        {
            await WriteDownAsync(take);
        }
    }

    /// <summary>No live words came, or they stopped part way: takes them from the whole recording.</summary>
    private async Task WriteDownAsync(int take)
    {
        using CancellationTokenSource writing = new();
        _writing = writing;
        Changed();
        string? words = null;
        string? failure = null;
        try
        {
            words = await recorder.WriteDownAsync(
                percent =>
                {
                    if (take == _take)
                    {
                        _downloading = percent < 100 ? percent : null;
                        Changed();
                    }
                },
                writing.Token);
        }
        catch (LifeOsException ex)
        {
            failure = ex.Message;
        }
        catch (OperationCanceledException)
        {
            // Discarded.
        }

        if (take != _take)
        {
            return;
        }

        (_writing, _downloading, Error) = (null, null, failure);
        if (!string.IsNullOrWhiteSpace(words))
        {
            (_text, MustKeep, SpeechIsOff) = (_before + words.Trim(), false, false);
        }
        else if (!_heard)
        {
            // Nothing spoken was made out, so the recording is all there is of it.
            MustKeep = true;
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

    /// <summary>Sends it to the Inbox, or the record. Answers whether it got there; a failure keeps the draft and says why.</summary>
    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!Ready || Recording)
        {
            return false;
        }

        string words = _text.Trim();
        bool did = IsDidIt;
        if (did && words.Length == 0)
        {
            return Fail("Say what you did first.");
        }

        if (did && _done == Done.Picked && _doneOn is null)
        {
            return Fail("Pick the day you did it first.");
        }

        if (words.Length == 0 && _audio is null)
        {
            return Fail("Write something first.");
        }

        bool keep = !did && _audio is not null && (KeepAudio || words.Length == 0);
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
            if (did)
            {
                DateOnly today = await api.TodayAsync(cancellationToken);
                DateOnly on = _done switch { Done.Today => today, Done.Yesterday => today.AddDays(-1), _ => _doneOn!.Value };
                await api.LogDoneAsync(words, on, RequestFor($"{on}\n{words}"), cancellationToken);
            }
            else if (Reviewing)
            {
                await api.CaptureVoiceAsync(words, Kind, keep ? _audio : null, cancellationToken);
            }
            else
            {
                await api.CaptureAsync(words, Kind, RequestFor($"{Kind}\n{words}"), cancellationToken);
            }

            Busy = false;
            Clear();
            (Saved, _savedAt) = (did ? "Logged" : "Captured to Inbox", clock.GetUtcNow());
            Changed();
            if (did)
            {
                Logged?.Invoke();
            }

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

    /// <summary>The same id for the same words, so a retry after a lost answer doesn't save them twice.</summary>
    private Guid RequestFor(string key)
    {
        if (_request?.Key != key)
        {
            _request = (key, Guid.NewGuid());
        }

        return _request.Value.Id;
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
        _writing?.Cancel();
        (_writing, _downloading) = (null, null);
        recorder.Discard();
        (_text, Kind, _audio, _request, _keepAudio) = ("", Spark, null, null, false);
        (_done, _doneOn, Month) = (Done.Today, null, null);
        (Recording, Reviewing, Waiting, MustKeep, SpeechIsOff, Error, Saved) = (false, false, false, false, false, null, null);
    }

    private void Pick(bool picked, string kind)
    {
        if (picked && Kind != kind)
        {
            (Kind, Error, Saved) = (kind, null, null);
            Changed();
        }
    }

    private void PickDone(bool picked, Done day)
    {
        if (picked && _done != day)
        {
            (_done, Month) = (day, null);
            Changed();
        }
    }

    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
