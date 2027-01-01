import { useLayoutEffect, useRef, useState } from "react";
import { formatDay } from "@/lib/dates";
import { cn } from "@/lib/utils";
import { weekAxisMarks } from "@/lib/week-axis";

/**
 * The days under a chart's bars, marked by the week: a letter under each day (M T W R F S S) and
 * the date under each Monday, then the last day's own word ("Today"). It measures itself: where the
 * days are too narrow the letters go, a tick marks each dated Monday, and the dates thin out.
 */
export function WeekAxis({ days, lastLabel }: { days: readonly string[]; lastLabel: string }) {
  const ref = useRef<HTMLDivElement>(null);
  const [width, setWidth] = useState(0);

  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    const measure = () => setWidth(el.getBoundingClientRect().width);
    measure();
    if (typeof ResizeObserver === "undefined") return;
    const observer = new ResizeObserver(measure);
    observer.observe(el);
    return () => observer.disconnect();
  }, []);

  const { letters, dates, lastFits } = weekAxisMarks(days, width);
  const last = days.length - 1;
  const centre = (i: number) => `${((i + 0.5) / days.length) * 100}%`;

  return (
    <div ref={ref} className="min-w-0 flex-1" data-testid="week-axis">
      {letters ? (
        <div className="flex" data-testid="week-axis-letters">
          {letters.map((letter, i) => (
            <span
              key={days[i]}
              className={cn("min-w-0 flex-1 text-center", (letter === "M" || i === last) && "font-semibold text-foreground")}
            >
              {letter}
            </span>
          ))}
        </div>
      ) : (
        <div className="relative h-1">
          {dates.map((i) => (
            <span key={days[i]} className="absolute top-0 h-1 border-l border-foreground/40" style={{ left: centre(i) }} />
          ))}
        </div>
      )}
      <div className="relative h-4">
        {dates.map((i) => (
          <span
            key={days[i]}
            data-testid="week-axis-date"
            className="absolute -translate-x-1/2 whitespace-nowrap"
            style={{ left: centre(i) }}
          >
            {i === last ? lastLabel : formatDay(days[i])}
          </span>
        ))}
        {lastFits && last >= 0 && !dates.includes(last) ? (
          <span className="absolute right-0 whitespace-nowrap">{lastLabel}</span>
        ) : null}
      </div>
    </div>
  );
}
