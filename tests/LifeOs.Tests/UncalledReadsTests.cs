using System.Text.RegularExpressions;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR214 (fifth review R23, in part): a read on one of the API's readers that nothing
/// calls is taken out. <c>SubjectReader</c> held four (the Browse tree's counts, a list by type, an
/// item's concerning events and every Appointment), left behind as their endpoints moved to other
/// reads, in the file every feature edits; one of them read every Appointment with no bound. This
/// finds a public method declared under <c>src/LifeOs.Api/Read</c> or in one of Contracts' readers
/// whose name appears nowhere else in the product's code (the Pilot has readers of its own).
/// <para>
/// It goes by name, so a method that shares its name with a called one isn't found: it is a net
/// for the plain case, a read whose last caller went.
/// </para>
/// </summary>
public sealed partial class UncalledReadsTests
{
    private static readonly string Source = Path.Combine(RepoRoot.Path, "src");

    [Fact]
    public void Every_read_on_the_APIs_readers_has_a_caller()
    {
        var files = Directory.EnumerateFiles(Source, "*.cs", SearchOption.AllDirectories)
            .Select(f => (Path: Path.GetRelativePath(Source, f).Replace('\\', '/'), Text: File.ReadAllText(f)))
            .Where(f => !f.Path.Contains("/obj/", StringComparison.Ordinal)
                && !f.Path.Contains("/bin/", StringComparison.Ordinal)
                && !f.Path.StartsWith("LifeOs.Pilot/", StringComparison.Ordinal))
            .ToList();
        var readers = files
            .Where(f => f.Path.StartsWith("LifeOs.Api/Read/", StringComparison.Ordinal)
                || (f.Path.StartsWith("LifeOs.Contracts/", StringComparison.Ordinal)
                    && f.Path.EndsWith("Reader.cs", StringComparison.Ordinal)))
            .ToList();
        Assert.Contains(readers, f => f.Path == "LifeOs.Api/Read/SubjectReader.cs");

        var uncalled = new SortedSet<string>(StringComparer.Ordinal);
        var declared = 0;
        foreach (var reader in readers)
        {
            foreach (var name in PublicMethod().Matches(reader.Text).Select(m => m.Groups["name"].Value).Distinct())
            {
                declared++;
                var uses = new Regex($@"\b{Regex.Escape(name)}\b");
                if (files.Sum(f => uses.Matches(f.Text).Count) < 2)
                {
                    uncalled.Add($"{reader.Path} {name}");
                }
            }
        }

        Assert.True(declared > 100, $"The scan found only {declared} reads; its pattern no longer matches the readers.");
        Assert.Empty(uncalled);
    }

    [Fact]
    public void The_scan_reads_a_method_s_name()
    {
        const string source = """
                public async Task<IReadOnlyList<Row>> GetRowsAsync(
                    Guid id, CancellationToken cancellationToken = default)
                public static string Describe(Row row) => row.Name;
                private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
                public sealed class RowReader(NpgsqlDataSource dataSource)
            """;
        Assert.Equal(["GetRowsAsync", "Describe"], PublicMethod().Matches(source).Select(m => m.Groups["name"].Value));
    }

    // A public method's declaration: its modifiers, a return type, its name and the opening
    // parenthesis. A type's own declaration (class, record, struct) has no return type before its name.
    [GeneratedRegex(@"(?m)^\s*public\s+(?:static\s+|async\s+|override\s+)*(?!sealed\b|class\b|record\b|readonly\b|struct\b|enum\b|interface\b|const\b)[\w<>\[\]?,.() ]+?\s(?<name>[A-Z]\w*)\s*\(")]
    private static partial Regex PublicMethod();
}
