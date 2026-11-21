/**
 * Code review CR158 (R28 in part): an instant built from a day and a wall-clock time is the home
 * zone's (`homeInstant` in `lib/dates.ts`), never the browser's. A lab visit built its default noon
 * with `new Date(y, m - 1, d, 12, 0)`, so from a browser five or more hours east of Pacific the
 * visit was written to the log on the home day before. A `new Date(...)` given a year, a month, a
 * day and an hour reads that time in the browser's zone; app code outside the mock writes none,
 * unless it's listed here with why. A `new Date(y, m - 1, d)` for a day's label stays, since it
 * is shown in the zone it was made in.
 */
import { describe, expect, it } from "vitest";

const sources = import.meta.glob<string>(
  ["../**/*.ts", "../**/*.tsx", "!../**/*.test.ts", "!../**/*.test.tsx", "!./mock/**", "!../test/**"],
  { query: "?raw", import: "default", eager: true },
);

/** Files that build a wall-clock instant in the browser's zone, with why. */
const exempt: Record<string, string> = {
  "./dates.ts": "homeInstant itself, for a home zone this browser doesn't know: its own clock, as homeDayAt falls back.",
};

// `new Date(a, b, c, d` — four or more arguments, the fourth an hour.
const wallClock = /new Date\(\s*[^,()]+,\s*[^,()]+,\s*[^,()]+,\s*[^,()]+/g;
// `new Date(`${day}T12:00`)`: a day and a time as text, with no zone, is the browser's too (CR165).
const wallClockText = /new Date\(\s*`[^`]*\$\{[^`]*\}T[^`]*`/g;
// A `...Local` field is the home zone's wall clock; `toLocalInput` would read it as the browser's (CR165).
const homeClockAsLocal = /toLocalInput\([^)]*\b\w+Local\b/g;

describe("instants from a day and a time (code review CR158)", () => {
  it("finds the app's files", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(100);
    expect(Object.keys(sources).some((f) => f.includes("/mock/"))).toBe(false);
  });

  it("are the home zone's, never the browser's", () => {
    const found = Object.entries(sources)
      .filter(([file]) => !(file in exempt))
      .flatMap(([file, source]) =>
        [wallClock, wallClockText, homeClockAsLocal].flatMap((form) =>
          [...source.matchAll(form)].map((m) => `${file}: ${m[0]}`),
        ),
      );
    expect(found).toEqual([]);
  });

  it("tells a day and time as text, and a home clock read as local", () => {
    expect("new Date(`${day}T12:00`)").toMatch(wallClockText);
    expect("new Date(`${day}T00:00:00Z`).getTime()").toMatch(wallClockText);
    expect("new Date(iso)").not.toMatch(wallClockText);
    expect("toLocalInput(taken ? taken.takenLocal : openedAt)").toMatch(homeClockAsLocal);
    expect("toLocalInput(taken ? taken.takenAt : openedAt)").not.toMatch(homeClockAsLocal);
  });

  it("tells a wall-clock instant from a day's label", () => {
    expect("new Date(y, m - 1, d, 12, 0)").toMatch(wallClock);
    expect("new Date(y, m - 1, d, h, min).toISOString()").toMatch(wallClock);
    expect("new Date(y, m - 1, d).toLocaleDateString()").not.toMatch(wallClock);
    expect("new Date(y, m - 1 + months, 1)").not.toMatch(wallClock);
  });
});
