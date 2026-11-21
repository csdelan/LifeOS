namespace LifeOs.Api.Read;

/// <summary>
/// A Task Chris himself assigned to an agent's Person that may be waiting for it (agent-access
/// plan §6.3): Not started or Waiting, and when he assigned it.
/// </summary>
public sealed class AssignedTask
{
    public Guid Id { get; set; }
    public string Urn { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? Status { get; set; }
    public DateTime AssignedAt { get; set; }
}

/// <summary>
/// One thing that happened on an assigned Task, as the queue weighs it: who wrote it, when, a
/// journal entry's text, and whether it changed the Task's title or description.
/// </summary>
public sealed class JobEvent
{
    public string SubjectId { get; set; } = "";
    public Guid EventId { get; set; }
    public string Kind { get; set; } = "";
    public string SourceId { get; set; } = "";
    public DateTime RecordedAt { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? Content { get; set; }
    public bool ChangesTitle { get; set; }
    public bool ChangesDescription { get; set; }
}
