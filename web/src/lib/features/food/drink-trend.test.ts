import { describe, expect, it } from "vitest";
import { averageText, drinkAxisTop, drinkCardMaxRem, drinkTrend, drinkTrendFrom, DRINK_TREND_DAYS } from "@/lib/features/food/drink-trend";
import { addDays, dayNumber } from "@/lib/dates";
import type { DrinkDaysRead } from "@/lib/features/food/types";

const TODAY = "2027-01-01";
const ago = (n: number) => addDays(TODAY, -n);
const daysShown = (from: string, today: string) => dayNumber(today) - dayNumber(from) + 1;

function read(firstDay: string | null, drinks: Record<string, number>): DrinkDaysRead {
  const days = Object.entries(drinks).map(([day, n]) => ({ day, drinks: n }));
  return { from: ago(DRINK_TREND_DAYS - 1), today: TODAY, firstDay, days: days.sort((a, b) => a.day.localeCompare(b.day)) };
}

describe("the range a tab shows (FOOD-8)", () => {
  it("counts whole weeks up to today", () => {
    expect([1, 2, 3, 4].map((n) => daysShown(drinkTrendFrom("weekly", n, TODAY), TODAY))).toEqual([7, 14, 21, 28]);
  });

  it("counts months by the calendar: twelve are a year of days", () => {
    expect(drinkTrendFrom("monthly", 12, TODAY)).toBe("2026-01-02");
    expect(daysShown(drinkTrendFrom("monthly", 12, TODAY), TODAY)).toBe(365);
    expect(daysShown(drinkTrendFrom("monthly", 12, "2027-12-15"), "2027-12-15")).toBe(365);
    // Over a leap day, and still within what the chart reads.
    const leap = daysShown(drinkTrendFrom("monthly", 12, "2028-03-01"), "2028-03-01");
    expect(leap).toBe(366);
    expect(leap + 29).toBeLessThanOrEqual(DRINK_TREND_DAYS);
  });

  it("starts after the last day of a month too short for the date", () => {
    expect(drinkTrendFrom("monthly", 1, "2027-03-31")).toBe("2027-03-01");
    expect(drinkTrendFrom("monthly", 1, "2027-02-28")).toBe("2027-01-29");
  });
});

describe("the card's width (FOOD-8)", () => {
  it("is the Day view's left column for a week, and 1.25rem more for each day more", () => {
    const width = (days: number) => drinkCardMaxRem(ago(days - 1), TODAY);
    expect([7, 8, 28].map(width)).toEqual([22, 23.25, 48.25]);
  });
});

describe("each day's drinks and averages (FOOD-8)", () => {
  it("averages a day with the 6, or the 29, before it, from days before the range too", () => {
    const data = read(ago(60), { [ago(30)]: 6, [ago(9)]: 3, [ago(8)]: 4, [ago(1)]: 7 });
    const days = drinkTrend(data, drinkTrendFrom("weekly", 1, TODAY));
    expect(days).toHaveLength(7);
    // Yesterday: its 7 over 7 days (the 4 is a day too old), and 7 + 4 + 3 + 6 over 30.
    expect(days[5]).toEqual({ day: ago(1), drinks: 7, shortAverage: 1, longAverage: 20 / 30 });
    // Six days back: the 4 and the 3 are still in the week.
    expect(days[0]).toMatchObject({ day: ago(6), drinks: 0, shortAverage: 1 });
  });

  it("leaves today out of the averages until it's over, and shows its drinks so far", () => {
    const days = drinkTrend(read(ago(60), { [TODAY]: 5 }), ago(6));
    expect(days.at(-1)).toEqual({ day: TODAY, drinks: 5, shortAverage: null, longAverage: null });
    expect(days.at(-2)).toMatchObject({ shortAverage: 0, longAverage: 0 });
  });

  it("knows nothing before the log's first day, and averages only over days the log holds", () => {
    const days = drinkTrend(read(ago(8), { [ago(8)]: 7 }), ago(10));
    expect(days.map((d) => d.drinks)).toEqual([null, null, 7, 0, 0, 0, 0, 0, 0, 0, 0]);
    // The seventh whole day, two days back, is the first with a 7-day average; none has 30 days.
    expect(days.map((d) => d.shortAverage)).toEqual([null, null, null, null, null, null, null, null, 1, 0, null]);
    expect(days.every((d) => d.longAverage === null)).toBe(true);
    expect(drinkTrend(read(null, {}), ago(1)).map((d) => d.drinks)).toEqual([null, null]);
  });
});

describe("the axis and the words", () => {
  it("tops the axis one drink above the tallest bar", () => {
    expect([0, 1, 3, 4, 5, 8, 12].map(drinkAxisTop)).toEqual([4, 4, 4, 5, 6, 9, 13]);
  });

  it("says an average to two decimals", () => {
    expect([3 / 7, 1.5, 2, 1 / 30].map(averageText)).toEqual(["0.43", "1.5", "2", "0.03"]);
  });
});
