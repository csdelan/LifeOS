using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using LifeOs.Api.Auth;
using LifeOs.Api.Http;
using LifeOs.Api.Mcp.Tools;
using LifeOs.Api.Read;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Capture;
using LifeOs.Application.Reviews;
using LifeOs.Application.Subjects;
using LifeOs.Domain;
using LifeOs.Infrastructure.DependencyInjection;
using ModelContextProtocol;

namespace LifeOs.Api.Mcp;

/// <summary>
/// An agent allowed to write, as one call sees it: its client, the AI-agent Person it acts as, and
/// the level it writes at (§5.1, decision 7).
/// </summary>
public sealed record McpAgent(string ClientId, Guid PersonId, string PersonName, string Level)
{
    /// <summary>The source its events carry: <c>mcp:&lt;client_id&gt;</c> (agent-access plan §5.3).</summary>
    public string SourceId => KernelSources.Agent(ClientId);
}

/// <summary>
/// Who may write through <c>/mcp</c>, and with which tools (agent-access plan §5.1): writes are
/// on, the client is on LifeOS's list, it's given a write level (on Connected agents, or else in
/// <c>Mcp:WriteClients</c>), and it acts as an AI-agent Person in use. It's listed, and may call,
/// the write tools of its level, held to <c>Mcp:Writes</c>, and the levels below. Anyone else
/// doesn't see the write tools, and a call to one is refused.
/// </summary>
public sealed class McpWriteAccess(McpOptions options, IHttpContextAccessor http, AgentAccessStore? access)
{
    /// <summary>
    /// Every write tool and the lowest level that lists it (§5.2): the server's call filter refuses
    /// a tool here to an agent below its level, so a new write tool can't forget to check.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> ToolLevels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Notes plans N7 and N8.
        ["capture"] = McpWrites.Capture,
        ["add_journal_entry"] = McpWrites.Capture,
        ["dismiss"] = McpWrites.Capture,
        ["log_done"] = McpWrites.Capture,
        ["link_reflection"] = McpWrites.Capture,

        // Agent-access plan §5.6 step 2.3: changing Chris's items.
        ["set_status"] = McpWrites.Full,
        ["update_item"] = McpWrites.Full,
        ["create_item"] = McpWrites.Full,
        ["tag"] = McpWrites.Full,
        ["link"] = McpWrites.Full,
        ["park"] = McpWrites.Full,
        ["correct_done"] = McpWrites.Full,

