namespace LifeOs.Tests;

/// <summary>
/// A command line <c>bsk</c> can't parse gets a line saying what's wrong with it. <c>bsk check -c</c>,
/// with the connection string left out, crashed with a stack trace: <c>Program.cs</c> read the
/// option's value before anything had looked at the parse errors, and reading one that didn't
/// parse throws. Nothing here reaches a database.
/// </summary>
public sealed class BskCommandLineTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("'-c'", "-c")]
    [InlineData("'-c'", "check", "-c")]
    [InlineData("'-c'", "check", "--json", "-c")]
    [InlineData("'--connection'", "new", "Task", "Fix the gate", "--connection")]
    [InlineData("'maybe'", "check", "--json=maybe")]
    [InlineData("'chekc'", "chekc")]
    public async Task A_command_line_it_cant_parse_says_whats_wrong(string named, params string[] args)
    {
        var (exit, _, error) = await BskProcess.RunAsync(args, Ct);

        Assert.Equal(1, exit);
        Assert.Contains(named, error, StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", error, StringComparison.Ordinal);
    }
}
