using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR136: every record kept as versions is one record to the change feed. A view over
/// <c>bsk.event</c> that keeps the newest version of something by <c>recorded_at</c> reads a
/// versioned record, and <c>bsk.event_record</c> must name it, or <c>recent_changes</c>
/// (<c>ChangeReader</c>) shows each superseded version, voided ones too, as a change of its own.
/// Exception days and workout notes were left out of it, and AGENTS.md's "a new kind of them also
/// goes in bsk.event_record" was the only thing that said so. This reads the catalog: each payload
/// key such a view reads (<c>jsonb_exists(e.payload, 'key')</c>) is in <c>bsk.event_record</c>,
/// is Oura's (named by its external id), or is listed here with why.
/// <para>
/// Code review CR179: the newest version is by <c>recorded_at</c>, never by <c>occurred_at</c>
/// (AGENTS.md). The check took <c>recorded_at DESC</c> anywhere in a view as that, so a window
/// ordered <c>occurred_at DESC, recorded_at DESC</c> over a versioned record passed. Now a view is
/// newest-by-<c>recorded_at</c> only where an <c>ORDER BY</c> puts <c>recorded_at DESC</c> ahead
/// of any <c>occurred_at</c>, and no view over a versioned record orders the other way round.
/// </para>
/// </summary>
public sealed partial class VersionedRecordTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Payload keys a newest-version view reads that aren't versions of one record, with why.</summary>
    private static readonly Dictionary<string, string> NotVersions = new(StringComparer.Ordinal)
    {
        ["timer"] = "A Task's timer is a state machine: each start, pause and stop is a change of its own.",
        ["occurrence"] = "A habit's check-off for a day is an action of its own: each one, and each correction, pays or reverses XP.",
    };

    [Fact]
    public async Task Every_record_a_view_keeps_the_newest_version_of_is_named_by_event_record()
    {
        var (views, recordRule) = await ViewsAsync();

        var versioned = views.Where(v => OrderBy().Matches(v.Definition).Any(m => NewestByRecordedAt(m.Groups["clause"].Value))).ToList();
        Assert.Contains(versioned, v => v.Name == "v_meal");
        var unnamed = versioned
            .SelectMany(v => PayloadKey().Matches(v.Definition).Select(m => (View: v.Name, Key: m.Groups[1].Value)))
            .Where(x => !x.Key.StartsWith("oura_", StringComparison.Ordinal))
            .Where(x => !NotVersions.ContainsKey(x.Key))
            .Where(x => !IsRecord(recordRule, x.Key))
            .Select(x => $"{x.View}: {x.Key}")
            .Distinct()
            .ToList();

        Assert.Empty(unnamed);
    }

    [Fact]
    public async Task No_view_over_a_versioned_record_orders_its_versions_by_occurred_at()
    {
        var (views, recordRule) = await ViewsAsync();

        var records = views
            .Where(v => PayloadKey().Matches(v.Definition).Any(m =>
                !NotVersions.ContainsKey(m.Groups[1].Value)
                && (m.Groups[1].Value.StartsWith("oura_", StringComparison.Ordinal) || IsRecord(recordRule, m.Groups[1].Value))))
            .ToList();
        Assert.Contains(records, v => v.Name == "v_meal");
        var byOccurredAt = records
            .SelectMany(v => OrderBy().Matches(v.Definition)
                .Where(m => OccurredAtFirst(m.Groups["clause"].Value))
                .Select(m => $"{v.Name}: ORDER BY {m.Groups["clause"].Value.Trim()}"))
            .ToList();

        Assert.Empty(byOccurredAt);
    }

    [Fact]
    public void The_check_tells_a_newest_version_window_from_an_event_time_one()
    {
        Assert.True(NewestByRecordedAt("e.recorded_at DESC, e.id DESC) AS rn"));
        Assert.True(NewestByRecordedAt("((e.payload -> 'oura_readiness'::text) ->> 'day'::text), recorded_at DESC, id DESC;"));
        Assert.False(NewestByRecordedAt("e.occurred_at DESC, e.recorded_at DESC, e.id DESC"));
        Assert.False(NewestByRecordedAt("e.occurred_at, e.recorded_at, e.id) AS next_at"));
        Assert.True(OccurredAtFirst("(e.payload ->> 'item_id'::text), e.occurred_at DESC, e.recorded_at DESC, e.id DESC"));
        Assert.True(OccurredAtFirst("e.occurred_at DESC, e.id DESC) AS rn"));
        Assert.False(OccurredAtFirst("e.recorded_at DESC, e.id DESC) AS rn"));
        Assert.False(OccurredAtFirst("e.recorded_at DESC, e.occurred_at DESC, e.id DESC) AS rn"));
    }

    [Fact]
    public void The_scan_sees_a_payload_key_with_or_without_its_tables_alias()
    {
        // Postgres prints a one-table view with a bare `payload`, as v_readiness_day is (CR187).
        Assert.Equal("meal", PayloadKey().Match("jsonb_exists(e.payload, 'meal'::text)").Groups[1].Value);
        Assert.Equal("oura_readiness", PayloadKey().Match("jsonb_exists(payload, 'oura_readiness'::text)").Groups[1].Value);
    }

    private async Task<(List<(string Name, string Definition)> Views, string RecordRule)> ViewsAsync()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync(Ct);
        var views = (await connection.QueryAsync<(string Name, string Definition)>(new CommandDefinition("""
            SELECT DISTINCT v.relname AS name, pg_get_viewdef(v.oid, true) AS definition
            FROM pg_depend d
            JOIN pg_rewrite r ON r.oid = d.objid
            JOIN pg_class v ON v.oid = r.ev_class
            WHERE d.refobjid = 'bsk.event'::regclass AND v.relkind = 'v'
            ORDER BY 1;
            """, cancellationToken: Ct))).AsList();
        var recordRule = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            "SELECT pg_get_functiondef('bsk.event_record(text, text, jsonb)'::regprocedure);", cancellationToken: Ct));
        return (views, recordRule!);
    }

    private static bool IsRecord(string recordRule, string key)
        => recordRule.Contains($"payload->'{key}'", StringComparison.Ordinal)
           || recordRule.Contains($"payload -> '{key}'", StringComparison.Ordinal);

    /// <summary>An ORDER BY that takes the newest by <c>recorded_at</c>: it's ordered descending, with no <c>occurred_at</c> ahead of it.</summary>
    private static bool NewestByRecordedAt(string clause)
    {
        var recorded = clause.IndexOf("recorded_at DESC", StringComparison.Ordinal);
        var occurred = clause.IndexOf("occurred_at", StringComparison.Ordinal);
        return recorded >= 0 && (occurred < 0 || occurred > recorded);
    }

    /// <summary>An ORDER BY that takes the newest by <c>occurred_at</c>: ahead of <c>recorded_at</c>, or with none at all.</summary>
    private static bool OccurredAtFirst(string clause)
    {
        var recorded = clause.IndexOf("recorded_at DESC", StringComparison.Ordinal);
        var occurred = clause.IndexOf("occurred_at DESC", StringComparison.Ordinal);
        return occurred >= 0 && (recorded < 0 || occurred < recorded);
    }

    /// <summary>Each ORDER BY and the rest of its line: pretty-printed, a window or a DISTINCT ON keeps its order on one line.</summary>
    [GeneratedRegex(@"ORDER BY (?<clause>[^\n]*)")]
    private static partial Regex OrderBy();

    [GeneratedRegex(@"jsonb_exists\((?:\w+\.)?payload, '(\w+)'")]
    private static partial Regex PayloadKey();
}
