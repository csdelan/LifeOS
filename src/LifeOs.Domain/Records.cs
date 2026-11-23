namespace LifeOs.Domain;

/// <summary>
/// An event to append to the source stream. Provenance, timestamps and source
/// are always set; payload is a JSON object; derived events carry their sources.
/// </summary>
public sealed record NewEvent(
    string Kind,
    string Provenance,
    DateTimeOffset OccurredAt,
    DateTimeOffset RecordedAt,
    string SourceId,
    string? ExternalId = null,
    string PayloadJson = "{}",
    IReadOnlyList<Guid>? DerivedFrom = null,
    Guid? ArtifactId = null);

/// <summary>
/// A subject to create. Attributes are a JSON object. <see cref="Status"/>, when set, is the
/// status it's born with, written as its first <c>state_change</c> in the same transaction.
/// </summary>
public sealed record NewSubject(
    string Urn,
    string Type,
    string Title,
    string AttributesJson = "{}",
    Guid? OriginEventId = null)
{
    public InitialStatus? Status { get; init; }
}

/// <summary>
/// The status a new subject is born with (<c>StatusVocabulary.InitialStatusFor</c>): the
/// word, when it was set and which source set it, as a status change would carry them. A create
/// that carries a request id (agent-access plan §5.4) is born at its type's first status, and
/// <paramref name="ExternalId"/> is that id: the source writes it once (invariant 5), so a retry
/// finds the item its first call made.
/// </summary>
public sealed record InitialStatus(string Status, DateTimeOffset At, string SourceId, string? ExternalId = null);

/// <summary>When a flag into the Inbox was set and which source set it, as a triage event carries them.</summary>
public sealed record TriageStamp(DateTimeOffset At, string SourceId);

/// <summary>A lightweight read view of a subject, used for resolve-or-create.</summary>
public sealed record SubjectRef(Guid Id, string Urn, string Type, string Title);

/// <summary>
/// An identity statement (type Value): its title is the short handle, and
/// <c>attributes.statement</c> is who Chris has chosen to be. The database refuses a Value
/// without one (<c>subject_value_has_statement</c>); the kernel refuses it first, in words, from
/// every door and promotion (code review CR72).
/// </summary>
public static class ValueStatements
{
    /// <summary>The attribute holding a Value's statement.</summary>
    public const string AttributeKey = "statement";

    /// <summary>The refusal for a Value without one.</summary>
    public const string Missing =
        "A Value needs a statement: the title is the short handle, the statement is who you've chosen to be.";

    /// <summary>Whether <paramref name="attributes"/> holds a statement that isn't blank, as the database's check reads it.</summary>
    public static bool Has(System.Text.Json.Nodes.JsonObject attributes)
        => attributes[AttributeKey] switch
        {
            null => false,
            System.Text.Json.Nodes.JsonValue value when value.TryGetValue<string>(out var text) => !string.IsNullOrWhiteSpace(text),
            var other => other.ToJsonString().Trim().Length > 0,
        };
}

/// <summary>
/// A lightweight read view of a source event, used by promotion. <c>SubjectId</c>
/// is the subject the event's payload references (e.g. the Problem an
/// <c>idea_session</c> is about), or <c>null</c> when the event names no subject.
/// </summary>
public sealed record SourceEvent(Guid Id, string Kind, Guid? SubjectId);

/// <summary>
/// An <c>event → subject</c> edge to write alongside its event: which subject, with
/// which relation (concerns/evidences/violates) and provenance. The event id is
/// supplied by the writer that creates the event in the same transaction.
/// </summary>
public sealed record SubjectEventEdge(Guid SubjectId, string Relation, string Provenance);

