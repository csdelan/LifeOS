using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using LifeOs.Api.Mcp;
using LifeOs.Application.Subjects;
using LifeOs.Cli;
using LifeOs.Domain;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR174: a typed attribute (a day, a time, a flag, a priority, a link) is checked once,
/// in the kernel, so every door refuses the same bad value in the same words and stores the same
/// form. Only the agent door checked them: <c>bsk set due=11/30/2026</c> and the item page's edit
/// stored the text for good, and every list that compares days as text then misread the item.
/// </summary>
public sealed class AttributeValuesTests(ClassDatabase classDb) : IClassFixture<ClassDatabase>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(SubjectTypes.Task, "due", "2026-12-01", "2026-12-01")]
    [InlineData(SubjectTypes.Task, "due", " 2026-12-01 ", "2026-12-01")]
    [InlineData(SubjectTypes.Task, "priority", "high", "High")]
    [InlineData(SubjectTypes.Task, "estimated_duration", "1h 30m", "1h 30m")]
    [InlineData(SubjectTypes.Appointment, "start", "09:30", "09:30")]
    [InlineData(SubjectTypes.Appointment, "all_day", "True", "true")]
    [InlineData(SubjectTypes.Appointment, "meeting_link", "https://example.test/room", "https://example.test/room")]
    [InlineData(SubjectTypes.Habit, "start", "2026-01-05", "2026-01-05")]
    [InlineData(SubjectTypes.Habit, "allows_partial", "FALSE", "false")]
    [InlineData(SubjectTypes.Problem, "date_identified", "2026-11-22", "2026-11-22")]
    // A key the table doesn't list is free text, and a Task's start is a day where an Appointment's is a time.
    [InlineData(SubjectTypes.Task, "description", "11/30/2026", "11/30/2026")]
    [InlineData(SubjectTypes.Task, "start", "2026-12-01", "2026-12-01")]
    [InlineData(SubjectTypes.Task, "due", "", "")]
    public void A_good_value_is_stored_in_its_one_form(string type, string key, string value, string stored)
    {
        Assert.Equal(stored, AttributeValues.Check(type, key, value));
    }

    [Theory]
    [InlineData(SubjectTypes.Task, "due", "11/30/2026", "due is a day as yyyy-MM-dd")]
    [InlineData(SubjectTypes.Task, "scheduled", "tomorrow", "scheduled is a day as yyyy-MM-dd")]
    [InlineData(SubjectTypes.Commitment, "due", "2026-13-01", "due is a day as yyyy-MM-dd")]
    [InlineData(SubjectTypes.Goal, "target_date", "Dec 2026", "target_date is a day as yyyy-MM-dd")]
    [InlineData(SubjectTypes.Task, "priority", "urgent", "priority is Low, Medium, High")]
    [InlineData(SubjectTypes.Appointment, "start", "3pm", "start is a time as HH:mm")]
    [InlineData(SubjectTypes.Appointment, "all_day", "maybe", "all_day is true or false")]
    [InlineData(SubjectTypes.Appointment, "meeting_link", "javascript:alert(1)", "meeting_link is an http or https address")]
    [InlineData(SubjectTypes.Habit, "end", "never", "end is a day as yyyy-MM-dd")]
    [InlineData(SubjectTypes.Decision, "decision_date", "soon", "decision_date is a day as yyyy-MM-dd")]
    public void A_bad_value_is_refused_in_words(string type, string key, string value, string refusal)
    {
        var error = Assert.Throws<ArgumentException>(() => AttributeValues.Check(type, key, value));
        Assert.Contains(refusal, error.Message, StringComparison.Ordinal);

        Assert.False(AttributeValues.TryCanonical(type, key, value, out _, out var why));
        Assert.Equal(error.Message, why);
    }

    [Fact]
    public void An_estimate_is_short()
    {
        var longest = new string('x', AttributeValues.MaxEstimateLength);
        Assert.Equal(longest, AttributeValues.Check(SubjectTypes.Task, "estimated_duration", longest));
        Assert.Throws<ArgumentException>(() => AttributeValues.Check(SubjectTypes.Task, "estimated_duration", longest + "x"));
    }

    // The agent door checks which fields an agent may set; what a value may be is the kernel's.
    [Fact]
    public void Every_typed_field_an_agent_sets_is_checked_by_the_kernel()
    {
        string[] freeText = [AgentFieldKeys.Description, AgentFieldKeys.Location, AgentFieldKeys.Notes, AgentFieldKeys.Area];
        var missing = AgentItemWrites.FieldTypes
            .Where(f => !freeText.Contains(f.Key))
            .SelectMany(f => f.Value.Select(type => (Type: type, Field: f.Key)))
            .Where(x => !AttributeValues.KeysFor(x.Type).Contains(x.Field))
            .Select(x => $"{x.Type}.{x.Field}")
            .ToList();

        Assert.Empty(missing);
        Assert.Equal(AgentItemWrites.Priorities, AttributeValues.Priorities);
    }

    [Fact]
    public async Task Every_door_refuses_a_bad_day_and_stores_a_priority_in_its_one_form()
    {
        await using var kernel = classDb.Kernel();
        var subjects = kernel.GetRequiredService<SubjectService>();
        var task = await subjects.CreateAsync(SubjectTypes.Task, $"Paint the shed {Guid.NewGuid():N}", "{}", cancellationToken: Ct);
        const string refusal = "due is a day as yyyy-MM-dd";

        // The service bsk set and the item page's edit share.
        var service = await Assert.ThrowsAsync<ArgumentException>(() => kernel.GetRequiredService<AttributeService>()
            .SetAsync(task.Urn, [new AttributeAssignment("due", "11/30/2026")], Ct));
        Assert.Contains(refusal, service.Message, StringComparison.Ordinal);

        // bsk set, and bsk new --attr.
        var (exit, _, error) = await BskAsync(["set", task.Urn, "due=11/30/2026"]);
        Assert.Equal(1, exit);
        Assert.Contains(refusal, error, StringComparison.Ordinal);
        var made = await BskAsync(["new", "Task", $"Buy paint {Guid.NewGuid():N}", "--attr", "priority=urgent"]);
        Assert.Equal(1, made.Exit);
        Assert.Contains("priority is Low, Medium, High", made.Error, StringComparison.Ordinal);

        // POST /api/attributes and POST /api/subjects.
        await using var host = await ApiTestHost.StartAsync(classDb.ConnectionString, Ct);
        var edit = await host.Client.PostAsJsonAsync(
            "/api/attributes", new { subject = task.Id.ToString(), attrs = new Dictionary<string, string> { ["due"] = "11/30/2026", ["description"] = "Two coats." } }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, edit.StatusCode);
        Assert.Contains(refusal, (await edit.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("error").GetString(), StringComparison.Ordinal);
        var title = $"Dentist {Guid.NewGuid():N}";
        var create = await host.Client.PostAsJsonAsync(
            "/api/subjects", new { type = "Appointment", title, attrs = new Dictionary<string, string> { ["date"] = "2026-12-03", ["start"] = "3pm" } }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
        Assert.Contains("start is a time as HH:mm", (await create.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("error").GetString(), StringComparison.Ordinal);

        // Nothing was written by any of them.
        Assert.Null(await ReadAttributeAsync(task.Id, "due"));
        Assert.Null(await ReadAttributeAsync(task.Id, "description"));
        Assert.Equal(0, await CountAsync("SELECT count(*) FROM bsk.subject WHERE title = @title;", new { title }));

        // A good value is stored in its one form, whichever door it came through.
        var stored = await host.Client.PostAsJsonAsync(
            "/api/attributes", new { subject = task.Id.ToString(), attrs = new Dictionary<string, string> { ["priority"] = "high", ["due"] = " 2026-12-01 " } }, Ct);
        Assert.True(stored.IsSuccessStatusCode, await stored.Content.ReadAsStringAsync(Ct));
        Assert.Equal("High", await ReadAttributeAsync(task.Id, "priority"));
        Assert.Equal("2026-12-01", await ReadAttributeAsync(task.Id, "due"));
        var viaBsk = await BskAsync(["new", "Appointment", $"Haircut {Guid.NewGuid():N}", "--attr", "date=2026-12-03", "all_day=True", "--json"]);
        Assert.True(viaBsk.Exit == 0, viaBsk.Error);
        var id = JsonDocument.Parse(viaBsk.Out).RootElement.GetProperty("id").GetGuid();
        Assert.Equal("true", await ReadAttributeAsync(id, "all_day"));
    }

    /// <summary>
    /// Code review CR227: a typed key in another case was checked as the key it meant and stored as
    /// typed, so <c>bsk set due</c> spelled <c>Due</c> said it had set the day and no view read it.
    /// Every typed key, on every type, is stored in its one spelling by an edit and by a create.
    /// </summary>
    [Fact]
    public async Task A_typed_key_in_another_case_is_stored_in_its_one_spelling()
    {
        await using var kernel = classDb.Kernel();
        var edits = kernel.GetRequiredService<AttributeService>();
        var task = await kernel.GetRequiredService<SubjectService>()
            .CreateAsync(SubjectTypes.Task, $"Mend the gate {Guid.NewGuid():N}", "{}", cancellationToken: Ct);

        var set = await edits.SetAsync(task.Urn, [new AttributeAssignment("Due", "2026-12-01")], Ct);
        Assert.Equal(["due"], set.SetKeys);
        Assert.Equal("2026-12-01", await ReadAttributeAsync(task.Id, "due"));
        Assert.Null(await ReadAttributeAsync(task.Id, "Due"));

        // Cleared by either spelling, and so is one stored before under the wrong one.
        await edits.SetAsync(task.Urn, [new AttributeAssignment("DUE", null)], Ct);
        Assert.Null(await ReadAttributeAsync(task.Id, "due"));

        var (exit, output, error) = await BskAsync(
            ["new", "Task", $"Oil the gate {Guid.NewGuid():N}", "--attr", "Due=2026-12-02", "PRIORITY=high", "--json"]);
        Assert.True(exit == 0, error);
        var made = JsonDocument.Parse(output).RootElement.GetProperty("id").GetGuid();
        Assert.Equal("2026-12-02", await ReadAttributeAsync(made, "due"));
        Assert.Equal("High", await ReadAttributeAsync(made, "priority"));
        Assert.Null(await ReadAttributeAsync(made, "Due"));
    }

    private async Task<(int Exit, string Out, string Error)> BskAsync(string[] args)
        => await ConsoleCapture.RunAsync(() => BskRoot.Create().Command
            .Parse([.. args, "--connection", classDb.ConnectionString])
            .InvokeAsync(cancellationToken: Ct));

    private async Task<string?> ReadAttributeAsync(Guid id, string key)
    {
        await using var connection = new NpgsqlConnection(classDb.ConnectionString);
        return await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT attributes->>@key FROM bsk.subject WHERE id = @id;", new { id, key }, cancellationToken: Ct));
    }

    private async Task<long> CountAsync(string sql, object args)
    {
        await using var connection = new NpgsqlConnection(classDb.ConnectionString);
        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(sql, args, cancellationToken: Ct));
    }
}
