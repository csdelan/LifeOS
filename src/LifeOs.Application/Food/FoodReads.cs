using LifeOs.Application.Abstractions;
using LifeOs.Application.Rewards;
using LifeOs.Domain;

namespace LifeOs.Application.Food;

/// <summary>
/// The Food Log's reads (FOOD-1..4, food-log plan §3.6): one day, a range of days and recent
/// entries, each day with its score and what the ledger pays it. Nothing here writes, so a
/// host can build it on the reader connection (the API's <c>FoodReader</c>) as well as behind
/// <see cref="FoodLogService"/>, and both read alike.
/// </summary>
public sealed class FoodReads(IFoodLogRepository food, ILedgerRepository ledger, IHomeCalendar calendar)
{
    /// <summary>The widest range <see cref="GetDaysAsync"/> answers.</summary>
    public const int MaxRangeDays = 62;

    /// <summary>The most recent entries <see cref="GetRecentAsync"/> answers.</summary>
    public const int MaxRecent = 100;

    /// <summary>
    /// The most days <see cref="GetDrinkDaysAsync"/> answers: the drinks chart's twelve months, and
    /// the 29 days before them that its first 30-day average reads.
    /// </summary>
    public const int MaxDrinkDays = 400;

    /// <summary>The diet rules days are scored with.</summary>
    public DietRules Rules { get; } = DietRules.Default;