/// <summary>
/// A binary capture to write as one atomic unit: an event, its artifact (whose text
/// <c>content</c> is the transcript/description sidecar — empty when there is none),
/// and the binary payload with its metadata. <see cref="Sha256"/> is the lowercase-hex
/// content hash. With the <see cref="Intake"/> it names the event's <c>external_id</c>
/// (<see cref="ExternalId"/>), so re-capturing an identical file from the same source for the
/// same feature collapses to one event (idempotency, inv. 7; code review CR112). Every door
/// builds one through <see cref="Of"/>.
/// </summary>
public sealed record NewBinaryCapture(
    BinaryIntake Intake,
    string Kind,
    string Provenance,
    DateTimeOffset OccurredAt,
    DateTimeOffset RecordedAt,
    string SourceId,
    string Sha256,
    byte[] Bytes,
    string ContentType,
    long ByteSize,
    string? Filename = null,
    string TextContent = "",
    string PayloadJson = "{}")
{
    public string ExternalId => Intake.ExternalId(Sha256);

    /// <summary>
    /// The one intake every file comes in by: the feature it's for, its kind, its bytes and
    /// what they are, hashed here. A direct capture happened when it was recorded, unless
    /// <paramref name="occurredAt"/> says otherwise.
    /// </summary>
    public static NewBinaryCapture Of(
        BinaryIntake intake, string kind, byte[] bytes, string contentType, string sourceId,
        DateTimeOffset recordedAt, DateTimeOffset? occurredAt = null, string? filename = null,
        string payloadJson = "{}", string textContent = "")
    {
        ArgumentNullException.ThrowIfNull(intake);
        ArgumentNullException.ThrowIfNull(bytes);
        return new NewBinaryCapture(
            intake, kind, Provenances.Declared, occurredAt ?? recordedAt, recordedAt, sourceId,
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)),
            bytes, contentType, bytes.Length, filename, textContent, payloadJson);
    }
}

/// <summary>
/// The outcome of a binary capture: the event and artifact written (or, on a dedup
/// hit, the pre-existing ones). <see cref="Deduplicated"/> is <c>true</c> when an
/// event for this (source, feature, hash) already existed and nothing new was inserted.
/// </summary>
public sealed record BinaryCaptureResult(Guid EventId, Guid ArtifactId, bool Deduplicated);

/// <summary>An artifact's binary payload plus its metadata — the export read model.</summary>
public sealed record ArtifactBlob(
    Guid ArtifactId, byte[] Bytes, string ContentType, long ByteSize, string Sha256, string? Filename);

/// <summary>
/// A Task's timer as <c>bsk.v_task_timer</c> folds it (TASKS-2). <see cref="TotalSeconds"/>
/// and <see cref="SessionSeconds"/> count closed segments only; while the timer is
/// running, the live figure adds <c>now − RunningSince</c>.
/// </summary>
public sealed record TimerSnapshot(
    Guid SubjectId,
    string Urn,
    string Type,
    string Title,
    string State,
    DateTimeOffset? RunningSince,
    long TotalSeconds,
    long SessionSeconds);

/// <summary>
/// One timer action to append: its event, the task it concerns, and the state the
/// timer must still be in when the write lands (so two windows racing on one timer
/// cannot both win).
/// </summary>
public sealed record TimerWrite(Guid SubjectId, string ExpectedState, NewEvent Event);

/// <summary>An artifact's binary metadata without the bytes — for list/metadata reads.</summary>
public sealed record ArtifactBlobMetadata(
    Guid ArtifactId, string ContentType, long ByteSize, string Sha256, string? Filename);

/// <summary>
/// One currency's totals as <c>bsk.v_wallet</c> folds them (REWARD-1 / D11). Earned,
/// reversed and spent are positive totals; <see cref="Balance"/> is the signed sum of
/// every ledger entry in that currency.
/// </summary>
public sealed record WalletBalance(string Currency, long Earned, long Reversed, long Spent, long Balance);

/// <summary>
/// One local day's totals in one currency (REWARD-5): what that day's ledger entries —
/// dated in the viewer's time zone — earned, reversed and spent (positive totals), and
/// <see cref="Net"/>, the signed sum of every entry that day in that currency.
/// </summary>
public sealed record LedgerDayTotal(DateOnly Date, string Currency, long Earned, long Reversed, long Spent, long Net);

/// <summary>
/// One currency's credit on one local day (xp-domains plan §3.4): what the ledger pays now for
/// the awards credited to that day in the home zone — <see cref="Base"/> before any
/// life-domain multiplier, <see cref="Paid"/> as paid, and <see cref="Passive"/>, the part of
/// the base from passive awards (<see cref="LifeDomains.PassiveTriggers"/>, §7.4.2).
/// </summary>
public sealed record CreditDay(string Currency, DateOnly Day, long Base, long Paid, long Passive = 0);

