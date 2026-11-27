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

    // A line that reads, compares or declares a status.
    [GeneratedRegex(@"[Ss]tatus")]
    private static partial Regex NamesAStatus();

    // A quoted word or two as a status is written: "Active", "In progress".
    [GeneratedRegex("\"(?<word>[A-Z][a-z]+(?: [a-z]+)?)\"")]
    private static partial Regex Word();
}
