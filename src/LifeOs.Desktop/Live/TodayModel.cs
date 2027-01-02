using System.ComponentModel;
using System.Globalization;

namespace LifeOs.Desktop.Live;

/// <summary>One Task: an objective of today's, or in the focus list under them.</summary>
internal sealed record TaskLine(
    Guid Id, string Title, string When, bool Late, string Status, string State, string Clock, ParkChoices? Park, bool Picked = false, bool Done = false)
{
    public bool ToDo => !Done;

    /// <summary>Its dates and status, in one line.</summary>
    public string About => When.Length == 0 ? Status : $"{When} · {Status}";

    public string PicksTo => Picked ? $"Take {Title} off today's objectives" : $"Make {Title} one of today's objectives";

    public bool Running => State == "running";

    /// <summary>What the row's button says and does.</summary>
    public string Does => State switch { "running" => "pause", "paused" => "resume", _ => "start" };

    public string DoesTo => $"{char.ToUpperInvariant(Does[0])}{Does[1..]} the timer on {Title}";

    public string ParksTo => $"Park {Title}";

    public string OpensTo => WebPages.Says(Title);
}

/// <summary>Something that came back from being parked, and waits in the Inbox.</summary>
internal sealed record BackLine(Guid Item, string Title, string When, ParkChoices? Park);

/// <summary>The title of the Task an Inbox item is about to become, while it's being written.</summary>
internal sealed class TaskDraft(string title)
{
    public string Title { get; set; } = title;
}

/// <summary>One item of the Inbox. Opened, it shows the rest of its words and what can be done with it.</summary>
internal sealed record InboxLine(Guid Item, string Title, string? More, string When, bool Open, bool CanBeTask, TaskDraft? Draft, ParkChoices? Park)
{
    public bool HasMore => Open && More is not null;

    public bool Asks => Open && Draft is null;

    public bool Drafting => Open && Draft is not null;

    public string ParksTo => $"Park {Title}";

    public string Says => $"{Title}. {When}";
}

/// <summary>A timer that has run a long time without a pause, to ask whether Chris is still on it.</summary>
internal sealed record TimerNudge(Guid Task, string Title, long Seconds)
{
    public string Says => $"The timer has been running for {TodayModel.FormatTracked(Seconds)}. Still on it?";
}

/// <summary>What the strip and its panel show, and the timer's rules, which are the web's (TASKS-2).</summary>
internal sealed class TodayModel(ILifeOs api, TimeProvider clock) : INotifyPropertyChanged
{
    private const string NotStarted = "Not started";
    internal const string InProgress = "In progress";

    /// <summary>Long enough to reach for Undo, as the web gives.</summary>
    private const int MostObjectives = 3;

    /// <summary>From this hour a day without objectives is left alone.</summary>
    private const int TooLateToPick = 17;

    private static readonly TimeSpan UndoShows = TimeSpan.FromSeconds(10);

    private IReadOnlyList<TaskRow> _rows = [];
    private IReadOnlyList<TimerRow> _timers = [];
    private IReadOnlyList<DoneRow> _done = [];
    private IReadOnlyList<InboxRow> _inbox = [];
    private Guid? _open;
    private TaskDraft? _draft;
    private (Guid Item, string Title)? _undo;
    private DateTimeOffset _undoUntil;
    private bool _showsInbox;
    private bool _showsList;
    private bool _adding;
    private string _find = "";
    private int _finds;
    private IReadOnlyList<TaskRow> _picked = [];
    private IReadOnlyList<TaskRow> _found = [];
    private DateOnly? _pickNudged;
    private DateTimeOffset _pickNext;
    private readonly HashSet<Guid> _quick = [];
    private (Guid Item, string Title, MonthModel? Month)? _parking;
    private DateOnly _today;
    private DateOnly? _settled;
    private (Guid Task, string Title, bool Completing)? _asking;
    private long _reads;
    private (DateTimeOffset Since, DateTimeOffset At)? _nudged;
    private DateTimeOffset _nudgeNext;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool SignedIn { get; private set; }

    public bool SignedOut => !SignedIn;

    /// <summary>It has read today at least once, so an empty list means no tasks.</summary>
    public bool Loaded { get; private set; }

    /// <summary>A write is on its way: the timer's buttons wait for it.</summary>
    public bool Busy { get; private set; }

    public bool Ready => !Busy;

