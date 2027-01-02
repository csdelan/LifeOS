using LifeOs.Domain;

namespace LifeOs.Application.Abstractions;

// The clock, the home calendar and the event log every service writes through.

/// <summary>A clock, so services can be tested with a fixed time.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary>
/// Where a write's follow-up that failed after the write committed is told (code review CR113):
/// the reward reconcile, or a repeating Task's next repetition. The host logs it; the catch-up
/// and the reconcile sweep heal what it left.
/// </summary>
public interface IFollowUpLog
{
    void Failed(string followUp, string about, Exception exception);
}

/// <summary>
/// The calendar in the home zone (<see cref="HomeZone"/>, <c>Rewards:HomeTimeZone</c>): what
/// day it is where Chris lives, whatever zone the server or the database runs in. The
/// solution runs with invariant globalization, so the database does the zone math.
/// </summary>
public interface IHomeCalendar
{
    /// <summary>
    /// The date in the home zone at <paramref name="instant"/>. Throws
    /// <see cref="InvalidOperationException"/> for a zone the database doesn't know.
    /// </summary>
    Task<DateOnly> DateAtAsync(DateTimeOffset instant, CancellationToken cancellationToken = default);

    /// <summary>
    /// Today in the home zone, by the kernel's <see cref="IClock"/>: the one way the kernel asks
    /// what day it is (code review CR42), so a test's clock moves "today" for every service. A
    /// view that says "today" (<c>bsk.home_today()</c>) reads the database's clock instead, which
    /// a test can't move.
    /// </summary>
    Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default);

    /// <summary>Noon of <paramref name="day"/> in the home zone: when something known only by its day happened.</summary>
    Task<DateTimeOffset> NoonAsync(DateOnly day, CancellationToken cancellationToken = default);
}

/// <summary>Appends events to the source stream. The only write path for events.</summary>
public interface IEventStore
{
    Task<Guid> AppendAsync(NewEvent newEvent, CancellationToken cancellationToken = default);
}

/// <summary>Reads source events. Read-only; the source stream is never mutated.</summary>
public interface IEventReader
{
    Task<SourceEvent?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>A capture's kind, who wrote it and its text; null when no event has that id.</summary>
    Task<CaptureText?> FindCaptureTextAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Whether any <c>triage</c> event names <paramref name="itemId"/>: it was flagged or cleared at least once.</summary>
    Task<bool> EverTriagedAsync(Guid itemId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The event <paramref name="sourceId"/> wrote for <paramref name="externalId"/>, with the items
    /// it concerns, oldest edge first; null when there's none. A retried request finishes from
    /// this what its first call stopped before (code review CR68).
    /// </summary>
    Task<EarlierWrite?> FindWriteAsync(string sourceId, string externalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The items the event <paramref name="eventId"/> concerns, oldest edge first: how a file
    /// captured again finds what its first send was filed as (code review CR114).
    /// </summary>
    Task<IReadOnlyList<SubjectRef>> ConcernsAsync(Guid eventId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The logged entry (CAP-7) whose first event, or one of whose corrections, is
    /// <paramref name="id"/>, as it reads now; null when that isn't one.
    /// </summary>
    Task<LoggedEntry?> FindLoggedAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Something logged as done, as its newest version has it. <paramref name="Id"/> is its first
/// event's, which stays its id; <paramref name="EventId"/> the version's. <paramref name="Text"/> is
/// null once it's <paramref name="Removed"/>. <paramref name="OnCommitment"/> says that it's evidence
/// for a Commitment, or a breach of one.
/// </summary>
public sealed record LoggedEntry(
    Guid Id, Guid EventId, string? Text, DateTimeOffset OccurredAt, string SourceId, bool Removed, bool OnCommitment);

/// <summary>
/// A capture as Request to Claude reads it: its kind, the source that wrote it, its text, and
/// whether it carries a file (a note with one is a captured document, a voice capture its recording).
/// </summary>
public sealed record CaptureText(Guid Id, string Kind, string SourceId, string? Text, bool HasFile);

/// <summary>An event a source already wrote for a request: its id, kind, text and the items it concerns.</summary>
public sealed record EarlierWrite(Guid EventId, string Kind, Guid? ArtifactId, IReadOnlyList<SubjectRef> Concerns)
{
    /// <summary>
    /// The subject its payload names (<c>subject_id</c>), when it names one: the item a create that
    /// carried a request id made, whose first status change carries the id.
    /// </summary>
    public Guid? PayloadSubjectId { get; init; }
}
