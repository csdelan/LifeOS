import { useEffect, useRef, useState, type KeyboardEvent } from "react";
import { ChevronLeftIcon, ChevronRightIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  addDays,
  daysInMonth,
  endOfWeekSunday,
  formatDayFull,
  sameDayIn,
  startOfMonth,
  startOfWeekMonday,
} from "@/lib/dates";
import { cn } from "@/lib/utils";

const WEEKDAYS = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
const MONTHS = [
  "January", "February", "March", "April", "May", "June",
  "July", "August", "September", "October", "November", "December",
];

/**
 * A month of days, weeks from Monday; clicking a day picks it. The arrows move by day and week,
 * Home and End to the week's ends, Page Up and Page Down by month, and Enter picks.
 */
export function DateCalendar({
  value,
  today,
  onPick,
  min,
  max,
  autoFocus = false,
}: {
  value?: string | null;
  today: string;
  onPick: (day: string) => void;
  /** The first and last days that can be picked; any when left out. */
  min?: string;
  max?: string;
  /** Starts on the chosen day (or today), for a popover the keyboard opened. */
  autoFocus?: boolean;
}) {
  const [cursor, setCursor] = useState(value || today);
  const grid = useRef<HTMLTableElement>(null);
  // Focus follows the cursor only when a key moved it, never when a month button did.
  const follow = useRef(autoFocus);
  useEffect(() => {
    if (!follow.current) return;
    follow.current = false;
    grid.current?.querySelector<HTMLButtonElement>(`[data-day="${cursor}"]`)?.focus({ preventScroll: true });
  }, [cursor]);

  const blocked = (day: string) => (!!min && day < min) || (!!max && day > max);
  const month = startOfMonth(cursor);
  const lastDay = addDays(month, daysInMonth(month) - 1);
  const weeks: string[][] = [];
  for (let monday = startOfWeekMonday(month); monday <= endOfWeekSunday(lastDay); monday = addDays(monday, 7)) {
    weeks.push(WEEKDAYS.map((_, i) => addDays(monday, i)));
  }
  const title = `${MONTHS[Number(month.slice(5, 7)) - 1]} ${month.slice(0, 4)}`;

  function onKeyDown(e: KeyboardEvent) {
    const to: Record<string, () => string> = {
      ArrowLeft: () => addDays(cursor, -1),
      ArrowRight: () => addDays(cursor, 1),
      ArrowUp: () => addDays(cursor, -7),
      ArrowDown: () => addDays(cursor, 7),
      Home: () => startOfWeekMonday(cursor),
      End: () => endOfWeekSunday(cursor),
      PageUp: () => sameDayIn(cursor, -1),
      PageDown: () => sameDayIn(cursor, 1),
    };
    const move = to[e.key];
    if (!move) return;
    e.preventDefault();
    const next = move();
    if (next === cursor) return;
    follow.current = true;
    setCursor(next);
  }

  return (
    <div>
      <div className="mb-1 flex items-center justify-between">
        <Button
          type="button"
          variant="ghost"
          size="icon-sm"
          aria-label="Previous month"
          onClick={() => setCursor(sameDayIn(cursor, -1))}
        >
          <ChevronLeftIcon aria-hidden />
        </Button>
        <span aria-live="polite" className="text-sm font-medium">
          {title}
        </span>
        <Button
          type="button"
          variant="ghost"
          size="icon-sm"
          aria-label="Next month"
          onClick={() => setCursor(sameDayIn(cursor, 1))}
        >
          <ChevronRightIcon aria-hidden />
        </Button>
      </div>
      <table ref={grid} aria-label={title} className="w-full border-collapse" onKeyDown={onKeyDown}>
        <thead>
          <tr>
            {WEEKDAYS.map((name) => (
              <th key={name} scope="col" abbr={name} className="h-7 text-center text-xs font-normal text-muted-foreground">
                {name.slice(0, 2)}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {weeks.map((week) => (
            <tr key={week[0]}>
              {week.map((day) => (
                <td key={day} className="p-0 text-center">
                  <button
                    type="button"
                    data-day={day}
                    tabIndex={day === cursor ? 0 : -1}
                    aria-label={formatDayFull(day)}
                    aria-pressed={day === value}
                    aria-current={day === today ? "date" : undefined}
                    aria-disabled={blocked(day) || undefined}
                    onClick={() => {
                      if (!blocked(day)) onPick(day);
                    }}
                    className={cn(
                      "size-9 rounded-md text-sm tabular-nums outline-none hover:bg-muted focus-visible:ring-2 focus-visible:ring-ring",
                      blocked(day) && "cursor-not-allowed opacity-40",
                      day.slice(0, 7) !== month.slice(0, 7) && "text-muted-foreground",
                      day === today && "font-semibold underline underline-offset-4",
                      day === value && "bg-primary text-primary-foreground hover:bg-primary/90",
                    )}
                  >
                    {Number(day.slice(8))}
                  </button>
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
