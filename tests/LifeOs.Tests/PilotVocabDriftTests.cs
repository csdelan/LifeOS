using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LifeOs.Domain;

namespace LifeOs.Tests;

/// <summary>
/// Invariant 9 keeps the Pilot free of a ProjectReference to the kernel, so its
/// status vocabulary is a hand-copy of <see cref="StatusVocabulary"/> in
/// <c>PilotVocab.cs</c>, kept in lockstep "by convention". This test turns that
/// convention into a red build: it parses the Pilot source and asserts every type's
/// status list matches the kernel word-for-word. We read the source file rather than
/// reference the assembly because the Pilot is a Windows-only WinForms exe and its
/// vocab is <c>internal</c> — a reference would drag WinForms into the test suite and
/// pin it to a windows target for one comparison.
/// </summary>
public sealed class PilotVocabDriftTests
{
    private static readonly Regex EntryPattern =
        new(@"\[(\w+)\]\s*=\s*\[([^\]]*)\]", RegexOptions.Compiled);

    [Fact]
    public void Pilot_status_vocabulary_matches_the_kernel_word_for_word()
    {
        var pilot = ParsePilotStatusByType();

        // Sanity: if the parser found nothing, the source shape changed — fail loudly
        // rather than pass a vacuous comparison.
        Assert.NotEmpty(pilot);

        var kernelTypes = StatusVocabulary.StatusBearingTypes;

        Assert.Equal(
            kernelTypes.OrderBy(t => t, StringComparer.Ordinal),
            pilot.Keys.OrderBy(t => t, StringComparer.Ordinal));

        foreach (var type in kernelTypes)
        {
            // Exact spelling and order: the Pilot's status folding relies on the
            // documented casing, and the default status is the first list item.
            Assert.Equal(StatusVocabulary.For(type), pilot[type]);
        }
    }

    /// <summary>
    /// The rest of the Pilot's copies (code review CR141). The kernel learned a Goal under a Goal
    /// (focus plan G2) and the Pilot's parent map didn't, so its New dialog never offered a
    /// sub-goal; nothing compared the map, the terminal words or Drop's statuses. <c>PilotVocab.cs</c>
    /// is compiled into this assembly, so these compare its answers with the kernel's directly.
    /// </summary>
    [Fact]
    public void Pilot_parent_map_matches_the_kernel_for_every_pair_of_types()
    {
        var pairs = SubjectTypes.All.SelectMany(child => SubjectTypes.All.Select(parent => (child, parent)));

        Assert.Empty(pairs
            .Where(p => LifeOs.Pilot.Shell.PilotVocab.InferChildRelation(p.child, p.parent) != ParentChildRelations.Infer(p.child, p.parent))
            .Select(p => $"{p.child} under {p.parent}: Pilot {LifeOs.Pilot.Shell.PilotVocab.InferChildRelation(p.child, p.parent) ?? "none"}, kernel {ParentChildRelations.Infer(p.child, p.parent) ?? "none"}"));
    }

    [Fact]
    public void Pilot_drop_status_matches_the_kernel_for_every_type()
    {
        Assert.Empty(SubjectTypes.All
            .Where(t => LifeOs.Pilot.Shell.PilotVocab.DismissStatusFor(t) != StatusVocabulary.DismissStatusFor(t))
            .Select(t => $"{t}: Pilot '{LifeOs.Pilot.Shell.PilotVocab.DismissStatusFor(t)}', kernel '{StatusVocabulary.DismissStatusFor(t)}'"));
    }

    [Fact]
    public void Pilot_terminal_words_match_the_kernel()
    {
        // Every status any type has, and the legacy words the kernel's set also carries.
        var words = SubjectTypes.All.SelectMany(StatusVocabulary.For)
            .Concat(["done", "dropped", "archived", "superseded", "active", "open", "", "  "])
            .Distinct(StringComparer.OrdinalIgnoreCase);

        Assert.Empty(words
            .Where(w => LifeOs.Pilot.Shell.PilotVocab.IsTerminal(w) != StatusVocabulary.IsTerminal(w))
            .Select(w => $"'{w}': Pilot {LifeOs.Pilot.Shell.PilotVocab.IsTerminal(w)}, kernel {StatusVocabulary.IsTerminal(w)}"));
    }

