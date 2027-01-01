namespace LifeOs.Desktop.Docking;

/// <summary>The screen edges the strip docks to. The values are Windows' own ABE_* numbers.</summary>
internal enum DockEdge
{
    Left = 0,
    Top = 1,
    Right = 2,
}

/// <summary>A rectangle in physical screen pixels, which may be negative left of or above the main screen.</summary>
internal readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public bool Overlaps(PixelRect other) =>
        Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
}

/// <summary>Where the strip and its panel go. Sizes are in DIPs; rectangles are in pixels.</summary>
internal static class DockGeometry
{
    public const int RailWidth = 72;
    public const int BarHeight = 52;
    public const int PanelWidth = 360;
    public const int DropWidth = 1180;
    public const int DropHeight = 400;

    public static int Scale(int dips, uint dpi) => (int)Math.Round(dips * dpi / 96.0, MidpointRounding.AwayFromZero);

    /// <summary>The strip along one edge of the room Windows has left it.</summary>
    public static PixelRect Strip(PixelRect room, DockEdge edge, uint dpi) => edge switch
    {
        DockEdge.Left => room with { Right = room.Left + Scale(RailWidth, dpi) },
        DockEdge.Right => room with { Left = room.Right - Scale(RailWidth, dpi) },
        DockEdge.Top => room with { Bottom = room.Top + Scale(BarHeight, dpi) },
        _ => throw new ArgumentOutOfRangeException(nameof(edge)),
    };

    /// <summary>
    /// The opened panel: against the strip's inner side, over the other windows, and never past the
    /// work area, which already leaves out the strip and the taskbar.
    /// </summary>
    public static PixelRect Panel(PixelRect workArea, DockEdge edge, uint dpi)
    {
        int width = Math.Min(Scale(edge == DockEdge.Top ? DropWidth : PanelWidth, dpi), workArea.Width);
        return edge switch
        {
            DockEdge.Left => workArea with { Right = workArea.Left + width },
            DockEdge.Right => workArea with { Left = workArea.Right - width },
            DockEdge.Top => new PixelRect(
                workArea.Left,
                workArea.Top,
                workArea.Left + width,
                workArea.Top + Math.Min(Scale(DropHeight, dpi), workArea.Height)),
            _ => throw new ArgumentOutOfRangeException(nameof(edge)),
        };
    }
}
