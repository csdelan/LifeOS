using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LifeOs.Desktop.Live;

/// <summary>A Task as <c>/api/focus</c> lists it, as much as the strip shows.</summary>
internal sealed record TaskRow(Guid Id, string Title, string? Status = null, string? Due = null, string? Scheduled = null, bool Done = false);

internal sealed record FocusTitle(string Title, string SubjectId);

/// <summary><c>GET /api/focus</c>: the focus goal, and the open Tasks due or planned on or before today.</summary>
internal sealed record FocusRead(FocusTitle PrimaryFocus, IReadOnlyList<TaskRow> DueAndOverdue);

/// <summary><c>GET /api/focus/today</c>: the Tasks picked as today's objectives, three at most (TODAY-1).</summary>
internal sealed record ObjectivesRead(IReadOnlyList<TaskRow> Tasks);

/// <summary><c>GET /api/browse</c>, as much as the strip's search reads.</summary>
internal sealed record FoundRead(IReadOnlyList<TaskRow> Rows);

/// <summary>A Task's timer. The seconds leave out the stretch running since <see cref="RunningSince"/>.</summary>
internal sealed record TimerRow(
    Guid SubjectId,
    string SubjectTitle,
    string State,
    DateTimeOffset? RunningSince,
    long TotalSeconds,
    long SessionSeconds,
    DateTimeOffset LastChangedAt);

/// <summary>One thing done, from <c>GET /api/done</c>: logged, or a Task completed.</summary>
internal sealed record DoneRow(Guid Id, string Title, string Kind = "logged")
{
    /// <summary>A Task, which has a page to open. What was only logged has none.</summary>
    public bool IsTask => Kind == "task";

    public bool IsLogged => !IsTask;

    public string OpensTo => WebPages.Says(Title);
}

/// <summary>
/// An Inbox item, as much as the strip shows. <see cref="TriagedAt"/> is when it went in, or was
/// parked if it came back from that, in Chris's home zone.
/// </summary>
internal sealed record InboxRow(
    Guid ItemId,
    DateTimeOffset TriagedAt,
    string? SubjectTitle = null,
    string? EventContent = null,
    string? CameBackOn = null,
    string? SubjectType = null,
    string? EventKind = null);

internal sealed record CreatedRow(Guid Id);

internal sealed record PausedRow(string Title);

internal sealed record TimerResult(TimerRow Timer, IReadOnlyList<PausedRow> Paused, bool Completed);

/// <summary>What the strip reads and writes. SelfCheck stands in for it with made-up tasks.</summary>
internal interface ILifeOs
{
    Task<FocusRead> FocusAsync(CancellationToken cancellationToken);

    Task<ObjectivesRead> ObjectivesAsync(CancellationToken cancellationToken);

    /// <summary>Makes a Task one of today's objectives, or takes it off. The Task itself isn't changed.</summary>
    Task PickAsync(Guid task, bool picked, CancellationToken cancellationToken);

    /// <summary>A few open Tasks with every word given in their title.</summary>
    Task<IReadOnlyList<TaskRow>> FindTasksAsync(string words, CancellationToken cancellationToken);

    /// <summary>The running and paused timers.</summary>
    Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken);

    Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken);

    Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken);

    /// <summary>Gives a repeating Task the repetition it's owed by today, as the web does as it opens Tasks.</summary>
    Task SettleAsync(CancellationToken cancellationToken);

    /// <summary>A typed capture for the Inbox; the same <paramref name="request"/> again finishes the first.</summary>
    Task CaptureAsync(string text, string kind, Guid request, CancellationToken cancellationToken);

    /// <summary>A spoken one, with its recording only when that's to be kept.</summary>
    Task CaptureVoiceAsync(string transcript, string kind, VoiceRecording? keep, CancellationToken cancellationToken);

    /// <summary>Logs something done that was never a Task (CAP-7); the same <paramref name="request"/> again finishes the first.</summary>
    Task LogDoneAsync(string text, DateOnly on, Guid request, CancellationToken cancellationToken);

    /// <summary>What was logged on a day, and the Tasks completed on it.</summary>
    Task<IReadOnlyList<DoneRow>> DoneAsync(DateOnly day, CancellationToken cancellationToken);

    Task<IReadOnlyList<InboxRow>> InboxAsync(CancellationToken cancellationToken);

    /// <summary>Puts an item away until a day, when it's back in the Inbox (INBOX-5).</summary>
    Task ParkAsync(Guid item, DateOnly until, CancellationToken cancellationToken);

    /// <summary>Clears an item from the Inbox and changes nothing else about it.</summary>
    Task DismissAsync(Guid item, CancellationToken cancellationToken);

    /// <summary>Makes a Task planned for a day; answers its id.</summary>
    Task<Guid> NewTaskAsync(string title, string? description, DateOnly planned, CancellationToken cancellationToken);

    /// <summary>Makes a Task of an Inbox item, which leaves the Inbox; answers the Task's id.</summary>
    Task<Guid> MakeTaskAsync(Guid item, string title, CancellationToken cancellationToken);

    /// <summary>Plans a Task for a day.</summary>
    Task PlanAsync(Guid task, DateOnly day, CancellationToken cancellationToken);

    /// <summary>Puts an item back in the Inbox, parked or dismissed.</summary>
    Task FlagAsync(Guid item, CancellationToken cancellationToken);

    /// <summary>Today in Chris's home zone, which the PC may not be in.</summary>
    Task<DateOnly> TodayAsync(CancellationToken cancellationToken);

    /// <summary>The hour in Chris's home zone, 0 to 23.</summary>
    Task<int> HourAsync(CancellationToken cancellationToken);
}

