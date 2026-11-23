using System.Globalization;
using System.Text.Json;
using Dapper;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Rewards;
using LifeOs.Domain;
using Npgsql;

namespace LifeOs.Infrastructure.Persistence;

/// <summary>
/// The rewards ledger (REWARD-1 / D11). Reads go through the <c>bsk.v_ledger</c> /
/// <c>bsk.v_wallet</c> folds and <c>bsk.ledger_opened_at()</c> (migration 0025), and
/// reconcile's reads through <c>bsk.v_reward_due</c> / <c>bsk.v_reward_trigger</c>
/// (migration 0026). The catalog and the domain credit beside the ledger are read by
/// <see cref="NpgsqlRewardCatalogReader"/> and <see cref="NpgsqlDomainCreditReader"/> (code review CR47).
/// Every write takes one transaction-scoped advisory lock shared by
/// all ledger writes, re-checks that each earn or reversal's award is still in the state
/// reconcile saw, inserts each entry's event and edges, and — for a guarded entry (a
/// redemption) — re-reads the balances it touched before committing, so two
/// redemptions racing from two windows cannot together overspend, and two reconciles
/// racing on one item cannot both pay it.
/// <para>
/// <paramref name="homeTimeZone"/> (an IANA name, <see cref="HomeZone"/>) files each due
/// award on a local day — the day it counts on (xp-domains plan §3.3): its own date when it
/// has one (a habit day), else its trigger's instant read in that zone. Postgres does the
/// conversion; a zone it doesn't know fails the read loudly, and so does one that isn't the
/// database's own <c>bsk.home_zone</c> (<see cref="HomeZoneCheck"/>, code review CR88), read in
/// the same round trip, since the views date the same events in that one.
/// </para>
/// </summary>
public sealed class NpgsqlLedgerRepository(NpgsqlDataSource dataSource, string homeTimeZone = HomeZone.Default)
    : ILedgerRepository
{
    // Each currency a guarded entry touched that is now below zero, with the entries'
    // own (negative) amount in it, so the refusal can say what the balance was.
    private const string OverdrawnSql = """
        SELECT w.currency, w.balance,
               sum(((e.payload->'amounts')->>w.currency)::numeric)::bigint AS delta
        FROM bsk.v_wallet w
        JOIN bsk.event e
          ON e.id = ANY(@ids)
         AND jsonb_exists(e.payload->'amounts', w.currency)
        WHERE w.balance < 0
        GROUP BY w.currency, w.balance
        ORDER BY w.currency;
        """;

    // Whether an award key currently nets to non-zero in any currency — i.e. is paid.
    private const string IsPaidSql = """
        SELECT EXISTS (
            SELECT 1
            FROM bsk.v_ledger
            WHERE award_key = @key
            GROUP BY currency
            HAVING sum(amount) <> 0);
        """;

    // An award key's latest earn, as bsk.v_award_credit picks it.
    private const string LatestEarnSql = """
        SELECT e.id
        FROM bsk.event e
        WHERE e.kind = 'ledger'
          AND e.payload->>'entry' = 'earn'
          AND e.payload->>'award_key' = @key
        ORDER BY e.occurred_at DESC, e.recorded_at DESC, e.id DESC
        LIMIT 1;
        """;

    // Every award key with one of @triggers, ever written: what a re-pricing reconcile compares against.
    private const string KeyedAwardsSql = """
        WITH keyed AS (
            SELECT e.id, e.occurred_at, e.recorded_at, e.payload, e.derived_from, e.payload->>'award_key' AS award_key
            FROM bsk.event e
            WHERE e.kind = 'ledger'
              AND e.payload->>'award_key' IS NOT NULL
              AND e.payload->>'trigger' = ANY(@triggers)
        ),
        """ + NetFromLedgerSql + KeyedFoldSql;

    /// <summary>
    /// The awards of some keys, as <see cref="KeyedAwardsSql"/> folds them, looked up by
    /// <c>event_ledger_award_key_idx</c>: a page's days, not every keyed award (code review CR78).
    /// Every entry of those keys is in <c>keyed</c>, so their net is summed from it, not from a
    /// semi-join of <c>bsk.v_ledger</c>, which read the whole ledger to find them (CR128). The keys
    /// are looked up one at a time (OFFSET 0 keeps each a subquery of its own): the planner has no
    /// statistics for an expression only a partial index holds, so it took a week's 14 keys for
    /// 7% of the ledger and read all of it in date order instead.
    /// </summary>
    public const string AwardsByKeySql = """
        WITH keyed AS (
            SELECT e.id, e.occurred_at, e.recorded_at, e.payload, e.derived_from, e.award_key
            FROM (SELECT DISTINCT unnest(@keys::text[]) AS award_key) k
            CROSS JOIN LATERAL (
                SELECT e.id, e.occurred_at, e.recorded_at, e.payload, e.derived_from, e.payload->>'award_key' AS award_key
                FROM bsk.event e
                WHERE e.kind = 'ledger'
                  AND e.payload->>'award_key' = k.award_key
                OFFSET 0
            ) e
        ),
        """ + NetFromKeyedSql + KeyedFoldSql;

    // Each key's net per currency (an empty object once reversed): from bsk.v_ledger, for a
    // `keyed` of the entries naming one of its triggers, since every entry of a key counts
    // whatever trigger it names; or from `keyed` itself, when it holds every entry of its keys.
    // Each amount as v_ledger reads it.
    private const string NetFromLedgerSql = """

        net AS (
            SELECT l.award_key,
                   coalesce(jsonb_object_agg(l.currency, l.net) FILTER (WHERE l.net <> 0), '{}'::jsonb) AS net
            FROM (
                SELECT award_key, currency, sum(amount)::bigint AS net
                FROM bsk.v_ledger
                WHERE award_key IN (SELECT award_key FROM keyed)
                GROUP BY award_key, currency
            ) l
            GROUP BY l.award_key
        ),
        """;

    private const string NetFromKeyedSql = """

        net AS (
            SELECT l.award_key,
                   coalesce(jsonb_object_agg(l.currency, l.net) FILTER (WHERE l.net <> 0), '{}'::jsonb) AS net
            FROM (
                SELECT k.award_key, a.key AS currency,
                       sum(((a.value #>> '{}')::numeric)::bigint)::bigint AS net
                FROM keyed k
                CROSS JOIN LATERAL jsonb_each(
                    CASE WHEN jsonb_typeof(k.payload->'amounts') = 'object' THEN k.payload->'amounts' ELSE '{}'::jsonb END) a(key, value)
                GROUP BY k.award_key, a.key
            ) l
            GROUP BY l.award_key
        ),
        """;

    // Each of the `keyed` events' keys, after its net: its latest earn as bsk.v_award_credit picks
    // it, and its newest entry. Aliased to KeyedRow's names.
    private const string KeyedFoldSql = """

        latest_earn AS (
            SELECT DISTINCT ON (k.award_key)
                k.award_key, k.id, k.occurred_at, k.derived_from,
                CASE WHEN jsonb_typeof(k.payload->'base') = 'object' THEN k.payload->'base' END       AS base,
                CASE WHEN jsonb_typeof(k.payload->'amounts') = 'object' THEN k.payload->'amounts' END AS amounts,
                CASE WHEN jsonb_typeof(k.payload->'multipliers') = 'object' THEN k.payload->'multipliers' END AS multipliers
            FROM keyed k
            WHERE k.payload->>'entry' = 'earn'
            ORDER BY k.award_key, k.occurred_at DESC, k.recorded_at DESC, k.id DESC
        ),
        last_entry AS (
            SELECT DISTINCT ON (k.award_key) k.award_key, k.id
            FROM keyed k
            ORDER BY k.award_key, k.occurred_at DESC, k.recorded_at DESC, k.id DESC
        )
        SELECT la.award_key AS awardkey,
               coalesce(n.net, '{}'::jsonb)::text AS netjson,
               le.id AS latestearnid,
               le.occurred_at AS latestearnat,
               le.base::text AS basejson,
               le.amounts::text AS amountsjson,
               le.multipliers::text AS multipliersjson,
               coalesce(le.derived_from, '{}'::uuid[]) AS latestsources,
               la.id AS lasteventid
        FROM last_entry la
        LEFT JOIN net n USING (award_key)
        LEFT JOIN latest_earn le USING (award_key)
        ORDER BY la.award_key;
        """;

    public async Task<IReadOnlyList<WalletBalance>> GetBalancesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<BalanceRow>(new CommandDefinition(
            "SELECT currency, earned, reversed, spent, balance FROM bsk.v_wallet ORDER BY currency;",
            cancellationToken: cancellationToken));
        return rows.Select(r => new WalletBalance(r.Currency, r.Earned, r.Reversed, r.Spent, r.Balance)).ToList();
    }

    public async Task<IReadOnlyList<LedgerEntry>> GetEntriesAsync(
        DateTimeOffset? from, DateTimeOffset? to, int? limit, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // Page by entry, not by row: the newest `limit` events, then every currency row
        // they carry, aliased to the row's property names.
        var rows = await connection.QueryAsync<LedgerRow>(new CommandDefinition(
            """
            WITH picked AS (
                SELECT event_id, occurred_at
                FROM bsk.v_ledger
                WHERE (@from::timestamptz IS NULL OR occurred_at >= @from::timestamptz)
                  AND (@to::timestamptz IS NULL OR occurred_at < @to::timestamptz)
                GROUP BY event_id, occurred_at
                ORDER BY occurred_at DESC, event_id DESC
                LIMIT @limit::bigint
            )
            SELECT l.event_id AS eventid, l.occurred_at AS occurredat, l.entry, l.provenance,
                   l.currency, l.amount, l.trigger, l.award_key AS awardkey,
                   l.subject_id AS subjectid, l.subject_urn AS subjecturn,
                   l.subject_type AS subjecttype, l.subject_title AS subjecttitle,
                   l.note, l.dollars, l.coin_rate AS coinrate
            FROM bsk.v_ledger l
            JOIN picked p ON p.event_id = l.event_id
            ORDER BY l.occurred_at DESC, l.event_id DESC;
            """,
            new { from = from?.ToUniversalTime(), to = to?.ToUniversalTime(), limit = (long?)limit },
            cancellationToken: cancellationToken));

        return rows
            .GroupBy(r => r.EventId)
            .Select(ToEntry)
            .ToList();
    }

    public async Task<IReadOnlyList<LedgerDayTotal>> GetDailyTotalsAsync(
        DateOnly from, DateOnly to, string timeZone, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // The range ends are local midnights in the zone (`timestamp AT TIME ZONE` gives the
        // instant, across DST changes), so the occurred_at index still serves the scan; each
        // row is filed on the date its instant reads in the zone. Aliased to DayRow's names.
        const string sql = """
            SELECT to_char((l.occurred_at AT TIME ZONE @tz)::date, 'YYYY-MM-DD') AS day,
                   l.currency,
                   coalesce(sum(l.amount) FILTER (WHERE l.entry = 'earn'), 0)::bigint      AS earned,
                   coalesce(-sum(l.amount) FILTER (WHERE l.entry = 'reversal'), 0)::bigint AS reversed,
                   coalesce(-sum(l.amount) FILTER (WHERE l.entry = 'redeem'), 0)::bigint   AS spent,
                   sum(l.amount)::bigint                                                   AS net
            FROM bsk.v_ledger l
            WHERE l.occurred_at >= (@from::date)::timestamp AT TIME ZONE @tz
              AND l.occurred_at <  (@to::date)::timestamp AT TIME ZONE @tz
            GROUP BY 1, 2
            ORDER BY 1, 2;
            """;

        try
        {
            var rows = await connection.QueryAsync<DayRow>(new CommandDefinition(
                sql,
                new
                {
                    tz = timeZone,
                    from = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    to = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                },
                cancellationToken: cancellationToken));
            return rows
                .Select(r => new LedgerDayTotal(
                    DateOnly.ParseExact(r.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    r.Currency, r.Earned, r.Reversed, r.Spent, r.Net))
                .ToList();
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InvalidParameterValue)
        {
            // `time zone "…" not recognized`: the caller named a zone Postgres doesn't have.
            throw new ArgumentException($"Unknown time zone '{timeZone}'.", e);
        }
    }

    public async Task<IReadOnlySet<string>> GetPaidKeysAsync(
        string trigger, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var keys = await connection.QueryAsync<string>(new CommandDefinition(
            """
            SELECT DISTINCT award_key
            FROM bsk.v_ledger
            WHERE trigger = @trigger AND award_key IS NOT NULL
            GROUP BY award_key, currency
            HAVING sum(amount) <> 0;
            """,
            new { trigger }, cancellationToken: cancellationToken));
        return keys.ToHashSet(StringComparer.Ordinal);
    }

    public async Task<DateTimeOffset?> GetOpenedAtAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var openedAt = await connection.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
            "SELECT bsk.ledger_opened_at();", cancellationToken: cancellationToken));
        return AsUtc(openedAt);
    }

    public async Task<(DateTimeOffset OpenedAt, bool Created)> OpenAsync(
        NewEvent openEvent, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await LockAsync(connection, transaction, cancellationToken);

        var existing = AsUtc(await connection.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
            "SELECT bsk.ledger_opened_at();", transaction: transaction, cancellationToken: cancellationToken)));
        if (existing is { } openedAt)
        {
            return (openedAt, false);
        }

        await InsertEventAsync(connection, transaction, openEvent, cancellationToken);

        // Read back what was stored (microsecond precision), so this opening compares
        // equal to every later read of it.
        var stored = AsUtc(await connection.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
            "SELECT bsk.ledger_opened_at();", transaction: transaction, cancellationToken: cancellationToken)))!.Value;
        await transaction.CommitAsync(cancellationToken);
        return (stored, true);
    }

    public async Task<IReadOnlyList<Guid>> AppendAsync(
        IReadOnlyList<LedgerWrite> writes, CancellationToken cancellationToken = default)
    {
        if (writes.Count == 0)
        {
            return [];
        }

        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await LockAsync(connection, transaction, cancellationToken);

        // Each write is checked, then inserted, in order: a later write's guard sees the
        // earlier ones, so a re-price (a reversal, then an earn of the same key) passes.
        var ids = new List<Guid>(writes.Count);
        var guarded = new List<Guid>();
        foreach (var write in writes)
        {
            await CheckAwardAsync(connection, transaction, write, cancellationToken);
            var eventId = await InsertEventAsync(connection, transaction, write.Event, cancellationToken);
            await EventSql.InsertEdgesAsync(connection, eventId, write.Edges, transaction, cancellationToken);

            ids.Add(eventId);
            if (write.GuardBalance)
            {
                guarded.Add(eventId);
            }
        }

        if (guarded.Count > 0)
        {
            var overdrawn = await connection.QueryFirstOrDefaultAsync<OverdrawnRow>(new CommandDefinition(
                OverdrawnSql,
                new { ids = guarded.ToArray() },
                transaction: transaction,
                cancellationToken: cancellationToken));
            if (overdrawn is not null)
            {
                // Disposing the uncommitted transaction rolls every entry back.
                throw new InsufficientBalanceException(
                    overdrawn.Currency, overdrawn.Balance - overdrawn.Delta, -overdrawn.Delta);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return ids;
    }

    public Task<IReadOnlyList<DueAward>> GetDueAsync(Guid subjectId, CancellationToken cancellationToken = default)
        => GetAwardsAsync("bsk.v_reward_due", subjectId, cancellationToken);

    public Task<IReadOnlyList<DueAward>> GetTriggersAsync(Guid subjectId, CancellationToken cancellationToken = default)
        => GetAwardsAsync("bsk.v_reward_trigger", subjectId, cancellationToken);

    public async Task<IReadOnlyList<PaidAward>> GetPaidAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<PaidRow>(new CommandDefinition(
            // One statement, so the net and the latest earn are of the same moment. Each key's earn
            // is looked up on its own, picked as LatestEarnSql picks it.
            """
            WITH paid AS MATERIALIZED (
                SELECT event_id, occurred_at, recorded_at, award_key, trigger, currency, amount
                FROM bsk.v_ledger
                WHERE subject_id = @subjectId
                  AND award_key IS NOT NULL
            ), latest AS (
                SELECT k.award_key, earn.id
                FROM (SELECT DISTINCT award_key FROM paid) k
                LEFT JOIN LATERAL (
                    SELECT e.id
                    FROM bsk.event e
                    WHERE e.kind = 'ledger'
                      AND e.payload->>'entry' = 'earn'
                      AND e.payload->>'award_key' = k.award_key
                    ORDER BY e.occurred_at DESC, e.recorded_at DESC, e.id DESC
                    LIMIT 1 OFFSET 0
                ) earn ON true
            )
            SELECT p.event_id AS eventid, p.occurred_at AS occurredat, p.recorded_at AS recordedat,
                   p.award_key AS awardkey, p.trigger, p.currency, p.amount, l.id AS latestearnid
            FROM paid p
            JOIN latest l ON l.award_key = p.award_key;
            """,
            new { subjectId },
            cancellationToken: cancellationToken));

        // Net each key per currency; a key that nets to zero everywhere is not paid.
        return rows
            .GroupBy(r => r.AwardKey)
            .Select(key =>
            {
                var net = key
                    .GroupBy(r => r.Currency)
                    .Select(c => (Currency: c.Key, Net: c.Sum(r => r.Amount)))
                    .Where(c => c.Net != 0)
                    .OrderBy(c => DisplayOrder(c.Currency))
                    .ThenBy(c => c.Currency, StringComparer.Ordinal)
                    .ToDictionary(c => c.Currency, c => c.Net);
                var last = key
                    .OrderByDescending(r => r.OccurredAt)
                    .ThenByDescending(r => r.RecordedAt)
                    .ThenByDescending(r => r.EventId)
                    .First();
                return new PaidAward(key.Key, last.Trigger, net, last.EventId, last.LatestEarnId);
            })
            .Where(award => award.Net.Count > 0)
            .OrderBy(award => award.AwardKey, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<IReadOnlyList<SubjectRef>> GetReconcileCandidatesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<SubjectRow>(new CommandDefinition(
            """
            SELECT s.id, s.urn, s.type, s.title
            FROM bsk.subject s
            WHERE s.id IN (
                SELECT subject_id FROM bsk.v_reward_due
                UNION
                SELECT subject_id FROM bsk.v_ledger
                WHERE award_key IS NOT NULL AND subject_id IS NOT NULL)
            ORDER BY s.urn;
            """,
            cancellationToken: cancellationToken));
        return rows.Select(r => new SubjectRef(r.Id, r.Urn, r.Type, r.Title)).ToList();
    }

    public async Task<Guid?> GetLatestSubjectEventAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // Events name their subject either in the payload (state_change, archive_change)
        // or through an event -> subject edge (adherence, timer, activity).
        return await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            """
            SELECT x.id
            FROM (
                SELECT e.id, e.occurred_at, e.recorded_at
                FROM bsk.event e
                WHERE e.kind <> 'ledger'
                  AND e.payload->>'subject_id' = @subjectId::text
                UNION
                SELECT e.id, e.occurred_at, e.recorded_at
                FROM bsk.subject_event se
                JOIN bsk.event e ON e.id = se.event_id
                WHERE se.subject_id = @subjectId
                  AND e.kind <> 'ledger'
            ) x
            ORDER BY x.occurred_at DESC, x.recorded_at DESC, x.id DESC
            LIMIT 1;
            """,
            new { subjectId },
            cancellationToken: cancellationToken));
    }

    private async Task<IReadOnlyList<DueAward>> GetAwardsAsync(
        string view, Guid subjectId, CancellationToken cancellationToken)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        List<AwardRow> rows;
        try
        {
            // The awards first, so a zone Postgres doesn't know says so before the check does. A job
            // an agent closed is no trigger at all: the view leaves it out (migration 0078), so what
            // bsk_reader's programs see as due is what the reconcile pays.
            await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(
                $"""
                SELECT award_key AS awardkey, trigger, source_event_ids AS sourceeventids,
                       triggered_at AS triggeredat, timed_seconds AS timedseconds,
                       to_char(coalesce(occurred_on, (triggered_at AT TIME ZONE @tz)::date), 'YYYY-MM-DD')
                           AS creditedon
                FROM {view} d
                WHERE d.subject_id = @subjectId
                ORDER BY award_key;
                SELECT bsk.home_zone();
                """,
                new { subjectId, tz = homeTimeZone },
                cancellationToken: cancellationToken));
            rows = (await grid.ReadAsync<AwardRow>()).ToList();
            HomeZoneCheck.Ensure(homeTimeZone, await grid.ReadSingleAsync<string>());
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InvalidParameterValue)
        {
            throw UnknownHomeZone(e);
        }

        return rows
            .Select(r => new DueAward(
                r.AwardKey, r.Trigger, r.SourceEventIds, AsUtc(r.TriggeredAt)!.Value, r.TimedSeconds,
                ParseDay(r.CreditedOn)))
            .ToList();
    }

    // `time zone "…" not recognized`: the configured home zone is well formed but unknown.
    private InvalidOperationException UnknownHomeZone(PostgresException e) => NpgsqlHomeCalendar.UnknownZone(homeTimeZone, e);

    // Days come back as text: Dapper has no DateOnly mapping in every host.
    private static DateOnly ParseDay(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// Refuses <paramref name="write"/> when its award key is no longer in the state it was
    /// decided against: paid or not (<see cref="LedgerWrite.ExpectPaid"/>), and its latest earn
    /// (<see cref="LedgerWrite.ExpectLatestEarn"/>).
    /// </summary>
    private static async Task CheckAwardAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, LedgerWrite write,
        CancellationToken cancellationToken)
    {
        if (write.AwardKey is not { } awardKey)
        {
            return;
        }

        if (write.ExpectPaid is { } expectPaid)
        {
            var paid = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                IsPaidSql, new { key = awardKey }, transaction: transaction, cancellationToken: cancellationToken));
            if (paid != expectPaid)
            {
                throw new LedgerConflictException(awardKey);
            }
        }

        if (write.ExpectLatestEarn is { } expectEarn)
        {
            var latest = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                LatestEarnSql, new { key = awardKey }, transaction: transaction, cancellationToken: cancellationToken));
            if (latest != expectEarn)
            {
                throw new LedgerConflictException(awardKey);
            }
        }
    }

    public Task<IReadOnlyList<KeyedAward>> GetKeyedAwardsAsync(
        IReadOnlyCollection<string> triggers, CancellationToken cancellationToken = default)
        => ReadKeyedAsync(KeyedAwardsSql, new { triggers = triggers.ToArray() }, cancellationToken);

    public Task<IReadOnlyList<KeyedAward>> GetDayAwardsAsync(
        IReadOnlyCollection<string> triggers, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        => ReadKeyedAsync(AwardsByKeySql, new { keys = DayAwardKeys.Keys(triggers, from, to).ToArray() }, cancellationToken);

    private async Task<IReadOnlyList<KeyedAward>> ReadKeyedAsync(string sql, object args, CancellationToken cancellationToken)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<KeyedRow>(new CommandDefinition(sql, args, cancellationToken: cancellationToken));
        return rows.Select(r =>
            {
                var basis = Amounts(r.BaseJson);
                return new KeyedAward(
                    r.AwardKey,
                    Amounts(r.NetJson),
                    r.LatestEarnId,
                    AsUtc(r.LatestEarnAt),
                    basis.Count > 0 ? basis : Amounts(r.AmountsJson),
                    Multipliers(r.MultipliersJson),
                    r.LatestSources,
                    r.LastEventId);
            })
            .ToList();
    }

    /// <summary>A JSON object of currency to whole amount (an earn's amounts or base), read leniently.</summary>
    private static Dictionary<string, long> Amounts(string? json)
    {
        var amounts = new Dictionary<string, long>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return amounts;
        }

        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return amounts;
        }

        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt64(out var amount))
            {
                amounts[property.Name] = amount;
            }
        }

        return amounts;
    }

    /// <summary>A JSON object of currency to multiplier (an earn's <c>multipliers</c>), read leniently.</summary>
    private static Dictionary<string, decimal> Multipliers(string? json)
    {
        var multipliers = new Dictionary<string, decimal>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return multipliers;
        }

        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return multipliers;
        }

        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetDecimal(out var multiplier))
            {
                multipliers[property.Name] = multiplier;
            }
        }

        return multipliers;
    }

    private static Task LockAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken cancellationToken)
        => AdvisoryLocks.TakeAsync(connection, transaction, AdvisoryLocks.Wallet, cancellationToken);

    private static Task<Guid> InsertEventAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, NewEvent newEvent,
        CancellationToken cancellationToken)
        => EventSql.InsertAsync(connection, newEvent, transaction, cancellationToken);

    private static DateTimeOffset? AsUtc(DateTime? value)
        => value is { } at ? new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc)) : null;

    private static LedgerEntry ToEntry(IGrouping<Guid, LedgerRow> rows)
    {
        var first = rows.First();
        // Amounts in display order; a currency the vocabulary no longer names sorts last.
        var amounts = rows
            .GroupBy(r => r.Currency)
            .OrderBy(g => DisplayOrder(g.Key))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Amount));
        var subject = first.SubjectId is { } subjectId
            ? new SubjectRef(subjectId, first.SubjectUrn ?? "", first.SubjectType ?? "", first.SubjectTitle ?? "")
            : null;

        return new LedgerEntry(
            first.EventId,
            AsUtc(first.OccurredAt)!.Value,
            first.Entry ?? "",
            first.Provenance,
            amounts,
            first.Trigger,
            first.AwardKey,
            subject,
            first.Note,
            first.Dollars,
            first.CoinRate);
    }

    private static int DisplayOrder(string currency)
    {
        for (var i = 0; i < Currencies.All.Count; i++)
        {
            if (string.Equals(Currencies.All[i].Key, currency, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    private sealed class DayRow
    {
        public string Day { get; set; } = "";
        public string Currency { get; set; } = "";
        public long Earned { get; set; }
        public long Reversed { get; set; }
        public long Spent { get; set; }
        public long Net { get; set; }
    }

    private sealed class BalanceRow
    {
        public string Currency { get; set; } = "";
        public long Earned { get; set; }
        public long Reversed { get; set; }
        public long Spent { get; set; }
        public long Balance { get; set; }
    }

    private sealed class LedgerRow
    {
        public Guid EventId { get; set; }
        public DateTime OccurredAt { get; set; }
        public string? Entry { get; set; }
        public string Provenance { get; set; } = "";
        public string Currency { get; set; } = "";
        public long Amount { get; set; }
        public string? Trigger { get; set; }
        public string? AwardKey { get; set; }
        public Guid? SubjectId { get; set; }
        public string? SubjectUrn { get; set; }
        public string? SubjectType { get; set; }
        public string? SubjectTitle { get; set; }
        public string? Note { get; set; }
        public decimal? Dollars { get; set; }
        public decimal? CoinRate { get; set; }
    }

    private sealed class AwardRow
    {
        public string AwardKey { get; set; } = "";
        public string Trigger { get; set; } = "";
        public Guid[] SourceEventIds { get; set; } = [];
        public DateTime TriggeredAt { get; set; }
        public long? TimedSeconds { get; set; }
        public string CreditedOn { get; set; } = "";
    }

    private sealed class PaidRow
    {
        public Guid EventId { get; set; }
        public DateTime OccurredAt { get; set; }
        public DateTime RecordedAt { get; set; }
        public string AwardKey { get; set; } = "";
        public string? Trigger { get; set; }
        public string Currency { get; set; } = "";
        public long Amount { get; set; }
        public Guid? LatestEarnId { get; set; }
    }

    private sealed class SubjectRow
    {
        public Guid Id { get; set; }
        public string Urn { get; set; } = "";
        public string Type { get; set; } = "";
        public string Title { get; set; } = "";
    }

    private sealed class KeyedRow
    {
        public string AwardKey { get; set; } = "";
        public string NetJson { get; set; } = "{}";
        public Guid? LatestEarnId { get; set; }
        public DateTime? LatestEarnAt { get; set; }
        public string? BaseJson { get; set; }
        public string? AmountsJson { get; set; }
        public string? MultipliersJson { get; set; }
        public Guid[] LatestSources { get; set; } = [];
        public Guid LastEventId { get; set; }
    }

    private sealed class OverdrawnRow
    {
        public string Currency { get; set; } = "";
        public long Balance { get; set; }
        public long Delta { get; set; }
    }
}
