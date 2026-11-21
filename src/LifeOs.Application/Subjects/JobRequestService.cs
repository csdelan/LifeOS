using System.Text.Json.Nodes;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Capture;
using LifeOs.Domain;

namespace LifeOs.Application.Subjects;

/// <summary>
/// Request to Claude (agent-access plan §6.2, AGENT-3): turns Chris's own dictation or typed note
/// into a Task assigned to an AI-agent Person, so it's a job like any Task he assigns. The Task is
/// titled by the capture's first line, holds its whole text as its description and records the
/// capture as its origin, and the capture leaves the Inbox as promoted. A capture an agent wrote,
/// a clipped document or any other event is refused: only his own words make a job. Asked again,
/// it finishes and answers the Task it already made.
/// </summary>
public sealed class JobRequestService(
    IEventReader events, ISubjectRepository repository, SubjectService subjects, ITagRepository tags,
    PeopleService people, TriageService triage)
{
    public async Task<JobRequest> RequestAsync(
        Guid captureId, string agentReference, CancellationToken cancellationToken = default)
    {
        var capture = await events.FindCaptureTextAsync(captureId, cancellationToken)
            ?? throw new ArgumentException($"No capture has the id '{captureId}'.");
        if (capture.Kind is not (EventKinds.Note or EventKinds.Voice)
            || (capture.Kind == EventKinds.Note && capture.HasFile))
        {
            throw new ArgumentException("Request to Claude takes a dictation or a typed note.");
        }

        if (capture.SourceId is not (KernelSources.Api or KernelSources.Cli))
        {
            throw new ArgumentException("This capture wasn't written by Chris, so it can't become a request.");
        }

        var text = capture.Text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            throw new ArgumentException("This capture has no text yet, so there's nothing to request.");
        }

        var agent = await subjects.ResolveAsync(agentReference, cancellationToken);
        var kind = agent.Type == SubjectTypes.Person
            ? await repository.GetAttributeValueAsync(agent.Id, "person_kind", cancellationToken)
            : null;
        if (!string.Equals(kind?.Trim(), "ai", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"'{agent.Title}' isn't an AI agent, so it can't take a request.");
        }

        var earlier = await repository.FindByOriginEventAsync(captureId, SubjectTypes.Task, cancellationToken);
        var task = earlier ?? await subjects.CreateAsync(
            SubjectTypes.Task,
            InboxFilingService.FirstLine(text) ?? "Request",
            new JsonObject { ["description"] = text }.ToJsonString(),
            originEventId: captureId,
            cancellationToken: cancellationToken);

        // Once the Task exists, the rest runs to the end, so it can't be left unassigned.
        var none = CancellationToken.None;
        await tags.CopyToSubjectAsync(fromIsEvent: true, captureId, task.Id, none);
        await people.AddAsync(task.Urn, agent.Urn, PersonRoles.Assignee, none);
        await triage.SetStateAsync(isEvent: true, captureId, TriageStates.Promoted, none);
        return new JobRequest(task, agent, AlreadyMade: earlier is not null);
    }
}

/// <summary>The Task a request made (or had made), and the agent it's assigned to.</summary>
public sealed record JobRequest(SubjectRef Task, SubjectRef Agent, bool AlreadyMade);
