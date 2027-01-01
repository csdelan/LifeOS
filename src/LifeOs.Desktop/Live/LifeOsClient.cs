using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LifeOs.Desktop.Live;

/// <summary>A Task as <c>/api/focus</c> lists it, as much as the strip shows.</summary>
internal sealed record TaskRow(Guid Id, string Title, string? Status = null, string? Due = null, string? Scheduled = null);

internal sealed record FocusTitle(string Title, string SubjectId);

/// <summary><c>GET /api/focus</c>: the focus goal, and the open Tasks due or planned on or before today.</summary>
internal sealed record FocusRead(FocusTitle PrimaryFocus, IReadOnlyList<TaskRow> DueAndOverdue);

/// <summary>A Task's timer. The seconds leave out the stretch running since <see cref="RunningSince"/>.</summary>
internal sealed record TimerRow(
    Guid SubjectId,
    string SubjectTitle,
    string State,
    DateTimeOffset? RunningSince,
    long TotalSeconds,
    long SessionSeconds,
    DateTimeOffset LastChangedAt);

internal sealed record PausedRow(string Title);

internal sealed record TimerResult(TimerRow Timer, IReadOnlyList<PausedRow> Paused, bool Completed);

/// <summary>What the strip reads and writes. SelfCheck stands in for it with made-up tasks.</summary>
internal interface ILifeOs
{
    Task<FocusRead> FocusAsync(CancellationToken cancellationToken);

    /// <summary>The running and paused timers.</summary>
    Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken);

    Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken);

    Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken);

    /// <summary>Gives a repeating Task the repetition it's owed by today, as the web does as it opens Tasks.</summary>
    Task SettleAsync(CancellationToken cancellationToken);

    /// <summary>Today in Chris's home zone, which the PC may not be in.</summary>
    Task<DateOnly> TodayAsync(CancellationToken cancellationToken);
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

    public async Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken)
        => await SendAsync<List<TimerRow>>(HttpMethod.Get, "api/timers?active=true", null, cancellationToken);

    public Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken)
        => SendAsync<TimerResult>(HttpMethod.Post, "api/timer", new { task = task.ToString(), action }, cancellationToken);

    public Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/status", new { subject = task.ToString(), status }, cancellationToken);

    public Task SettleAsync(CancellationToken cancellationToken)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/tasks/settle", null, cancellationToken);

    public async Task<DateOnly> TodayAsync(CancellationToken cancellationToken)
    {
        string zone = (await config(cancellationToken)).HomeTimeZone;
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(zone)).DateTime);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        // A token the API turns down is renewed once; the write it came with was never run.
        HttpResponseMessage response = await OnceAsync(renew: false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            response = await OnceAsync(renew: true);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await RefusalAsync(response, cancellationToken);
            }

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

        async Task<HttpResponseMessage> OnceAsync(bool renew)
        {
            using HttpRequestMessage request = new(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await token(renew, cancellationToken));
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, options: Json);
            }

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
    /// <summary>Sends, and says a network failure in words.</summary>
    public static async Task<HttpResponseMessage> SendAsync(HttpClient http, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await http.SendAsync(request, cancellationToken);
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
