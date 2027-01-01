using System.Text.Json.Nodes;
using LifeOs.Application.Abstractions;
using LifeOs.Domain;

namespace LifeOs.Application.Subjects;

/// <summary>
/// Logs an activity and relates it to a Commitment as either evidence or a breach
/// (<c>bsk log activity</c>) — the mechanism behind breach detection.
///
/// It is also how an accomplishment that was never a Task is logged (CAP-7): what Chris did, the
/// day he did it, and the items it's about, as <c>concerns</c> edges. It earns nothing, and it
/// isn't flagged: a record needs no triage.
///
/// The event carries only its text; the evidences/violates edges are recorded in
/// <c>bsk.subject_event</c> as event → subject edges, because an activity is an
/// event, not a subject. This is the domain-generality seam — later, imported trade
/// rows become the same <c>activity</c> events, some evidencing and some violating a
/// Commitment such as "never add to a losing position", answered by the same SQL
/// over <c>subject_event WHERE relation = 'violates'</c>.
/// </summary>
public sealed class ActivityService(SubjectService subjects, IActivityWriter writer, IClock clock, IHomeCalendar calendar, EventSource eventSource)
{
    public async Task<ActivityResult> LogAsync(
        ActivityInput input, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            throw new ArgumentException("Activity text must not be empty.", nameof(input));
        }

        var now = clock.UtcNow;
        var today = await calendar.TodayAsync(cancellationToken);
        if (input.On > today)
        {
            throw new ArgumentException($"{input.On:yyyy-MM-dd} hasn't come yet. Log what you did on or before today ({today:yyyy-MM-dd}).");
        }

        // A day on its own has no time of day: noon keeps it on that day, as a room rating's does.
        var occurredAt = input.On is { } on && on != today ? await calendar.NoonAsync(on, cancellationToken) : now;

        // Resolve (and type-check) the referenced Commitments before writing anything.
        // Ids are de-duplicated so naming the same commitment twice — e.g. once by urn
        // and once by title — records one edge rather than tripping the unique index.
        var evidences = await ResolveCommitmentsAsync(input.Evidences, cancellationToken);
        var violates = await ResolveCommitmentsAsync(input.Violates, cancellationToken);

        var about = new List<SubjectRef>();
        foreach (var reference in input.About ?? [])
        {
            var subject = await subjects.ResolveAsync(reference, cancellationToken);
            if (about.All(s => s.Id != subject.Id))
            {
                about.Add(subject);
            }
        }

        var edges = new List<SubjectEventEdge>(about.Count + evidences.Count + violates.Count);
        edges.AddRange(about.Select(s =>
            new SubjectEventEdge(s.Id, SubjectEventRelations.Concerns, Provenances.Declared)));
        edges.AddRange(evidences.Select(id =>
            new SubjectEventEdge(id, SubjectEventRelations.Evidences, Provenances.Declared)));
        edges.AddRange(violates.Select(id =>
            new SubjectEventEdge(id, SubjectEventRelations.Violates, Provenances.Declared)));

        var payload = JsonNode.Parse(input.PayloadJson)!.AsObject();
        payload["text"] = input.Text.Trim();
        var activityEvent = new NewEvent(
            Kind: EventKinds.Activity,
            Provenance: Provenances.Declared,
            OccurredAt: occurredAt,
            RecordedAt: now,
            SourceId: eventSource.Id,
            ExternalId: input.ExternalId,
            PayloadJson: payload.ToJsonString());

        // The event and its edges land together, or not at all (the stream is
        // append-only, so a half-written activity could never be repaired).
        var written = await writer.WriteOnceAsync(activityEvent, text: null, edges, cancellationToken);
        RequestReusedException.ThrowIfOtherKind(written.Kind, EventKinds.Activity, input.ExternalId);
        return new ActivityResult(written.EventId, evidences, violates, about, written.AlreadyWritten);
    }

    // Each named subject must be a Commitment — evidence and breaches are recorded
    // against commitments, so a mistyped reference is a clear error, not a silent
    // edge to the wrong kind of subject. De-duplicates on the resolved id so distinct
    // references to the same commitment collapse to one.
    private async Task<IReadOnlyList<Guid>> ResolveCommitmentsAsync(
        IReadOnlyList<string>? references, CancellationToken cancellationToken)
    {
        if (references is not { Count: > 0 })
        {
            return [];
        }

        var ids = new List<Guid>(references.Count);
        var seen = new HashSet<Guid>();
        foreach (var reference in references)
        {
            var subject = await subjects.ResolveAsync(reference, cancellationToken);
            if (subject.Type != SubjectTypes.Commitment)
            {
                throw new InvalidOperationException(
                    $"'{subject.Urn}' is a {subject.Type}, not a Commitment; " +
                    "activities evidence or violate Commitments.");
            }

            if (seen.Add(subject.Id))
            {
                ids.Add(subject.Id);
            }
        }

        return ids;
    }
}

/// <summary>
/// The inputs to an activity log: free text plus optional commitment references.
/// <paramref name="On"/> is the home-zone day it happened (today when null), and
/// <paramref name="About"/> the items it's about. <paramref name="ExternalId"/> makes a retried
/// request the same event (invariant 5), and <paramref name="PayloadJson"/> is what the door
/// records with it, such as the agent's Person.
/// </summary>
public sealed record ActivityInput(
    string Text,
    IReadOnlyList<string>? Evidences = null,
    IReadOnlyList<string>? Violates = null,
    DateOnly? On = null,
    IReadOnlyList<string>? About = null,
    string? ExternalId = null,
    string PayloadJson = "{}");

/// <summary>
/// The outcome of a logged activity: the event, the commitments it touches and the items it's
/// about. A retried request is <paramref name="AlreadyWritten"/>, and the event is its first call's.
/// </summary>
public sealed record ActivityResult(
    Guid EventId, IReadOnlyList<Guid> EvidencesCommitmentIds, IReadOnlyList<Guid> ViolatesCommitmentIds,
    IReadOnlyList<SubjectRef> About, bool AlreadyWritten);
