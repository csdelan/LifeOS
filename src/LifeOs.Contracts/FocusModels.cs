using LifeOs.Domain;

namespace LifeOs.Contracts;

/// <summary>
/// The Primary focus as last chosen (TODAY-1, D6, focus plan G1): what <c>POST /api/focus/primary</c>
/// answers and <c>bsk focus --json</c> prints. <see cref="GoalId"/> is null when Chris chose No focus,
/// or when no focus was ever chosen (<see cref="ChosenAt"/> null too). <see cref="Holds"/> is whether
/// that Goal is still Active and unarchived, so the focus; when it isn't, <see cref="LapsedAs"/>
/// says what it is now (Completed, Abandoned, Archived, ...) and Focus suggests one instead.
/// </summary>
public sealed class FocusChoiceRow
{
    /// <summary>D6's level: <c>weekly</c>.</summary>
    public string Level { get; set; } = PrimaryFocus.Weekly;

    public Guid? GoalId { get; set; }
    public string? GoalUrn { get; set; }
    public string? GoalTitle { get; set; }

    /// <summary>Whether the chosen Goal is still Active and unarchived.</summary>
    public bool Holds { get; set; }

    /// <summary>What the chosen Goal reads as now when it no longer holds: its status, or Archived.</summary>
    public string? LapsedAs { get; set; }

    /// <summary>The review it was chosen in, when it was.</summary>
    public Guid? ReviewId { get; set; }

    public string? ReviewTitle { get; set; }

    /// <summary>When it was chosen; null when no focus ever was.</summary>
    public DateTimeOffset? ChosenAt { get; set; }

    /// <summary>Whether this write wrote anything: choosing the focus already held doesn't.</summary>
    public bool Written { get; set; }

    public static FocusChoiceRow From(ChosenFocus? focus, bool written = false)
        => focus is null
            ? new FocusChoiceRow { Written = written }
            : new FocusChoiceRow
            {
                Level = focus.Level,
                GoalId = focus.GoalId,
                GoalUrn = focus.GoalUrn,
                GoalTitle = focus.GoalTitle,
                Holds = focus.Holds,
                LapsedAs = focus.LapsedAs,
                ReviewId = focus.ReviewId,
                ReviewTitle = focus.ReviewTitle,
                ChosenAt = focus.ChosenAt,
                Written = written,
            };
}

/// <summary>Today's objectives (TODAY-1, D6), which <c>GET</c> and <c>POST /api/focus/today</c> both answer.</summary>
public sealed class DayObjectivesRead
{
    /// <summary>The home-zone day, <c>yyyy-MM-dd</c>.</summary>
    public string Day { get; set; } = "";

    /// <summary>The Tasks picked, in the order they were: none at the start of a day, three at most.</summary>
    public IReadOnlyList<DayObjectiveRow> Tasks { get; set; } = [];

    public static DayObjectivesRead From(DateOnly day, IReadOnlyList<DayObjective> tasks) => new()
    {
        Day = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        Tasks = [.. tasks.Select(t => new DayObjectiveRow { Id = t.Id, Title = t.Title, Status = t.Status, Done = t.Done, Due = t.Due, Scheduled = t.Scheduled })],
    };
}

/// <summary>A Task picked as one of a day's objectives, as it is now.</summary>
public sealed class DayObjectiveRow
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string? Status { get; set; }

    /// <summary>It's Completed. A finished objective stays on its day's list.</summary>
    public bool Done { get; set; }

    public string? Due { get; set; }
    public string? Scheduled { get; set; }
}