    /// <summary>The last failure, or what a start also did.</summary>
    public string? Message { get; private set; }

    /// <summary>The last thing parked or dismissed can go back in the Inbox.</summary>
    public bool CanUndo => _undo is not null;

    public string Focus { get; private set; } = "LifeOS";

    /// <summary>The panel's two lists: what today is for, and what waits to be sorted.</summary>
    public bool ShowsFocus { get => !_showsInbox; set => ShowInbox(!value); }

    public bool ShowsInbox { get => _showsInbox; set => ShowInbox(value); }

    /// <summary>Everything in the Inbox, in the web's order.</summary>
    public IReadOnlyList<InboxLine> Inbox { get; private set; } = [];

    public string InboxTab => Inbox.Count == 0 ? "Inbox" : $"Inbox, {Inbox.Count}";

    public bool InboxEmpty => Loaded && Inbox.Count == 0;

    /// <summary>The Tasks Chris picked for today (TODAY-1), in his order; a finished one stays.</summary>
    public IReadOnlyList<TaskLine> Objectives { get; private set; } = [];

    public bool NoObjectives => Loaded && Objectives.Count == 0;

    public string ObjectivesTitle => Objectives.Count == 0 ? "Today's objectives" : $"Today's objectives, {Objectives.Count(o => o.Done)} of {Objectives.Count} done";

    public bool CanAdd => Loaded && Objectives.Count < MostObjectives && !_adding;

    /// <summary>The focus list: what's due or planned by today and isn't an objective. It's folded away until asked for.</summary>
    public IReadOnlyList<TaskLine> Tasks { get; private set; } = [];

    public bool ShowsList
    {
        get => _showsList;
        set
        {
            _showsList = value;
            Changed(nameof(ShowsList));
        }
    }

    public string ListTitle => $"Focus list, {Tasks.Count}";

    /// <summary>On the strip: how many objectives are done, or with none picked, how long the focus list is.</summary>
    public string Count => !Loaded ? "" : Objectives.Count > 0 ? $"{Objectives.Count(o => o.Done)} of {Objectives.Count}" : $"{Tasks.Count} today";

    public string CountSays => Objectives.Count > 0 ? ObjectivesTitle : "Tasks due or planned for today";

    public bool Empty => SignedIn && Loaded && Tasks.Count == 0;

    /// <summary>The box that finds a Task to pick, or names a new one, is open.</summary>
    public bool Adding
    {
        get => _adding;
        set
        {
            (_adding, _find, _found) = (value, "", []);
            _finds++;
            Changed();
        }
    }

    public string Find
    {
        get => _find;
        set => _ = FindAsync(value);
    }

    /// <summary>Open Tasks with the words in the box.</summary>
    public IReadOnlyList<TaskLine> Found { get; private set; } = [];

    public bool CanName => _adding && _find.Trim().Length > 0;

    public string NamesTo => $"New task: {Shorten(_find.Trim())}";

    /// <summary>What came back from being parked, and hasn't been dealt with.</summary>
    public IReadOnlyList<BackLine> Back { get; private set; } = [];

    public bool HasBack => Back.Count > 0;

    public string BackCount => $"{Back.Count} back";

    public string BackSays => Back.Count == 1 ? "1 parked item is back" : $"{Back.Count} parked items are back";

    /// <summary>Tasks completed today and things logged today, which were never Tasks (CAP-7).</summary>
    public IReadOnlyList<DoneRow> DoneToday { get; private set; } = [];

    public bool HasDone => DoneToday.Count > 0;

    /// <summary>A finished objective is counted with the objectives.</summary>
    public string DoneCount => Objectives.Any(o => o.Done) ? $"Also done today, {DoneToday.Count}" : $"Done today, {DoneToday.Count}";

    /// <summary>The running timer, else the one paused last.</summary>
    public TimerRow? Active { get; private set; }

    public bool HasTimer => Active is not null;

    public bool NoTimer => Active is null;

    public bool Running => Active?.State == "running";

    public string TimerOpensTo => Active is { } t ? WebPages.Says(t.SubjectTitle) : Focus;

    public string TimerTitle => Active?.SubjectTitle ?? "";

    /// <summary>What to read at a glance: the Task being timed, else the focus.</summary>
    public string Headline => Active?.SubjectTitle ?? Focus;

    public string TimerState => Running ? "Running" : "Paused";

