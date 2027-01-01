using System.ComponentModel;

namespace LifeOs.Desktop.Live;

/// <summary>A finished recording.</summary>
internal sealed record VoiceRecording(byte[] Bytes, string ContentType, string Filename);

/// <summary>The microphone. SelfCheck and the tests stand in for it.</summary>
internal interface IRecorder
{
    /// <summary>
    /// Records, and tells <paramref name="heard"/> all the words so far each time there are more.
    /// <paramref name="deaf"/> is told when no more words will come; the recording goes on. Throws a
    /// <see cref="LifeOsException"/> when the microphone won't start.
    /// </summary>
    Task StartAsync(Action<string> heard, Action deaf);

    /// <summary>Stops once the last words are in. Null when nothing was recorded.</summary>
    Task<VoiceRecording?> StopAsync();

    /// <summary>
    /// Writes down the finished recording on this computer, better than the live words.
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
/// CAP-2), something done that was never a Task, on its way to the record (CAP-7), or a Task to do
/// this minute (CAP-8). The draft lives here, so closing the panel or signing in again doesn't lose it.
/// </summary>
internal sealed class CaptureModel(ILifeOs api, IRecorder recorder, TimeProvider clock, Action<string> signedOut) : INotifyPropertyChanged
{
    private const string Spark = "Spark";
    private const string Idea = "Idea";
    private const string Problem = "Problem";
    private const string DidIt = "Did it";
    private const string DoIt = "Do it";

    /// <summary>The largest file LifeOS keeps.</summary>
    internal const int MaxAudioBytes = 25 * 1024 * 1024;

    private static readonly TimeSpan SavedShows = TimeSpan.FromSeconds(5);

    private string _text = "";
    private bool _keepAudio;
    private VoiceRecording? _audio;
    private (string Key, Guid Id)? _request;
    private Doing? _doing;
    private DateTimeOffset _since;
    private DateTimeOffset _savedAt;
    private int _take;
    private string _before = "";
    private bool _deaf;
    private int? _downloading;
    private CancellationTokenSource? _writing;
    private Done _done;
    private DateOnly? _doneOn;

    /// <summary>How far a Do it got, so trying the same words again finishes it and makes no second Task.</summary>
    private sealed class Doing(string words)
    {
        public string Words => words;

        public Guid? Task { get; set; }

        public bool Moved { get; set; }
    }

    private enum Done
    {
        Today,
        Yesterday,
        Picked,
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>It got there, so the Inbox, or today's list of what's done, is out of date.</summary>
    public event Action? Landed;

    /// <summary>A Do it's Task is made and its timer runs.</summary>
    public event Action<Guid>? Started;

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

    /// <summary>It's a Task for right now: saving it makes the Task and starts its timer (CAP-8).</summary>
    public bool IsDoIt { get => Kind == DoIt; set => Pick(value, DoIt); }

    /// <summary>Only its words are wanted, so a recording is never kept and can't stand in for them.</summary>
    private bool WordsOnly => IsDidIt || IsDoIt;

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

    public bool CanSave => Ready && !Recording && (HasWords || (_audio is not null && !WordsOnly));

    public bool HasWords => !string.IsNullOrWhiteSpace(_text);

    /// <summary>There's something to lose.</summary>
    public bool HasDraft => HasWords || Recording || Reviewing;

    public bool HasAudio => _audio is not null;

    /// <summary>The words may be missing, so the recording is kept whatever the box says.</summary>
    public bool MustKeep { get; private set; }

    /// <summary>A recording can go to the Inbox with its words; what's done or to do is kept as words only.</summary>
    public bool OffersAudio => Reviewing && !WordsOnly;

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

    public string Elapsed => Recording ? TodayModel.FormatClock((long)(clock.GetUtcNow() - _since).TotalSeconds) : "";

    public string? Error { get; private set; }

    public bool HasError => Error is not null;

    public string? Saved { get; private set; }

    /// <summary>What the empty box says.</summary>
    public string Hint => Saved ?? (Recording ? _deaf ? "Recording…" : "Listening…"
        : _downloading is { } percent ? $"Getting the speech model, first time only: {percent}%"
        : WritingDown ? "Writing down your words…"
        : Reviewing ? "Transcript…"
        : Kind switch { Idea => "An idea…", Problem => "A problem…", DidIt => "What did you do?", DoIt => "What are you doing now?", _ => "A Spark…" });