/// <summary>
/// The life-domain credit per currency and day, with today's date in the home zone and the
/// day the wallet opened there (null before it has), before which no rank-up pays.
/// <para>
/// It also carries what the fold reads beside the credit (xp-domains plan §7.4.2): the days
/// Chris marked as exceptions (<see cref="ExceptionDays"/>, oldest first) and
/// <see cref="SettledThrough"/>, the last day that has settled — yesterday from
/// <see cref="LifeDomains.SettleHour"/> in the home zone, the day before until then — and the
/// home's spaces and ratings (<see cref="Home"/>, environment plan §4.6).
/// </para>
/// </summary>
public sealed record DomainCredit(DateOnly Today, IReadOnlyList<CreditDay> Days, DateOnly? OpenedOn = null)
{
    /// <summary>The days marked as exceptions, oldest first (REWARD-8).</summary>
    public IReadOnlyList<ExceptionDay> ExceptionDays { get; init; } = [];

    /// <summary>The last settled day: yesterday from 4 a.m. in the home zone, the day before until then.</summary>
    public DateOnly SettledThrough { get; init; } = Today.AddDays(-1);

    /// <summary>The home's spaces and ratings, read beside the credit, for the Home Score (HOME-3, environment plan §4.6).</summary>
    public HomeInputs Home { get; init; } = HomeInputs.None;

    /// <summary>
    /// This credit after a write that changed only some awards (code review CR123): those awards'
    /// credit before it (<paramref name="was"/>) taken out, and theirs after it
    /// (<paramref name="now"/>) put in, since a day's credit is the sum of its awards'. A day left
    /// with none has no row, as a read leaves it; the days stay in a read's order.
    /// </summary>
    public DomainCredit WithAwards(IReadOnlyList<CreditDay> was, IReadOnlyList<CreditDay> now)
    {
        var days = Days.ToDictionary(d => (d.Currency, d.Day));
        foreach (var (change, sign) in was.Select(d => (d, -1)).Concat(now.Select(d => (d, 1))))
        {
            var day = days.GetValueOrDefault((change.Currency, change.Day)) ?? new CreditDay(change.Currency, change.Day, 0, 0);
            days[(change.Currency, change.Day)] = day with
            {
                Base = day.Base + sign * change.Base,
                Paid = day.Paid + sign * change.Paid,
                Passive = day.Passive + sign * change.Passive,
            };
        }

        return this with
        {
            Days = days.Values
                .Where(d => d is not { Base: 0, Paid: 0, Passive: 0 })
                .OrderBy(d => d.Currency, StringComparer.Ordinal).ThenBy(d => d.Day)
                .ToList(),
        };
    }
}

/// <summary>
/// A day Chris marked as an exception (REWARD-8, xp-domains plan §7.4.3): sickness, injury or
/// travel, with <paramref name="Comment"/> saying which. <paramref name="MarkedAt"/> is when
/// its newest version was written.
/// </summary>
public sealed record ExceptionDay(DateOnly Day, string Comment, DateTimeOffset MarkedAt);

/// <summary>
/// One ledger entry as <c>bsk.v_ledger</c> reads it (REWARD-5): what it was
/// (<see cref="LedgerEntries"/>), its signed amounts per currency, and what it concerns —
/// the item that earned it, or the reward it bought.
/// </summary>
public sealed record LedgerEntry(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string Entry,
    string Provenance,
    IReadOnlyDictionary<string, long> Amounts,
    string? Trigger,
    string? AwardKey,
    SubjectRef? Subject,
    string? Note,
    decimal? Dollars,
    decimal? CoinRate);

