import { describe, expect, it } from "vitest";
import { addDays } from "@/lib/dates";
import { weekAxisMarks } from "@/lib/week-axis";

// Friday, Jan 1, 2027; the Monday before it is Dec 28.
const TODAY = "2027-01-01";
const lastDays = (n: number) => Array.from({ length: n }, (_, i) => addDays(TODAY, i - n + 1));
const dated = (n: number, width: number) => weekAxisMarks(lastDays(n), width).dates.map((i) => lastDays(n)[i]);

describe("the axis of weeks (FOOD-8)", () => {
  it("gives each day its letter, R for Thursday, and each Monday its date", () => {
    expect(weekAxisMarks(lastDays(7), 272).letters?.join("")).toBe("SSMTWRF");
    expect(dated(7, 272)).toEqual(["2026-12-28"]);
    expect(dated(28, 692)).toEqual(["2026-12-07", "2026-12-14", "2026-12-21", "2026-12-28"]);
  });

  it("drops the letters where the days are too narrow, and keeps every week's date while it fits", () => {
    const year = weekAxisMarks(lastDays(365), 2183);
    expect(year.letters).toBeNull();
    expect(year.dates).toHaveLength(52);
  });

  it("thins the dates evenly where they'd crowd, always keeping the newest week's", () => {
    for (const width of [278, 904]) {
      const { dates } = weekAxisMarks(lastDays(365), width);
      const gaps = new Set(dates.slice(1).map((d, n) => d - dates[n]));
      expect(gaps.size).toBe(1);
      expect(([...gaps][0] * width) / 365).toBeGreaterThanOrEqual(40);
      expect(lastDays(365)[dates.at(-1)!]).toBe("2026-12-28");
    }
  });

  it("names the last day only where it stands clear of the last date", () => {
    expect(weekAxisMarks(lastDays(28), 692).lastFits).toBe(true);
    expect(weekAxisMarks(lastDays(365), 904).lastFits).toBe(false);
  });

  it("draws nothing before it's measured, or with no days", () => {
    expect(weekAxisMarks(lastDays(7), 0)).toEqual({ letters: null, dates: [], lastFits: false });
    expect(weekAxisMarks([], 300).dates).toEqual([]);
  });
});
