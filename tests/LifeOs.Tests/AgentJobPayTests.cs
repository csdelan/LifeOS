using System.Text.Json;
using Dapper;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Rewards;
using LifeOs.Application.Subjects;
using LifeOs.Domain;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LifeOs.Tests;

/// <summary>
/// A job pays nothing when an agent closes it (agent-access plan §6.5, decision 5): neither its
/// completion nor its timer time, then or at a later sweep, whoever it's assigned to by then. A job
/// Chris closes himself pays, and so does a Task an agent completes that isn't assigned to an AI.
/// </summary>
public sealed class AgentJobPayTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_job_an_agent_closes_pays_nothing_and_a_later_sweep_or_unassigning_changes_nothing()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var agent = AgentKernel(db);
        await db.Get<RewardService>().OpenAsync(DateTimeOffset.UtcNow.AddHours(-2), Ct);
        var claude = await PersonAsync(db, "ai");
        var job = await TaskAsync(db);
        await db.Get<BountyService>().SetAsync(
            job.Urn, BountyTriggers.Timed, new Dictionary<string, long> { [Currencies.Xp] = 2 }, everyMinutes: 15, Ct);
        await TimeAsync(db, job, (60, "start"), (30, "stop"));
        await db.Get<PeopleService>().AddAsync(job.Urn, claude.Urn, PersonRoles.Assignee, Ct);

        var closed = await agent.GetRequiredService<StatusService>().ChangeStatusAsync(job.Urn, "Completed", Ct);

        Assert.Empty(closed.Awards);
        Assert.False(closed.FollowUpsPending);
        Assert.Empty(await PaidAsync(db, job));
        await using (var owner = new NpgsqlConnection(db.ConnectionString))
        {
            var payload = await owner.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT payload::text FROM bsk.event WHERE id = @id;", new { id = closed.EventId }, cancellationToken: Ct));
            using var read = JsonDocument.Parse(payload!);
            Assert.True(read.RootElement.GetProperty(AgentJobClose.PayloadKey).GetBoolean());
            // The view BI reads as "due right now" says the same as the reconcile (migration 0078, CR182).
            Assert.Equal(0, await DueRowsAsync(owner, job));
        }

        // A sweep doesn't pay it, and neither does taking the agent off it afterwards.
        Assert.DoesNotContain(await db.Get<RewardService>().ReconcileAllAsync(Ct), a => a.Subject?.Id == job.Id);
        await db.Get<PeopleService>().RemoveAsync(job.Urn, claude.Urn, PersonRoles.Assignee, Ct);
        Assert.DoesNotContain(await db.Get<RewardService>().ReconcileAllAsync(Ct), a => a.Subject?.Id == job.Id);
        Assert.Empty(await PaidAsync(db, job));
    }

    [Fact]
    public async Task A_job_Chris_closes_pays_and_an_agent_reclosing_it_takes_that_back()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var agent = AgentKernel(db);
        var claude = await PersonAsync(db, "ai");
        var job = await TaskAsync(db);
        await db.Get<PeopleService>().AddAsync(job.Urn, claude.Urn, PersonRoles.Assignee, Ct);
        var chris = db.Get<StatusService>();
        var asAgent = agent.GetRequiredService<StatusService>();

        var his = await chris.ChangeStatusAsync(job.Urn, "Completed", Ct);
        Assert.Contains(his.Awards, a => a.Entry == LedgerEntries.Earn);
        Assert.NotEmpty(await PaidAsync(db, job));
        await using var owner = new NpgsqlConnection(db.ConnectionString);
        Assert.Equal(1, await DueRowsAsync(owner, job));

        await asAgent.ChangeStatusAsync(job.Urn, "In progress", Ct);
        Assert.Empty(await PaidAsync(db, job));

        var agents = await asAgent.ChangeStatusAsync(job.Urn, "Completed", Ct);
        Assert.Empty(agents.Awards);
        Assert.Empty(await PaidAsync(db, job));
        Assert.Equal(0, await DueRowsAsync(owner, job));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("human")]
    public async Task A_Task_not_assigned_to_an_AI_still_pays_when_an_agent_completes_it(string? assignee)
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var agent = AgentKernel(db);
        var task = await TaskAsync(db);
        if (assignee is not null)
        {
            var person = await PersonAsync(db, assignee);
            await db.Get<PeopleService>().AddAsync(task.Urn, person.Urn, PersonRoles.Assignee, Ct);
        }

        var done = await agent.GetRequiredService<StatusService>().ChangeStatusAsync(task.Urn, "Completed", Ct);

        Assert.Contains(done.Awards, a => a.Entry == LedgerEntries.Earn);
        Assert.NotEmpty(await PaidAsync(db, task));
    }

    [Fact]
    public async Task A_job_an_agent_closes_does_not_open_the_wallet()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await using var agent = AgentKernel(db);
        var claude = await PersonAsync(db, "ai");
        var job = await TaskAsync(db);
        await db.Get<PeopleService>().AddAsync(job.Urn, claude.Urn, PersonRoles.Assignee, Ct);

        await agent.GetRequiredService<StatusService>().ChangeStatusAsync(job.Urn, "Completed", Ct);

        Assert.Null(await db.Get<ILedgerRepository>().GetOpenedAtAsync(Ct));
    }

    private static ServiceProvider AgentKernel(DomainTestDatabase db)
        => db.Services(KernelSources.Agent("job-pay-agent")).BuildServiceProvider();

    private static Task<SubjectRef> TaskAsync(DomainTestDatabase db)
        => db.Get<SubjectService>().CreateAsync(SubjectTypes.Task, $"Job {Guid.NewGuid():N}", "{}", cancellationToken: Ct);

    private static Task<SubjectRef> PersonAsync(DomainTestDatabase db, string kind)
        => db.Get<SubjectService>().CreateAsync(
            SubjectTypes.Person, $"Person {Guid.NewGuid():N}", JsonSerializer.Serialize(new { person_kind = kind }),
            cancellationToken: Ct);

    private static Task<IReadOnlyList<PaidAward>> PaidAsync(DomainTestDatabase db, SubjectRef subject)
        => db.Get<ILedgerRepository>().GetPaidAsync(subject.Id, Ct);

    /// <summary>The awards <c>bsk.v_reward_due</c> itself lists for the subject: what a reader outside the kernel sees as due.</summary>
    private static Task<int> DueRowsAsync(NpgsqlConnection owner, SubjectRef subject)
        => owner.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT count(*) FROM bsk.v_reward_due WHERE subject_id = @id;", new { id = subject.Id }, cancellationToken: Ct));

    /// <summary>Timer actions, each <c>(minutes ago, action)</c>, written as the timer writes them.</summary>
    private static async Task TimeAsync(
        DomainTestDatabase db, SubjectRef task, params (double MinutesAgo, string Action)[] actions)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (minutesAgo, action) in actions)
        {
            await db.Get<IEventStore>().AppendAsync(new NewEvent(
                EventKinds.Activity, Provenances.Declared, now.AddMinutes(-minutesAgo), now, KernelSources.Cli,
                PayloadJson: JsonSerializer.Serialize(new { subject_id = task.Id.ToString(), timer = action })), Ct);
        }
    }
}