    /// <summary>
    /// The last of the Pilot's copies (code review CR196, R30): the roles a Person can have on an
    /// item, the alignment edges, and the types its New offers, which may leave some out (it has no
    /// form for a Constraint, a Season or a Reward) but never offer one the kernel won't make.
    /// </summary>
    [Fact]
    public void Pilot_roles_relations_and_creatable_types_match_the_kernel()
    {
        Assert.Equal(PersonRoles.All, LifeOs.Pilot.Shell.PilotVocab.PersonRoles);
        Assert.Equal(SubjectRelations.All, LifeOs.Pilot.Shell.PilotVocab.AlignmentRelations);
        Assert.Empty(LifeOs.Pilot.Shell.PilotVocab.CreatableTypes.Except(SubjectTypes.Creatable, StringComparer.Ordinal));
        Assert.Equal(
            LifeOs.Pilot.Shell.PilotVocab.CreatableTypes.Length,
            LifeOs.Pilot.Shell.PilotVocab.CreatableTypes.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    /// Code review CR210: the words the Pilot copies outside <c>PilotVocab.cs</c>. Its timer bar
    /// compares a timer's state with three constants of its own (<c>TimerFormat</c>), and its
    /// habit and timer buttons pass a result or an action to <c>bsk</c> as a literal. A state the
    /// kernel renamed would leave the bar showing a running timer as stopped, and a renamed result
    /// would make every check-off a refusal, with nothing failing here.
    /// </summary>
    [Fact]
    public void Pilot_timer_states_and_the_words_its_buttons_send_are_the_kernels()
    {
        var timerFormat = File.ReadAllText(PilotPath("Shell", "TimerFormat.cs"));
        var states = Regex.Matches(timerFormat, @"public const string (\w+) = ""(\w+)"";")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);
        var kernelStates = typeof(TimerStates).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .ToDictionary(f => f.Name, f => (string)f.GetRawConstantValue()!, StringComparer.Ordinal);
        Assert.Equal(kernelStates.OrderBy(p => p.Key, StringComparer.Ordinal), states.OrderBy(p => p.Key, StringComparer.Ordinal));

        var results = Sent(@"\bAdhere(?:Button)?\((?:\w+, )?""(\w+)""\)", "Views/DashboardView.cs", "Views/HabitsView.cs");
        Assert.Equal(6, results.Count);
        Assert.Equal(AdherenceResults.All.Order(StringComparer.Ordinal), results.Distinct().Order(StringComparer.Ordinal));

        // `complete` is bsk timer's own verb (stop and mark Completed), not a timer action.
        var actions = Sent(@"\bRun\(""(\w+)""\)", "Controls/TaskTimerBar.cs", "Controls/RunningTimerIndicator.cs");
        Assert.Equal(7, actions.Count);
        Assert.Equal(
            TimerActions.All.Append("complete").Order(StringComparer.Ordinal),
            actions.Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>The literal each call matching <paramref name="call"/> passes, in the Pilot files named.</summary>
    private static List<string> Sent(string call, params string[] files)
        => files
            .SelectMany(f => Regex.Matches(File.ReadAllText(PilotPath(f.Split('/'))), call).Select(m => m.Groups[1].Value))
            .ToList();

    private static string PilotPath(params string[] parts)
        => Path.Combine([Path.GetDirectoryName(Path.GetDirectoryName(PilotVocabPath()))!, .. parts]);

    private static Dictionary<string, string[]> ParsePilotStatusByType()
    {
        var source = File.ReadAllText(PilotVocabPath());

        // Restrict to the StatusByType dictionary so no other `[Key] = [...]` shape
        // could be picked up.
        var start = source.IndexOf("StatusByType", StringComparison.Ordinal);
        Assert.True(start >= 0, "Could not find StatusByType in PilotVocab.cs.");
        var end = source.IndexOf("};", start, StringComparison.Ordinal);
        Assert.True(end > start, "Could not find the end of StatusByType in PilotVocab.cs.");
        var block = source[start..end];

        var map = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (Match entry in EntryPattern.Matches(block))
        {
            var type = entry.Groups[1].Value;
            var statuses = entry.Groups[2].Value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => s.Trim('"'))
                .ToArray();
            map[type] = statuses;
        }

        return map;
    }

    private static string PilotVocabPath([CallerFilePath] string thisFile = "")
    {
        // tests/LifeOs.Tests/PilotVocabDriftTests.cs → repo root → the Pilot source.
        var testsDir = Path.GetDirectoryName(thisFile)!;
        var repoRoot = Path.GetFullPath(Path.Combine(testsDir, "..", ".."));
        return Path.Combine(repoRoot, "src", "LifeOs.Pilot", "Shell", "PilotVocab.cs");
    }
}
