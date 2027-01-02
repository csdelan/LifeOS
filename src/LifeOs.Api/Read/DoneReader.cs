using System.Globalization;
using Dapper;
using LifeOs.Application.Abstractions;
using Npgsql;

namespace LifeOs.Api.Read;

/// <summary>
/// What Chris did over some days (CAP-7), on the <c>bsk_reader</c> connection: the accomplishments
/// he logged (<c>ActivityService</c>) and the Tasks he completed, together. Days are home-zone.
/// </summary>
public sealed class DoneReader(NpgsqlDataSource dataSource, IHomeCalendar calendar)
{
    /// <summary>The longest read, in days: a month and a bit, as the recap's.</summary>
    public const int MaxDays = ReviewReader.MaxRecapDays;

    /// <summary>Today in the home zone.</summary>
    public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
        => calendar.TodayAsync(cancellationToken);

    /// <summary>
    /// What was done from <paramref name="from"/> to <paramref name="to"/>, newest first, each with
    /// the agent that recorded it by <paramref name="agents"/>.
    /// </summary>
    public async Task<IReadOnlyList<DoneItem>> ListAsync(
        DateOnly from, DateOnly to, AgentSources? agents = null, CancellationToken cancellationToken = default)
    {
        await using var db = await dataSource.OpenConnectionAsync(cancellationToken);
        var args = (agents ?? AgentSources.None).AddTo(new DynamicParameters(new { from = Text(from), to = Text(to) }));
        var items = (await db.QueryAsync<DoneItem, AgentVia?, DoneItem>(new CommandDefinition(
            $"{LoggedSql} UNION ALL {TasksSql} ORDER BY done_at DESC, title",
            args, cancellationToken: cancellationToken),
            (item, via) =>
            {
                item.Via = via;
                return item;
            },
            splitOn: "name")).AsList();

        var logged = items.Where(i => i.Kind == DoneItem.Logged).Select(i => i.EventId).ToArray();
        var about = (await db.QueryAsync<AboutRow>(new CommandDefinition("""
            SELECT se.event_id, s.id, s.type, s.title
            FROM bsk.subject_event se
            JOIN bsk.subject s ON s.id = se.subject_id
            WHERE se.event_id = ANY(@logged) AND se.relation IN ('concerns', 'evidences')
            ORDER BY se.created_at, se.id
            """, new { logged }, cancellationToken: cancellationToken)))
            .ToLookup(a => a.EventId, a => new DoneAbout { Id = a.Id, Type = a.Type, Title = a.Title });
        foreach (var item in items)
        {
            item.About = item.Kind == DoneItem.Logged ? [.. about[item.EventId].DistinctBy(a => a.Id)] : [];
        }

        return items;
    }

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // As the recap's window: a range of times, which event_kind_occurred_idx serves.
    private const string Window = """
        e.occurred_at >= ((@from::date)::timestamp AT TIME ZONE bsk.home_zone())
        AND e.occurred_at < (((@to::date) + 1)::timestamp AT TIME ZONE bsk.home_zone())
        """;

    private const string Day = "to_char(e.occurred_at AT TIME ZONE bsk.home_zone(), 'YYYY-MM-DD') AS day";

    /// <summary>
    /// What was logged. Only an activity that says what happened in words has <c>text</c> (timers,
    /// habit days and workouts don't), and one that breached a Commitment isn't an accomplishment.
    /// A corrected entry (migration 0081) reads as its newest correction, under the id it was first logged
    /// with; a removed one's has no text, so it's left out.
    /// </summary>
    public static readonly string LoggedSql = $"""
        SELECT CASE WHEN bsk.is_uuid_text(e.payload->'done'->>'id') THEN (e.payload->'done'->>'id')::uuid ELSE e.id END AS id,
               e.id AS event_id, 'logged' AS kind, e.payload->>'text' AS title, {Day}, e.occurred_at AS done_at, {AgentSources.Columns}
        FROM bsk.event e
        {AgentSources.Join("e.source_id", AgentSources.PayloadPerson("e"))}
        WHERE e.kind = 'activity'
          AND jsonb_typeof(e.payload->'text') = 'string'
          AND NOT EXISTS (SELECT 1 FROM bsk.subject_event v WHERE v.event_id = e.id AND v.relation = 'violates')
          AND NOT EXISTS (
              SELECT 1 FROM bsk.event n
              WHERE bsk.event_record(n.source_id, n.external_id, n.payload) = 'done:' || coalesce(e.payload->'done'->>'id', e.id::text)
                AND (e.payload->'done'->>'id' IS NULL OR (n.recorded_at, n.id) > (e.recorded_at, e.id)))
          AND {Window}
        """;

    /// <summary>The Tasks that are Completed now, by when that was set; an archived one is left out.</summary>
    public static readonly string TasksSql = $"""
        SELECT s.id, e.id AS event_id, 'task' AS kind, s.title, {Day}, e.occurred_at AS done_at, {AgentSources.Columns}
        FROM bsk.event e
        JOIN bsk.v_subject s ON s.id::text = e.payload->>'subject_id'
        JOIN bsk_derived.subject_current_source c ON c.subject_id = s.id AND c.status_event_id = e.id
        {AgentSources.Join("e.source_id", AgentSources.PayloadPerson("e"))}
        WHERE e.kind = 'state_change'
          AND lower(btrim(e.payload->>'status')) = 'completed'
          AND s.type = 'Task'
          AND NOT s.archived
          AND NOT bsk.is_task_series(s.type, s.attributes)
          AND {Window}
        """;

    private sealed class AboutRow
    {
        public Guid EventId { get; set; }
        public Guid Id { get; set; }
        public string Type { get; set; } = "";
        public string Title { get; set; } = "";
    }
}