    public string Clock => Active is { } t ? FormatClock(Live(t, t.SessionSeconds)) : "";

    public string Recorded => Active is { } t ? $"{FormatTracked(Live(t, t.TotalSeconds))} recorded" : "";

    public string PauseOrResume => Running ? "Pause" : "Resume";

    /// <summary>The web asks too: to move a Task that was Not started, and before completing one.</summary>
    public string? Question => _asking is not { } q ? null
        : q.Completing ? $"Complete {q.Title}? This stops the timer and marks the task Completed."
        : $"Move {q.Title} to In progress? The timer is running, and the task is still Not started.";

    public bool HasQuestion => _asking is not null;

    public string Yes => _asking is { Completing: true } ? "Complete" : "Move it";

    public string No => _asking is { Completing: true } ? "Cancel" : "Leave as is";

    public void SetSignedIn(bool signedIn, string? message = null)
    {
        SignedIn = signedIn;
        Message = message;
        if (!signedIn)
        {
            _reads++;
            _rows = [];
            _timers = [];
            _done = [];
            _inbox = [];
            (_picked, _found, _adding, _find) = ([], [], false, "");
            (_parking, _open, _draft, _undo) = (null, null, null, null);
            _asking = null;
            _settled = null;
            Focus = "LifeOS";
            Loaded = false;
        }

        Build();
    }