/// <summary>A failure in words to show: the API's own refusal, or what kept it from answering.</summary>
internal class LifeOsException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>There's no session to use: sign in.</summary>
internal sealed class SignedOutException(string message) : LifeOsException(message);

/// <summary>The LifeOS API, as the web app calls it.</summary>
internal sealed class LifeOsClient(HttpClient http, Func<bool, CancellationToken, Task<string>> token, Func<CancellationToken, Task<PublicConfig>> config, TimeProvider clock)
    : ILifeOs
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<FocusRead> FocusAsync(CancellationToken cancellationToken)
        => SendAsync<FocusRead>(HttpMethod.Get, "api/focus", null, cancellationToken);

    public Task<ObjectivesRead> ObjectivesAsync(CancellationToken cancellationToken)
        => SendAsync<ObjectivesRead>(HttpMethod.Get, "api/focus/today", null, cancellationToken);

    public Task PickAsync(Guid task, bool picked, CancellationToken cancellationToken)
        => WriteAsync("api/focus/today", () => JsonContent.Create(new { taskId = task, picked }, options: Json), cancellationToken);

    public async Task<IReadOnlyList<TaskRow>> FindTasksAsync(string words, CancellationToken cancellationToken)
        => (await SendAsync<FoundRead>(
            HttpMethod.Get,
            $"api/browse?type=Task&limit=6&status=Not%20started&status=In%20progress&status=Waiting&text={Uri.EscapeDataString(words)}",
            null,
            cancellationToken)).Rows;

    public async Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken)
        => await SendAsync<List<TimerRow>>(HttpMethod.Get, "api/timers?active=true", null, cancellationToken);

    public Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken)
        => SendAsync<TimerResult>(HttpMethod.Post, "api/timer", new { task = task.ToString(), action }, cancellationToken);

    public Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/status", new { subject = task.ToString(), status }, cancellationToken);

    public Task SettleAsync(CancellationToken cancellationToken)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/tasks/settle", null, cancellationToken);

    public Task CaptureAsync(string text, string kind, Guid request, CancellationToken cancellationToken)
        => WriteAsync("api/capture", () => JsonContent.Create(new { text, type = kind, requestId = request.ToString() }, options: Json), cancellationToken);

    public Task CaptureVoiceAsync(string transcript, string kind, VoiceRecording? keep, CancellationToken cancellationToken)
        => WriteAsync(
            "api/capture/voice",
            () =>
            {
                MultipartFormDataContent form = new() { { new StringContent(kind), "type" }, { new StringContent(keep is null ? "false" : "true"), "keepAudio" } };
                if (transcript.Length > 0)
                {
                    form.Add(new StringContent(transcript), "transcript");
                }

                if (keep is not null)
                {
                    ByteArrayContent audio = new(keep.Bytes);
                    audio.Headers.ContentType = new MediaTypeHeaderValue(keep.ContentType);
                    form.Add(audio, "audio", keep.Filename);
                }

                return form;
            },
            cancellationToken);

    public Task LogDoneAsync(string text, DateOnly on, Guid request, CancellationToken cancellationToken)
        => WriteAsync("api/done", () => JsonContent.Create(new { text, on = Iso(on), requestId = request.ToString() }, options: Json), cancellationToken);

    public async Task<IReadOnlyList<DoneRow>> DoneAsync(DateOnly day, CancellationToken cancellationToken)
        => await SendAsync<List<DoneRow>>(HttpMethod.Get, $"api/done?from={Iso(day)}&to={Iso(day)}", null, cancellationToken);

    public async Task<IReadOnlyList<InboxRow>> InboxAsync(CancellationToken cancellationToken)
    {
        TimeZoneInfo home = await HomeAsync(cancellationToken);
        List<InboxRow> rows = await SendAsync<List<InboxRow>>(HttpMethod.Get, "api/inbox", null, cancellationToken);
        return [.. rows.Select(r => r with { TriagedAt = TimeZoneInfo.ConvertTime(r.TriagedAt, home) })];
    }

    public Task ParkAsync(Guid item, DateOnly until, CancellationToken cancellationToken)
        => WriteAsync("api/park", () => JsonContent.Create(new { item = item.ToString(), until = Iso(until) }, options: Json), cancellationToken);

    public Task DismissAsync(Guid item, CancellationToken cancellationToken)
        => WriteAsync("api/dismiss", () => JsonContent.Create(new { item = item.ToString() }, options: Json), cancellationToken);

    public async Task<Guid> NewTaskAsync(string title, string? description, DateOnly planned, CancellationToken cancellationToken)
    {
        Dictionary<string, string> attrs = new() { ["scheduled"] = Iso(planned) };
        if (description is not null)
        {
            attrs["description"] = description;
        }

        return (await SendAsync<CreatedRow>(HttpMethod.Post, "api/subjects", new { type = "Task", title, attrs }, cancellationToken)).Id;
    }

    public async Task<Guid> MakeTaskAsync(Guid item, string title, CancellationToken cancellationToken)
        => (await SendAsync<CreatedRow>(HttpMethod.Post, "api/promote", new { source = item.ToString(), type = "Task", title }, cancellationToken)).Id;

    public Task PlanAsync(Guid task, DateOnly day, CancellationToken cancellationToken)
        => WriteAsync(
            "api/attributes",
            () => JsonContent.Create(new { subject = task.ToString(), attrs = new Dictionary<string, string> { ["scheduled"] = Iso(day) } }, options: Json),
            cancellationToken);

    public Task FlagAsync(Guid item, CancellationToken cancellationToken)
        => WriteAsync("api/flag", () => JsonContent.Create(new { item = item.ToString() }, options: Json), cancellationToken);

    public async Task<DateOnly> TodayAsync(CancellationToken cancellationToken)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), await HomeAsync(cancellationToken)).DateTime);

    public async Task<int> HourAsync(CancellationToken cancellationToken)
        => TimeZoneInfo.ConvertTime(clock.GetUtcNow(), await HomeAsync(cancellationToken)).Hour;

    private async Task<TimeZoneInfo> HomeAsync(CancellationToken cancellationToken)
        => TimeZoneInfo.FindSystemTimeZoneById((await config(cancellationToken)).HomeTimeZone);

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await AnswerAsync(
            method, path, () => body is null ? null : JsonContent.Create(body, options: Json), cancellationToken);
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
                ?? throw new LifeOsException("LifeOS sent an empty answer.");
        }
        catch (JsonException ex)
        {
            throw new LifeOsException("LifeOS sent an answer this app can't read. It may need an update.", ex);
        }
    }

    /// <summary>A write whose answer says nothing more than that it landed.</summary>
    private async Task WriteAsync(string path, Func<HttpContent?> body, CancellationToken cancellationToken)
        => (await AnswerAsync(HttpMethod.Post, path, body, cancellationToken)).Dispose();

    /// <summary>The API's answer, or its refusal thrown. <paramref name="body"/> is made for each try: sending one uses it up.</summary>
    private async Task<HttpResponseMessage> AnswerAsync(HttpMethod method, string path, Func<HttpContent?> body, CancellationToken cancellationToken)
    {
        // A token the API turns down is renewed once; the write it came with was never run.
        HttpResponseMessage response = await OnceAsync(renew: false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            response = await OnceAsync(renew: true);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw await RefusalAsync(response, cancellationToken);
        }

        async Task<HttpResponseMessage> OnceAsync(bool renew)
        {
            using HttpRequestMessage request = new(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await token(renew, cancellationToken));
            request.Content = body();
            return await Web.SendAsync(http, request, cancellationToken);
        }
    }

    private static async Task<LifeOsException> RefusalAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        switch (response.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                return new SignedOutException("Your sign-in ended. Sign in again.");
            case HttpStatusCode.Forbidden:
                return new SignedOutException("That Google account can't use this LifeOS.");
        }

        try
        {
            JsonElement error = await response.Content.ReadFromJsonAsync<JsonElement>(Json, cancellationToken);
            if (error.ValueKind == JsonValueKind.Object && error.TryGetProperty("error", out JsonElement text) && text.ValueKind == JsonValueKind.String)
            {
                return new LifeOsException(text.GetString()!);
            }
        }
        catch (JsonException)
        {
            // Not the API's own refusal, such as a proxy's error page.
        }

        return new LifeOsException($"LifeOS couldn't answer ({(int)response.StatusCode}).");
    }
}

internal static class Web
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan UploadPatience = TimeSpan.FromMinutes(5);

    /// <summary>Sends, and says a network failure in words. A recording gets longer to upload.</summary>
    public static async Task<HttpResponseMessage> SendAsync(HttpClient http, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(request.Content is MultipartContent ? UploadPatience : Patience);
        try
        {
            return await http.SendAsync(request, limit.Token);
        }
        catch (HttpRequestException ex)
        {
            throw new LifeOsException("Can't reach LifeOS. Check your connection.", ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new LifeOsException("LifeOS took too long to answer.", ex);
        }
    }
}
