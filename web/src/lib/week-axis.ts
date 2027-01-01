/** A chart's axis of days, marked by the week (food-log plan §9): a letter a day, and each Monday's date. */
import { weekdayIndex } from "@/lib/dates";

/** Each weekday's letter from Sunday, as `weekdayIndex` counts: R is Thursday, so it isn't Tuesday's T. */
const LETTERS = ["S", "M", "T", "W", "R", "F", "S"] as const;

/** The least room, in pixels, that a letter and a date ("Dec 28") need to stand clear of the next. */
const LETTER_ROOM = 9;
const DATE_ROOM = 40;

export interface WeekAxisMarks {
  /** Each day's letter, or null where the days are too narrow for them. */
  letters: string[] | null;
  /** The places (in `days`) of the Mondays whose date shows: every one, or every few where they'd crowd. */
  dates: number[];
  /** Whether the last day has room for its own word ("Today") beside the last date. */
  lastFits: boolean;
}

/** What fits under `days` (oldest first, a day each) drawn evenly across `width` pixels. */
export function weekAxisMarks(days: readonly string[], width: number): WeekAxisMarks {
  if (days.length === 0 || width <= 0) return { letters: null, dates: [], lastFits: false };
  const dayWidth = width / days.length;
  const every = Math.ceil(DATE_ROOM / (7 * dayWidth));
  // Counted back from the newest Monday, so the latest week always has its date.
  const dates = days
    .flatMap((d, i) => (weekdayIndex(d) === 1 ? [i] : []))
    .reverse()
    .filter((_, n) => n % every === 0)
    .reverse();
  const last = days.length - 1;
  return {
    letters: dayWidth >= LETTER_ROOM ? days.map((d) => LETTERS[weekdayIndex(d)]) : null,
    dates,
    lastFits: dates.length === 0 || (last - dates[dates.length - 1]) * dayWidth >= DATE_ROOM,
  };
}
