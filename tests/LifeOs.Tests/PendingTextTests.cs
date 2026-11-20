using LifeOs.Cli.Commands;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR163: what <c>bsk</c> says when a write landed but a follow-up after it failed.
/// It said the rewards "catch up when the API next starts", but the start's catch-up pays the
/// day rewards (food, activity, rank-ups) and makes repetitions, and leaves an item's own reward
/// to its reconcile (CR46, CR57). A completed Task whose reconcile failed stayed unpaid while
/// Chris waited for a start that never paid it. The text now says what pays which.
/// </summary>
public sealed class PendingTextTests
{
    [Fact]
    public async Task A_pending_write_names_what_pays_an_items_reward_and_doesnt_promise_the_start_does()
    {
        var (_, text, _) = await ConsoleCapture.RunAsync(() =>
        {
            RewardOutput.WritePending(pending: true);
            return Task.FromResult(0);
        });

        Assert.Contains("bsk rewards reconcile", text, StringComparison.Ordinal);
        Assert.Contains("bsk tasks settle", text, StringComparison.Ordinal);
        Assert.DoesNotContain("they catch up when the API next starts", text, StringComparison.Ordinal);
        Assert.Contains("not an item's", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_write_with_nothing_pending_says_nothing()
    {
        var (_, text, _) = await ConsoleCapture.RunAsync(() =>
        {
            RewardOutput.WritePending(pending: false);
            return Task.FromResult(0);
        });

        Assert.Equal("", text);
    }
}