    /// <summary>Today in the home zone.</summary>
    public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default) => calendar.TodayAsync(cancellationToken);

    /// <summary>
    /// One day of the Food Log (default today): its entries (oldest first), the fasts that ended
    /// on it, the running fast, when food with calories was last eaten (for Begin fast), its
    /// score, what the ledger pays it, and the sobriety streak as of it.
    /// </summary>
    public async Task<FoodDayView> GetDayAsync(DateOnly? day = null, CancellationToken cancellationToken = default)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        var target = day ?? today;
        var facts = (await food.GetDaysAsync(target, target, cancellationToken)).FirstOrDefault()
                    ?? FoodDay.Empty(target, target < today);
        var meals = await food.GetMealsAsync(target, target, cancellationToken);
        var fasts = await food.GetFastsEndedAsync(target, target, cancellationToken);
        var running = await food.GetRunningFastAsync(cancellationToken);
        var last = (await food.GetLatestMealsAsync(1, withCalories: true, cancellationToken)).FirstOrDefault();
        var paid = await GetPaidAsync(target, target, cancellationToken);
        var history = await food.GetDrinkHistoryAsync(target, cancellationToken);
        return new FoodDayView(
            target, today, meals.OrderBy(m => m.EatenAt).ThenBy(m => m.Id).ToList(), fasts, running, last, facts,
            Rules.Score(facts.Facts), await EatenDuringFastsAsync(meals, cancellationToken),
            paid.GetValueOrDefault(target) ?? FoodDayPaid.None, history.StreakOn(target, today));
    }

    /// <summary>
    /// Every day from <paramref name="from"/> to <paramref name="to"/> (inclusive, at most
    /// <see cref="MaxRangeDays"/>), each with its facts, score and what's paid; a day with
    /// nothing on it is empty. The sobriety streak is as of the range's last day so far: today,
    /// when the range holds it.
    /// </summary>
    public async Task<FoodRange> GetDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        CheckRange(from, to);
        var today = await calendar.TodayAsync(cancellationToken);
        var byDay = (await food.GetDaysAsync(from, to, cancellationToken)).ToDictionary(d => d.Day);
        var paid = await GetPaidAsync(from, to, cancellationToken);
        var days = new List<FoodDaySummary>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var facts = byDay.TryGetValue(d, out var found) ? found : FoodDay.Empty(d, d < today);
            days.Add(new FoodDaySummary(facts, Rules.Score(facts.Facts), paid.GetValueOrDefault(d) ?? FoodDayPaid.None));
        }

        var asOf = to < today ? to : today;
        var streak = asOf < from ? null : (await food.GetDrinkHistoryAsync(asOf, cancellationToken)).StreakOn(asOf, today);
        return new FoodRange(from, to, today, days, streak);
    }

    /// <summary>
    /// Each day from <paramref name="from"/> to <paramref name="to"/> (inclusive, at most
    /// <see cref="MaxRangeDays"/>) with the entries <see cref="GetDayAsync"/> lists for it, oldest
    /// first, and the fasts that ended on it: the range's meals and fasts read once, not one day at
    /// a time, since a day's own read also folds every day's totals (code review CR192).
    /// </summary>
    public async Task<IReadOnlyList<FoodDayEntries>> GetEntriesAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        CheckRange(from, to);
        var meals = await food.GetMealsAsync(from, to, cancellationToken);
        var fasts = await food.GetFastsEndedAsync(from, to, cancellationToken);
        var during = await EatenDuringFastsAsync(meals, cancellationToken);
        var entries = new List<FoodDayEntries>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var day = d;
            entries.Add(new FoodDayEntries(
                day,
                meals.Where(m => m.EatenOn == day).OrderBy(m => m.EatenAt).ThenBy(m => m.Id).ToList(),
                fasts.Where(f => f.EndedOn == day).ToList(),
                during));
        }

        return entries;
    }

    private static void CheckRange(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw new ArgumentException("The range must end on or after the day it starts.");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            throw new ArgumentException($"Ask for at most {MaxRangeDays} days at a time.");
        }
    }

    /// <summary>
    /// The drinks drunk from <paramref name="from"/> up to (not including)
    /// <paramref name="to"/> (FOOD-6): how many, on how many home-zone days, and the most in one
    /// day. Any range, since it's one count.
    /// </summary>
    public async Task<DrinkTally> GetDrinksAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        if (to < from)
        {
            throw new ArgumentException("The range must end on or after the time it starts.");
        }

        return DrinkTally.Of(from, to, await food.CountDrinksAsync(from, to, cancellationToken));
    }

    /// <summary>The instant a home-zone day starts (midnight in the home zone).</summary>
    public Task<DateTimeOffset> StartOfDayAsync(DateOnly day, CancellationToken cancellationToken = default)
        => food.InstantAtAsync(day.ToDateTime(TimeOnly.MinValue), cancellationToken);

    /// <summary>
    /// The drinks drunk over the home-zone days <paramref name="from"/> to <paramref name="to"/>,
    /// both included: from the start of the first to the start of the day after the last.
    /// </summary>
    public async Task<DrinkTally> GetDrinksAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (to < from)
        {
            throw new ArgumentException("The range must end on or after the day it starts.");
        }

        var start = await StartOfDayAsync(from, cancellationToken);
        var end = await StartOfDayAsync(to.AddDays(1), cancellationToken);
        return await GetDrinksAsync(start, end, cancellationToken);
    }

    /// <summary>
    /// The drinks on each of the last <paramref name="days"/> home-zone days, today included
    /// (1 to <see cref="MaxDrinkDays"/>), and the Food Log's first day (FOOD-8).
    /// </summary>
    public async Task<DrinkDays> GetDrinkDaysAsync(int days, CancellationToken cancellationToken = default)
    {
        if (days is < 1 or > MaxDrinkDays)
        {
            throw new ArgumentException($"Ask for 1 to {MaxDrinkDays} days of drinks.");
        }

        var today = await calendar.TodayAsync(cancellationToken);
        var from = today.AddDays(1 - days);
        var start = await StartOfDayAsync(from, cancellationToken);
        var end = await StartOfDayAsync(today.AddDays(1), cancellationToken);
        return new DrinkDays(
            from, today, await food.GetFirstDayAsync(cancellationToken),
            await food.CountDrinksAsync(start, end, cancellationToken));
    }

    /// <summary>
    /// The latest entry of each distinct name (any case), newest first, at most
    /// <paramref name="limit"/> — what "Log again" offers. Each shows the newest photo its name
    /// has had: its own, or an older entry's when it was logged without one.
    /// </summary>
    public async Task<IReadOnlyList<Meal>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > MaxRecent)
        {
            throw new ArgumentException($"Ask for 1 to {MaxRecent} recent entries.");
        }

        var latest = await food.GetLatestMealsAsync(limit * 10, withCalories: false, cancellationToken);
        return latest
            .GroupBy(m => m.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First() with
            {
                // Log again brings the newest photo the name has had: an entry logged without
                // one doesn't lose it for the next.
                PhotoArtifactId = g.Select(m => m.PhotoArtifactId).FirstOrDefault(p => p is not null)
            })
            .Take(limit)
            .ToList();
    }

    /// <summary>
    /// What the ledger pays each day from <paramref name="from"/> to <paramref name="to"/> for
    /// its fast and its food: base, paid and multiplier, for the keys paid now.
    /// </summary>
    public async Task<IReadOnlyDictionary<DateOnly, FoodDayPaid>> GetPaidAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var paid = await ledger.GetDayPaidAsync(FoodAwards.Triggers, from, to, Rules.Currency, cancellationToken);
        return paid.ToDictionary(
            day => day.Key,
            day => new FoodDayPaid(
                day.Value.GetValueOrDefault(FoodAwards.FastTrigger), day.Value.GetValueOrDefault(FoodAwards.DietTrigger)));
    }

    /// <summary>
    /// Which of <paramref name="meals"/> (with calories) were eaten strictly inside a recorded
    /// fast, and which fast: the day view flags them and offers to end that fast there.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, Guid>> EatenDuringFastsAsync(
        IReadOnlyList<Meal> meals, CancellationToken cancellationToken)
    {
        var eating = meals.Where(m => m.Calories > 0).ToList();
        if (eating.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        var span = new FastSpan(eating.Min(m => m.EatenAt), eating.Max(m => m.EatenAt));
        var fasts = await food.GetOverlappingFastsAsync(span, cancellationToken);
        var flagged = new Dictionary<Guid, Guid>();
        foreach (var meal in eating)
        {
            var inside = fasts.FirstOrDefault(f => f.StartedAt < meal.EatenAt && (f.EndedAt is null || meal.EatenAt < f.EndedAt));
            if (inside is not null)
            {
                flagged[meal.Id] = inside.Id;
            }
        }

        return flagged;
    }
}

/// <summary>
/// One day's entries, oldest first, and the fasts that ended on it, as <see cref="FoodReads.GetEntriesAsync"/>
/// answers them; <paramref name="EatenDuringFast"/> maps each entry eaten inside a recorded fast to that fast.
/// </summary>
public sealed record FoodDayEntries(
    DateOnly Day, IReadOnlyList<Meal> Meals, IReadOnlyList<Fast> Fasts, IReadOnlyDictionary<Guid, Guid> EatenDuringFast);
