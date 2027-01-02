using Dapper;
using LifeOs.Application.Abstractions;
using LifeOs.Domain;
using Npgsql;

namespace LifeOs.Infrastructure.Persistence;

/// <summary>Reads source events from <c>bsk.event</c>.</summary>
public sealed class NpgsqlEventReader(NpgsqlDataSource dataSource) : IEventReader
{
    public async Task<SourceEvent?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // subject_id is read as text and parsed here; a payload need not carry one,
        // and when present it is a subject uuid (e.g. the Problem an idea_session names).
        var row = await connection.QuerySingleOrDefaultAsync<(Guid Id, string Kind, string? SubjectId)?>(
            new CommandDefinition(
                "SELECT id, kind, payload->>'subject_id' AS SubjectId FROM bsk.event WHERE id = @id;",
                new { id }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return null;
        }

        var subjectId = Guid.TryParse(row.Value.SubjectId, out var parsed) ? parsed : (Guid?)null;
        return new SourceEvent(row.Value.Id, row.Value.Kind, subjectId);
    }

    public async Task<CaptureText?> FindCaptureTextAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<(Guid Id, string Kind, string SourceId, string? Text, bool HasFile)?>(
            new CommandDefinition(
                """
                SELECT e.id, e.kind, e.source_id, a.content,
                       EXISTS (SELECT 1 FROM bsk.artifact_blob b WHERE b.artifact_id = e.artifact_id) AS has_file
                FROM bsk.event e
                LEFT JOIN bsk.artifact a ON a.id = e.artifact_id
                WHERE e.id = @id;
                """,
                new { id }, cancellationToken: cancellationToken));
        return row is { } r ? new CaptureText(r.Id, r.Kind, r.SourceId, r.Text, r.HasFile) : null;
    }

    public async Task<bool> EverTriagedAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            EverTriagedSql, new { item = itemId.ToString() }, cancellationToken: cancellationToken));
    }

    public async Task<EarlierWrite?> FindWriteAsync(
        string sourceId, string externalId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var rows = (await connection.QueryAsync<WriteRow>(new CommandDefinition(
            FindWriteSql, new { sourceId, externalId }, cancellationToken: cancellationToken))).AsList();
        return rows.Count == 0
            ? null
            : new EarlierWrite(
                rows[0].Id,
                rows[0].Kind,
                rows[0].ArtifactId,
                rows.Where(r => r.SubjectId is not null)
                    .Select(r => new SubjectRef(r.SubjectId!.Value, r.Urn!, r.Type!, r.Title!))
                    .ToList())
            {
                PayloadSubjectId = Guid.TryParse(rows[0].PayloadSubject, out var named) ? named : null,
            };
    }

    public async Task<IReadOnlyList<SubjectRef>> ConcernsAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        return (await connection.QueryAsync<SubjectRef>(new CommandDefinition(
            """
            SELECT s.id, s.urn, s.type, s.title
            FROM bsk.subject_event se
            JOIN bsk.subject s ON s.id = se.subject_id
            WHERE se.event_id = @eventId AND se.relation = 'concerns'
            ORDER BY se.created_at, se.id;
            """,
            new { eventId }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<LoggedEntry?> FindLoggedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<LoggedRow>(new CommandDefinition(
            FindLoggedSql, new { id }, cancellationToken: cancellationToken));
        return row is null
            ? null
            : new LoggedEntry(row.Id, row.EventId, row.Text, new DateTimeOffset(row.OccurredAt, TimeSpan.Zero), row.SourceId, row.Text is null, row.OnCommitment);
    }

    /// <summary>
    /// The read behind <see cref="FindLoggedAsync"/>: the entry's first event, and its newest
    /// correction when it has any (<c>bsk.event_record</c>, migration 0081).
    /// </summary>
    public const string FindLoggedSql = """
        SELECT f.id, coalesce(c.id, f.id) AS eventid,
               CASE WHEN c.id IS NULL THEN f.payload->>'text' ELSE c.payload->>'text' END AS text,
               coalesce(c.occurred_at, f.occurred_at) AS occurredat,
               coalesce(c.source_id, f.source_id) AS sourceid,
               EXISTS (SELECT 1 FROM bsk.subject_event se
                       WHERE se.event_id = f.id AND se.relation IN ('evidences', 'violates')) AS oncommitment
        FROM bsk.event asked
        JOIN bsk.event f ON f.id = CASE WHEN bsk.is_uuid_text(asked.payload->'done'->>'id')
                                        THEN (asked.payload->'done'->>'id')::uuid ELSE asked.id END
        LEFT JOIN LATERAL (
            SELECT n.id, n.payload, n.occurred_at, n.source_id
            FROM bsk.event n
            WHERE bsk.event_record(n.source_id, n.external_id, n.payload) = 'done:' || f.id::text
            ORDER BY n.recorded_at DESC, n.id DESC
            LIMIT 1
        ) c ON true
        WHERE asked.id = @id AND f.kind = 'activity' AND jsonb_typeof(f.payload->'text') = 'string';
        """;

    private sealed class LoggedRow
    {
        public Guid Id { get; set; }
        public Guid EventId { get; set; }
        public string? Text { get; set; }
        public DateTime OccurredAt { get; set; }
        public string SourceId { get; set; } = "";
        public bool OnCommitment { get; set; }
    }

    /// <summary>The read behind <see cref="FindWriteAsync"/>; <c>EventIndexTests</c> checks it uses <c>event_source_external_key</c>.</summary>
    public const string FindWriteSql = """
        SELECT e.id, e.kind, e.artifact_id AS artifactid, e.payload->>'subject_id' AS payloadsubject,
               s.id AS subjectid, s.urn, s.type, s.title
        FROM bsk.event e
        LEFT JOIN bsk.subject_event se ON se.event_id = e.id AND se.relation = 'concerns'
        LEFT JOIN bsk.subject s ON s.id = se.subject_id
        WHERE e.source_id = @sourceId AND e.external_id = @externalId
        ORDER BY se.created_at, se.id;
        """;

    private sealed class WriteRow
    {
        public Guid Id { get; set; }
        public string Kind { get; set; } = "";
        public Guid? ArtifactId { get; set; }
        public string? PayloadSubject { get; set; }
        public Guid? SubjectId { get; set; }
        public string? Urn { get; set; }
        public string? Type { get; set; }
        public string? Title { get; set; }
    }

    /// <summary>The read behind <see cref="EverTriagedAsync"/>; <c>EventIndexTests</c> checks it uses <c>event_triage_item</c>.</summary>
    public const string EverTriagedSql =
        "SELECT EXISTS (SELECT 1 FROM bsk.event WHERE kind = 'triage' AND payload->>'item_id' = @item);";
}
