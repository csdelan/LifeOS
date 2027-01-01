using LifeOs.Desktop.Docking;

namespace LifeOs.Tests;

/// <summary>Where the desktop strip and its panel go, on any screen and at any scaling.</summary>
public class DockGeometryTests
{
    // A side monitor left of the main one, so its pixels are negative.
    private static readonly PixelRect Side = new(-1920, 0, 0, 1080);

    [Fact]
    public void The_strip_takes_one_edge_of_a_side_monitor()
    {
        Assert.Equal(new PixelRect(-1920, 0, -1848, 1080), DockGeometry.Strip(Side, DockEdge.Left, 96));
        Assert.Equal(new PixelRect(-72, 0, 0, 1080), DockGeometry.Strip(Side, DockEdge.Right, 96));
        Assert.Equal(new PixelRect(-1920, 0, 0, 52), DockGeometry.Strip(Side, DockEdge.Top, 96));
    }

    [Fact]
    public void Its_size_follows_the_screens_scaling()
    {
        Assert.Equal(108, DockGeometry.Strip(Side, DockEdge.Right, 144).Width);
        Assert.Equal(65, DockGeometry.Strip(Side, DockEdge.Top, 120).Height);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void The_panel_opens_against_the_strip_and_never_over_it(int value)
    {
        DockEdge edge = (DockEdge)value;
        PixelRect strip = DockGeometry.Strip(Side, edge, 96);
        PixelRect work = edge switch
        {
            DockEdge.Left => Side with { Left = strip.Right },
            DockEdge.Right => Side with { Right = strip.Left },
            _ => Side with { Top = strip.Bottom },
        };

        PixelRect panel = DockGeometry.Panel(work, edge, 96);

        Assert.False(panel.Overlaps(strip));
        Assert.True(edge switch
        {
            DockEdge.Left => panel.Left == strip.Right,
            DockEdge.Right => panel.Right == strip.Left,
            _ => panel.Top == strip.Bottom,
        });
    }

    [Fact]
    public void The_panel_fits_a_screen_smaller_than_it()
    {
        PixelRect small = new(0, 52, 800, 400);

        Assert.Equal(small, DockGeometry.Panel(small, DockEdge.Top, 96));
    }
}
