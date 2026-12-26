using LifeOs.Pilot.Shell;
using static LifeOs.Pilot.Shell.VisionOrder;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR230: the Pilot's Vision buttons move the item picked last. Once an Identity
/// Statement had been picked, picking a Goal and pressing Move up reordered the Identity Statements,
/// one <c>vision_order</c> write each.
/// </summary>
public sealed class PilotVisionOrderTests
{
    [Fact]
    public void The_list_picked_last_is_the_one_moved()
    {
        var order = new VisionOrder();
        Assert.Null(order.Picked);

        order.Pick(Column.Who, 1);
        order.Pick(Column.Where, 0);
        // Picking in one list clears the other, which reports no selection.
        order.Pick(Column.Who, -1);
        Assert.Equal(Column.Where, order.Picked);

        order.Pick(Column.Who, 0);
        order.Pick(Column.Where, -1);
        Assert.Equal(Column.Who, order.Picked);
    }

    [Fact]
    public void A_move_makes_a_new_order_and_leaves_the_old_one_for_a_write_that_fails()
    {
        string[] items = ["a", "b", "c"];

        Assert.Equal(["b", "a", "c"], VisionOrder.Moved(items, 1, -1));
        Assert.Equal(["a", "c", "b"], VisionOrder.Moved(items, 1, 1));
        Assert.Equal(["a", "b", "c"], items);

        Assert.Null(VisionOrder.Moved(items, 0, -1));
        Assert.Null(VisionOrder.Moved(items, 2, 1));
        Assert.Null(VisionOrder.Moved(items, -1, 1));
    }
}
