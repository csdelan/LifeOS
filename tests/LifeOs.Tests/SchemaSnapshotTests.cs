using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using LifeOs.Domain;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// <c>db/schema/current.sql</c> is the schema every migration adds up to: each table, index,
/// view and function as it stands now, where the migrations hold every version of them. It is
/// generated from a migrated database and checked here, so CI fails when it is stale (code
/// review CR13). Regenerate it with <c>./scripts/update-schema.ps1</c>.
/// </summary>
public sealed partial class SchemaSnapshotTests(PostgresFixture postgres)
{
    /// <summary>Set to 1 to write the snapshot instead of checking it.</summary>
    public const string WriteVariable = "LIFEOS_WRITE_SCHEMA";

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_schema_snapshot_is_current()
    {
        var path = Path.Combine(RepoRoot.Path, "db", "schema", "current.sql");
        var actual = await SnapshotAsync();

        if (Environment.GetEnvironmentVariable(WriteVariable) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, actual, new UTF8Encoding(false), Ct);
            return;
        }

        var committed = File.Exists(path) ? Normalize(await File.ReadAllTextAsync(path, Ct)) : "";
        Assert.True(
            committed == actual,
            "db/schema/current.sql is out of date. Run ./scripts/update-schema.ps1 and commit the result.");
    }

    [Fact]
    public async Task The_kernel_vocabulary_matches_the_check_constraints()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync(Ct);

        Assert.Equal(Constants(typeof(SubjectTypes)), await AllowedAsync(connection, "bsk.subject", "type"));
        Assert.Equal(Constants(typeof(EventKinds)), await AllowedAsync(connection, "bsk.event", "kind"));
        Assert.Equal(Constants(typeof(Provenances)), await AllowedAsync(connection, "bsk.event", "provenance"));
    }

    /// <summary>
    /// Every list the schema copies from C# (code review CR142, CR177): a column's CHECK
    /// (<c>col = ANY (ARRAY[...])</c>) refuses a value the kernel added later, and a view that
    /// keeps a value only when it's one of a list (<c>attributes ->> 'panel' = ANY (ARRAY[...])</c>)
    /// reads it as null, and nothing failed. CR142 compared the three view copies it knew, and the
    /// test above three of the seven CHECKs, each by hand; now every such list in the catalog is
    /// found and must be here, compared whole with its C# list, or as the part of one it copies,
    /// with why. A JSON type list (<c>jsonb_typeof(...) = ANY</c>) names JSON's own types, not the
    /// kernel's, and isn't one.
    /// </summary>
    private static readonly Dictionary<string, (IReadOnlyList<string> Kernel, string? Part)> Copies = new(StringComparer.Ordinal)
    {
        ["bsk.subject: type"] = (SubjectTypes.All, null),
        ["bsk.event: kind"] = (EventKinds.All, null),
        ["bsk.event: provenance"] = (Constants(typeof(Provenances)).ToList(), null),
        ["bsk.subject_event: provenance"] = (Constants(typeof(Provenances)).ToList(), null),
        ["bsk.subject_event: relation"] = (SubjectEventRelations.All, null),
        ["bsk.subject_relation: provenance"] = (Constants(typeof(Provenances)).ToList(), null),
        ["bsk.subject_relation: relation"] = (SubjectRelations.All, null),
        ["bsk_ops.agent_call: outcome"] = (Constants(typeof(LifeOs.Api.Mcp.AgentAccessStore)).ToList(), null),
        ["bsk_ops.agent_client: write_level"] = (LifeOs.Api.Mcp.McpWrites.Levels, null),
        ["bsk.v_inbox_resolved: lt.state"] = ([TriageStates.Flagged, TriageStates.Parked, TriageStates.Dismissed, TriageStates.Promoted],
            "the two states that leave an item waiting, now or on its day, so only a Status resolves it"),
        ["bsk.v_metric: m.attributes ->> 'better'"] = (MetricBetter.All, null),
        ["bsk.v_metric: m.attributes ->> 'panel'"] = (LabPanels.All, null),
        ["bsk.v_review: r.attributes ->> 'kind'"] = (ReviewKinds.All, null),
        ["bsk.v_reward_trigger: c.type"] = (BountyTriggers.EarningTypes.ToList(),
            "the types that pay on completion; RewardEarningTests holds each type's triggers to BountyTriggers"),
        ["bsk.v_reward_trigger: o.state"] = (AdherenceResults.All, "the two results that pay a habit's day, followed and partial"),
        ["bsk.v_reward_trigger: s.action"] = (TimerActions.All, "the two actions that start a running segment, start and resume"),
        ["bsk.v_task_timer: sequenced.action"] = (TimerActions.All, "the two actions that start a running segment, start and resume"),
        ["bsk.v_task_timer: l.action"] = (TimerActions.All, "the two actions that start a running segment, start and resume"),
    };

    [Fact]
    public async Task Every_list_the_schema_copies_from_the_kernel_matches_it()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync(Ct);
        var definitions = (await connection.QueryAsync<(string Object, string Text)>(new CommandDefinition(
            """
            SELECT c.conrelid::regclass::text AS object, pg_get_constraintdef(c.oid) AS text
            FROM pg_constraint c JOIN pg_namespace n ON n.oid = c.connamespace
            WHERE c.contype = 'c' AND n.nspname LIKE 'bsk%'
            UNION ALL
            SELECT schemaname || '.' || viewname, pg_get_viewdef((schemaname || '.' || viewname)::regclass, true)
            FROM pg_views WHERE schemaname LIKE 'bsk%';
            """,
            cancellationToken: Ct))).AsList();

        var found = definitions
            .SelectMany(d => ListCopy().Matches(d.Text).Select(m => (
                Key: $"{d.Object}: {m.Groups["expr"].Value.Replace("::text", "", StringComparison.Ordinal).Trim('(', ')')}",
                Values: Quoted().Matches(m.Groups["values"].Value).Select(q => q.Groups[1].Value).Order(StringComparer.Ordinal).ToList())))
            .GroupBy(f => f.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Values, StringComparer.Ordinal);

        var unlisted = found.Keys.Except(Copies.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        Assert.True(unlisted.Count == 0, "A list the schema copies isn't compared with the kernel; add it to Copies: " + string.Join("; ", unlisted));
        var gone = Copies.Keys.Except(found.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        Assert.True(gone.Count == 0, "No longer copies a list; take its case out of Copies: " + string.Join("; ", gone));

        foreach (var (key, (kernel, part)) in Copies)
        {
            var values = found[key];
            if (part is null)
            {
                Assert.Equal(kernel.Order(StringComparer.Ordinal), values);
            }
            else
            {
                Assert.True(values.Count < kernel.Count && values.All(kernel.Contains), $"{key} is {part}, so it copies part of its list; it has [{string.Join(", ", values)}].");
            }
        }

        // The regex tells a kernel list from a JSON type list.
        Assert.Equal("(c.type", ListCopy().Match("WHERE (c.type = ANY (ARRAY['Task'::text, 'Goal'::text])) AND").Groups["expr"].Value);
        Assert.Equal("(m.attributes ->> 'panel'::text)", ListCopy().Match("WHEN (m.attributes ->> 'panel'::text) = ANY (ARRAY['cmp'::text]) THEN").Groups["expr"].Value);
        Assert.DoesNotMatch(ListCopy(), "(jsonb_typeof((payload -> 'archived'::text)) = ANY (ARRAY['boolean'::text, 'null'::text]))");
    }

    [GeneratedRegex(@"(?<expr>\(?[a-z_]+(?:\.[a-z_]+)?(?: ->> '[a-z_]+'::text\))?) = ANY \(ARRAY\[(?<values>[^\]]*)\]\)")]
    private static partial Regex ListCopy();

    /// <summary>
    /// The lists of numbers a view or function copies from C# as a <c>VALUES</c> list (code review
    /// CR207), which the scan above doesn't read: <c>v_reward_trigger</c> crosses each habit's best
    /// run with <c>(VALUES (7), (30), (100))</c> to find the streak bounties it has reached. A
    /// milestone added to <see cref="BountyTriggers.StreakMilestones"/> would be offered as a bounty
    /// line and never be a trigger, so never paid, and only <c>streak_7</c> is ever earned in a test.
    /// Every such list in the catalog must be here with the C# list it copies.
    /// </summary>
    private static readonly Dictionary<string, IReadOnlyList<int>> NumberCopies = new(StringComparer.Ordinal)
    {
        ["bsk.v_reward_trigger"] = BountyTriggers.StreakMilestones,
    };

    [Fact]
    public async Task Every_list_of_numbers_the_schema_copies_from_the_kernel_matches_it()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync(Ct);
        var definitions = (await connection.QueryAsync<(string Object, string Text)>(new CommandDefinition(
            """
            SELECT schemaname || '.' || viewname AS object, pg_get_viewdef((schemaname || '.' || viewname)::regclass, true) AS text
            FROM pg_views WHERE schemaname LIKE 'bsk%'
            UNION ALL
            SELECT n.nspname || '.' || p.proname, pg_get_functiondef(p.oid)
            FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE p.prokind IN ('f', 'p') AND n.nspname LIKE 'bsk%'
              AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.objid = p.oid AND d.deptype = 'e');
            """,
            cancellationToken: Ct))).AsList();

        var found = definitions
            .SelectMany(d => NumberList().Matches(d.Text).Select(m => (
                d.Object,
                Values: Regex.Matches(m.Groups["values"].Value, @"\d+").Select(n => int.Parse(n.Value, System.Globalization.CultureInfo.InvariantCulture)).ToList())))
            .ToList();

        var unlisted = found.Select(f => f.Object).Distinct().Except(NumberCopies.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        Assert.True(unlisted.Count == 0, "A list of numbers the schema copies isn't compared with the kernel; add it to NumberCopies: " + string.Join("; ", unlisted));
        var gone = NumberCopies.Keys.Except(found.Select(f => f.Object), StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        Assert.True(gone.Count == 0, "No longer copies a list of numbers; take its case out of NumberCopies: " + string.Join("; ", gone));
        Assert.All(found, f => Assert.Equal(NumberCopies[f.Object], f.Values));

        // The regex reads a list of two numbers or more, however Postgres spaces it, and not one row of several columns.
        Assert.Equal("(7), (30), (100)", NumberList().Match("CROSS JOIN ( VALUES (7), (30), (100)) n(n)").Groups["values"].Value);
        Assert.Matches(NumberList(), "(VALUES (7),(30))");
        Assert.DoesNotMatch(NumberList(), "VALUES (7, 30)");
        Assert.DoesNotMatch(NumberList(), "VALUES ('a'::text), ('b'::text)");
    }

    [GeneratedRegex(@"VALUES\s*(?<values>\(\d+\)(?:\s*,\s*\(\d+\))+)")]
    private static partial Regex NumberList();

    // The lists the doors read hold every constant once, so a new type or kind reaches them all
    // (code review CR41).
    [Fact]
    public void The_type_and_kind_lists_hold_every_constant()
    {
        Assert.Equal(Constants(typeof(SubjectTypes)), new SortedSet<string>(SubjectTypes.All, StringComparer.Ordinal));
        Assert.Equal(SubjectTypes.All.Count, SubjectTypes.All.Distinct().Count());
        Assert.Equal(Constants(typeof(EventKinds)), new SortedSet<string>(EventKinds.All, StringComparer.Ordinal));
        Assert.Equal(EventKinds.All.Count, EventKinds.All.Distinct().Count());
        Assert.All(SubjectTypes.All, type => Assert.Contains(type, LifeOs.Api.Mcp.Tools.ItemTools.TypeHelp));
    }

    /// <summary>The values a column's CHECK constraint allows, from <c>column IN (...)</c>.</summary>
    private async Task<SortedSet<string>> AllowedAsync(NpgsqlConnection connection, string table, string column)
    {
        var definitions = await connection.QueryAsync<string>(new CommandDefinition(
            """
            SELECT pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conrelid = @table::regclass AND contype = 'c';
            """,
            new { table }, cancellationToken: Ct));
        var check = Assert.Single(definitions, d => Regex.IsMatch(d, $@"^CHECK \(\({column} = ANY"));
        return new SortedSet<string>(Quoted().Matches(check).Select(m => m.Groups[1].Value), StringComparer.Ordinal);
    }

    private static SortedSet<string> Constants(Type type) => new(
        type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!),
        StringComparer.Ordinal);

    [GeneratedRegex(@"'([^']+)'::text")]
    private static partial Regex Quoted();

    private async Task<string> SnapshotAsync()
    {
        // A database of its own, so no test's rows or temporary objects reach the snapshot.
        await using var database = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(Ct);

        var latest = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT max(version) FROM public.schema_migrations;", cancellationToken: Ct));
        var text = new StringBuilder();
        text.Append($"""
            -- The LifeOS schema as migrations 0001 to {latest:0000} leave it. GENERATED: don't edit it.
            -- Change the schema with a new migration in db/migrations, then run
            -- ./scripts/update-schema.ps1 to regenerate this file. CI fails while it is stale.
            --
            -- Read this to see what a view or function is now; read the migrations for why.

            """);

        foreach (var schema in await QueryAsync<string>(connection, $"""
            SELECT nspname FROM pg_namespace WHERE nspname LIKE 'bsk%' ORDER BY nspname;
            """))
        {
            text.Append($"\nCREATE SCHEMA {schema};\n");
        }

        text.Append("\n-- ---------------------------------------------------------------- tables\n");
        foreach (var (oid, name) in await QueryAsync<(long, string)>(connection, $"""
            SELECT c.oid::int8, quote_ident(n.nspname) || '.' || quote_ident(c.relname)
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('r', 'p') AND {OurSchemas("n.nspname")}
            ORDER BY n.nspname, c.relname;
            """))
        {
            var lines = new List<string>();
            lines.AddRange(await QueryAsync<string>(connection, """
                SELECT '    ' || quote_ident(a.attname) || ' ' || format_type(a.atttypid, a.atttypmod)
                       || CASE WHEN a.attnotnull THEN ' NOT NULL' ELSE '' END
                       || coalesce(' DEFAULT ' || pg_get_expr(d.adbin, d.adrelid), '')
                FROM pg_attribute a
                LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum
                WHERE a.attrelid = @oid::oid AND a.attnum > 0 AND NOT a.attisdropped
                ORDER BY a.attnum;
                """, new { oid }));
            lines.AddRange(await QueryAsync<string>(connection, """
                SELECT '    CONSTRAINT ' || quote_ident(conname) || ' ' || pg_get_constraintdef(oid)
                FROM pg_constraint
                WHERE conrelid = @oid::oid
                ORDER BY conname;
                """, new { oid }));
            text.Append($"\n{Comment(await DescriptionAsync(connection, oid, "pg_class"))}CREATE TABLE {name} (\n");
            text.Append(string.Join(",\n", lines)).Append("\n);\n");
        }

        text.Append("\n-- ---------------------------------------------------------------- indexes\n\n");
        foreach (var index in await QueryAsync<string>(connection, $"""
            SELECT pg_get_indexdef(i.indexrelid) || ';'
            FROM pg_index i
            JOIN pg_class t ON t.oid = i.indrelid
            JOIN pg_class x ON x.oid = i.indexrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE {OurSchemas("n.nspname")}
              AND NOT EXISTS (SELECT 1 FROM pg_constraint c WHERE c.conindid = i.indexrelid)
            ORDER BY n.nspname, t.relname, x.relname;
            """))
        {
            text.Append(index).Append('\n');
        }

        text.Append("\n-- ---------------------------------------------------------------- views\n");
        foreach (var (oid, name, kind) in await QueryAsync<(long, string, string)>(connection, $"""
            SELECT c.oid::int8, quote_ident(n.nspname) || '.' || quote_ident(c.relname), c.relkind::text
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('v', 'm') AND {OurSchemas("n.nspname")}
            ORDER BY n.nspname, c.relname;
            """))
        {
            var definition = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT pg_get_viewdef(@oid::oid, true);", new { oid }, cancellationToken: Ct));
            var create = kind == "m" ? "CREATE MATERIALIZED VIEW" : "CREATE VIEW";
            text.Append($"\n{Comment(await DescriptionAsync(connection, oid, "pg_class"))}{create} {name} AS\n{definition!.TrimEnd()}\n");
        }

        text.Append("\n-- ---------------------------------------------------------------- functions\n");
        foreach (var (oid, definition) in await QueryAsync<(long, string)>(connection, $"""
            SELECT p.oid::int8, pg_get_functiondef(p.oid)
            FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE p.prokind IN ('f', 'p') AND {OurSchemas("n.nspname")}
              AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.objid = p.oid AND d.deptype = 'e')
            ORDER BY n.nspname, p.proname, pg_get_function_identity_arguments(p.oid);
            """))
        {
            text.Append($"\n{Comment(await DescriptionAsync(connection, oid, "pg_proc"))}{definition.TrimEnd()};\n");
        }

        var triggers = await QueryAsync<string>(connection, $"""
            SELECT pg_get_triggerdef(t.oid) || ';'
            FROM pg_trigger t
            JOIN pg_class c ON c.oid = t.tgrelid
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE NOT t.tgisinternal AND {OurSchemas("n.nspname")}
            ORDER BY n.nspname, c.relname, t.tgname;
            """);
        if (triggers.Count > 0)
        {
            text.Append("\n-- ---------------------------------------------------------------- triggers\n\n");
            foreach (var trigger in triggers)
            {
                text.Append(trigger).Append('\n');
            }
        }

        return Normalize(text.ToString());
    }

    /// <summary>The schemas the migrations make, and <c>public</c> for their history table.</summary>
    private static string OurSchemas(string column)
        => $"({column} IN ('public') OR {column} LIKE 'bsk%')";

    private async Task<string?> DescriptionAsync(NpgsqlConnection connection, long oid, string catalog)
        => await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            $"SELECT obj_description(@oid::oid, '{catalog}');", new { oid }, cancellationToken: Ct));

    /// <summary>An object's COMMENT, as SQL comment lines above it.</summary>
    private static string Comment(string? description)
        => string.IsNullOrWhiteSpace(description)
            ? ""
            : string.Concat(description.Replace("\r\n", "\n").Trim().Split('\n').Select(line => $"-- {line}".TrimEnd() + "\n"));

    private async Task<List<T>> QueryAsync<T>(NpgsqlConnection connection, string sql, object? parameters = null)
        => [.. await connection.QueryAsync<T>(new CommandDefinition(sql, parameters, cancellationToken: Ct))];

    private static string Normalize(string text) => text.Replace("\r\n", "\n").TrimEnd() + "\n";
}
