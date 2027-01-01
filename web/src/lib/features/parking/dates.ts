import { addDays, formatDay, sameDayIn, startOfWeekMonday } from "@/lib/dates";

/** The days Park offers at a click (INBOX-5); any later day can be picked from a month. */
export function parkDays(today: string): { name: string; day: string }[] {
  return [
    { name: "Tomorrow", day: addDays(today, 1) },
    { name: "Next Monday", day: addDays(startOfWeekMonday(today), 7) },
    { name: "In a month", day: sameDayIn(today, 1) },
    { name: "In three months", day: sameDayIn(today, 3) },
  ];
}

/** "Back today", or the day it came back when it has waited since. */
export function cameBack(day: string, today: string): string {
  return day === today ? "Back today" : `Back since ${formatDay(day)}`;
}
