using System.Globalization;
using LifeOs.Api.Auth;
using LifeOs.Api.Mcp;
using LifeOs.Api.Read;
using LifeOs.Application.Subjects;

namespace LifeOs.Api.Http;

/// <summary>
/// Things Chris did (CAP-7). Days are home-zone <c>yyyy-MM-dd</c>.
/// <list type="bullet">
/// <item><c>POST /api/done</c>: logs something that was never a Task, as <c>bsk log activity</c> does.</item>
/// <item><c>GET /api/done?from=&amp;to=</c>: what was logged and the Tasks completed over the days
/// (today by default), newest first.</item>
/// <item><c>POST /api/done/{id}</c> and <c>/{id}/delete</c>: corrects or removes something logged.</item>
/// </list>
/// </summary>
public static class DoneEndpoints
{
    public static void MapDoneEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/done")
            .WithTags("Done")
            .RequireAuthorization(AuthServiceCollectionExtensions.AllowlistedUserPolicy);

        api.MapGet("", List).WithName("GetDone")
            .Produces<IReadOnlyList<DoneItem>>()
            .Produces<ApiError>(StatusCodes.Status400BadRequest);
        api.MapPost("", Log).WithName("LogDone")
            .Produces(StatusCodes.Status200OK)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces<ApiError>(StatusCodes.Status409Conflict);
        api.MapPost("/{id:guid}", Correct).WithName("CorrectDone")
            .Produces(StatusCodes.Status200OK)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces<ApiError>(StatusCodes.Status404NotFound);
        api.MapPost("/{id:guid}/delete", Remove).WithName("RemoveDone")
            .Produces(StatusCodes.Status200OK)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces<ApiError>(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> List(
        string? from, string? to, DoneReader reader, AgentAccessStore agents, CancellationToken cancellationToken)
    {
        var today = await reader.TodayAsync(cancellationToken);
        if (!TryDay(to, today, out var last) || !TryDay(from, last, out var first))
        {
            return Results.BadRequest(new ApiError("from and to are days. Send them as yyyy-MM-dd."));
        }

        if (first > last || last.DayNumber - first.DayNumber >= DoneReader.MaxDays)
        {
            return Results.BadRequest(new ApiError($"from must be on or before to, at most {DoneReader.MaxDays} days apart."));
        }

        return Results.Ok(await reader.ListAsync(first, last, await agents.SourcesAsync(cancellationToken), cancellationToken));
    }

    private static async Task<IResult> Log(LogDoneBody body, ActivityService activities, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Text))
        {
            return Results.BadRequest(new ApiError("text is required."));
        }

        if (!TryDay(body.On, out var on))
        {
            return Results.BadRequest(new ApiError(BadDay));
        }

        string? requestId = null;
        if (!string.IsNullOrWhiteSpace(body.RequestId))
        {
            if (!Guid.TryParse(body.RequestId.Trim(), out var id))
            {
                return Results.BadRequest(new ApiError("requestId is a UUID."));
            }

            requestId = id.ToString("D");
        }

        await activities.LogAsync(
            new ActivityInput(body.Text, On: on, About: body.About, ExternalId: requestId), cancellationToken);
        return Results.Ok();
    }

    private static async Task<IResult> Correct(
        Guid id, CorrectDoneBody body, ActivityService activities, CancellationToken cancellationToken)
    {
        if (!TryDay(body.On, out var on))
        {
            return Results.BadRequest(new ApiError(BadDay));
        }

        await activities.CorrectAsync(id, new DoneCorrection(body.Text, on, body.About), cancellationToken);
        return Results.Ok();
    }

    private static async Task<IResult> Remove(Guid id, ActivityService activities, CancellationToken cancellationToken)
    {
        await activities.RemoveAsync(id, cancellationToken: cancellationToken);
        return Results.Ok();
    }

    private const string BadDay = "on is a day. Send it as yyyy-MM-dd.";

    private static bool TryDay(string? text, out DateOnly? day)
    {
        var read = TryDay(text, default, out var value);
        day = string.IsNullOrWhiteSpace(text) ? null : value;
        return read;
    }

    private static bool TryDay(string? text, DateOnly fallback, out DateOnly day)
    {
        day = fallback;
        return string.IsNullOrWhiteSpace(text)
            || DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
    }
}

public sealed class LogDoneBody
{
    /// <summary>What was done, in Chris's words.</summary>
    public string Text { get; set; } = "";

    /// <summary>The day it was done, <c>yyyy-MM-dd</c>, today or earlier; today when left out.</summary>
    public string? On { get; set; }

    /// <summary>The items it's about, each an id, URN, short id or title.</summary>
    public List<string>? About { get; set; }

    /// <summary>A UUID kept across retries of one entry, so a retry doesn't log twice.</summary>
    public string? RequestId { get; set; }
}

/// <summary>What to change of something logged; what's left out stays as it is.</summary>
public sealed class CorrectDoneBody
{
    /// <summary>What was done, in Chris's words.</summary>
    public string? Text { get; set; }

    /// <summary>The day it was done, <c>yyyy-MM-dd</c>, today or earlier.</summary>
    public string? On { get; set; }

    /// <summary>The items it's about, each an id, URN, short id or title; an empty list is about nothing.</summary>
    public List<string>? About { get; set; }
}
