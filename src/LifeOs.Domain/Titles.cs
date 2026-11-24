namespace LifeOs.Domain;

/// <summary>
/// How an item's title is stored (code review CR197): trimmed, with each run of whitespace inside
/// it one space, so titles that differ only by spacing are the same title. Making an item, finding
/// one by title and renaming one all store and match the title this way.
/// </summary>
public static class Titles
{
    /// <summary><paramref name="title"/> trimmed, with each run of whitespace inside it one space.</summary>
    public static string Normalize(string title)
        => string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