    /// <summary>What happens to the recording, when it isn't the usual.</summary>
    public string? AudioNote => WritingDown ? HasWords ? Hint : null
        : Recording ? _deaf ? "Your words will show after you stop." : null
        : WordsOnly ? Reviewing && !HasWords ? $"No words came through, so type what you {(IsDoIt ? "are doing" : "did")}." : null
        : Reviewing && !HasWords ? "No words came through, so only the audio will be kept."
        : Reviewing && MustKeep ? "Some words may be missing, so the audio will be kept." : null;

    public bool HasAudioNote => AudioNote is not null;

    public string SaveText => IsDoIt ? Busy ? "Starting…" : "Start" : IsDidIt ? Busy ? "Logging…" : "Log it" : Busy ? "Capturing…" : "Capture";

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
        (_before, _deaf) = (HasWords ? _text.TrimEnd() + " " : "", false);
        (Waiting, Error, Saved, MustKeep, _keepAudio) = (true, null, null, false, false);
        Changed();
        try
        {
            await recorder.StartAsync(
                words =>
                {
                    if (take == _take && (Recording || Waiting))
                    {
                        _text = _before + words;
                        Changed();
                    }
                },
                () =>
                {
                    if (take == _take)
                    {
                        _deaf = true;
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
                Error = ex.Message;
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
            Error ??= HasWords ? null : "Nothing was recorded. Try again.";
        }

        Changed();
        if (Reviewing)
        {
            await WriteDownAsync(take);
        }
    }

    /// <summary>Takes the words from the whole recording, in place of the live ones.</summary>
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
            _text = _before + words.Trim();
        }
        else
        {
            // What was heard live may be missing some, or there was nothing, so the recording stays.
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
        bool doing = IsDoIt;
        if (did && words.Length == 0)
        {
            return Fail("Say what you did first.");
        }

        if (doing && words.Length == 0)
        {
            return Fail("Say what you're doing first.");
        }

        if (did && _done == Done.Picked && _doneOn is null)
        {
            return Fail("Pick the day you did it first.");
        }

        if (words.Length == 0 && _audio is null)
        {
            return Fail("Write something first.");
        }

        bool keep = !WordsOnly && _audio is not null && (KeepAudio || words.Length == 0);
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
            string landed = did ? "Logged" : "Captured to Inbox";
            if (doing)
            {
                landed = await DoItAsync(words, cancellationToken);
            }
            else if (did)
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
            Guid? started = _doing?.Task;
            Clear();
            (Saved, _savedAt) = (landed, clock.GetUtcNow());
            Changed();
            if (doing && started is { } task)
            {
                Started?.Invoke(task);
            }

            Landed?.Invoke();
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

    /// <summary>
    /// Makes the Task, planned for today so it's in the focus list, moves it to In progress and starts
    /// its timer, which pauses whichever was running. Answers what to say.
    /// </summary>
    private async Task<string> DoItAsync(string words, CancellationToken cancellationToken)
    {
        bool again = _doing?.Words == words;
        Doing doing = again ? _doing! : new Doing(words);
        _doing = doing;
        string title = TodayModel.Shorten(words.Split('\n')[0].Trim());
        if (doing.Task is null)
        {
            DateOnly today = await api.TodayAsync(cancellationToken);

            // The first try may have made it and lost the answer.
            TaskRow? made = again
                ? (await api.FocusAsync(cancellationToken)).DueAndOverdue.FirstOrDefault(t => t.Title == title && Days.Read(t.Scheduled) == today)
                : null;
            doing.Task = made?.Id ?? await api.NewTaskAsync(title, title == words ? null : words, today, cancellationToken);
        }

        Guid task = doing.Task.Value;
        if (!doing.Moved)
        {
            await api.SetStatusAsync(task, TodayModel.InProgress, cancellationToken);
            doing.Moved = true;
        }

        if (again && (await api.ActiveTimersAsync(cancellationToken)).Any(t => t.SubjectId == task && t.State == "running"))
        {
            return "Started";
        }

        TimerResult result = await api.TimerAsync(task, "start", cancellationToken);
        return result.Paused.Count > 0 ? $"Started, and paused {string.Join(", ", result.Paused.Select(p => p.Title))}" : "Started";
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
        (_text, Kind, _audio, _request, _doing, _keepAudio) = ("", Spark, null, null, null, false);
        (_done, _doneOn, Month) = (Done.Today, null, null);
        (Recording, Reviewing, Waiting, MustKeep, Error, Saved) = (false, false, false, false, null, null);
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
