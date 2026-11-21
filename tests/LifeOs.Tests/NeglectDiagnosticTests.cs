using System.Text.Json;
using Dapper;
using LifeOs.Infrastructure.Diagnostics;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// Integration tests for the neglect diagnostic (M4.2): a cadenced subject with
/// no concerning activity within its window is flagged; a recently-concerned one
/// is not; and Season awareness parks out-of-focus subjects so their dormancy is
/// not mistaken for neglect. Runs the real embedded diagnostic through the M4.1
/// runner. Assertions key off each test's own subjects (unique urns / focus
/// tags) so they are robust to the shared container.
/// </summary>
public sealed class NeglectDiagnosticTests(ClassDatabase classDb) : IClassFixture<ClassDatabase>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private DiagnosticRunner Runner => new(classDb.ConnectionString);

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(classDb.ConnectionString);
        await connection.OpenAsync(Ct);
        return connection;
    }

    // Insert a subject with attributes and an explicit creation time so staleness
    // can be exercised deterministically.
    private async Task<Guid> InsertSubjectAsync(
        NpgsqlConnection connection, string type, string ns, object attributes, DateTimeOffset createdAt)
    {
        var attrs = JsonSerializer.Serialize(attributes);
        return await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            """
            INSERT INTO bsk.subject (urn, type, title, attributes, created_at)
            VALUES (@urn, @type, @title, @attrs::jsonb, @createdAt)
            RETURNING id;
            """,
            new { urn = $"urn:bsk:{type.ToLowerInvariant()}:{ns}", type, title = $"subject {ns}", attrs, createdAt },
            cancellationToken: Ct));
    }

    private async Task<Guid> InsertConcerningEventAsync(
        NpgsqlConnection connection, Guid subjectId, DateTimeOffset occurredAt, string kind = "journal")
    {
        var eventId = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            """
            INSERT INTO bsk.event (kind, provenance, occurred_at, source_id)
            VALUES (@kind, 'declared', @occurredAt, 'test') RETURNING id;
            """,
            new { kind, occurredAt }, cancellationToken: Ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO bsk.subject_event (event_id, subject_id, relation, provenance)
            VALUES (@eventId, @subjectId, 'concerns', 'declared');
            """,
            new { eventId, subjectId }, cancellationToken: Ct));

        return eventId;
    }

    private async Task SetStatusAsync(
        NpgsqlConnection connection, Guid subjectId, string status, DateTimeOffset occurredAt)
    {
        var payload = JsonSerializer.Serialize(new { subject_id = subjectId.ToString(), status });
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO bsk.event (kind, provenance, occurred_at, source_id, payload)
            VALUES ('state_change', 'declared', @occurredAt, 'test', @payload::jsonb);
            """,
            new { occurredAt, payload }, cancellationToken: Ct));
    }

    private async Task<Finding?> FindAsync(Guid subjectId)
    {
        var report = await Runner.RunAsync(only: "neglect", cancellationToken: Ct);
        var neglect = Assert.Single(report.Diagnostics);
        Assert.Equal("neglect", neglect.Name);
        return neglect.Findings.FirstOrDefault(f => f.Subject.Id == subjectId);
    }

    /// <summary>
    /// Code review CR162: a cadence past an interval's range ("999999999 years") failed its cast,
    /// and with it the check. It now reads as a cadence the check can't use, and is skipped.
    /// </summary>
    [Fact]
    public async Task A_cadence_too_long_for_an_interval_is_skipped_and_the_check_still_runs()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Commitment", ns, new { expected_cadence = "999999999 years" },
            DateTimeOffset.UtcNow.AddDays(-30));

        Assert.Null(await FindAsync(subject));
    }

    [Fact]
    public async Task Stale_cadenced_subject_with_no_activity_is_flagged()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Commitment", ns, new { expected_cadence = "weekly" },
            DateTimeOffset.UtcNow.AddDays(-30));

        var finding = await FindAsync(subject);

        Assert.NotNull(finding);
        Assert.False(string.IsNullOrWhiteSpace(finding!.Summary));

        // Evidence carries the window that was exceeded; no event (never concerned).
        var window = finding.Evidence.EnumerateArray()
            .Single(e => e.GetProperty("kind").GetString() == "window");
        Assert.Equal("weekly", window.GetProperty("cadence").GetString());
        Assert.Equal("created_at", window.GetProperty("since_kind").GetString());
        Assert.True(window.GetProperty("elapsed_days").GetInt32() >= 29);
        Assert.DoesNotContain(finding.Evidence.EnumerateArray(),
            e => e.GetProperty("kind").GetString() == "event");
    }

    [Fact]
    public async Task Recently_concerned_subject_is_not_flagged()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Commitment", ns, new { expected_cadence = "weekly" },
            DateTimeOffset.UtcNow.AddDays(-30));
        await InsertConcerningEventAsync(connection, subject, DateTimeOffset.UtcNow.AddDays(-2));

        Assert.Null(await FindAsync(subject));
    }

    [Fact]
    public async Task A_rewards_ledger_entry_is_not_activity()
    {
        // An earn or reversal concerns the item it paid for, but bookkeeping is not
        // tending: it must not reset the neglect clock (rewards plan R2).
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Commitment", ns, new { expected_cadence = "weekly" },
            DateTimeOffset.UtcNow.AddDays(-30));
        await InsertConcerningEventAsync(connection, subject, DateTimeOffset.UtcNow.AddDays(-1), kind: "ledger");

        Assert.NotNull(await FindAsync(subject));
    }

    [Fact]
    public async Task Subject_past_its_window_is_flagged_with_the_last_event_as_evidence()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Project", ns, new { expected_cadence = "weekly" },
            DateTimeOffset.UtcNow.AddDays(-90));
        var stale = await InsertConcerningEventAsync(connection, subject, DateTimeOffset.UtcNow.AddDays(-30));

        var finding = await FindAsync(subject);

        Assert.NotNull(finding);
        var evidenceEvent = finding!.Evidence.EnumerateArray()
            .Single(e => e.GetProperty("kind").GetString() == "event");
        Assert.Equal(stale.ToString(), evidenceEvent.GetProperty("id").GetString());
        Assert.Equal("concerns", evidenceEvent.GetProperty("relation").GetString());

        var window = finding.Evidence.EnumerateArray()
            .Single(e => e.GetProperty("kind").GetString() == "window");
        Assert.Equal("last_concern", window.GetProperty("since_kind").GetString());
    }

    [Fact]
    public async Task Subject_without_a_cadence_is_never_flagged()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Task", ns, new { }, DateTimeOffset.UtcNow.AddDays(-365));

        Assert.Null(await FindAsync(subject));
    }

    [Fact]
    public async Task Uninterpretable_cadence_is_skipped_not_crashed()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Project", ns, new { expected_cadence = "whenever I feel like it" },
            DateTimeOffset.UtcNow.AddDays(-365));

        // The run completes and simply does not flag the subject with the bad cadence.
        Assert.Null(await FindAsync(subject));
    }

    [Fact]
    public async Task Cadence_words_map_to_windows()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");

        // Monthly, last concerned 40 days ago -> past window -> flagged.
        var overdue = await InsertSubjectAsync(
            connection, "Project", $"{ns}-a", new { expected_cadence = "monthly" },
            DateTimeOffset.UtcNow.AddDays(-200));
        await InsertConcerningEventAsync(connection, overdue, DateTimeOffset.UtcNow.AddDays(-40));

        // Monthly, last concerned 20 days ago -> within window -> not flagged.
        var fresh = await InsertSubjectAsync(
            connection, "Project", $"{ns}-b", new { expected_cadence = "monthly" },
            DateTimeOffset.UtcNow.AddDays(-200));
        await InsertConcerningEventAsync(connection, fresh, DateTimeOffset.UtcNow.AddDays(-20));

        Assert.NotNull(await FindAsync(overdue));
        Assert.Null(await FindAsync(fresh));
    }

    [Fact]
    public async Task In_focus_subject_is_flagged_while_out_of_focus_is_parked()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var inFocus = $"focus-in-{ns}";
        var outFocus = $"focus-out-{ns}";

        // An active Season whose focus is the in-focus tag.
        await InsertSubjectAsync(
            connection, "Season", ns,
            new { focus = inFocus, ends = DateTimeOffset.UtcNow.AddMonths(2).ToString("yyyy-MM-dd") },
            DateTimeOffset.UtcNow.AddDays(-10));

        var focused = await InsertSubjectAsync(
            connection, "Commitment", $"{ns}-in", new { expected_cadence = "weekly", focus = inFocus },
            DateTimeOffset.UtcNow.AddDays(-30));
        var parked = await InsertSubjectAsync(
            connection, "Commitment", $"{ns}-out", new { expected_cadence = "weekly", focus = outFocus },
            DateTimeOffset.UtcNow.AddDays(-30));

        // Same staleness for both; only the Season focus differs.
        Assert.NotNull(await FindAsync(focused));
        Assert.Null(await FindAsync(parked));
    }

    [Fact]
    public async Task An_ended_season_does_not_park_a_matching_subject()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var endedFocus = $"focus-ended-{ns}";

        // An active Season (so parking is in play at all) with an unrelated focus,
        // plus an ended Season whose focus matches the subject below.
        await InsertSubjectAsync(
            connection, "Season", $"{ns}-active",
            new { focus = $"active-{ns}", ends = DateTimeOffset.UtcNow.AddMonths(2).ToString("yyyy-MM-dd") },
            DateTimeOffset.UtcNow.AddDays(-10));
        await InsertSubjectAsync(
            connection, "Season", $"{ns}-ended",
            new { focus = endedFocus, ends = DateTimeOffset.UtcNow.AddDays(-1).ToString("yyyy-MM-dd") },
            DateTimeOffset.UtcNow.AddDays(-100));

        // The subject's focus matches only the ENDED season -> not in any active
        // focus -> parked -> not flagged.
        var subject = await InsertSubjectAsync(
            connection, "Commitment", ns, new { expected_cadence = "weekly", focus = endedFocus },
            DateTimeOffset.UtcNow.AddDays(-30));

        Assert.Null(await FindAsync(subject));
    }

    [Fact]
    public async Task Untagged_subject_is_flagged_even_while_a_season_is_active()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");

        await InsertSubjectAsync(
            connection, "Season", ns,
            new { focus = $"something-{ns}", ends = DateTimeOffset.UtcNow.AddMonths(2).ToString("yyyy-MM-dd") },
            DateTimeOffset.UtcNow.AddDays(-10));

        // No focus tag -> never parked, regardless of the active Season.
        var subject = await InsertSubjectAsync(
            connection, "Commitment", ns, new { expected_cadence = "weekly" },
            DateTimeOffset.UtcNow.AddDays(-30));

        Assert.NotNull(await FindAsync(subject));
    }

    [Theory]
    [InlineData("2026-02-15", false)] // valid
    [InlineData("2026-02-30", true)]  // right shape, impossible day -> NULL (the bug)
    [InlineData("2026-13-01", true)]  // impossible month -> NULL
    [InlineData("soon", true)]        // malformed -> NULL
    public async Task Try_to_date_returns_null_for_unparseable_values(string value, bool expectNull)
    {
        await using var connection = await OpenAsync();
        var parsed = await connection.ExecuteScalarAsync<object?>(new CommandDefinition(
            "SELECT bsk.try_to_date(@value);", new { value }, cancellationToken: Ct));
        Assert.Equal(expectNull, parsed is null);
    }

    // Code review CR171: a bad zone raises 22023 and an offset out of range 22009, which neither
    // parser caught, so one such attribute failed `v_subject` on every read.
    [Theory]
    [InlineData("try_to_date", "2026-11-20 10:00 Foo/Bar")]
    [InlineData("try_to_date", "2026-11-20 10:00+16:00")]
    [InlineData("try_to_timestamptz", "2026-11-20 10:00 Foo/Bar")]
    [InlineData("try_to_timestamptz", "2026-11-20 10:00+16:00")]
    public async Task The_date_parsers_read_a_bad_zone_or_offset_as_null(string parser, string value)
    {
        await using var connection = await OpenAsync();
        var parsed = await connection.ExecuteScalarAsync<object?>(new CommandDefinition(
            $"SELECT bsk.{parser}(@value);", new { value }, cancellationToken: Ct));
        Assert.Null(parsed);
    }

    [Fact]
    public async Task Invalid_season_end_date_does_not_crash_the_run_and_stays_active()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var inFocus = $"focus-in-{ns}";
        var outFocus = $"focus-out-{ns}";

        // A Season with a right-shaped but impossible end date. Before the fix this
        // crashed the whole `bsk check`; now the date is treated as open-ended, so
        // the Season is still active and parking is in effect.
        await InsertSubjectAsync(
            connection, "Season", ns, new { focus = inFocus, ends = "2026-02-30" },
            DateTimeOffset.UtcNow.AddDays(-10));

        var parked = await InsertSubjectAsync(
            connection, "Commitment", $"{ns}-out", new { expected_cadence = "weekly", focus = outFocus },
            DateTimeOffset.UtcNow.AddDays(-30));

        // The run completes (no throw) and the out-of-focus subject is parked,
        // proving the invalid-date Season is treated as active/open-ended.
        Assert.Null(await FindAsync(parked));
    }

    [Fact]
    public async Task Finished_subject_is_not_flagged()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Project", ns, new { expected_cadence = "weekly" },
            DateTimeOffset.UtcNow.AddDays(-30));

        // Stale by cadence, but done -> nothing left to tend -> not neglect.
        await SetStatusAsync(connection, subject, "done", DateTimeOffset.UtcNow.AddDays(-1));

        Assert.Null(await FindAsync(subject));
    }

    [Fact]
    public async Task Reopened_subject_is_flagged_again()
    {
        await using var connection = await OpenAsync();
        var ns = Guid.NewGuid().ToString("N");
        var subject = await InsertSubjectAsync(
            connection, "Project", ns, new { expected_cadence = "weekly" },
            DateTimeOffset.UtcNow.AddDays(-30));

        // Marked done, then reopened later: the CURRENT folded status is active,
        // so the subject is neglected again (not excluded on the stale 'done').
        await SetStatusAsync(connection, subject, "done", DateTimeOffset.UtcNow.AddDays(-10));
        await SetStatusAsync(connection, subject, "active", DateTimeOffset.UtcNow.AddDays(-3));

        Assert.NotNull(await FindAsync(subject));
    }
}
