using Dapper;
using LifeOs.Cli;
using LifeOs.Pilot.Cli;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR172: a title or a capture is free text, so nothing in it may be read as part of
/// the command line. Capturing "--help" printed help and exited 0, so the Pilot took it as saved,
/// and "@Sarah call back" was read as a response file. The command lines are the Pilot's own.
/// </summary>
public sealed class BskFreeTextTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("--help")]
    [InlineData("-c:x")]
    [InlineData("@Sarah call back")]
    public async Task A_capture_keeps_its_text(string text)
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);

        var exit = await BskAsync(db, BskArgs.EndingWith(["capture"], text));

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

        var exit = await BskAsync(db, BskArgs.WithJson(BskArgs.EndingWith(["new", "Task", "--attr", "priority=Medium"], title)));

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

    private static async Task<int> BskAsync(DomainTestDatabase db, string[] args)
    {
        var at = Array.IndexOf(args, "--");
        string[] line = [.. args.Take(at), "--connection", db.ConnectionString, .. args.Skip(at)];
        var bsk = BskRoot.Create();
        var (exit, _, _) = await ConsoleCapture.RunAsync(() => bsk.Parse(line).InvokeAsync());
        return exit;
    }
}
