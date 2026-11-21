using System.Text.Json;
using Dapper;
using LifeOs.Application.Abstractions;
using LifeOs.Domain;
using Npgsql;

namespace LifeOs.Infrastructure.Persistence;

/// <summary>
/// Reads and creates subjects in <c>bsk.subject</c>. A rename or an attribute change appends an
/// <c>attribute_change</c> event from <paramref name="eventSource"/> in the same transaction
/// (code review CR24).
/// </summary>
public sealed class NpgsqlSubjectRepository(NpgsqlDataSource dataSource, EventSource eventSource, IClock clock) : ISubjectRepository
{
    public async Task<SubjectRef?> FindByUrnAsync(
        string urn, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<SubjectRef>(new CommandDefinition(
            "SELECT id, urn, type, title FROM bsk.subject WHERE urn = @urn;",
            new { urn }, cancellationToken: cancellationToken));
    }

    public async Task<SubjectRef?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<SubjectRef>(new CommandDefinition(
            "SELECT id, urn, type, title FROM bsk.subject WHERE id = @id;",
            new { id }, cancellationToken: cancellationToken));
    }

    public async Task<SubjectRef?> FindByOriginEventAsync(
        Guid eventId, string type, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await connection.QueryFirstOrDefaultAsync<SubjectRef>(new CommandDefinition(
            """
            SELECT id, urn, type, title FROM bsk.subject
            WHERE origin_event_id = @eventId AND type = @type
            ORDER BY created_at, id
            LIMIT 1;
            """,
            new { eventId, type }, cancellationToken: cancellationToken));
    }

    public async Task<SubjectRef?> FindByTypeAndTitleAsync(
        string type, string title, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // Oldest match wins, so repeated resolves are stable.
        return await connection.QuerySingleOrDefaultAsync<SubjectRef>(new CommandDefinition(
            """
            SELECT id, urn, type, title
            FROM bsk.subject
            WHERE type = @type AND title = @title
            ORDER BY created_at, id
            LIMIT 1;
            """,
            new { type, title }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<SubjectRef>> FindByShortIdAsync(
        string shortId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // The short id is the URN's trailing token, separated from the slug by '-'
        // or (when there is no slug) from the type by ':'. Anchor on that separator
        // so a short id cannot match mid-slug. shortId is validated hex upstream, so
        // it carries no regex metacharacters.
        var matches = await connection.QueryAsync<SubjectRef>(new CommandDefinition(
            """
            SELECT id, urn, type, title
            FROM bsk.subject
            WHERE urn ~ ('[:-]' || @shortId || '$')
            ORDER BY created_at, id;
            """,
            new { shortId }, cancellationToken: cancellationToken));

        return matches.AsList();
    }

    public async Task<IReadOnlyList<SubjectRef>> FindByTitleContainsAsync(
        string fragment, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // Case-insensitive substring match; an exact (case-insensitive) title sorts
        // first so the resolver can prefer it when several titles contain the text.
        var matches = await connection.QueryAsync<SubjectRef>(new CommandDefinition(
            """
            SELECT id, urn, type, title
            FROM bsk.subject
            WHERE strpos(lower(title), lower(@fragment)) > 0
            ORDER BY (lower(title) = lower(@fragment)) DESC, created_at, id;
            """,
            new { fragment }, cancellationToken: cancellationToken));

        return matches.AsList();
    }

    public async Task<Guid> CreateAsync(
        NewSubject newSubject, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var id = await InsertAsync(connection, transaction, newSubject, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return id;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Translate the store's unique-violation into an application concept so
            // callers (e.g. SubjectService) don't depend on Npgsql error codes.
            throw new DuplicateSubjectException(newSubject.Type, newSubject.Title, ex);
        }
    }

    /// <summary>
    /// Inserts the subject and, when it's born with a status (a new Habit is Planned), that
    /// status as its first <c>state_change</c> event, inside the caller's transaction. A subject
    /// born with a status is made at that status's moment, so the two timestamps are equal:
    /// that's how the habit views tell a habit Planned since it was made (migration 0049).
    /// </summary>
    private static async Task<Guid> InsertAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, NewSubject newSubject,
        CancellationToken cancellationToken)
    {
        var id = newSubject.Status is { } born
            ? await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
                """
                INSERT INTO bsk.subject (urn, type, title, attributes, origin_event_id, created_at)
                VALUES (@Urn, @Type, @Title, @Attributes::jsonb, @OriginEventId, @CreatedAt)
                RETURNING id;
                """,
                new
                {
                    newSubject.Urn,
                    newSubject.Type,
                    newSubject.Title,
                    Attributes = newSubject.AttributesJson,
                    newSubject.OriginEventId,
                    CreatedAt = born.At
                },
                transaction: transaction, cancellationToken: cancellationToken))
            : await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
                """
                INSERT INTO bsk.subject (urn, type, title, attributes, origin_event_id)
                VALUES (@Urn, @Type, @Title, @Attributes::jsonb, @OriginEventId)
                RETURNING id;
                """,
                new
                {
                    newSubject.Urn,
                    newSubject.Type,
                    newSubject.Title,
                    Attributes = newSubject.AttributesJson,
                    newSubject.OriginEventId
                },
                transaction: transaction, cancellationToken: cancellationToken));

        if (newSubject.Status is { ExternalId: { } request } once)
        {
            // A create that carries a request id: its first status carries the id, so a create
            // its source already made is refused here and rolled back with the transaction.
            var made = await EventSql.InsertOnceAsync(
                connection,
                new NewEvent(
                    EventKinds.StateChange, Provenances.Declared, once.At, once.At, once.SourceId, request,
                    JsonSerializer.Serialize(new { subject_id = id.ToString(), status = once.Status })),
                transaction,
                cancellationToken);
            if (made is null)
            {
                throw new RequestAlreadyWrittenException(once.SourceId, request);
            }
        }
        else if (newSubject.Status is { } initial)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO bsk.event (kind, provenance, occurred_at, recorded_at, source_id, payload)
                VALUES (@Kind, @Provenance, @At, @At, @SourceId,
                        jsonb_build_object('subject_id', @Id::text, 'status', @Status));
                """,
                new
                {
                    Kind = EventKinds.StateChange,
                    Provenance = Provenances.Declared,
                    initial.At,
                    initial.SourceId,
                    Id = id,
                    initial.Status
                },
                transaction: transaction, cancellationToken: cancellationToken));
        }

        return id;
    }

    public async Task<(Guid ChildId, Guid EdgeId)> CreateWithParentEdgeAsync(
        NewSubject child, string relation, Guid parentId, string provenance,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var childId = await InsertAsync(connection, transaction, child, cancellationToken);

            // The child is the edge's `from`, the parent the `to`. A bad parent id
            // fails the FK here and rolls the whole thing back — no orphan child.
            var edgeId = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
                """
                INSERT INTO bsk.subject_relation (from_subject, relation, to_subject, provenance)
                VALUES (@ChildId, @Relation, @ParentId, @Provenance)
                RETURNING id;
                """,
                new { ChildId = childId, Relation = relation, ParentId = parentId, Provenance = provenance },
                transaction: transaction, cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return (childId, edgeId);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Not committed: the transaction is rolled back on dispose, so no partial row.
            throw new DuplicateSubjectException(child.Type, child.Title, ex);
        }
    }

    public async Task<Guid> CreateFiledAsync(
        NewSubject newSubject, Guid eventId, TriageStamp flag, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var id = await InsertAsync(connection, transaction, newSubject, cancellationToken);
            await FileAsync(connection, transaction, id, eventId, flag, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return id;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Not committed: the transaction is rolled back on dispose, so no partial row.
            throw new DuplicateSubjectException(newSubject.Type, newSubject.Title, ex);
        }
    }

    public async Task FileExistingAsync(
        Guid subjectId, Guid eventId, TriageStamp flag, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await FileAsync(connection, transaction, subjectId, eventId, flag, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// The capture's <c>concerns</c> edge to the item it's filed as, unless it's there, and the
    /// item's flag into the Inbox, inside the caller's transaction (code review CR114).
    /// </summary>
    private static async Task FileAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid itemId, Guid eventId, TriageStamp flag,
        CancellationToken cancellationToken)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO bsk.subject_event (event_id, relation, subject_id, provenance)
            VALUES (@EventId, @Relation, @SubjectId, @Provenance)
            ON CONFLICT (event_id, subject_id, relation) DO NOTHING;
            """,
            new
            {
                EventId = eventId,
                Relation = SubjectEventRelations.Concerns,
                SubjectId = itemId,
                Provenance = Provenances.Declared,
            },
            transaction, cancellationToken: cancellationToken));

        await EventSql.InsertAsync(connection, new NewEvent(
            Kind: EventKinds.Triage,
            Provenance: Provenances.Declared,
            OccurredAt: flag.At,
            RecordedAt: flag.At,
            SourceId: flag.SourceId,
            PayloadJson: TriageStates.Payload(isEvent: false, itemId, TriageStates.Flagged)), transaction, cancellationToken);
    }

    public Task<bool> RenameAsync(
        Guid id, string newTitle, CancellationToken cancellationToken = default)
        => ChangeAsync(id, newTitle, "{}", [], followed: null, cancellationToken);

    public async Task<string?> GetAttributeValueAsync(
        Guid id, string key, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT attributes->>@key FROM bsk.subject WHERE id = @id;",
            new { id, key }, cancellationToken: cancellationToken));
    }

    public async Task<string?> GetStatusAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT status FROM bsk_derived.subject_current_source WHERE subject_id = @id;",
            new { id }, cancellationToken: cancellationToken));
    }

    public async Task<bool> HasHabitDayAsync(Guid habitId, DateOnly day, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            """
            SELECT EXISTS (
                SELECT 1 FROM bsk_derived.habit_occurrence_source
                WHERE habit_id = @habitId AND occurrence_date = @day::date);
            """,
            new { habitId, day = day.ToString("yyyy-MM-dd") }, cancellationToken: cancellationToken));
    }

    public async Task<(Guid NewId, Guid EdgeId)> CreateWithIncomingEdgeAsync(
        NewSubject newSubject, string relation, Guid fromId, string provenance,
        CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var newId = await InsertAsync(connection, transaction, newSubject, cancellationToken);

            // Edge points into the new subject: existing `from` -> new `to`. A bad
            // `from` id fails the FK here and rolls the whole thing back — no orphan.
            var edgeId = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
                """
                INSERT INTO bsk.subject_relation (from_subject, relation, to_subject, provenance)
                VALUES (@FromId, @Relation, @NewId, @Provenance)
                RETURNING id;
                """,
                new { FromId = fromId, Relation = relation, NewId = newId, Provenance = provenance },
                transaction: transaction, cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return (newId, edgeId);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new DuplicateSubjectException(newSubject.Type, newSubject.Title, ex);
        }
    }

    public Task<bool> UpdateAttributesAsync(
        Guid id, string patchJson, IReadOnlyList<string> removeKeys,
        CancellationToken cancellationToken = default)
        => ChangeAsync(id, newTitle: null, patchJson, removeKeys, followed: null, cancellationToken);

    public Task<bool> UpdateAttributesAsync(
        Guid id, string patchJson, IReadOnlyList<string> removeKeys, FollowedChange followed,
        CancellationToken cancellationToken = default)
        => ChangeAsync(id, newTitle: null, patchJson, removeKeys, followed, cancellationToken);

    public Task<bool> EditAsync(
        Guid id, string? newTitle, string patchJson, IReadOnlyList<string> removeKeys,
        CancellationToken cancellationToken = default)
        => ChangeAsync(id, newTitle, patchJson, removeKeys, followed: null, cancellationToken);

    /// <summary>
    /// The title and the attributes changed in one transaction, each change with its
    /// <c>attribute_change</c>: declared, or derived from what <paramref name="followed"/> names.
    /// </summary>
    private async Task<bool> ChangeAsync(
        Guid id, string? newTitle, string patchJson, IReadOnlyList<string> removeKeys, FollowedChange? followed,
        CancellationToken cancellationToken)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var before = await connection.QuerySingleOrDefaultAsync<(string Title, string Attributes)?>(new CommandDefinition(
            "SELECT title, attributes::text FROM bsk.subject WHERE id = @Id FOR UPDATE;",
            new { Id = id }, transaction, cancellationToken: cancellationToken));
        if (before is not { } row)
        {
            return false;
        }

        var cause = followed switch
        {
            { EventId: { } eventId } => eventId,
            { Keys: { Count: > 0 } keys } => await AttributeChanges.CauseAsync(connection, transaction, id, keys, cancellationToken),
            _ => null,
        };

        if (newTitle is not null)
        {
            // Only the title column changes. The URN is left untouched, so no stored
            // reference is affected — edges and tags key on id, and the URN string is
            // unchanged; the slug it embeds is a birth-time convenience, not identity. Renaming a
            // reuse-by-title subject (e.g. a Problem) onto an existing title trips
            // subject_reuse_title_key, translated to the application concept (as CreateAsync does).
            try
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE bsk.subject SET title = @Title WHERE id = @Id;",
                    new { Id = id, Title = newTitle }, transaction, cancellationToken: cancellationToken));
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                await transaction.RollbackAsync(cancellationToken);
                var type = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                    "SELECT type FROM bsk.subject WHERE id = @Id;", new { Id = id }, cancellationToken: cancellationToken));
                throw new DuplicateSubjectException(type ?? "subject", newTitle, ex);
            }

            if (AttributeChanges.Title(row.Title, newTitle) is { } renamed)
            {
                await AttributeChanges.AppendAsync(
                    connection, transaction, id, renamed, eventSource, clock, cancellationToken, cause);
            }
        }

        // Merge the patch (right wins), then strip any keys marked for removal — one
        // update, so a set-and-clear in the same call is atomic. Only the attributes
        // bag changes; the subject row is otherwise untouched.
        const string sql = """
            UPDATE bsk.subject
            SET attributes = (attributes || @Patch::jsonb) - @Remove::text[]
            WHERE id = @Id;
            """;

        if (newTitle is not null && patchJson == "{}" && removeKeys.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return true;
        }

        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { Id = id, Patch = patchJson, Remove = removeKeys.ToArray() },
            transaction,
            cancellationToken: cancellationToken));
        if (AttributeChanges.Attributes(row.Attributes, patchJson, removeKeys) is { } change)
        {
            await AttributeChanges.AppendAsync(connection, transaction, id, change, eventSource, clock, cancellationToken, cause);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
