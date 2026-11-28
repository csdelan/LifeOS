using System.Text.RegularExpressions;
using LifeOs.Domain;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR215: a status word the code compares against is one the vocabulary still has.
/// Focus's In progress section, the snapshot's Active Goals, an agent's job queue and a few kernel
/// rules name a status as a string ("In progress", "Active", "Waiting", "Not started",
/// "Completed", "Cancelled"), beside <see cref="StatusVocabulary"/>, which nothing tied them to: a
/// status renamed there would leave each of them matching nothing, so Focus would show no Task in
/// progress and say nothing. This reads every line of the kernel, the API, Contracts and
/// <c>bsk</c> that names a status and holds a quoted word, and wants the word in the vocabulary of
/// some type, or listed here with what it is. The Pilot's copies have a check of their own
/// (<c>PilotVocabDriftTests</c>).
/// </summary>
public sealed partial class StatusLiteralTests
{
    private static readonly string Source = Path.Combine(RepoRoot.Path, "src");

    /// <summary>Quoted words on a line that names a status which aren't statuses, each with what it is.</summary>
    private static readonly Dictionary<string, string> NotAStatus = new(StringComparer.Ordinal)
    {
        ["Status changes"] = "The label of a review recap's section (ReviewReader).",
        ["Completed late"] = "What bsk review prints for a review completed after its day; no status is stored as it.",
        ["Archived"] = "What a lapsed focus says of a Goal that was archived (Focus.LapsedAs): archiving isn't a status.",
    };

    [Fact]
    public void Every_status_word_the_code_names_is_in_the_vocabulary()
    {
        var vocabulary = StatusVocabulary.StatusBearingTypes
            .SelectMany(StatusVocabulary.For)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("In progress", vocabulary);

        var named = new SortedSet<string>(StringComparer.Ordinal);
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Source, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(Source, file).Replace('\\', '/');
            if (relative.Contains("/obj/", StringComparison.Ordinal) || relative.Contains("/bin/", StringComparison.Ordinal)
                || relative.StartsWith("LifeOs.Pilot/", StringComparison.Ordinal)
                || relative == "LifeOs.Domain/StatusVocabulary.cs")
            {
                continue;
            }

            foreach (var line in File.ReadLines(file).Where(l => NamesAStatus().IsMatch(l) && !l.TrimStart().StartsWith("//", StringComparison.Ordinal)))
            {
                foreach (var word in Word().Matches(line).Select(m => m.Groups["word"].Value))
                {
                    named.Add(word);
                    if (!vocabulary.Contains(word) && !NotAStatus.ContainsKey(word))
                    {
                        unknown.Add($"{relative}: \"{word}\"");
                    }
                }
            }
        }

        // The words the review found, so the scan can't pass by finding nothing.
        Assert.Superset(new SortedSet<string>(["Active", "Cancelled", "Completed", "In progress", "Not started"], StringComparer.Ordinal), named);
        Assert.Empty(unknown);
        Assert.DoesNotContain(NotAStatus.Keys, w => !named.Contains(w));
    }

    /// <summary>
    /// Code review CR220: the same for the database. A view or a function compares a status with
    /// a word of its own (<c>lower(btrim(c.status)) = 'completed'</c> in <c>v_reward_trigger</c>,
    /// <c>'established'</c>, <c>'planned'</c>, a series' <c>'missed'</c> and <c>'cancelled'</c>
    /// counts, an Appointment's default <c>'Scheduled'</c>), and the scan above reads only C#. A
    /// status renamed in the vocabulary would leave a completion paying nothing, with every test
    /// passing. This reads the schema as the migrations leave it (<c>db/schema/current.sql</c>,
    /// which <c>SchemaSnapshotTests</c> keeps current) and wants each word a status is compared
    /// with, or defaults to, in the vocabulary, in any case. The lists
    /// (<c>status = ANY (ARRAY[...])</c>) have their own check there.
    /// </summary>
    [Fact]
    public void Every_status_word_a_view_or_function_compares_against_is_in_the_vocabulary()
    {
        var vocabulary = StatusVocabulary.StatusBearingTypes
            .SelectMany(StatusVocabulary.For)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var schema = File.ReadAllText(Path.Combine(RepoRoot.Path, "db", "schema", "current.sql"));

        var named = ComparedInSql().Matches(schema).Concat(DefaultInSql().Matches(schema))
            .Select(m => m.Groups["word"].Value)
            .ToHashSet(StringComparer.Ordinal);

        // The words the review found, so the scan can't pass by finding nothing.
        Assert.Superset(
            new HashSet<string>(["completed", "established", "planned", "missed", "cancelled", "Scheduled"], StringComparer.Ordinal),
            named);
        Assert.Empty(named.Where(word => !vocabulary.Contains(word)).Order(StringComparer.Ordinal));
    }

    // A status compared with a word: `lower(btrim(c.status)) = 'completed'::text`,
    // `lower(e.payload ->> 'status'::text) = 'completed'::text`, `... <> 'planned'::text`.
    [GeneratedRegex(@"status\b[^=<>;]{0,40}(?:=|<>)\s*'(?<word>[A-Za-z][A-Za-z ]*)'::text")]
    private static partial Regex ComparedInSql();

    // A status that defaults to a word: `COALESCE(scs.status, 'Scheduled'::text)`.
    [GeneratedRegex(@"COALESCE\([\w.]*status,\s*'(?<word>[A-Za-z][A-Za-z ]*)'::text\)")]
    private static partial Regex DefaultInSql();

    // A line that reads, compares or declares a status.
    [GeneratedRegex(@"[Ss]tatus")]
    private static partial Regex NamesAStatus();

    // A quoted word or two as a status is written: "Active", "In progress".
    [GeneratedRegex("\"(?<word>[A-Z][a-z]+(?: [a-z]+)?)\"")]
    private static partial Regex Word();
}
