using System.Text.Json;
using LifeOs.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOs.Tests.Scale;

/// <summary>
/// Code review CR192: the <c>food</c> tool lists up to 14 days' meals and fasts. It read each day
/// through the day's own read, which also folds every day's totals (<c>v_food_day</c>, over budget
/// as "food week" in <see cref="HotPathBudgetTests"/>), the running fast, the newest meal and the
/// drink history, so one call read the whole food history about 14 times. The range is now read
/// once, and each day lists what its own read lists.
/// </summary>
public sealed class FoodEntriesTests(PostgresFixture postgres)
{
    private const int Days = 14;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_day_of_a_range_lists_what_its_own_read_lists()
    {
        await using var db = await DomainTestDatabase.CreateSeededAsync(postgres, Ct);
        await using var readers = QueryMeter.Readers(db);
        var food = readers.GetRequiredService<FoodReader>();
        var today = await db.TodayAsync();
        var from = today.AddDays(1 - Days);

        var entries = await food.GetEntriesAsync(from, today, Ct);

        Assert.Equal(Days, entries.Count);
        Assert.Contains(entries, e => e.Meals.Count > 0);
        foreach (var day in entries)
        {
            var own = await food.GetDayAsync(DateOnly.Parse(day.Day, System.Globalization.CultureInfo.InvariantCulture), Ct);
            Assert.Equal(Json(new { own.Day, own.Meals, own.Fasts }), Json(new { day.Day, day.Meals, day.Fasts }));
        }
    }

    [Fact]
    public async Task A_range_reads_less_of_the_log_than_one_day_does()
    {
        await using var db = await DomainTestDatabase.CreateSeededAsync(postgres, Ct);
        await using var readers = QueryMeter.Readers(db);
        var food = readers.GetRequiredService<FoodReader>();
        var today = await db.TodayAsync();

        var (_, range) = await QueryMeter.MeasureAsync(() => food.GetEntriesAsync(today.AddDays(1 - Days), today, Ct));
        var (_, day) = await QueryMeter.MeasureAsync(() => food.GetDayAsync(today, Ct));

        Assert.True(range.EventRowsRead < day.EventRowsRead,
            $"{Days} days' entries read {range.EventRowsRead} event rows, one day's read {day.EventRowsRead}:\n{range.Describe()}");
        Assert.True(range.Count <= 4, $"{Days} days' entries ran {range.Count} statements:\n{range.Describe()}");
    }

    private static string Json(object value) => JsonSerializer.Serialize(value);
}
