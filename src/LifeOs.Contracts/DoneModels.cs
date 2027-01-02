using System.Text.Json.Serialization;

namespace LifeOs.Contracts;

/// <summary>
/// One thing Chris did (CAP-7): an accomplishment he logged that was never a Task
/// (<see cref="Logged"/>), or a Task he completed (<see cref="Task"/>).
/// </summary>
public sealed class DoneItem
{
    public const string Logged = "logged";
    public const string Task = "task";

    /// <summary>The logged entry's id (the event it was first logged as, whatever corrected it since), or the Task's.</summary>
    public Guid Id { get; set; }

    /// <summary>The event this is read from: a logged entry's newest version, for the items it's about.</summary>
    [JsonIgnore]
    public Guid EventId { get; set; }

    /// <summary><c>logged</c> or <c>task</c>.</summary>
    public string Kind { get; set; } = "";

    /// <summary>What was done: the words logged, or the Task's title.</summary>
    public string Title { get; set; } = "";

    /// <summary>The home-zone day it was done, <c>yyyy-MM-dd</c>.</summary>
    public string Day { get; set; } = "";

    /// <summary>When it was done. One logged for an earlier day says noon of it, since only the day is known.</summary>
    public DateTime DoneAt { get; set; }

    /// <summary>The items a logged one is about; empty for a Task.</summary>
    public IReadOnlyList<DoneAbout> About { get; set; } = [];

    /// <summary>The agent that logged it or completed the Task through <c>/mcp</c>; null when Chris did.</summary>
    public AgentVia? Via { get; set; }
}

/// <summary>An item an accomplishment is about.</summary>
public sealed class DoneAbout
{
    public Guid Id { get; set; }
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
}