    /// <summary>Reads today again. A failure keeps what's shown and says so.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (SignedIn && await ReadAsync(cancellationToken) is { } failure)
        {
            Say(failure);
        }
    }

    /// <summary>start, pause, resume or stop.</summary>
    public async Task TimeAsync(Guid task, string action, CancellationToken cancellationToken = default)
    {
        TaskRow? row = _picked.Concat(_rows).FirstOrDefault(r => r.Id == task);
        await WriteAsync(
            async () =>
            {
                TimerResult result = await api.TimerAsync(task, action, cancellationToken);

                // Asked once the clock is running, so the time spent answering counts.
                _asking = action == "start" && row is not null && StatusOf(row) == NotStarted ? (task, row.Title, false) : null;
                return result.Paused.Count > 0 ? $"Paused the timer on {string.Join(", ", result.Paused.Select(p => p.Title))}." : null;
            },
            cancellationToken);
    }

    public Task PauseOrResumeAsync(CancellationToken cancellationToken = default)
        => Active is { } t ? TimeAsync(t.SubjectId, Running ? "pause" : "resume", cancellationToken) : Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken = default)
        => Active is { } t ? TimeAsync(t.SubjectId, "stop", cancellationToken) : Task.CompletedTask;

    /// <summary>A Do it started this Task, so completing it takes one click (CAP-8).</summary>
    public void Started(Guid task)
    {
        _quick.Add(task);
        _asking = null; // whatever it asked was about the timer this one paused
        Changed();
    }

    /// <summary>
    /// Completing closes the Task and pays its reward, so it asks first, except for one that Do it
    /// started: getting those done is all they're for.
    /// </summary>
    public async Task CompleteAsync(CancellationToken cancellationToken = default)
    {
        if (Active is not { } t || Busy)
        {
            return;
        }

        _asking = (t.SubjectId, t.SubjectTitle, true);
        if (_quick.Contains(t.SubjectId))
        {
            await AnswerAsync(true, cancellationToken);
        }
        else
        {
            Changed();
        }
    }

    /// <summary>Opens the days to park an item until under it, or closes them.</summary>
    public void AskToPark(Guid item)
    {
        string? title = Objectives.Concat(Tasks).FirstOrDefault(t => t.Id == item)?.Title ?? Inbox.FirstOrDefault(i => i.Item == item)?.Title;
        _parking = title is null || _parking?.Item == item ? null : (item, title, null);
        Build();
    }

    /// <summary>Makes a Task one of today's objectives, or takes it off. The Task itself isn't changed.</summary>
    public Task PickAsync(Guid task, bool picked, CancellationToken cancellationToken = default)
        => WriteAsync(
            async () =>
            {
                await api.PickAsync(task, picked, cancellationToken);
                (_adding, _find, _found) = (false, "", []);
                return null;
            },
            cancellationToken);

    /// <summary>Picks a new Task by the words in the box, planned for today, or the open one that has that very title.</summary>
    public async Task PickNamedAsync(CancellationToken cancellationToken = default)
    {
        string words = _find.Trim();
        if (words.Length == 0 || Busy)
        {
            return;
        }

        string title = Shorten(words);
        await WriteAsync(
            async () =>
            {
                // Looked for first, so a try that failed halfway makes no second Task.
                TaskRow? there = (await api.FindTasksAsync(title, cancellationToken)).FirstOrDefault(t => string.Equals(t.Title, title, StringComparison.OrdinalIgnoreCase));
                Guid task = there?.Id ?? await api.NewTaskAsync(title, title == words ? null : words, await api.TodayAsync(cancellationToken), cancellationToken);
                await api.PickAsync(task, true, cancellationToken);
                (_adding, _find, _found) = (false, "", []);
                return null;
            },
            cancellationToken);
    }

    /// <summary>Looks for the words once typing pauses. Newer words overtake older ones.</summary>
    public async Task FindAsync(string words, CancellationToken cancellationToken = default)
    {
        int find = ++_finds;
        _find = words;
        Changed(nameof(CanName), nameof(NamesTo));
        IReadOnlyList<TaskRow> found = [];
        if (words.Trim().Length > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
            if (find != _finds)
            {
                return;
            }

            try
            {
                found = await api.FindTasksAsync(words.Trim(), cancellationToken);
            }
            catch (LifeOsException ex)
            {
                Ended(ex);
                Say(ex.Message);
                return;
            }
        }

        if (find == _finds)
        {
            _found = found;
            Build();
        }
    }

    /// <summary>
    /// Whether to ask for today's objectives: from <paramref name="hour"/> on, once a day, while none is
    /// picked. It reads first: they may have been picked on another computer.
    /// </summary>
    public async Task<bool> PickNudgeAsync(int hour, CancellationToken cancellationToken = default)
    {
        if (Busy || !NoObjectives || clock.GetUtcNow() < _pickNext)
        {
            return false;
        }

        _pickNext = clock.GetUtcNow() + TimeSpan.FromMinutes(1);
        try
        {
            int now = await api.HourAsync(cancellationToken);
            DateOnly today = await api.TodayAsync(cancellationToken);
            if (now < hour || now >= TooLateToPick || _pickNudged == today || await ReadAsync(cancellationToken) is not null || !NoObjectives)
            {
                return false;
            }

            _pickNudged = today;
            return true;
        }
        catch (LifeOsException)
        {
            return false;
        }
    }

    /// <summary>Opens a month for the item being parked.</summary>
    public void PickParkDay()
    {
        if (_parking is { } p)
        {
            _parking = p with { Month = new MonthModel(_today.AddDays(1), _today.AddDays(1), null, day => ParkAsync(day)) };
            Build();
        }
    }

    /// <summary>Puts the item away until a day, when it's back in the Inbox and here (INBOX-5).</summary>
    public async Task ParkAsync(DateOnly until, CancellationToken cancellationToken = default)
    {
        if (_parking is not { } p || Busy)
        {
            return;
        }

        _parking = null;
        await WriteAsync(
            async () =>
            {
                await api.ParkAsync(p.Item, until, cancellationToken);
                return $"Parked {p.Title} until {Days.Say(until)}.";
            },
            cancellationToken,
            p.Item);
    }

    /// <summary>Clears an item from the Inbox, and changes nothing else about it.</summary>
    public Task DismissAsync(Guid item, CancellationToken cancellationToken = default)
        => Inbox.FirstOrDefault(i => i.Item == item) is not { } line ? Task.CompletedTask : WriteAsync(
            async () =>
            {
                await api.DismissAsync(item, cancellationToken);
                return $"Dismissed {line.Title}.";
            },
            cancellationToken,
            item);

    /// <summary>Puts what was just parked or dismissed back in the Inbox.</summary>
    public Task UndoAsync(CancellationToken cancellationToken = default)
        => _undo is not { } undo ? Task.CompletedTask : WriteAsync(
            async () =>
            {
                await api.FlagAsync(undo.Item, cancellationToken);
                return $"{undo.Title} is back in the Inbox.";
            },
            cancellationToken);

    /// <summary>Opens an Inbox item, or closes it.</summary>
    public void OpenItem(Guid item)
    {
        (_open, _draft, _parking) = (_open == item ? null : item, null, null);
        Build();
    }

    /// <summary>Starts a Task from the open item, by the title it has, which can be changed first.</summary>
    public void DraftTask()
    {
        if (Inbox.FirstOrDefault(i => i.Open) is { CanBeTask: true } line)
        {
            (_draft, _parking) = (new TaskDraft(Shorten(line.Title)), null);
            Build();
        }
    }

    public void DropDraft()
    {
        _draft = null;
        Build();
    }

    /// <summary>Makes the Task, which takes the item out of the Inbox (the web's Promote).</summary>
    /// <param name="forToday">Plans it for today as well, so it's in the focus list.</param>
    public async Task MakeTaskAsync(bool forToday = false, CancellationToken cancellationToken = default)
    {
        if (_open is not { } item || _draft is not { } draft || Busy)
        {
            return;
        }

        string title = draft.Title.Trim();
        if (title.Length == 0)
        {
            Say("Give the task a title first.");
            return;
        }

        await WriteAsync(
            async () =>
            {
                DateOnly today = await api.TodayAsync(cancellationToken);
                Guid task = await api.MakeTaskAsync(item, title, cancellationToken);
                (_open, _draft) = (null, null);
                if (!forToday)
                {
                    return $"Made the task {title}.";
                }

                try
                {
                    await api.PlanAsync(task, today, cancellationToken);
                    return $"{title} is in today's list.";
                }
                catch (LifeOsException ex) when (ex is not SignedOutException)
                {
                    return $"Made the task {title}, but it isn't planned for today. {ex.Message}"; // the item has left the Inbox, so it can't be tried again here
                }
            },
            cancellationToken);
    }

    public async Task AnswerAsync(bool yes, CancellationToken cancellationToken = default)
    {
        if (_asking is not { } asked || Busy)
        {
            return;
        }

        _asking = null;
        if (!yes)
        {
            Changed();
            return;
        }

        await WriteAsync(
            async () =>
            {
                if (!asked.Completing)
                {
                    await api.SetStatusAsync(asked.Task, InProgress, cancellationToken);
                    return null;
                }

                TimerResult result = await api.TimerAsync(asked.Task, "complete", cancellationToken);
                return result.Timer.TotalSeconds > 0
                    ? $"Completed {asked.Title}. {FormatTracked(result.Timer.TotalSeconds)} recorded."
                    : $"Completed {asked.Title}.";
            },
            cancellationToken);
    }

    /// <summary>A second passed: the clocks move, and Undo goes once its time is up.</summary>
    public void Tick()
    {
        if (_undo is not null && !Busy && clock.GetUtcNow() >= _undoUntil)
        {
            _undo = null;
            Say(null);
        }

        if (Running)
        {
            Changed(nameof(Clock), nameof(Recorded));
        }
    }

    /// <summary>
    /// The running timer, once it has run <paramref name="after"/> without a pause, and again each time
    /// that long passes. It reads first: the timer may have been stopped on the web since.
    /// </summary>
    public async Task<TimerNudge?> NudgeAsync(TimeSpan after, CancellationToken cancellationToken = default)
    {
        if (Busy || !NudgeDue(after) || clock.GetUtcNow() < _nudgeNext)
        {
            return null;
        }

        _nudgeNext = clock.GetUtcNow() + TimeSpan.FromMinutes(1); // a failed read is tried again then
        if (await ReadAsync(cancellationToken) is not null || !NudgeDue(after))
        {
            return null;
        }

        DateTimeOffset now = clock.GetUtcNow();
        _nudged = (Active!.RunningSince!.Value, now);
        return new TimerNudge(Active.SubjectId, Active.SubjectTitle, (long)(now - Active.RunningSince.Value).TotalSeconds);
    }

    private bool NudgeDue(TimeSpan after)
        => Active is { State: "running", RunningSince: { } since }
            && clock.GetUtcNow() - (_nudged is { } last && last.Since == since ? last.At : since) >= after;

    /// <summary>One write at a time, then what the API holds now, whether it landed or not.</summary>
    /// <param name="undo">An item this takes out of the Inbox, which can go back. One that wasn't in it can't.</param>
    private async Task WriteAsync(Func<Task<string?>> write, CancellationToken cancellationToken, Guid? undo = null)
    {
        if (Busy)
        {
            return;
        }

        InboxLine? leaves = Inbox.FirstOrDefault(i => i.Item == undo);
        Busy = true;
        _undo = null;
        Say(null);
        string? said;
        bool landed = false;
        try
        {
            said = await write();
            landed = true;
        }
        catch (LifeOsException ex)
        {
            said = ex.Message;
            Ended(ex);
        }

        string? failure = SignedIn ? await ReadAsync(cancellationToken) : null;
        Busy = false;
        if (landed && SignedIn && leaves is not null)
        {
            (_undo, _undoUntil) = ((leaves.Item, leaves.Title), clock.GetUtcNow() + UndoShows);
        }

        Say(said ?? failure);
    }

    /// <summary>Reads and shows; answers what went wrong, or null.</summary>
    private async Task<string?> ReadAsync(CancellationToken cancellationToken)
    {
        long read = ++_reads;
        try
        {
            DateOnly today = await api.TodayAsync(cancellationToken);
            if (_settled != today)
            {
                // Without it a repeating task may be missing for today; the list is still worth showing.
                try
                {
                    await api.SettleAsync(cancellationToken);
                    _settled = today;
                }
                catch (LifeOsException ex) when (ex is not SignedOutException)
                {
                }
            }

            Task<FocusRead> focus = api.FocusAsync(cancellationToken);
            Task<IReadOnlyList<TimerRow>> timers = api.ActiveTimersAsync(cancellationToken);
            Task<IReadOnlyList<DoneRow>> done = api.DoneAsync(today, cancellationToken);
            Task<IReadOnlyList<InboxRow>> inbox = api.InboxAsync(cancellationToken);
            Task<ObjectivesRead> picked = api.ObjectivesAsync(cancellationToken);
            await Task.WhenAll(focus, timers, done, inbox, picked);

            // A newer read, or a sign-out, overtook this one.
            if (read == _reads)
            {
                (_rows, _timers, _today) = (focus.Result.DueAndOverdue, timers.Result, today);
                _done = done.Result;
                _inbox = inbox.Result;
                _picked = picked.Result.Tasks;
                Focus = focus.Result.PrimaryFocus.Title;
                Loaded = true;
                if (_undo is null || clock.GetUtcNow() >= _undoUntil)
                {
                    (Message, _undo) = (null, null);
                }

                Build();
            }

            return null;
        }
        catch (LifeOsException ex)
        {
            Ended(ex);
            return ex.Message;
        }
    }

    private void Ended(LifeOsException ex)
    {
        if (ex is SignedOutException)
        {
            SetSignedIn(false, ex.Message);
        }
    }

    private void Build()
    {
        Active = _timers.Where(t => t.State == "running").Concat(_timers.Where(t => t.State == "paused").OrderByDescending(t => t.LastChangedAt)).FirstOrDefault();
        Dictionary<Guid, TimerRow> timers = _timers.ToDictionary(t => t.SubjectId);
        HashSet<Guid> picked = [.. _picked.Select(r => r.Id)];
        TaskLine Line(TaskRow r)
        {
            TimerRow? timer = timers.GetValueOrDefault(r.Id);
            DateOnly? due = Days.Read(r.Due);
            return new TaskLine(
                r.Id,
                r.Title,
                r.Done ? "" : When(due, Days.Read(r.Scheduled)),
                due < _today && !r.Done,
                StatusOf(r),
                timer?.State ?? "stopped",
                timer?.State == "paused" ? FormatClock(timer.SessionSeconds) : "",
                ChoicesFor(r.Id),
                picked.Contains(r.Id),
                r.Done);
        }

        Objectives = [.. _picked.Select(Line)];
        Tasks = [.. _rows.Where(r => !picked.Contains(r.Id)).Select(Line)];
        Found = [.. _found.Where(r => !picked.Contains(r.Id)).Select(Line)];
        DoneToday = [.. _done.Where(d => !picked.Contains(d.Id))];
        Back =
        [
            .. _inbox.Where(i => i.CameBackOn is not null).Select(i => new BackLine(i.ItemId, TitleOf(i), BackWhen(i), ChoicesFor(i.ItemId))),
        ];
        if (_open is { } open && _inbox.All(i => i.ItemId != open))
        {
            (_open, _draft) = (null, null);
        }

        // The same list when nothing in it changed: a new one would take the cursor out of a title being written.
        List<InboxLine> inbox =
        [
            .. _inbox.Select(i => new InboxLine(
                i.ItemId,
                TitleOf(i),
                MoreOf(i),
                $"{KindOf(i)}, {(i.CameBackOn is null ? InboxWhen(i) : Lower(BackWhen(i)))}",
                i.ItemId == _open,
                i.SubjectType != "Task",
                i.ItemId == _open ? _draft : null,
                ChoicesFor(i.ItemId))),
        ];
        Inbox = inbox.SequenceEqual(Inbox) ? Inbox : inbox;
        Changed();
    }

    private string When(DateOnly? due, DateOnly? planned)
        => due is { } d ? d == _today ? "Due today" : d < _today ? $"Overdue, {Days.Say(d)}" : $"Due {Days.Say(d)}"
            : planned == _today ? "Planned today" : planned is { } p ? $"Planned {Days.Say(p)}" : "";

    private ParkChoices? ChoicesFor(Guid item)
        => _parking is { } p && p.Item == item ? new ParkChoices(item, Days.ToParkUntil(_today), p.Month) : null;

    private void ShowInbox(bool inbox)
    {
        if (_showsInbox != inbox)
        {
            (_showsInbox, _parking) = (inbox, null);
            Build();
        }
    }

    private string BackWhen(InboxRow item)
        => $"{(Days.Read(item.CameBackOn) is { } day && day < _today ? $"Back since {Days.Say(day)}" : "Back today")}, parked {Days.Say(DayOf(item))}";

    private string InboxWhen(InboxRow item)
        => DayOf(item) is var day && day == _today ? $"today {item.TriagedAt.ToString("h:mm tt", CultureInfo.InvariantCulture)}"
            : day == _today.AddDays(-1) ? "yesterday" : Days.Say(day);

    private static DateOnly DayOf(InboxRow item) => DateOnly.FromDateTime(item.TriagedAt.DateTime);

    private static string Lower(string text) => char.ToLowerInvariant(text[0]) + text[1..];

    /// <summary>An item's type, or what the capture was; a Spark's event is still a <c>note</c>.</summary>
    private static string KindOf(InboxRow item)
        => item.SubjectType ?? item.EventKind switch { "voice" => "Voice", null or "" or "note" => "Spark", string kind => char.ToUpperInvariant(kind[0]) + kind[1..] };

    /// <summary>What its title leaves out of its words.</summary>
    private static string? MoreOf(InboxRow item)
    {
        string words = item.EventContent?.Trim() ?? "";
        string more = item.SubjectTitle is { } title ? words == title ? "" : words
            : words.IndexOf('\n', StringComparison.Ordinal) is > 0 and int end ? words[end..].Trim() : "";
        return more.Length == 0 ? null : more;
    }

    /// <summary>The web's <c>deriveTitle</c>: 80 characters at most.</summary>
    internal static string Shorten(string title) => title.Length <= 80 ? title : $"{title[..79].TrimEnd()}…";

    /// <summary>What the web's Inbox calls it: an item's title, else a capture's first line.</summary>
    private static string TitleOf(InboxRow item)
        => item.SubjectTitle ?? item.EventContent?.Trim().Split('\n')[0].TrimEnd() switch { null or "" => "A capture with no words", string line => line };

    /// <summary>A Task with no status yet is Not started.</summary>
    private static string StatusOf(TaskRow row) => string.IsNullOrWhiteSpace(row.Status) ? NotStarted : row.Status;

    /// <summary>The stored seconds and the running stretch; never negative when this PC's clock is behind.</summary>
    private long Live(TimerRow timer, long stored)
        => stored + (timer is { State: "running", RunningSince: { } since } ? Math.Max(0, (long)(clock.GetUtcNow() - since).TotalSeconds) : 0);

    /// <summary><c>m:ss</c> under an hour, <c>h:mm:ss</c> from there, as the web shows it.</summary>
    internal static string FormatClock(long seconds)
        => seconds >= 3600 ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}" : $"{seconds / 60}:{seconds % 60:00}";

    /// <summary><c>45s</c>, <c>25m</c>, <c>1h 20m</c>, <c>3h</c>, as the web says recorded time.</summary>
    internal static string FormatTracked(long seconds)
        => seconds < 60 ? $"{seconds}s"
            : seconds < 3600 ? $"{seconds / 60}m"
            : seconds / 60 % 60 == 0 ? $"{seconds / 3600}h" : $"{seconds / 3600}h {seconds / 60 % 60}m";

    private void Say(string? message)
    {
        Message = message;
        Changed();
    }

    /// <summary>Everything, or only the names given.</summary>
    private void Changed(params string[] names)
    {
        foreach (string name in names.Length == 0 ? [""] : names)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
