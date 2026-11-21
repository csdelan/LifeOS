namespace LifeOs.Pilot.Cli;

/// <summary>
/// Command lines for <c>bsk</c> that carry free text. Text after <c>--</c> is never read as an
/// option, so a capture of "--help" is saved rather than printing help (code review CR172).
/// </summary>
public static class BskArgs
{
    /// <summary>The arguments, then <c>--</c>, then <paramref name="text"/>.</summary>
    public static string[] EndingWith(IEnumerable<string> args, string text) => [.. args, "--", text];

    /// <summary><paramref name="args"/> with <c>--json</c>, ahead of any <c>--</c>, where it's still an option.</summary>
    public static string[] WithJson(IReadOnlyList<string> args)
    {
        var at = args.ToList().IndexOf("--");
        return at < 0 ? [.. args, "--json"] : [.. args.Take(at), "--json", .. args.Skip(at)];
    }
}
