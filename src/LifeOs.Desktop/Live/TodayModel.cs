using System.ComponentModel;
using System.Globalization;

namespace LifeOs.Desktop.Live;

/// <summary>One Task in today's list.</summary>
internal sealed record TaskLine(Guid Id, string Title, string When, bool Late, string Status, string State, string Clock)
{
    public bool Running => State == "running";

    /// <summary>What the row's button says and does.</summary>
    public string Does => State switch { "running" => "pause", "paused" => "resume", _ => "start" };

    public string DoesTo => $"{char.ToUpperInvariant(Does[0])}{Does[1..]} the timer on {Title}";
}

/// <summary>What the strip and its panel show, and the timer's rules, which are the web's (TASKS-2).</summary>
internal sealed class TodayModel(ILifeOs api, TimeProvider clock) : INotifyPropertyChanged
{
    private const string NotStarted = "Not started";
    private const string InProgress = "In progress";

    private IReadOnlyList<TaskRow> _rows = [];
    private IReadOnlyList<TimerRow> _timers = [];
    private DateOnly _today;
    private DateOnly? _settled;
    private (Guid Task, string Title, bool Completing)? _asking;
    private long _reads;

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

    public string Focus { get; private set; } = "LifeOS";

    public IReadOnlyList<TaskLine> Tasks { get; private set; } = [];

    public string Count => !Loaded ? "" : Tasks.Count == 1 ? "1 today" : $"{Tasks.Count} today";

    public bool Empty => SignedIn && Loaded && Tasks.Count == 0;

    /// <summary>The running timer, else the one paused last.</summary>
    public TimerRow? Active { get; private set; }

    public bool HasTimer => Active is not null;

    public bool NoTimer => Active is null;

    public bool Running => Active?.State == "running";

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
        TaskRow? row = _rows.FirstOrDefault(r => r.Id == task);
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

    /// <summary>Completing closes the Task and pays its reward, so it asks first.</summary>
    public void AskToComplete()
    {
        if (Active is { } t)
        {
            _asking = (t.SubjectId, t.SubjectTitle, true);
            Changed();
        }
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

    /// <summary>A second passed: only the clocks move.</summary>
    public void Tick()
    {
        if (Running)
        {
            Changed(nameof(Clock), nameof(Recorded));
        }
    }

    /// <summary>One write at a time, then what the API holds now, whether it landed or not.</summary>
    private async Task WriteAsync(Func<Task<string?>> write, CancellationToken cancellationToken)
    {
        if (Busy)
        {
            return;
        }

        Busy = true;
        Say(null);
        string? said;
        try
        {
            said = await write();
        }
        catch (LifeOsException ex)
        {
            said = ex.Message;
            Ended(ex);
        }

        string? failure = SignedIn ? await ReadAsync(cancellationToken) : null;
        Busy = false;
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
            await Task.WhenAll(focus, timers);

            // A newer read, or a sign-out, overtook this one.
            if (read == _reads)
            {
                (_rows, _timers, _today) = (focus.Result.DueAndOverdue, timers.Result, today);
                Focus = focus.Result.PrimaryFocus.Title;
                Loaded = true;
                Message = null;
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
        Tasks =
        [
            .. _rows.Select(r =>
            {
                TimerRow? timer = timers.GetValueOrDefault(r.Id);
                DateOnly? due = Day(r.Due);
                return new TaskLine(
                    r.Id,
                    r.Title,
                    When(due, Day(r.Scheduled)),
                    due < _today,
                    StatusOf(r),
                    timer?.State ?? "stopped",
                    timer?.State == "paused" ? FormatClock(timer.SessionSeconds) : "");
            }),
        ];
        Changed();
    }

    private string When(DateOnly? due, DateOnly? planned)
        => due is { } d ? d == _today ? "Due today" : d < _today ? $"Overdue, {Say(d)}" : $"Due {Say(d)}"
            : planned == _today ? "Planned today" : planned is { } p ? $"Planned {Say(p)}" : "";

    private static string Say(DateOnly day) => day.ToString("ddd MMM d", CultureInfo.InvariantCulture);

    private static DateOnly? Day(string? text)
        => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day) ? day : null;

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
