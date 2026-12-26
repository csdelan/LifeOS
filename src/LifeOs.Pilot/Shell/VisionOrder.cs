namespace LifeOs.Pilot.Shell;

/// <summary>
/// Which of Vision's two lists Move up and Move down act on, and the order they make (code review
/// CR230). A button's click takes the focus from both lists, and each kept its selection, so once an
/// Identity Statement had been picked, moving a Goal renumbered the Identity Statements instead.
/// The list picked last is the one moved, and the lists change only once the write has landed.
/// Kept free of WinForms so tests can compile it.
/// </summary>
internal sealed class VisionOrder
{
    public enum Column
    {
        Who,
        Where,
    }

    /// <summary>The list the last pick was in, or null before one.</summary>
    public Column? Picked { get; private set; }

    /// <summary>A list's selection changed to <paramref name="index"/>; -1, when it's cleared, is no pick.</summary>
    public void Pick(Column column, int index)
    {
        if (index >= 0)
        {
            Picked = column;
        }
    }

    /// <summary>
    /// <paramref name="items"/> with the one at <paramref name="index"/> moved by
    /// <paramref name="delta"/>, as a new list, or null when nothing is picked or it's at the end.
    /// </summary>
    public static List<T>? Moved<T>(IReadOnlyList<T> items, int index, int delta)
    {
        var target = index + delta;
        if (index < 0 || index >= items.Count || target < 0 || target >= items.Count)
        {
            return null;
        }

        var moved = items.ToList();
        (moved[index], moved[target]) = (moved[target], moved[index]);
        return moved;
    }
}
