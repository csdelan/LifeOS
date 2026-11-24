using System.Runtime.CompilerServices;
using LifeOs.Infrastructure.Migrations;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR193: <c>bsk migrate</c> refuses a migration whose checksum differs from the one it
/// recorded, but only against a database that already applied it, which for a pushed migration is
/// staging's migrate step after CI has passed. So an edited, renamed or deleted migration went green
/// in CI and failed the deploy. <c>db/migration-checksums.txt</c> lists every migration with its
/// checksum, and this holds the folder to it: a listed one can't change, and a new one adds its line.
/// </summary>
public sealed class MigrationChecksumTests
{
    [Fact]
    public void Every_listed_migration_is_unchanged()
    {
        var scripts = new EmbeddedMigrationSource().Load().ToDictionary(s => s.Version);

        var changed = Listed()
            .Where(l => !scripts.TryGetValue(l.Version, out var s) || s.Name != l.Name || s.Checksum != l.Checksum)
            .Select(l => scripts.TryGetValue(l.Version, out var s)
                ? $"{l.Version:0000}__{l.Name}.sql is now {s.Version:0000}__{s.Name}.sql with checksum {s.Checksum}"
                : $"{l.Version:0000}__{l.Name}.sql is gone")
            .ToList();

        Assert.True(changed.Count == 0,
            "A migration already listed changed. Add a new migration instead (AGENTS.md, Migrations):\n"
            + string.Join("\n", changed));
    }

    [Fact]
    public void Every_migration_is_listed_in_order()
    {
        var listed = Listed();
        var known = listed.Select(l => l.Version).ToHashSet();
        var missing = new EmbeddedMigrationSource().Load().Where(s => !known.Contains(s.Version)).ToList();

        Assert.True(missing.Count == 0,
            "Add these lines to the end of db/migration-checksums.txt:\n"
            + string.Join("\n", missing.Select(s => $"{s.Version:0000} {s.Name} {s.Checksum}")));
        Assert.Equal(listed.Select(l => l.Version).Order(), listed.Select(l => l.Version));
        Assert.Equal(listed.Count, known.Count);
    }

    [Fact]
    public void A_changed_migration_is_told_from_the_list()
    {
        var first = new EmbeddedMigrationSource().Load()[0];
        var edited = new MigrationScript(first.Version, first.Name, first.Sql + "\n-- an edit\n");
        var crlf = new MigrationScript(first.Version, first.Name, first.Sql.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal));

        var line = Assert.Single(Listed(), l => l.Version == first.Version);
        Assert.NotEqual(line.Checksum, edited.Checksum);
        Assert.Equal(line.Checksum, crlf.Checksum);
    }

    private static List<(long Version, string Name, string Checksum)> Listed()
    {
        var lines = File.ReadAllLines(ListPath())
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split(' '))
            .ToList();
        Assert.All(lines, parts => Assert.Equal(3, parts.Length));
        Assert.NotEmpty(lines);
        return lines.Select(p => (long.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), p[1], p[2])).ToList();
    }

    private static string ListPath([CallerFilePath] string thisFile = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "db", "migration-checksums.txt"));
}
