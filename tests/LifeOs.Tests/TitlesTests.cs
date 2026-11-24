using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LifeOs.Domain;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR197: making an item and renaming one each squeezed a title's whitespace with a
/// copy of their own, tied by a comment ("as SubjectService does"), so a change to one would have
/// let a renamed title differ from a made one that should match it. Both use <see cref="Titles"/>,
/// and no other file in <c>src/</c> squeezes text but the listed ones, which aren't titles.
/// </summary>
public sealed class TitlesTests
{
    /// <summary>Files that squeeze whitespace in text that isn't a title, with why.</summary>
    private static readonly Dictionary<string, string> NotTitles = new(StringComparer.Ordinal)
    {
        ["LifeOs.Domain/Titles.cs"] = "the rule itself",
        ["LifeOs.Application/Covers/CoverService.cs"] = "a cover's photographer and description, as Unsplash gives them",
        ["LifeOs.Infrastructure/Integrations/OuraHttpClient.cs"] = "Oura's error text, onto one line",
        ["LifeOs.Infrastructure/Integrations/UnsplashHttpClient.cs"] = "Unsplash's error text and alt text, onto one line",
    };

    [Theory]
    [InlineData("Run", "Run")]
    [InlineData("  Run  ", "Run")]
    [InlineData("Long \t run\n Saturday", "Long run Saturday")]
    [InlineData(" ", "")]
    public void A_title_is_trimmed_and_its_spaces_squeezed(string title, string stored)
        => Assert.Equal(stored, Titles.Normalize(title));

    [Fact]
    public void Only_titles_and_the_listed_text_squeeze_whitespace()
    {
        var src = SrcPath();
        var found = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(src, f).Replace('\\', '/'))
            .Where(p => !p.Contains("/obj/", StringComparison.Ordinal) && !p.Contains("/bin/", StringComparison.Ordinal))
            .Where(p => Squeeze.IsMatch(File.ReadAllText(Path.Combine(src, p))))
            .ToList();

        Assert.Equal(NotTitles.Keys.Order(StringComparer.Ordinal), found.Order(StringComparer.Ordinal));
    }

    // Text split on whitespace and joined with one space; a search splitting its words isn't one.
    private static readonly Regex Squeeze = new(@"string\.Join\(' ',\s*\w+\.Split\(\(char\[\]\?\)null,\s*StringSplitOptions\.RemoveEmptyEntries\)\)");

    private static string SrcPath([CallerFilePath] string thisFile = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src"));
}
