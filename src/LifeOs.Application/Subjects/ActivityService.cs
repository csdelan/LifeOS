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
public sealed class ActivityService(SubjectService subjects, IActivityWriter writer, IEventReader events, IClock clock, IHomeCalendar calendar, EventSource eventSource)
{
    public async Task<ActivityResult> LogAsync(
        ActivityInput input, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            throw new ArgumentException("Activity text must not be empty.", nameof(input));
        }

        var now = clock.UtcNow;
        var occurredAt = input.On is { } on ? await AtAsync(on, now, cancellationToken) : now;

        // Resolve (and type-check) the referenced Commitments before writing anything.
        // Ids are de-duplicated so naming the same commitment twice — e.g. once by urn
        // and once by title — records one edge rather than tripping the unique index.
        var evidences = await ResolveCommitmentsAsync(input.Evidences, cancellationToken);
        var violates = await ResolveCommitmentsAsync(input.Violates, cancellationToken);

        var about = await ResolveAboutAsync(input.About, cancellationToken);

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

    /// <summary>
    /// Corrects something logged as done (CAP-7): the words, the day, and the items it's about, each
    /// kept as it is when it's null (an empty <see cref="DoneCorrection.About"/> is about nothing).
    /// The log is append-only, so the correction is a new event naming the entry, and the newest one
    /// is how it reads. Nothing is written when it already reads that way.
    /// </summary>
    public async Task<LoggedEntry> CorrectAsync(
        Guid id, DoneCorrection correction, CancellationToken cancellationToken = default)
    {
        var entry = await FindForChangeAsync(id, correction.OnlyIfFrom, cancellationToken);
        if (correction.Text is not null && string.IsNullOrWhiteSpace(correction.Text))
        {
            throw new ArgumentException("Say what you did, or remove the entry.");
        }

        var now = clock.UtcNow;
        var text = correction.Text?.Trim() ?? entry.Text!;
        // Its time stays while its day does.
        var day = await calendar.DateAtAsync(entry.OccurredAt, cancellationToken);
        var occurredAt = correction.On is { } on && on != day ? await AtAsync(on, now, cancellationToken) : entry.OccurredAt;
        var before = await events.ConcernsAsync(entry.EventId, cancellationToken);
        var about = correction.About is null ? before : await ResolveAboutAsync(correction.About, cancellationToken);
        if (text == entry.Text && occurredAt == entry.OccurredAt && before.Select(s => s.Id).ToHashSet().SetEquals(about.Select(s => s.Id)))
        {
            return entry;
        }

        var payload = JsonNode.Parse(correction.PayloadJson)!.AsObject();
        payload[DonePayloadKey] = new JsonObject { ["id"] = entry.Id.ToString("D") };
        payload["text"] = text;
        var written = await writer.WriteAsync(
            Declared(occurredAt, now, payload),
            [.. about.Select(s => new SubjectEventEdge(s.Id, SubjectEventRelations.Concerns, Provenances.Declared))],
            cancellationToken);
        return entry with { EventId = written, Text = text, OccurredAt = occurredAt, SourceId = eventSource.Id };
    }

    /// <summary>
    /// Takes something logged as done out of the record (CAP-7): what it said stays in the log, and
    /// no read shows it. <paramref name="onlyIfFrom"/> is <see cref="DoneCorrection.OnlyIfFrom"/>.
    /// </summary>
    public async Task<LoggedEntry> RemoveAsync(
        Guid id, string? onlyIfFrom = null, string payloadJson = "{}", CancellationToken cancellationToken = default)
    {
        var entry = await FindForChangeAsync(id, onlyIfFrom, cancellationToken);
        var payload = JsonNode.Parse(payloadJson)!.AsObject();
        payload[DonePayloadKey] = new JsonObject { ["id"] = entry.Id.ToString("D"), ["voided"] = true };
        var written = await writer.WriteAsync(Declared(entry.OccurredAt, clock.UtcNow, payload), [], cancellationToken);
        return entry with { EventId = written, Text = null, SourceId = eventSource.Id, Removed = true };
    }

    /// <summary>The payload key of a correction: the entry it's of, and whether it removes it (migration 0081).</summary>
    public const string DonePayloadKey = "done";

    private async Task<LoggedEntry> FindForChangeAsync(Guid id, string? onlyIfFrom, CancellationToken cancellationToken)
    {
        var entry = await events.FindLoggedAsync(id, cancellationToken);
        if (entry is null or { Removed: true })
        {
            throw new LoggedEntryException(
                RefusalKind.NotFound, entry is null ? $"Nothing you logged has the id {id}." : "That entry was already removed.");
        }

        if (entry.OnCommitment)
        {
            throw new LoggedEntryException(
                RefusalKind.Invalid, "That entry is evidence for a Commitment, or a breach of one, so it stays as it was logged.");
        }

        if (onlyIfFrom is not null && entry.SourceId != onlyIfFrom)
        {
            throw new LoggedEntryException(RefusalKind.Invalid, "That entry isn't in your words, so it isn't yours to change.");
        }

        return entry;
    }

    private NewEvent Declared(DateTimeOffset occurredAt, DateTimeOffset now, JsonObject payload)
        => new(
            Kind: EventKinds.Activity,
            Provenance: Provenances.Declared,
            OccurredAt: occurredAt,
            RecordedAt: now,
            SourceId: eventSource.Id,
            PayloadJson: payload.ToJsonString());

    // When something done on `on` happened: now for today. A day on its own has no time of day, and
    // noon keeps it on that day, as a room rating's does.
    private async Task<DateTimeOffset> AtAsync(DateOnly on, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        if (on > today)
        {
            throw new ArgumentException($"{on:yyyy-MM-dd} hasn't come yet. Log what you did on or before today ({today:yyyy-MM-dd}).");
        }

        return on == today ? now : await calendar.NoonAsync(on, cancellationToken);
    }

    private async Task<IReadOnlyList<SubjectRef>> ResolveAboutAsync(
        IReadOnlyList<string>? references, CancellationToken cancellationToken)
    {
        var about = new List<SubjectRef>();
        foreach (var reference in references ?? [])
        {
            var subject = await subjects.ResolveAsync(reference, cancellationToken);
            if (about.All(s => s.Id != subject.Id))
            {
                about.Add(subject);
            }
        }

        return about;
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
/// What to change of something logged as done; a null is left as it is. <paramref name="OnlyIfFrom"/>
/// is the source whose words they must be, for an agent, which changes only its own text.
/// </summary>
public sealed record DoneCorrection(
    string? Text = null,
    DateOnly? On = null,
    IReadOnlyList<string>? About = null,
    string? OnlyIfFrom = null,
    string PayloadJson = "{}");

/// <summary>A logged entry that can't be changed or removed, or isn't there.</summary>
public sealed class LoggedEntryException(RefusalKind kind, string message) : KernelRefusalException(kind, message);

/// <summary>
/// The outcome of a logged activity: the event, the commitments it touches and the items it's
/// about. A retried request is <paramref name="AlreadyWritten"/>, and the event is its first call's.
/// </summary>
public sealed record ActivityResult(
    Guid EventId, IReadOnlyList<Guid> EvidencesCommitmentIds, IReadOnlyList<Guid> ViolatesCommitmentIds,
    IReadOnlyList<SubjectRef> About, bool AlreadyWritten);
