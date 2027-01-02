using System.Globalization;
using System.Text.Json.Nodes;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Reviews;
using LifeOs.Application.Subjects;
using LifeOs.Domain;

namespace LifeOs.Application.Focus;

/// <summary>
/// Chooses the Primary focus (TODAY-1, D6, focus plan G1), behind <c>bsk focus</c> and
/// <c>POST /api/focus/primary</c>. The focus is an Active, unarchived Goal, or none. Each change is
/// a <c>declared</c> <c>note</c> event, <c>{focus: {level, goal_id, review_id}}</c>, that
/// <c>concerns</c> the Goal and the review it was chosen in; the newest wins, so the log keeps every
/// one. Choosing the focus already held writes nothing. Chosen in a review, it also turns that
/// review's Keep focus off, so the review records that it changed the focus.
/// <para>
/// It also keeps the day's objectives, the Tasks picked for today, behind
/// <c>POST /api/focus/today</c> (<see cref="PickAsync"/>).
/// </para>
/// </summary>
public sealed class FocusService(
    IFocusRepository focus,
    SubjectService subjects,
    ReviewService reviews,
    IParkingRepository parking,
    IHomeCalendar calendar,
    IActivityWriter writer,
    IClock clock,
    EventSource eventSource)
{
    /// <summary>The focus as last chosen, or null when none ever was.</summary>
    public Task<ChosenFocus?> GetAsync(CancellationToken cancellationToken = default)
        => focus.GetAsync(PrimaryFocus.Weekly, cancellationToken);

    /// <summary>
    /// Makes the Goal <paramref name="goalReference"/> names (an id, URN, short id or title) the
    /// Primary focus, or clears it when it's blank (No focus). <paramref name="reviewId"/> is the
    /// review it's chosen in, if any. Refused in words for anything but an Active, unarchived Goal,
    /// and for a review that isn't there.
    /// </summary>
    public async Task<FocusChange> SetAsync(
        string? goalReference, Guid? reviewId = null, CancellationToken cancellationToken = default)
    {
        var review = reviewId is { } id ? await reviews.MustGetAsync(id, cancellationToken) : null;
        var goal = string.IsNullOrWhiteSpace(goalReference) ? null : await GoalAsync(goalReference, cancellationToken);

        var current = await GetAsync(cancellationToken);
        if (current?.GoalId == goal?.Id && (current is not null || goal is null))
        {
            return new FocusChange(current, Written: false);
        }

        var choice = new JsonObject
        {
            ["level"] = PrimaryFocus.Weekly,
            ["goal_id"] = goal?.Id.ToString(),
            ["review_id"] = review?.Id.ToString(),
        };
        var edges = new List<SubjectEventEdge>();
        if (goal is not null)
        {
            edges.Add(new SubjectEventEdge(goal.Id, SubjectEventRelations.Concerns, Provenances.Declared));
        }

        if (review is not null)
        {
            edges.Add(new SubjectEventEdge(review.Id, SubjectEventRelations.Concerns, Provenances.Declared));
        }

        var now = clock.UtcNow;
        await writer.WriteAsync(
            new NewEvent(
                Kind: EventKinds.Note,
                Provenance: Provenances.Declared,
                OccurredAt: now,
                RecordedAt: now,
                SourceId: eventSource.Id,
                PayloadJson: new JsonObject { [PrimaryFocus.PayloadKey] = choice }.ToJsonString()),
            edges,
            cancellationToken);

        if (review is not null)
        {
            await reviews.SetKeepFocusAsync(review.Id, keepFocus: false, cancellationToken);
        }

        return new FocusChange(await GetAsync(cancellationToken), Written: true);
    }

    /// <summary>Today's objectives: what was picked and still counts.</summary>
    public async Task<(DateOnly Day, IReadOnlyList<DayObjective> Tasks)> TodayAsync(CancellationToken cancellationToken = default)
    {
        var day = await calendar.TodayAsync(cancellationToken);
        return (day, [.. (await focus.GetObjectivesAsync(day, cancellationToken)).Where(t => t.Holds)]);
    }

    /// <summary>
    /// Picks a Task as one of today's objectives, or drops it. It doesn't change the Task. A fourth
    /// is refused rather than pushing one out, as are a Task that's closed, archived or parked, and a
    /// repeating one's series. Saying what already is writes nothing.
    /// </summary>
    public async Task PickAsync(Guid task, bool picked, CancellationToken cancellationToken = default)
    {
        var (day, now) = await TodayAsync(cancellationToken);
        if (now.Any(t => t.Id == task) == picked)
        {
            return;
        }

        if (picked)
        {
            await CheckPickAsync(task, day, now, cancellationToken);
        }

        var tasks = now.Select(t => t.Id).Where(id => id != task).Concat(picked ? [task] : []);
        var at = clock.UtcNow;
        await writer.WriteAsync(
            new NewEvent(
                Kind: EventKinds.Note,
                Provenance: Provenances.Declared,
                OccurredAt: at,
                RecordedAt: at,
                SourceId: eventSource.Id,
                PayloadJson: new JsonObject
                {
                    [DayObjectives.PayloadKey] = new JsonObject
                    {
                        ["day"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        ["tasks"] = new JsonArray([.. tasks.Select(id => JsonValue.Create(id.ToString()))]),
                    },
                }.ToJsonString()),
            [],
            cancellationToken);
    }

    private async Task CheckPickAsync(Guid task, DateOnly day, IReadOnlyList<DayObjective> now, CancellationToken cancellationToken)
    {
        var subject = await subjects.ResolveAsync(task.ToString(), cancellationToken);
        var state = await parking.GetAsync(task, cancellationToken);
        var why = subject.Type != SubjectTypes.Task ? $"'{subject.Title}' is a {subject.Type}. An objective for the day is a Task."
            : state.Archived ? $"'{subject.Title}' is archived. Restore it first."
            : StatusVocabulary.IsTerminal(state.Status) ? $"'{subject.Title}' is {state.Status} already."
            : state.Series ? $"'{subject.Title}' repeats. Pick one of its repetitions, not the series."
            : state.State == TriageStates.Parked && state.Until > day ? $"'{subject.Title}' is parked. Bring it back first."
            : now.Count >= DayObjectives.Limit
                ? $"Today has {DayObjectives.Limit} objectives already: {string.Join(", ", now.Select(t => t.Title))}. Take one off first."
            : null;
        if (why is not null)
        {
            throw new ArgumentException(why);
        }
    }

    /// <summary>The Goal the reference names, refused in words when it can't be the focus.</summary>
    private async Task<SubjectRef> GoalAsync(string reference, CancellationToken cancellationToken)
    {
        var subject = await subjects.ResolveAsync(reference.Trim(), cancellationToken);
        var (status, archived) = await focus.GetStateAsync(subject.Id, cancellationToken);
        return PrimaryFocus.WhyNot(subject.Title, subject.Type, status, archived) is { } why
            ? throw new ArgumentException(why)
            : subject;
    }
}

/// <summary>What choosing did: the focus as it now reads (null when none was ever chosen), and whether anything was written.</summary>
public sealed record FocusChange(ChosenFocus? Focus, bool Written);
