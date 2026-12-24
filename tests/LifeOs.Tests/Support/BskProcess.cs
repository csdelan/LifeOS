using System.Diagnostics;

namespace LifeOs.Tests;

/// <summary>
/// <c>bsk</c> run as its own program, for what happens before a verb does: a test that parses and
/// invokes in process skips <c>Program.cs</c>.
/// </summary>
internal static class BskProcess
{
    /// <summary>Runs <c>bsk</c> with no connection string in its environment.</summary>
    public static async Task<(int Exit, string Out, string Error)> RunAsync(IEnumerable<string> args, CancellationToken ct)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in args.Prepend(Build()))
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment.Remove("BSK_CONNECTION_STRING");
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(ct);
        var error = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        return (process.ExitCode, await output, await error);
    }

    /// <summary>
    /// bsk.dll in its own build output, built alongside these tests (same configuration and
    /// framework): the copy beside the test binaries runs with the tests' dependencies, not its own.
    /// </summary>
    private static string Build()
    {
        var framework = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var path = Path.Combine(RepoRoot.Path, "src", "LifeOs.Cli", "bin", framework.Parent!.Name, framework.Name, "bsk.dll");
        Assert.True(File.Exists(path), $"No bsk build at {path}.");
        return path;
    }
}
