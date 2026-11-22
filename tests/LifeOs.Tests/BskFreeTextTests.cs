using System.CommandLine;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dapper;
using LifeOs.Cli;
using LifeOs.Pilot.Cli;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR172: a title or a capture is free text, so nothing in it may be read as part of
/// the command line. Capturing "--help" printed help and exited 0, so the Pilot took it as saved,
/// and "@Sarah call back" was read as a response file. The command lines are the Pilot's own.
/// CR172 fixed capture and new; rename and promote still sent the title raw, so a rename to
/// "--help" printed help and the edit went on to write the attributes (CR175). Now every verb
/// whose argument is a title or text is found from <c>bsk</c>'s own command tree, and the Pilot's
/// sources are read for a call that sends one of them raw.
/// </summary>
public sealed partial class BskFreeTextTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("--help")]
    [InlineData("@Sarah call back")]
    public async Task A_rename_keeps_its_title(string title)
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var made = await BskJsonAsync(db, BskArgs.EndingWith(["new", "Task"], $"Rename me {Guid.NewGuid():N}"));
        var urn = made["urn"]!.GetValue<string>();

        var (exit, _) = await BskAsync(db, BskArgs.EndingWith(["rename", urn], title));

        Assert.Equal(0, exit);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(title, await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT title FROM bsk.subject WHERE urn = @urn;", new { urn }, cancellationToken: Ct)));
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("@Sarah call back")]
    public async Task A_promote_keeps_its_title(string title)
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var idea = await BskJsonAsync(db, BskArgs.EndingWith(["new", "Idea"], $"Promote me {Guid.NewGuid():N}"));
        var urn = idea["urn"]!.GetValue<string>();

        var (exit, _) = await BskAsync(db, BskArgs.EndingWith(["promote", urn, "Task"], title));

        Assert.Equal(0, exit);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(1, await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT count(*) FROM bsk.subject WHERE type = 'Task' AND title = @title;", new { title }, cancellationToken: Ct)));
    }

    /// <summary>
    /// The verbs whose own argument is a title or text, from the command tree, and the Pilot's
    /// sources: a call that starts one of those verbs as a literal sends the text raw, where
    /// <see cref="BskArgs.EndingWith"/> would send it after <c>--</c>.
    /// </summary>
    [Fact]
    public void The_Pilot_sends_every_verb_that_takes_free_text_after_a_double_dash()
    {
        var freeText = BskRoot.Create().Command.Subcommands
            .Where(c => c.Arguments.Any(a => a.Name is "title" or "text"))
            .Select(c => c.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Superset(new HashSet<string> { "capture", "new", "rename", "promote" }, freeText);

        var pilot = Path.Combine(RepoRoot.Path, "src", "LifeOs.Pilot");
        var raw = Directory.EnumerateFiles(pilot, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetRelativePath(pilot, f), Line: i + 1, Text: line)))
            .SelectMany(l => LiteralVerb().Matches(l.Text).Select(m => (l.File, l.Line, Verb: m.Groups["verb"].Value)))
            .Where(c => freeText.Contains(c.Verb))
            .Select(c => $"{c.File}:{c.Line}: bsk {c.Verb} with its text raw")
            .ToList();

        Assert.Empty(raw);
        // The scan tells a raw call from one that sends its text after `--`.
        Assert.Equal("rename", LiteralVerb().Match("""_bsk.Run("rename", _urn, newTitle);""").Groups["verb"].Value);
        Assert.Equal("new", LiteralVerb().Match("""bsk.RunJson<CreatedSubject>("new", type, title);""").Groups["verb"].Value);
        Assert.DoesNotMatch(LiteralVerb(), """_bsk.Run(BskArgs.EndingWith(["rename", _urn], newTitle));""");
    }

    /// <summary>A <c>bsk</c> call whose first token is a verb written out: <c>Run("rename", ...)</c>, <c>RunJson&lt;T&gt;("new", ...)</c>.</summary>
    [GeneratedRegex("""\.Run(?:Json<[^>]*>)?\(\s*"(?<verb>[a-z-]+)"\s*[,)]""")]
    private static partial Regex LiteralVerb();

    [Theory]
    [InlineData("--help")]
    [InlineData("-c:x")]
    [InlineData("@Sarah call back")]
    public async Task A_capture_keeps_its_text(string text)
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);

        var (exit, _) = await BskAsync(db, BskArgs.EndingWith(["capture"], text));

        Assert.Equal(0, exit);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(1, await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT count(*) FROM bsk.event e JOIN bsk.artifact a ON a.id = e.artifact_id WHERE a.content = @text;",
            new { text }, cancellationToken: Ct)));
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("@Sarah call back")]
    public async Task A_new_item_keeps_its_title(string title)
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);

        var (exit, _) = await BskAsync(db, BskArgs.WithJson(BskArgs.EndingWith(["new", "Task", "--attr", "priority=Medium"], title)));

        Assert.Equal(0, exit);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal("Medium", await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT attributes->>'priority' FROM bsk.subject WHERE title = @title;", new { title }, cancellationToken: Ct)));
    }

    [Fact]
    public void Json_goes_ahead_of_the_free_text()
    {
        Assert.Equal(["new", "Task", "--json", "--", "--help"], BskArgs.WithJson(["new", "Task", "--", "--help"]));
        Assert.Equal(["tasks", "--json"], BskArgs.WithJson(["tasks"]));
    }

    /// <summary>Runs <c>bsk</c> as the Pilot does, with the connection ahead of the <c>--</c>.</summary>
    private static async Task<(int Exit, string Out)> BskAsync(DomainTestDatabase db, string[] args)
    {
        var at = Array.IndexOf(args, "--");
        string[] line = [.. args.Take(at), "--connection", db.ConnectionString, .. args.Skip(at)];
        var bsk = BskRoot.Create();
        var (exit, output, _) = await ConsoleCapture.RunAsync(() => bsk.Parse(line).InvokeAsync());
        return (exit, output);
    }

    private static async Task<JsonNode> BskJsonAsync(DomainTestDatabase db, string[] args)
    {
        var (exit, output) = await BskAsync(db, BskArgs.WithJson(args));
        Assert.Equal(0, exit);
        return JsonNode.Parse(output)!;
    }
}
