using System.Text.Json;

namespace LifeOs.Domain;

/// <summary>
/// A job pays nothing when an agent closes it (agent-access plan §6.5, decision 5, Chris
/// 2026-11-21): the agent did the work, and coins are real money. The Completed status change
/// says so in its payload as it's written, so the record holds what happened and a later change
/// of assignee can't make it pay. A Task with no AI assignee that an agent completes on Chris's
/// word still pays (§5, decision 6), and so does a job Chris closes himself.
/// </summary>
public static class AgentJobClose
{
    /// <summary>On a <c>state_change</c>: an agent completed a Task assigned to an AI agent.</summary>
    public const string PayloadKey = "agent_job";

    /// <summary>The URNs with the <c>assignee</c> role in an item's <c>attributes.people</c>.</summary>
    public static IReadOnlyList<string> AssigneeUrns(string? peopleJson)
    {
        if (string.IsNullOrWhiteSpace(peopleJson))
        {
            return [];
        }

        try
        {
            using var people = JsonDocument.Parse(peopleJson);
            if (people.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var urns = new List<string>();
            foreach (var entry in people.RootElement.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object
                    && entry.TryGetProperty("role", out var role) && role.ValueKind == JsonValueKind.String
                    && role.GetString() == PersonRoles.Assignee
                    && entry.TryGetProperty("person", out var person) && person.ValueKind == JsonValueKind.String)
                {
                    urns.Add(person.GetString()!);
                }
            }

            return urns;
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
