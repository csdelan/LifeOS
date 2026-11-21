using LifeOs.Api.Mcp.Tools;
using LifeOs.Api.Read;
using LifeOs.Domain;

namespace LifeOs.Api.Mcp;

/// <summary>
/// What makes a Task a job for an agent (agent-access plan §6.2, §6.3). Only Chris's own action
/// makes one: he assigned the Task through <c>/api</c> or <c>bsk</c>, which an agent's token can't
/// reach. The job's words are the Task's title and description as he assigned them, and the
/// journal entries he wrote. Whatever an agent wrote stays data, so a title or description an
/// agent changed after the assignment is left out of the instructions and named instead.
/// </summary>
public static class AgentJobs
{
    /// <summary>The sources only Chris writes through.</summary>
    public static readonly IReadOnlyList<string> ChrisSources = [KernelSources.Api, KernelSources.Cli];

    /// <summary>A job nobody has picked up.</summary>
    public const string New = "new";

    /// <summary>A Waiting job Chris has answered in its journal.</summary>
    public const string Answered = "answered";

    private const string Waiting = "Waiting";

    public static bool IsChris(string? source) => source is KernelSources.Api or KernelSources.Cli;

    private static bool IsAgent(string? source)
        => source?.StartsWith(KernelSources.Mcp + ":", StringComparison.Ordinal) == true;

    /// <summary>
    /// The job <paramref name="task"/> is, or null when it isn't waiting for the agent: a Waiting
    /// Task is one only once an agent has written on it and Chris has answered in its journal since.
    /// </summary>
    public static AgentJob? Read(AssignedTask task, IReadOnlyList<JobEvent> events, IReadOnlyList<string> tags)
    {
        var agentLast = events.Where(e => IsAgent(e.SourceId)).Select(e => (DateTime?)e.RecordedAt).Max();
        var entries = events
            .Where(e => e.Kind == EventKinds.Journal && IsChris(e.SourceId))
            .OrderBy(e => e.OccurredAt).ThenBy(e => e.EventId)
            .ToList();

        var waiting = string.Equals(task.Status?.Trim(), Waiting, StringComparison.OrdinalIgnoreCase);
        if (waiting && !(agentLast is { } last && entries.Any(e => e.RecordedAt > last)))
        {
            return null;
        }

        var titleChanged = ChangedByAgent(events, task.AssignedAt, e => e.ChangesTitle);
        var descriptionChanged = ChangedByAgent(events, task.AssignedAt, e => e.ChangesDescription);
        List<string> changed = [];
        if (titleChanged)
        {
            changed.Add(AgentFieldKeys.Title);
        }

        if (descriptionChanged)
        {
            changed.Add(AgentFieldKeys.Description);
        }

        return new AgentJob(
            task.Id, task.Urn, task.Status ?? "Not started", waiting ? Answered : New, tags, task.AssignedAt,
            new AgentJobInstructions(
                titleChanged ? null : task.Title,
                descriptionChanged ? null : task.Description,
                entries.Select(Entry).ToList()),
            changed.Count > 0 ? changed : null);
    }

    /// <summary>Whether the newest change of a field since the assignment is an agent's.</summary>
    private static bool ChangedByAgent(IEnumerable<JobEvent> events, DateTime assignedAt, Func<JobEvent, bool> changes)
        => events
            .Where(e => e.Kind == EventKinds.AttributeChange && e.RecordedAt > assignedAt && changes(e))
            .OrderByDescending(e => e.RecordedAt).ThenByDescending(e => e.EventId)
            .FirstOrDefault() is { } newest && !IsChris(newest.SourceId);

    private static AgentJobEntry Entry(JobEvent e)
    {
        var text = e.Content ?? "";
        var cut = text.Length > PlanTools.MaxCaptureLength;
        return new AgentJobEntry(e.EventId, e.OccurredAt, cut ? text[..PlanTools.MaxCaptureLength] : text, cut ? true : null);
    }
}

/// <summary>
/// A job as <c>my_jobs</c> answers it. <paramref name="State"/> is new or answered.
/// <paramref name="AgentChanged"/> names a title or description an agent changed since Chris
/// assigned the Task, which is why it's missing from the instructions.
/// </summary>
public sealed record AgentJob(
    Guid Id, string Urn, string Status, string State, IReadOnlyList<string> Tags, DateTime AssignedAt,
    AgentJobInstructions Instructions, IReadOnlyList<string>? AgentChanged);

/// <summary>Chris's own words for a job, the one thing in LifeOS an agent acts on.</summary>
public sealed record AgentJobInstructions(string? Title, string? Description, IReadOnlyList<AgentJobEntry> Journal);

/// <summary>A journal entry Chris wrote on a job, oldest first.</summary>
public sealed record AgentJobEntry(Guid EventId, DateTime OccurredAt, string Text, bool? Cut);