        // Agent-access plan §6.3: the queue itself only reads, but it's held to the level a job
        // needs, so an agent that can only capture is never handed one.
        ["my_jobs"] = McpWrites.Full,
    };

    /// <summary>Every write tool, at any level.</summary>
    public static readonly IReadOnlySet<string> Tools = ToolLevels.Keys.ToHashSet(StringComparer.Ordinal);

    /// <summary>The write tools an agent at <paramref name="level"/> is listed and may call.</summary>
    public static IReadOnlySet<string> ToolsAt(string level)
        => ToolLevels.Where(t => McpWrites.Reaches(level, t.Value)).Select(t => t.Key).ToHashSet(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="agent"/>'s level reaches <paramref name="tool"/>'s; a tool that doesn't write always does.</summary>
    public static bool Allows(McpAgent agent, string tool)
        => !ToolLevels.TryGetValue(tool, out var needed) || McpWrites.Reaches(agent.Level, needed);

    public const string Refusal =
        "This agent can't write to LifeOS. Chris lets an agent write on LifeOS's Connected agents page: "
        + "he gives it a write level, and it acts as an AI-agent Person.";

    /// <summary>Why <paramref name="agent"/> can't call <paramref name="tool"/>, a tool above its level.</summary>
    public static string LevelRefusal(McpAgent agent, string tool)
        => $"This agent writes to LifeOS at the {agent.Level} level, and {tool} needs {ToolLevels[tool]}. "
            + "Chris sets each agent's level on LifeOS's Connected agents page.";

    /// <summary>The agent <paramref name="user"/> signed in as, when it may write; null otherwise.</summary>
    public async Task<McpAgent?> WriterAsync(ClaimsPrincipal? user, CancellationToken cancellationToken)
        => (await CheckAsync(user, cancellationToken)).Agent;

    /// <summary>
    /// Whether <paramref name="user"/> may write, and if not, why, in words for the log: the
    /// server logs it when it hides the write tools, so a missing tool can be traced to its setting.
    /// </summary>
    public async Task<McpWriteCheck> CheckAsync(ClaimsPrincipal? user, CancellationToken cancellationToken)
    {
        var clientId = user is null ? null : AgentClaims.ClientId(user);
        if (clientId is null)
        {
            return new McpWriteCheck(null, "the token names no agent client");
        }

        if (!options.WritesOn)
        {
            return new McpWriteCheck(null, WritesOff);
        }

        if (access is null)
        {
            return new McpWriteCheck(null, "this host has no list of allowed agents");
        }

        var writer = await access.WriterAsync(clientId, cancellationToken);
        if (writer is null)
        {
            return new McpWriteCheck(null, NotAllowed);
        }

        if (LevelRefuse(options, clientId, writer.StoredLevel) is { } why)
        {
            return new McpWriteCheck(null, why);
        }

        return writer.PersonId is { } personId
            ? new McpWriteCheck(new McpAgent(clientId, personId, writer.PersonName ?? "", options.WriteLevel(clientId, writer.StoredLevel)!), null)
            : new McpWriteCheck(null, NoPerson);
    }

    /// <summary>
    /// Why <paramref name="agent"/> can't write, as the Connected agents page shows it, or null when
    /// it may: the rule <see cref="CheckAsync"/> applies on each call, read from the list instead of
    /// a token (code review CR64), so the page and <c>/mcp</c> can't disagree about who writes.
    /// </summary>
    public static string? ReadOnlyBecause(McpOptions options, AgentClient agent)
        => !agent.Allowed ? NotAllowed
            : !options.WritesOn ? WritesOff
            : LevelRefuse(options, agent.ClientId, agent.StoredLevel) ?? (agent.ActsAsAgentPerson ? null : NoPerson);

    /// <summary>The level <paramref name="agent"/> writes at, as the Connected agents page shows it; null when it can't write.</summary>
    public static string? LevelOf(McpOptions options, AgentClient agent)
        => ReadOnlyBecause(options, agent) is null ? options.WriteLevel(agent.ClientId, agent.StoredLevel) : null;

    private const string NoPerson = "it acts as no AI-agent Person in use (Connected agents)";
    private const string NotAllowed = "LifeOS doesn't allow it";
    private static readonly string WritesOff = $"{McpOptions.WritesKey} is off";

    /// <summary>Why a client given <paramref name="stored"/> (or its setting) can't write, or null when its level lets it.</summary>
    private static string? LevelRefuse(McpOptions options, string clientId, string? stored)
        => options.GivenLevel(clientId, stored) switch
        {
            null => "it has no write level (Connected agents)",
            McpWrites.Off => "its write level is read only (Connected agents)",
            _ => null,
        };

    /// <summary>The agent making this call, or a refusal it can read.</summary>
    public async Task<McpAgent> CurrentAsync(CancellationToken cancellationToken)
        => await WriterAsync(http.HttpContext?.User, cancellationToken) ?? throw new McpException(Refusal);
}

/// <summary>Whether a client may write: the agent when it may, else why not.</summary>
public sealed record McpWriteCheck(McpAgent? Agent, string? Why);

