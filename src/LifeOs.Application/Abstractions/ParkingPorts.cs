namespace LifeOs.Application.Abstractions;

/// <summary>What an item is now, for the rule that says whether it can be parked (INBOX-5).</summary>
public interface IParkingRepository
{
    /// <summary>The newest triage marker of the event or subject <paramref name="itemId"/> names, and what it is.</summary>
    Task<ParkingState> GetAsync(Guid itemId, CancellationToken cancellationToken = default);
}

/// <summary>
/// An item's newest triage state and the day it's parked until, with a
/// subject's status, whether it's archived and whether it's a repeating Task's series.
/// </summary>
public sealed record ParkingState(
    string? State, DateOnly? Until, string? Status, bool Archived, bool Series);
