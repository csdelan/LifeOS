using System.Reflection;
using System.Text.Json;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Rewards;
using LifeOs.Application.Subjects;
using LifeOs.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR186: an item's reversal guarded only "this key is still paid". A re-price landing
/// between the reconcile's read and its write kept the key paid, so the stale reversal passed and
/// gave back the old amount, leaving the key paid the difference for good.
/// </summary>
public sealed class ItemReversalRaceTests(PostgresFixture postgres)
{
    private const long RaisedBy = 10;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_reversal_decided_against_an_earn_since_repriced_retries_and_leaves_nothing_paid()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        await db.Get<RewardService>().OpenAsync(DateTimeOffset.UtcNow.AddHours(-2), Ct);
        var task = await db.Get<SubjectService>().CreateAsync(SubjectTypes.Task, "Raced", cancellationToken: Ct);
        await db.Get<StatusService>().ChangeStatusAsync(task.Urn, "Completed", Ct);
        Assert.NotEmpty(await db.Get<ILedgerRepository>().GetPaidAsync(task.Id, Ct));

        var racing = RacingLedger.Over(db.Get<ILedgerRepository>(), task);
        var services = db.Services();
        services.AddSingleton(racing);
        await using var kernel = services.BuildServiceProvider();

        await kernel.GetRequiredService<StatusService>().ChangeStatusAsync(task.Urn, "Not started", Ct);

        Assert.True(((RacingLedger)racing).Raced);
        Assert.Empty(await db.Get<ILedgerRepository>().GetPaidAsync(task.Id, Ct));
    }

    /// <summary>A ledger on which, just after the first read of what's paid, another writer re-prices it.</summary>
    public class RacingLedger : DispatchProxy
    {
        private ILedgerRepository _inner = null!;
        private SubjectRef _subject = null!;

        public bool Raced { get; private set; }

        public static ILedgerRepository Over(ILedgerRepository inner, SubjectRef subject)
        {
            var proxy = Create<ILedgerRepository, RacingLedger>();
            var racing = (RacingLedger)(object)proxy;
            racing._inner = inner;
            racing._subject = subject;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var result = targetMethod!.Invoke(_inner, args);
            return targetMethod.Name == nameof(ILedgerRepository.GetPaidAsync) && !Raced
                ? RaceAfterAsync((Task<IReadOnlyList<PaidAward>>)result!)
                : result;
        }

        private async Task<IReadOnlyList<PaidAward>> RaceAfterAsync(Task<IReadOnlyList<PaidAward>> read)
        {
            var paid = await read;
            if (paid.Count == 0)
            {
                return paid;
            }

            Raced = true;
            var award = paid[0];
            var now = DateTimeOffset.UtcNow;
            await _inner.AppendAsync(
                [
                    Write(award, LedgerEntries.Reversal, award.Net.ToDictionary(kv => kv.Key, kv => -kv.Value), now, expectPaid: true),
                    Write(award, LedgerEntries.Earn, award.Net.ToDictionary(kv => kv.Key, kv => kv.Value + RaisedBy), now.AddMilliseconds(1), expectPaid: false),
                ],
                TestContext.Current.CancellationToken);
            return paid;
        }

        private LedgerWrite Write(
            PaidAward award, string entry, Dictionary<string, long> amounts, DateTimeOffset at, bool expectPaid)
            => new(
                new NewEvent(
                    EventKinds.Ledger, Provenances.Derived, at, at, KernelSources.Cli,
                    PayloadJson: JsonSerializer.Serialize(new
                    {
                        entry,
                        amounts,
                        award_key = award.AwardKey,
                        trigger = award.Trigger,
                        subject_id = _subject.Id.ToString(),
                    }),
                    DerivedFrom: [award.LastEventId]),
                [new SubjectEventEdge(_subject.Id, SubjectEventRelations.Concerns, Provenances.Derived)],
                GuardBalance: false,
                AwardKey: award.AwardKey,
                ExpectPaid: expectPaid);
    }
}
