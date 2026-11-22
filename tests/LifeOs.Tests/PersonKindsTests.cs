using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using LifeOs.Application.Subjects;
using LifeOs.Domain;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR176: "this Person is an AI agent" is one test, <see cref="PersonKinds"/>, where it
/// was written six times (two in C# that trimmed, four in SQL that didn't), so a kind of
/// <c>"ai "</c> could take a job but not write. A write now stores the kind in its one form, so the
/// SQL copies that remain read what the services read.
/// </summary>
public sealed class PersonKindsTests(ClassDatabase classDb) : IClassFixture<ClassDatabase>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("ai", "ai")]
    [InlineData(" AI ", "ai")]
    [InlineData("Human", "human")]
    [InlineData("", "human")]
    [InlineData(null, "human")]
    [InlineData("robot", null)]
    public void A_kind_has_one_stored_form(string? kind, string? canonical)
    {
        Assert.Equal(canonical, PersonKinds.Canonical(kind));
    }

    [Theory]
    [InlineData("ai", true)]
    [InlineData(" Ai ", true)]
    [InlineData("human", false)]
    [InlineData(null, false)]
    public void An_agent_is_told_from_a_human_however_the_kind_was_written(string? kind, bool agent)
    {
        Assert.Equal(agent, PersonKinds.IsAgent(kind));
    }

    [Fact]
    public async Task Every_door_stores_a_kind_in_its_one_form_and_refuses_another()
    {
        await using var kernel = classDb.Kernel();
        var made = await kernel.GetRequiredService<SubjectCreationService>().CreateAsync(
            SubjectTypes.Person, $"Claude {Guid.NewGuid():N}", JsonSerializer.Serialize(new { person_kind = " AI " }), cancellationToken: Ct);
        Assert.Equal(PersonKinds.Ai, await KindAsync(made.Subject.Id));

        var attributes = kernel.GetRequiredService<AttributeService>();
        await attributes.SetAsync(made.Subject.Urn, [new AttributeAssignment(PersonKinds.AttributeKey, "Human")], Ct);
        Assert.Equal(PersonKinds.Human, await KindAsync(made.Subject.Id));

        var refused = await Assert.ThrowsAsync<ArgumentException>(
            () => attributes.SetAsync(made.Subject.Urn, [new AttributeAssignment(PersonKinds.AttributeKey, "robot")], Ct));
        Assert.Contains("person_kind is human or ai", refused.Message, StringComparison.Ordinal);
        Assert.Equal(PersonKinds.Human, await KindAsync(made.Subject.Id));
    }

    /// <summary>
    /// The kernel, the API, the CLI and the Contracts spell the agent kind only in
    /// <see cref="PersonKinds"/>. The Pilot keeps copies of the kernel's vocabularies by design
    /// (it talks to the kernel through <c>bsk</c>), and <c>PilotVocabDriftTests</c> is where a copy
    /// is compared.
    /// </summary>
    [Fact]
    public void The_agent_kind_is_spelled_once()
    {
        var source = Path.Combine(RepoRoot.Path, "src");
        var spelled = new Regex("""["']ai["']""");
        var found = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (File: Path.GetRelativePath(source, f), Path: f))
            .Where(f => !f.File.StartsWith("LifeOs.Pilot" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Where(f => f.File != Path.Combine("LifeOs.Domain", "PersonKinds.cs"))
            .SelectMany(f => File.ReadLines(f.Path).Select((line, i) => (f.File, Line: i + 1, Text: line)))
            .Where(l => spelled.IsMatch(l.Text))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}")
            .ToList();

        Assert.Empty(found);
    }

    private async Task<string?> KindAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(classDb.ConnectionString);
        return await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT attributes->>'person_kind' FROM bsk.subject WHERE id = @id;", new { id }, cancellationToken: Ct));
    }
}