/// <summary>
/// A ledger entry to append: its event and <c>event → subject</c> edges. When
/// <see cref="GuardBalance"/> is set (a redemption), the write is refused if it would
/// leave any of its currencies below zero — there is no overdraft (REWARD-3).
/// <para>
/// An earn or reversal names its <see cref="AwardKey"/> and whether that award must
/// still be paid (<see cref="ExpectPaid"/>) when the write lands, so two reconciles
/// racing on one item cannot both pay it or both give it back. A batch's guards are checked
/// in order, each seeing the writes before it, so a re-price — a reversal then an earn of
/// the same key — is one batch. A re-price's reversal also names the key's latest earn it
/// read (<see cref="ExpectLatestEarn"/>), so two racing re-pricers can't both pass.
/// </para>
/// </summary>
public sealed record LedgerWrite(
    NewEvent Event,
    IReadOnlyList<SubjectEventEdge> Edges,
    bool GuardBalance,
    string? AwardKey = null,
    bool? ExpectPaid = null,
    Guid? ExpectLatestEarn = null);

/// <summary>
/// An award key as the ledger holds it, for awards re-priced when their facts change (food
/// days, food-log plan §3.3): what it nets to per currency (empty once reversed), and its
/// latest earn — its id, when it's dated, what it paid before any multiplier
/// (<see cref="LatestBase"/>: the earn's <c>base</c> where stamped, else its amounts), the
/// multipliers it was paid at (empty at 1.0) and the events it cites
/// (<see cref="LatestSources"/>, what it was scored from). <see cref="LastEventId"/> is the
/// key's newest entry of any kind.
/// </summary>
public sealed record KeyedAward(
    string AwardKey,
    IReadOnlyDictionary<string, long> Net,
    Guid? LatestEarnId,
    DateTimeOffset? LatestEarnAt,
    IReadOnlyDictionary<string, long> LatestBase,
    IReadOnlyDictionary<string, decimal> LatestMultipliers,
    IReadOnlyList<Guid> LatestSources,
    Guid LastEventId)
{
    /// <summary>Whether the ledger pays this key now: some currency nets to non-zero.</summary>
    public bool Paid => Net.Values.Any(v => v != 0);
}

/// <summary>
/// An award <c>bsk.v_reward_due</c> says an item is due (rewards plan §3.2): its key,
/// its trigger, the events that make it due (cited by the earn), and when it became due.
/// A <c>timed</c> award also carries the seconds the timer recorded before the completion.
/// <see cref="CreditedOn"/> is the local day it counts on (xp-domains plan §3.3): a habit
/// day's own date, a streak's last day, else the day <see cref="TriggeredAt"/> falls on in
/// the home time zone.
/// </summary>
public sealed record DueAward(
    string AwardKey, string Trigger, IReadOnlyList<Guid> SourceEventIds, DateTimeOffset TriggeredAt,
    long? TimedSeconds = null, DateOnly? CreditedOn = null);

/// <summary>
/// An award the ledger currently holds for an item: its key, its trigger, what it nets
/// to per currency (never all zero — a key that nets to zero is not paid), its
/// newest ledger entry, and its latest earn, read with the net so a reversal of that net can
/// say which earn it was decided against (<see cref="LedgerWrite.ExpectLatestEarn"/>, code
/// review CR186).
/// </summary>
public sealed record PaidAward(
    string AwardKey, string? Trigger, IReadOnlyDictionary<string, long> Net, Guid LastEventId,
    Guid? LatestEarnId = null);

/// <summary>
/// One Reward as <c>bsk.v_reward</c> reads it (REWARD-3): its kind
/// (<see cref="RewardKinds"/>), an instant reward's price (spendable currencies only, in
/// display order; empty when it has none), a savings goal's target, and what has been
/// redeemed against it. <see cref="DollarsRedeemed"/> sums the dollars stamped on each
/// redemption, so a savings goal's progress never moves when the coin rate does.
/// <see cref="PercentOfTarget"/> and <see cref="RemainingUsd"/> are set only for a
/// savings goal with a target.
/// </summary>
public sealed record CatalogReward(
    SubjectRef Reward,
    string Kind,
    IReadOnlyDictionary<string, long> Price,
    decimal? TargetUsd,
    long Redemptions,
    long CoinsRedeemed,
    decimal DollarsRedeemed,
    DateTimeOffset? LastRedeemedAt,
    decimal? PercentOfTarget,
    decimal? RemainingUsd,
    string? Description,
    bool Archived);