/// <summary>
/// The writes an agent can make at the <c>capture</c> level (agent-access plan §5.2, notes plan
/// N7), through the same Application services the API's endpoints use, from a kernel of the
/// agent's own (<see cref="SourceKernels"/>), so every event carries <c>mcp:&lt;client_id&gt;</c>
/// and provenance <c>declared</c> (§5.3). A
/// capture, journal entry or reflection link also records the agent's Person in its payload.
/// Nothing here changes or removes what's already there, except that <see cref="DismissAsync"/>
/// clears a raw capture from the Inbox, which flagging it again undoes, and a newer reflection
/// link replaces the older one (both stay in the log).
/// </summary>
public sealed class AgentWrites(
    SourceKernels kernels,
    IHomeCalendar calendar,
    IClock clock,
    SubjectReader reader,
    IEventReader events,
    McpOptions options)
{
    /// <summary>The longest request id kept as an event's external id.</summary>
    public const int MaxRequestIdLength = 200;

    /// <summary>The payload field that names the agent's Person (§5.3).</summary>
    public const string PersonField = "agent_person_id";

    /// <summary>
    /// Puts <paramref name="text"/> in Chris's Inbox as a typed capture does (D4): a Spark is the
    /// capture event, flagged; an idea or a problem is made now from it and flagged.
    /// </summary>
    public async Task<AgentCapture> CaptureAsync(
        McpAgent agent, string text, string? kind, string? concerning, string? requestId,
        CancellationToken cancellationToken)
    {
        var body = Body(text);
        if (!InboxFilingService.TryKind(kind, out var type))
        {
            throw new McpException($"kind is spark, idea or problem, not '{kind}'.");
        }

        var about = string.IsNullOrWhiteSpace(concerning) ? null : await FindAsync(concerning, "concerning", cancellationToken);

        // A retried request id finishes and answers its first capture (code review CR68). Once
        // the capture is written, filing it runs to the end even if the agent hangs up.
        var captured = await Kernel(agent).Filing.CaptureAsync(
            body, type, RequestKey(requestId), Payload(agent), about?.Urn, cancellationToken);
        var item = captured.Item is { } made ? Ref(made) : null;
        return new AgentCapture(captured.EventId, type, item, captured.Concerns.Select(Ref).ToList(), captured.AlreadyWritten);
    }

    /// <summary>Adds an entry to an item's journal (JOURNAL-1), as <c>POST /api/journal</c> does.</summary>
    public async Task<AgentJournalEntry> AddJournalEntryAsync(
        McpAgent agent, string item, string text, string? requestId, CancellationToken cancellationToken)
    {
        var body = Body(text);
        var subject = await FindAsync(item, "item", cancellationToken);
        var entry = await Kernel(agent).Journal.AppendAsync(subject.Urn, body, RequestKey(requestId), Payload(agent), cancellationToken);
        return new AgentJournalEntry(entry.EventId, Ref(entry.Subject), entry.AlreadyWritten);
    }

    /// <summary>
    /// Clears a raw capture (a Spark or a voice capture) from the Inbox, attention-only: the capture
    /// stays, and flagging it again brings it back. An Idea, a Problem or any other item isn't an
    /// agent's to dismiss. One that has already left the Inbox is left alone.
    /// </summary>
    public async Task<AgentDismissal> DismissAsync(McpAgent agent, string itemId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse((itemId ?? "").Trim(), out var id))
        {
            throw new McpException($"item_id is a capture's item_id from inbox, a GUID; '{itemId}' isn't one.");
        }

        var waiting = (await reader.GetInboxAsync(itemId: id, cancellationToken: cancellationToken)).FirstOrDefault();
        if (waiting is null)
        {
            return new AgentDismissal(id, Dismissed: false);
        }

        if (waiting.ItemKind != "event" || waiting.EventKind is not (EventKinds.Note or EventKinds.Voice))
        {
            var what = waiting.SubjectType is { } type ? $"{Article(type)} {type}" : $"{Article(waiting.EventKind ?? "")} {waiting.EventKind} capture";
            throw new McpException(
                $"dismiss clears only a raw capture, a Spark or a voice capture. {id} is {what}, which Chris triages himself in LifeOS.");
        }

        await Kernel(agent).Triage.SetStateAsync(isEvent: true, id, TriageStates.Dismissed, cancellationToken);
        return new AgentDismissal(id, Dismissed: true);
    }

    /// <summary>
    /// Logs something Chris did that was never a Task (CAP-7), as <c>POST /api/done</c> does:
    /// <paramref name="on"/> is its day (today when blank), <paramref name="about"/> the items it's about.
    /// </summary>
    public async Task<AgentDone> LogDoneAsync(
        McpAgent agent, string text, string? on, IReadOnlyList<string>? about, string? requestId,
        CancellationToken cancellationToken)
    {
        var body = Body(text);
        DateOnly? day = string.IsNullOrWhiteSpace(on) ? null : Day(on, "on");
        var items = new List<McpItemRef>();
        foreach (var reference in about ?? [])
        {
            items.Add(await FindAsync(reference, "about", cancellationToken));
        }

        var logged = await Kernel(agent).Activities.LogAsync(
            new ActivityInput(
                body, On: day, About: items.Select(i => i.Urn).ToList(), ExternalId: RequestKey(requestId), PayloadJson: Payload(agent)),
            cancellationToken);
        return new AgentDone(logged.EventId, items, logged.AlreadyWritten);
    }

    /// <summary>
    /// Corrects or removes something the agent itself logged (CAP-7), as <c>POST /api/done/{id}</c>
    /// does. What Chris or another agent wrote is refused: an agent rewrites only its own text.
    /// </summary>
    public async Task<AgentDoneChange> CorrectDoneAsync(
        McpAgent agent, string entryId, string? text, string? on, IReadOnlyList<string>? about, bool remove,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse((entryId ?? "").Trim(), out var id))
        {
            throw new McpException("entry_id is the entry_id log_done answered.");
        }

        var activities = Kernel(agent).Activities;
        var own = agent.SourceId;
        if (remove)
        {
            if (text is not null || on is not null || about is not null)
            {
                throw new McpException("Send remove on its own, or what to change without it.");
            }

            var removed = await activities.RemoveAsync(id, own, Payload(agent), cancellationToken);
            return new AgentDoneChange(removed.Id, Removed: true);
        }

        DateOnly? day = string.IsNullOrWhiteSpace(on) ? null : Day(on, "on");
        List<string>? items = null;
        if (about is not null)
        {
            items = [];
            foreach (var reference in about)
            {
                items.Add((await FindAsync(reference, "about", cancellationToken)).Urn);
            }
        }

        var corrected = await activities.CorrectAsync(
            id, new DoneCorrection(text is null ? null : Body(text), day, items, own, Payload(agent)), cancellationToken);
        return new AgentDoneChange(corrected.Id, Removed: false);
    }

    /// <summary>
    /// Parks a raw capture or an item until a day (INBOX-5), as <c>POST /api/park</c> does, or with
    /// no day brings a parked one back to the Inbox now. A Review stays Chris's.
    /// </summary>
    public async Task<AgentParking> ParkAsync(McpAgent agent, string item, string until, CancellationToken cancellationToken)
    {
        DateOnly? day = string.IsNullOrWhiteSpace(until) ? null : Day(until, "until");
        string reference;
        McpItemRef? subject = null;
        if (Guid.TryParse((item ?? "").Trim(), out var id) && await events.FindAsync(id, cancellationToken) is { } capture)
        {
            reference = capture.Id.ToString();
        }
        else
        {
            subject = await FindAsync(item ?? "", "item", cancellationToken);
            if (subject.Type == SubjectTypes.Review)
            {
                throw new McpException($"'{subject.Title}' is a Review, which stays Chris's.");
            }

            reference = subject.Urn;
        }

        var triage = Kernel(agent).Triage;
        if (day is { } back)
        {
            var parked = await triage.ParkAsync(reference, back, cancellationToken);
            return new AgentParking(parked.Item.Id, subject, back, Written: parked.EventId is not null);
        }

        var itemId = subject?.Id ?? id;
        var away = (await reader.GetParkedAsync(cancellationToken: cancellationToken)).Any(p => p.ItemId == itemId);
        if (away)
        {
            await triage.FlagAsync(reference, cancellationToken);
        }

        return new AgentParking(itemId, subject, Until: null, Written: away);
    }

    private static DateOnly Day(string text, string name)
        => DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : throw new McpException($"{name} is a day as yyyy-MM-dd; '{text}' isn't one.");

    /// <summary>
    /// Links a review to the vault note that answers it (reviews plan §4.1, notes plan N8). The
    /// review is named by id or URN, or by kind and day, and then opened if it isn't yet. A link
    /// that fails its checks opens nothing.
    /// </summary>
    public async Task<AgentReflection> LinkReflectionAsync(
        McpAgent agent, string path, string vault, string summary, string? review, string? kind, string? day,
        string? requestId, CancellationToken cancellationToken)
    {
        // Checked first, so a bad link doesn't open a review.
        ReviewReflections.Check(path, vault, summary, clock.UtcNow);
        var key = RequestKey(requestId);
        var kernel = Kernel(agent);
        var (target, opened) = await ReviewForAsync(kernel, review, kind, day, key, cancellationToken);
        var today = await calendar.TodayAsync(cancellationToken);
        var linked = await kernel.Reflections.LinkAsync(target.Id, path, vault, summary, key, Person(agent), cancellationToken);
        return new AgentReflection(linked.Review, linked.Review.StatusAsOf(today), opened, linked.Written, linked.AlreadyWritten);
    }

    /// <summary>The review a link names, opened first when it's named by kind and day.</summary>
    private async Task<(Review Review, bool Opened)> ReviewForAsync(
        AgentKernel kernel, string? review, string? kind, string? day, string? requestKey, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(review))
        {
            var item = await FindAsync(review, "review", cancellationToken);
            if (item.Type != SubjectTypes.Review)
            {
                throw new McpException($"review: {item.Title} is {Article(item.Type)} {item.Type}, not a Review.");
            }

            return (await kernel.Reflections.MustGetAsync(item.Id, cancellationToken), false);
        }

        if (string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(day))
        {
            throw new McpException("Name the review: its id or URN as review, or kind (daily or weekly) and day (yyyy-MM-dd).");
        }

        if (!DateOnly.TryParseExact(day.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on))
        {
            throw new McpException($"day is a day as yyyy-MM-dd; '{day}' isn't one.");
        }

        await kernel.Reflections.RefuseReusedRequestAsync(requestKey, kind, on, cancellationToken);
        var result = await kernel.Reviews.OpenAsync(kind, on, cancellationToken);
        return (result.Review, result.Created);
    }

    private static JsonObject Person(McpAgent agent) => new() { [PersonField] = agent.PersonId.ToString() };

    internal static string Article(string word) => word.Length > 0 && "AEIOUaeiou".Contains(word[0]) ? "an" : "a";

    private static string Body(string text)
    {
        var body = text?.Trim();
        if (string.IsNullOrEmpty(body))
        {
            throw new McpException("text is empty. Send what to write.");
        }

        return body.Length <= PlanTools.MaxCaptureLength
            ? body
            : throw new McpException(
                $"text is {body.Length:N0} characters; the most is {PlanTools.MaxCaptureLength:N0}. Split it into parts, each with its own request_id.");
    }

    internal static string? RequestKey(string? requestId)
    {
        var key = requestId?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        return key.Length <= MaxRequestIdLength
            ? key
            : throw new McpException($"request_id is at most {MaxRequestIdLength} characters. Send a new UUID.");
    }

    private static string Payload(McpAgent agent)
        => JsonSerializer.Serialize(new Dictionary<string, Guid> { [PersonField] = agent.PersonId });

    internal static McpItemRef Ref(SubjectRef subject) => new(subject.Id, subject.Urn, subject.Type, subject.Title);

    /// <summary>The item an id or URN names, as <c>get_item</c> finds it, or a refusal the agent can act on.</summary>
    private async Task<McpItemRef> FindAsync(string reference, string name, CancellationToken cancellationToken)
    {
        var detail = await reader.FindByIdOrUrnAsync(reference, cancellationToken);
        return detail is not null && options.AllowsType(detail.Type)
            ? new McpItemRef(detail.Id, detail.Urn, detail.Type, detail.Title)
            : throw NotFound(name, reference);
    }

    /// <summary>The refusal for an id or URN that names no item an agent may see.</summary>
    internal static McpException NotFound(string name, string reference)
        => new($"{name}: no item has the id or URN '{reference}'. Find one with find_items or list_items.");

    /// <summary>The services for one agent, from its own kernel, writing as its source.</summary>
    private AgentKernel Kernel(McpAgent agent)
    {
        var kernel = kernels.For(agent.SourceId);
        return new AgentKernel(
            kernel.GetRequiredService<TriageService>(),
            kernel.GetRequiredService<InboxFilingService>(),
            kernel.GetRequiredService<JournalService>(),
            kernel.GetRequiredService<ReviewService>(),
            kernel.GetRequiredService<ReflectionService>(),
            kernel.GetRequiredService<ActivityService>());
    }

    private sealed record AgentKernel(
        TriageService Triage, InboxFilingService Filing, JournalService Journal,
        ReviewService Reviews, ReflectionService Reflections, ActivityService Activities);
}

