using LifeOs.Api.Auth;
using LifeOs.Api.Mcp;
using LifeOs.Api.Read;

namespace LifeOs.Api.Http;

/// <summary>
/// Read endpoints over <c>bsk.v_*</c> via the <c>bsk_reader</c> connection.
/// The OpenAPI document is the contract for their shapes; the web checks its own types
/// against the generated ones (<c>web/src/lib/live/fits.ts</c>). Focus is composed here
/// (<see cref="FocusReader"/>), as an agent's <c>life_snapshot</c> sees it, and Browse
/// (<see cref="BrowseReader"/>); the Map's alignment forest is folded in <c>web/src/lib/derive.ts</c>
/// from <c>GET /api/alignment</c>, the read the <c>alignment</c> tool folds too.
/// </summary>
public static class ReadEndpoints
{
    public static void MapReadEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api")
            .WithTags("Reads")
            .RequireAuthorization(AuthServiceCollectionExtensions.AllowlistedUserPolicy);

        api.MapGet("/subjects", ListSubjects).WithName("ListSubjects")
            .Produces<IReadOnlyList<SubjectListItem>>();
        api.MapGet("/subjects/search", SearchSubjects).WithName("SearchSubjects")
            .Produces<SubjectSearchResult>();
        api.MapGet("/subjects/{id:guid}", GetSubject).WithName("GetSubject")
            .Produces<SubjectDetail>().Produces(StatusCodes.Status404NotFound);
        api.MapGet("/subjects/{id:guid}/list-item", GetListItem).WithName("GetListItem")
            .Produces<SubjectListItem>().Produces(StatusCodes.Status404NotFound);
        api.MapGet("/subjects/{id:guid}/relations", GetRelations).WithName("GetRelations")
            .Produces<SubjectRelationsResponse>();
        api.MapGet("/subjects/{id:guid}/tags", GetTags).WithName("GetSubjectTags")
            .Produces<IReadOnlyList<string>>();
        api.MapGet("/subjects/{id:guid}/journal", GetJournal).WithName("GetJournal")
            .Produces<IReadOnlyList<JournalEntry>>();
        api.MapGet("/subjects/{id:guid}/history", GetHistory).WithName("GetHistory")
            .Produces<IReadOnlyList<HistoryEntry>>();
        api.MapGet("/subjects/{id:guid}/timer", GetTimer).WithName("GetTimer")
            .Produces<TaskTimer>().Produces(StatusCodes.Status404NotFound);
        api.MapGet("/subjects/{id:guid}/files", GetFiles).WithName("GetSubjectFiles")
            .Produces<IReadOnlyList<ArtifactRecord>>();
        api.MapGet("/tags", GetTagUniverse).WithName("GetTagUniverse")
            .Produces<IReadOnlyList<TagUniverseItem>>();
        api.MapGet("/inbox", GetInbox).WithName("GetInbox")
            .Produces<IReadOnlyList<InboxItem>>();
        api.MapGet("/inbox/resolved", GetResolvedInbox).WithName("GetResolvedInbox")
            .Produces<IReadOnlyList<ResolvedInboxItem>>();
        api.MapGet("/inbox/parked", GetParked).WithName("GetParked")
            .Produces<IReadOnlyList<InboxItem>>();
        api.MapGet("/inbox/count", CountInbox).WithName("CountInbox")
            .Produces<InboxCount>();
        api.MapGet("/focus", GetFocus).WithName("GetFocus")
            .Produces<DashboardRead>();
        api.MapGet("/areas", GetAreas).WithName("GetAreas")
            .Produces<IReadOnlyList<AreaRow>>();
        api.MapGet("/people", GetPeople).WithName("GetPeople")
            .Produces<IReadOnlyList<PersonRow>>();
        api.MapGet("/habits", GetHabits).WithName("GetHabits")
            .Produces<IReadOnlyList<HabitRow>>();
        api.MapGet("/habits/{id:guid}", GetHabit).WithName("GetHabit")
            .Produces<HabitRow>().Produces(StatusCodes.Status404NotFound);
        api.MapGet("/habits/occurrences", GetOccurrences).WithName("GetHabitOccurrences")
            .Produces<IReadOnlyList<HabitOccurrenceRow>>();
        api.MapGet("/alignment", GetAlignment).WithName("GetAlignment")
            .Produces<AlignmentRead>();
        api.MapGet("/browse", GetBrowse).WithName("GetBrowse")
            .Produces<BrowseRead>();
        api.MapGet("/timers", GetTimers).WithName("GetTimers")
            .Produces<IReadOnlyList<TaskTimer>>();
    }

    /// <summary>What the Map draws, and the edges among them (code review CR120).</summary>
    private static async Task<IResult> GetAlignment(SubjectReader reader, CancellationToken cancellationToken, bool includeArchived = false)
        => Results.Ok(await reader.GetAlignmentAsync(includeArchived, cancellationToken));

    /// <summary>
    /// A page of Browse (BROWSE-2, code review CR120): <paramref name="type"/>'s items (every type
    /// Browse lists for <c>all</c>) through the filters, sorted, the first <paramref name="limit"/>
    /// of them, with the type list's counts and the type's filter options and columns.
    /// </summary>
    private static async Task<IResult> GetBrowse(
        BrowseReader reader, CancellationToken cancellationToken, string type = BrowseRules.All, string? text = null,
        string[]? status = null, string[]? area = null, string[]? tag = null, string due = "any", string entered = "any",
        bool archived = false, string sort = "title", string dir = "asc", int limit = BrowseRules.PageSize)
        => Results.Ok(await reader.ReadAsync(
            new BrowseQuery
            {
                Type = type, Text = text ?? "", Statuses = status ?? [], Areas = area ?? [], Tags = tag ?? [],
                Due = due, Entered = entered, Archived = archived, Sort = sort, Dir = dir, Limit = limit,
            },
            cancellationToken));

    /// <summary>
    /// Timed Tasks' timers: with <paramref name="active"/>, the running and paused ones (the
    /// shell's), and with <paramref name="status"/>, those of the Tasks a list of that status reads
    /// (the Tasks page's), not every timer ever (code review CR121).
    /// </summary>
    private static async Task<IResult> GetTimers(
        SubjectReader reader, CancellationToken cancellationToken, bool active = false, string? status = null)
        => Results.Ok(await reader.GetTimersAsync(active, status, cancellationToken));

    /// <summary>One Task's timer; 404 when it has never run (code review CR121).</summary>
    private static async Task<IResult> GetTimer(Guid id, SubjectReader reader, CancellationToken cancellationToken)
        => await reader.GetTimerAsync(id, cancellationToken) is { } timer ? Results.Ok(timer) : Results.NotFound();

    /// <summary>
    /// Subjects of a type, or every type. A repeating Task's series is left out unless
    /// <paramref name="includeSeries"/>: its repetitions are the Tasks to do (D16).
    /// <paramref name="status"/> narrows them to <c>open</c> ones (any status not finished),
    /// <c>closed</c> ones or one status, and <paramref name="limit"/> (1 to 1000) cuts the list, so a
    /// page that shows open items reads only those however many repetitions are done (code review CR76).
    /// <paramref name="types"/> reads any of several types; <paramref name="area"/> (a URN or a
    /// name), <paramref name="tag"/>, <paramref name="dueFrom"/> and <paramref name="dueTo"/> narrow
    /// them as the kernel's filter does (code review CR120).
    /// </summary>
    private static async Task<IResult> ListSubjects(
        SubjectReader reader, CancellationToken cancellationToken, string? type, bool includeArchived = false,
        bool includeSeries = false, string? status = null, int? limit = null, bool excludeRepetitions = false,
        string[]? types = null, string? area = null, string? tag = null, string? dueFrom = null, string? dueTo = null)
        => Results.Ok(await reader.ListSubjectsAsync(
            new SubjectFilter
            {
                Type = type, Types = types ?? [], IncludeArchived = includeArchived, IncludeSeries = includeSeries,
                ExcludeRepetitions = excludeRepetitions, Status = status, Limit = HistoryLimit(limit),
                Area = area, Tag = tag, DueFrom = Day(dueFrom, "dueFrom"), DueTo = Day(dueTo, "dueTo"),
                ByDue = dueFrom is not null || dueTo is not null,
            },
            cancellationToken));

    /// <summary>A yyyy-MM-dd day as given, or a refusal; the filter compares days as text.</summary>
    private static string? Day(string? value, string name)
        => value is null || DateOnly.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _)
            ? value
            : throw new ArgumentException($"{name} is a day, yyyy-MM-dd, not '{value}'.");

    /// <summary>
    /// The command palette's search (code review CR76): subjects with every word of
    /// <paramref name="q"/> in their title, type, URN, area or tags, archived ones too, ranked as
    /// <see cref="SubjectReader.FindSubjectsAsync"/> says; at most <paramref name="limit"/> (1 to
    /// 200), with how many match in all. <paramref name="types"/> narrows it to those types.
    /// </summary>
    private static async Task<IResult> SearchSubjects(
        SubjectReader reader, CancellationToken cancellationToken, string? q = null, string[]? types = null, int limit = 50)
        => limit is >= 1 and <= 200
            ? Results.Ok(await reader.FindSubjectsAsync(q ?? "", types, limit, cancellationToken))
            : throw new ArgumentException($"limit is a whole number from 1 to 200, not {limit}.");

    private static async Task<IResult> GetSubject(Guid id, SubjectReader reader, CancellationToken cancellationToken)
    {
        var subject = await reader.GetSubjectAsync(id, cancellationToken: cancellationToken);
        return subject is null ? Results.NotFound() : Results.Ok(subject);
    }

    private static async Task<IResult> GetListItem(Guid id, SubjectReader reader, CancellationToken cancellationToken)
    {
        var item = await reader.GetListItemAsync(id, cancellationToken: cancellationToken);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> GetRelations(Guid id, SubjectReader reader, CancellationToken cancellationToken)
        => Results.Ok(new SubjectRelationsResponse
        {
            Parents = (await reader.GetServesAsync(id, cancellationToken: cancellationToken)),
            Children = (await reader.GetServedByAsync(id, cancellationToken: cancellationToken))
        });

    private static async Task<IResult> GetTags(Guid id, SubjectReader reader, CancellationToken cancellationToken)
        => Results.Ok((await reader.GetTagsAsync(id, cancellationToken: cancellationToken)));

    /// <summary>
    /// The item's journal, oldest first; with <c>limit</c>, only the newest that many (code review
    /// CR54). An entry an agent wrote says which (agent-access plan §5.6 step 2.4).
    /// </summary>
    private static async Task<IResult> GetJournal(
        Guid id, int? limit, SubjectReader reader, AgentAccessStore agents, CancellationToken cancellationToken)
        => Results.Ok(await reader.GetJournalAsync(
            id, HistoryLimit(limit), await agents.SourcesAsync(cancellationToken), cancellationToken));

    /// <summary>
    /// The item's status changes, renames and field changes, newest first; with <c>limit</c>, at most
    /// that many (code review CR54). One an agent made says which (step 2.4).
    /// </summary>
    private static async Task<IResult> GetHistory(
        Guid id, int? limit, SubjectReader reader, AgentAccessStore agents, CancellationToken cancellationToken)
        => Results.Ok(await reader.GetHistoryAsync(
            id, HistoryLimit(limit), await agents.SourcesAsync(cancellationToken), cancellationToken));

    private static int? HistoryLimit(int? limit)
        => limit is null or (>= 1 and <= 1000)
            ? limit
            : throw new ArgumentException($"limit is a whole number from 1 to 1000, not {limit}.");

    private static async Task<IResult> GetFiles(Guid id, SubjectReader reader, CancellationToken cancellationToken)
        => Results.Ok((await reader.GetSubjectFilesAsync(id, cancellationToken: cancellationToken)));

    private static async Task<IResult> GetTagUniverse(SubjectReader reader, CancellationToken cancellationToken)
        => Results.Ok((await reader.GetTagUniverseAsync(cancellationToken: cancellationToken)));

    /// <summary>What waits in the Inbox; an item an agent put there says which (step 2.4).</summary>
    private static async Task<IResult> GetInbox(SubjectReader reader, AgentAccessStore agents, CancellationToken cancellationToken)
        => Results.Ok(await reader.GetInboxAsync(
            agents: await agents.SourcesAsync(cancellationToken), cancellationToken: cancellationToken));

    /// <summary>
    /// The newest <paramref name="limit"/> (1 to 1000) items to leave the Inbox; Resolved's Load older
    /// asks for more (code review CR76). One an agent dismissed says which (step 2.4).
    /// </summary>
    private static async Task<IResult> GetResolvedInbox(
        SubjectReader reader, AgentAccessStore agents, CancellationToken cancellationToken, int limit = 50)
        => Results.Ok(await reader.GetResolvedInboxAsync(
            Math.Clamp(limit, 1, 1000), await agents.SourcesAsync(cancellationToken), cancellationToken));

    /// <summary>What's parked until a day still ahead (INBOX-5), the soonest back first.</summary>
    private static async Task<IResult> GetParked(SubjectReader reader, AgentAccessStore agents, CancellationToken cancellationToken)
        => Results.Ok(await reader.GetParkedAsync(
            agents: await agents.SourcesAsync(cancellationToken), cancellationToken: cancellationToken));

    /// <summary>How many items wait in the Inbox: Focus shows the number, not the rows (code review CR76).</summary>
    private static async Task<IResult> CountInbox(SubjectReader reader, CancellationToken cancellationToken)
        => Results.Ok(new InboxCount { Count = await reader.CountInboxAsync(cancellationToken) });

    /// <summary>The Focus page, worked out as <c>life_snapshot</c> works out today (code review CR106).</summary>
    private static async Task<IResult> GetFocus(FocusReader focus, CancellationToken cancellationToken)
        => Results.Ok(await focus.DashboardAsync(cancellationToken));

    private static async Task<IResult> GetAreas(SubjectReader reader, CancellationToken cancellationToken)
        => Results.Ok((await reader.GetAreasAsync(cancellationToken: cancellationToken)));

    private static async Task<IResult> GetPeople(SubjectReader reader, CancellationToken cancellationToken, bool includeArchived = false, string? kind = null)
        => Results.Ok((await reader.GetPeopleAsync(includeArchived, kind, cancellationToken: cancellationToken)));

    private static async Task<IResult> GetHabits(SubjectReader reader, CancellationToken cancellationToken, bool includeArchived = false)
        => Results.Ok((await reader.GetHabitsAsync(includeArchived, cancellationToken: cancellationToken)));

    /// <summary>One habit, archived or not, for its detail; 404 when the id is no habit (code review CR121).</summary>
    private static async Task<IResult> GetHabit(Guid id, SubjectReader reader, CancellationToken cancellationToken)
        => await reader.GetHabitAsync(id, cancellationToken) is { } habit ? Results.Ok(habit) : Results.NotFound();

    /// <summary>
    /// Habit days: one habit's or every habit's, on one day (<paramref name="on"/>) or from
    /// <paramref name="from"/> to <paramref name="to"/> (each end optional; a review's days,
    /// REVIEW-5). A day is yyyy-MM-dd; one that doesn't parse is refused (code review CR135),
    /// where it was once ignored, which read every habit day ever.
    /// </summary>
    private static async Task<IResult> GetOccurrences(
        SubjectReader reader, CancellationToken cancellationToken, Guid? habitId = null, string? on = null, string? from = null, string? to = null)
        => Results.Ok((await reader.GetHabitOccurrencesAsync(
            habitId, Occurrence(on, "on"), Occurrence(from, "from"), Occurrence(to, "to"), cancellationToken: cancellationToken)));

    /// <summary>A yyyy-MM-dd day, null when left out, or a refusal.</summary>
    private static DateOnly? Occurrence(string? text, string name)
        => string.IsNullOrWhiteSpace(text)
            ? null
            : DateOnly.TryParseExact(text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed)
                ? parsed
                : throw new ArgumentException($"{name} is a day, yyyy-MM-dd, not '{text}'.");
}
