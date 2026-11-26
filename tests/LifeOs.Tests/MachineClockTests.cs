using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR194: a day is the home zone's, from <c>IHomeCalendar</c> or <c>bsk.home_today()</c>,
/// and now is the kernel's <c>IClock</c>, which a <c>TestClock</c> moves (AGENTS.md, Time and
/// dates). <see cref="HomeZoneDateTests"/> holds the SQL to that; nothing held the C#, so a
/// <c>DateTime.Now</c> or <c>TimeZoneInfo.Local</c> could enter the kernel or the API and write the
/// PC's day, or the real clock's, with every test green. This scans every C# file under
/// <c>src/</c> for the machine's clock and zone. The files that read one are listed with how many
/// times and why; a new one fails, and so does a listed file that reads it more often or less.
/// A conversion to the machine's zone (<c>ToLocalTime()</c>, <c>LocalDateTime</c>,
/// <c>DateTimeKind.Local</c>) counts too (code review CR209): it names no clock, so the scan
/// missed it, and the same call in the kernel or the API would have dated a day by the server's zone.
/// </summary>
public sealed partial class MachineClockTests
{
    /// <summary>The files that read the machine's clock or zone, how many times, and why.</summary>
    private static readonly Dictionary<string, (int Count, string Why)> Allowed = new(StringComparer.Ordinal)
    {
        ["LifeOs.Infrastructure/SystemClock.cs"] = (1, "the kernel's IClock itself"),
        ["LifeOs.Infrastructure/Integrations/OuraHttpClient.cs"] = (1, "Retry-After as a date is compared with the real clock, not the kernel's"),
        ["LifeOs.Cli/Commands/DomainsSimulateCommand.cs"] = (2, "the simulator plays made-up days from the PC's today and writes nothing"),
        ["LifeOs.Cli/Commands/FoodCommand.cs"] = (2, "--at refuses a time in the future, and a running fast prints its time so far; the parser is to move to IClock (P3)"),
        ["LifeOs.Cli/Commands/LedgerCommand.cs"] = (5, "bsk ledger reads days in the machine's zone unless --tz says (nightly review 2026-11-24, CLI #9)"),
        ["LifeOs.Cli/Commands/OuraCommand.cs"] = (1, "bsk oura prints a workout's clock time in the terminal's zone, not the home zone; display only (nightly review 2026-11-26, CLI #8)"),
        ["LifeOs.Cli/Commands/RewardOutput.cs"] = (1, "a ledger line's stamp prints in the terminal's zone, as bsk ledger's days do; display only (nightly review 2026-11-26, CLI #8)"),
        ["LifeOs.Pilot/Controls/DateField.cs"] = (3, "a date box's starting value on the PC's clock; what it writes is the typed date"),
        ["LifeOs.Pilot/Controls/RunningTimerIndicator.cs"] = (1, "the running timer counts up on screen"),
        ["LifeOs.Pilot/Controls/TaskTimerBar.cs"] = (1, "the running timer counts up on screen"),
        ["LifeOs.Pilot/Views/TasksView.cs"] = (1, "the running timer counts up on screen"),
        ["LifeOs.Pilot/Views/DashboardView.cs"] = (1, "the time the dashboard last refreshed"),
        ["LifeOs.Pilot/Shell/Ui.cs"] = (1, "Ui.PcToday, a prompt's starting value only; the Pilot's today is the database's (CR199)"),
    };

    [Fact]
    public void Only_the_listed_files_read_the_machines_clock_or_zone()
    {
        var found = Sources()
            .Select(f => (f.Path, Count: MachineClock().Matches(Code(f.Text)).Count))
            .Where(f => f.Count > 0)
            .ToDictionary(f => f.Path, f => f.Count, StringComparer.Ordinal);

        var wrong = found
            .Where(f => !Allowed.TryGetValue(f.Key, out var allowed) || allowed.Count != f.Value)
            .Select(f => Allowed.TryGetValue(f.Key, out var allowed)
                ? $"{f.Key}: {f.Value}, listed as {allowed.Count}"
                : $"{f.Key}: {f.Value}, not listed")
            .Concat(Allowed.Keys.Where(k => !found.ContainsKey(k)).Select(k => $"{k}: none now, take it off the list"))
            .ToList();

        Assert.True(wrong.Count == 0,
            "Take the day from IHomeCalendar and now from IClock, or list the file with why:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void The_scan_tells_the_machines_clock_from_the_kernels()
    {
        Assert.Equal(5, MachineClock().Matches(
            "DateTime.Now; DateTime.Today; DateTimeOffset.Now; DateTime.UtcNow; TimeZoneInfo.Local.Id").Count);
        // Code review CR209: the ways to the machine's zone that name no clock.
        Assert.Equal(4, MachineClock().Matches(
            "at.ToLocalTime(); at.LocalDateTime; DateTimeKind.Local; TimeZoneInfo.ConvertTime(at, TimeZoneInfo.Local)").Count);
        Assert.Empty(MachineClock().Matches("clock.UtcNow; calendar.TodayAsync(); DateTime.Nowhere; x.ToLocalTimeline(); x.LocalDateTimes"));
        Assert.Empty(MachineClock().Matches(Code("// DateTime.Now in a comment\n/// <c>DateTime.Today</c>")));
        Assert.Contains(Sources(), f => f.Path == "LifeOs.Application/Subjects/StatusService.cs");
    }

    /// <summary>
    /// Code review CR199 (R28): the Pilot passed the PC's date to <c>bsk adhere --on</c>, so on a PC
    /// east of Pacific a check-off went to the wrong day of an append-only log. Its today is now the
    /// database's (<c>SubjectReader.GetHomeToday</c>); the PC's date, <c>Ui.PcToday</c>, may only
    /// start a prompt Chris confirms, in the files listed here.
    /// </summary>
    [Fact]
    public void The_Pilot_uses_the_PCs_date_only_to_start_a_prompt()
    {
        string[] prompts = ["LifeOs.Pilot/Controls/DetailPane.cs"];
        var found = Sources()
            .Where(f => f.Path.StartsWith("LifeOs.Pilot/", StringComparison.Ordinal) && f.Path != "LifeOs.Pilot/Shell/Ui.cs")
            .Where(f => Code(f.Text).Contains("Ui.PcToday", StringComparison.Ordinal))
            .Select(f => f.Path)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(prompts, found);
    }

    // The machine's clock: DateTime.Now, Today and UtcNow, DateTimeOffset.Now and UtcNow, and its zone,
    // by name (TimeZoneInfo.Local, DateTimeKind.Local) or by a conversion to it (ToLocalTime, LocalDateTime).
    [GeneratedRegex(@"\b(?:DateTime\.(?:Now|Today|UtcNow)|DateTimeOffset\.(?:Now|UtcNow)|TimeZoneInfo\.Local|DateTimeKind\.Local)\b|\.(?:ToLocalTime\(|LocalDateTime\b)")]
    private static partial Regex MachineClock();

    /// <summary>The source without its comment lines, so a comment can name what it doesn't use.</summary>
    private static string Code(string text)
        => string.Join('\n', text.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    private static List<(string Path, string Text)> Sources([CallerFilePath] string thisFile = "")
    {
        var src = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src"));
        return Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(src, f).Replace('\\', '/'))
            .Where(p => !p.Contains("/obj/", StringComparison.Ordinal) && !p.Contains("/bin/", StringComparison.Ordinal))
            .Select(p => (p, File.ReadAllText(Path.Combine(src, p))))
            .ToList();
    }
}