/// <summary>
/// What <c>capture</c> wrote: the capture event, its kind (Note, Idea or Problem), the Idea or
/// Problem made from it, and the items it concerns. A retried request answers with the capture
/// it wrote the first time, and <paramref name="AlreadyDone"/>.
/// </summary>
public sealed record AgentCapture(
    Guid CaptureId, string? Kind, McpItemRef? Item, IReadOnlyList<McpItemRef> Concerns, bool AlreadyDone);

/// <summary>What <c>add_journal_entry</c> wrote, and on which item.</summary>
public sealed record AgentJournalEntry(Guid EntryId, McpItemRef Item, bool AlreadyDone);

/// <summary>Whether <c>dismiss</c> cleared the capture, or found it already out of the Inbox.</summary>
public sealed record AgentDismissal(Guid ItemId, bool Dismissed);

/// <summary>
/// What <c>link_reflection</c> did: the review as it reads now and its status today, whether the
/// link opened it, whether a link was written, and whether this request_id had written it before.
/// </summary>
public sealed record AgentReflection(Review Review, string Status, bool Opened, bool Written, bool AlreadyDone);

/// <summary>What <c>log_done</c> logged: its event and the items it's about; a retried request's is its first call's.</summary>
public sealed record AgentDone(Guid EntryId, IReadOnlyList<McpItemRef> About, bool AlreadyDone);

/// <summary>What <c>correct_done</c> did: the entry, and whether it was removed.</summary>
public sealed record AgentDoneChange(Guid EntryId, bool Removed);

/// <summary>
/// What <c>park</c> did: the item (none for a raw capture), the day it comes back (null when it was
/// brought back now), and whether anything was written.
/// </summary>
public sealed record AgentParking(Guid ItemId, McpItemRef? Item, DateOnly? Until, bool Written);
