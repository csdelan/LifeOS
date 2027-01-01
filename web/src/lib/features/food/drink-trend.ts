/** The drinks chart's days and averages (FOOD-8, food-log plan §9). */
import { addDays, addMonths, dayNumber, daysInMonth, startOfMonth } from "@/lib/dates";
import type { DrinkDaysRead } from "@/lib/features/food/types";

/** The two simple moving averages drawn over the bars, in days. */
export const SHORT_AVERAGE = 7;
export const LONG_AVERAGE = 30;

/** The most days a range shows (twelve months over a leap day), and the days its first 30-day average reads before them. */
export const DRINK_TREND_DAYS = 366 + LONG_AVERAGE - 1;

/** The chart's two tabs: how much history, counted in weeks or in months. Either way, a bar is a day. */
export type DrinkTrendTab = "weekly" | "monthly";

/** One day of the chart. */
export interface DrinkTrendDay {
  day: string;
  /** The day's drinks; null before the Food Log's first day, when nothing is known. */
  drinks: number | null;
  /** The mean of this day and the 6 before it; null until the log holds that many whole days. */
  shortAverage: number | null;
  /** The mean of this day and the 29 before it, likewise. */
  longAverage: number | null;
}

/**
 * The first day a range shows, ending `today`: whole weeks back (4 weeks is 28 days), or the day
 * after the same date that many months back (12 months is a year's 365 days, or 366). A month
 * too short for the date counts from its last day.
 */
export function drinkTrendFrom(tab: DrinkTrendTab, count: number, today: string): string {
  if (tab === "weekly") return addDays(today, 1 - 7 * count);
  const month = addMonths(startOfMonth(today), -count);
  const date = Math.min(Number(today.slice(8)), daysInMonth(month));
  return addDays(month, date);
}

/**
 * The card's widest, in rem, for a range starting `from`: a week is as wide as the Day view's left
 * column (22rem: Fasting, Diet XP and the streak), and each day more adds 1.25rem, so a day keeps
 * about the same width until the range fills the page.
 */
export function drinkCardMaxRem(from: string, today: string): number {
  const days = dayNumber(today) - dayNumber(from) + 1;
  return 22 + (days - 7) * 1.25;
}

/**
 * Every day from `from` to today with its drinks and both averages. An average counts whole days
 * only, as the sobriety streak does (§7.3): today has none until it's over. A day in the log with
 * no drink logged counts as 0.
 */
export function drinkTrend(read: DrinkDaysRead, from: string): DrinkTrendDay[] {
  const { today, firstDay } = read;
  const byDay = new Map(read.days.map((d) => [d.day, d.drinks]));
  const drinksOn = (day: string) => (firstDay == null || day < firstDay ? null : (byDay.get(day) ?? 0));

  function average(day: string, window: number): number | null {
    const start = addDays(day, 1 - window);
    if (day >= today || firstDay == null || start < firstDay) return null;
    let total = 0;
    for (let d = start; d <= day; d = addDays(d, 1)) total += byDay.get(d) ?? 0;
    return total / window;
  }

  const days: DrinkTrendDay[] = [];
  for (let day = from; day <= today; day = addDays(day, 1)) {
    days.push({
      day,
      drinks: drinksOn(day),
      shortAverage: average(day, SHORT_AVERAGE),
      longAverage: average(day, LONG_AVERAGE),
    });
  }
  return days;
}

/** The axis's top, one drink above the tallest bar: 4 at least, so one drink doesn't fill the chart. */
export function drinkAxisTop(most: number): number {
  return Math.max(4, most + 1);
}

/** An average in words: "0.43", "1.5", "2". */
export function averageText(value: number): string {
  return value.toLocaleString(undefined, { maximumFractionDigits: 2 });
}
