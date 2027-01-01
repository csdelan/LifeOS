import { useId } from "react";
import { cn } from "@/lib/utils";
import { useChartCursor } from "@/components/charts/use-chart-cursor";
import { WeekAxis } from "@/components/charts/week-axis";

/** A clean axis top at or above `n`: 100, 125, 150, 200, 250, 300, 400, 500, 600, 800, 1,000… */
function niceTop(n: number): number {
  const steps = [1, 1.25, 1.5, 2, 2.5, 3, 4, 5, 6, 8, 10];
  const scale = 10 ** Math.floor(Math.log10(Math.max(n, 1)));
  return (steps.find((s) => s * scale >= n) ?? 10) * scale;
}

/** One bar: a day, or a week in the year view. */
export interface MetricBar {
  key: string;
  /** Nothing recorded: no bar, and the readout says so. */
  value: number | null;
  /** The bar's tone, a Tailwind background class (`bg-steps-goal`). */
  tone: string;
  /** Still going (today, this week): drawn hatched, and the legend says what that means. */
  partial?: boolean;
  /** A marked day (an exception day): its column is hatched behind the bar. */
  marked?: boolean;
  /** A second part stacked on top in its own tone: a domain's sleep XP above its action XP. */
  stack?: { value: number; tone: string };
  /** The readout's first words: "Today", "Tue, Oct 21", "Week of Oct 6". */
  title: string;
  /** The readout: "6,240 steps, over the minimum, 1,260 short of the goal". */
  text: string;
  /** A second line under it: "7-day average 6,800". */
  detail?: string;
  /** Under the axis, for the first, middle and last bars: "Oct 21", "Today". */
  axis: string;
}

/** A threshold across the bars, labelled on the axis: dashed for the goal, dotted for a minimum. */
export interface MetricReference {
  value: number;
  label: string;
  pattern: "dashed" | "dotted";
}

export interface MetricLegendItem {
  label: string;
  kind: "bar" | "so-far" | "line" | "long-line" | "dashed" | "dotted" | "marked";
  /** For `bar` and `so-far`: the tone class. */
  tone?: string;
}

/** Hatching behind a marked day's column, as the Character page marks an exception day. */
const MARKED_HATCH =
  "repeating-linear-gradient(135deg, color-mix(in oklch, var(--muted-foreground) 22%, transparent) 0 2px, transparent 2px 6px)";

/** An SVG path for a threshold that moves by day: a flat step across each bar, joined where it moves. */
function stepPath(values: (number | null)[], top: number): string {
  let path = "";
  let last: number | null = null;
  values.forEach((v, i) => {
    if (v == null) {
      last = null;
      return;
    }
    path += last == null ? `M${i},${top - v}` : `V${top - v}`;
    path += `H${i + 1}`;
    last = v;
  });
  return path;
}

/** The SVG polyline points for each unbroken run of the average. */
function lineRuns(values: (number | null)[], top: number): string[] {
  const runs: string[] = [];
  let run: string[] = [];
  values.forEach((v, i) => {
    if (v == null) {
      if (run.length > 1) runs.push(run.join(" "));
      run = [];
      return;
    }
    run.push(`${i + 0.5},${top - v}`);
  });
  if (run.length > 1) runs.push(run.join(" "));
  return runs;
}

function LegendSwatch({ item }: { item: MetricLegendItem }) {
  switch (item.kind) {
    case "bar":
      return <span className={cn("size-2.5 rounded-[2px]", item.tone)} aria-hidden />;
    case "so-far":
      return <span className={cn("metric-so-far size-2.5 rounded-[2px]", item.tone)} aria-hidden />;
    case "line":
      return <span className="h-0.5 w-3 rounded-full bg-metric-average" aria-hidden />;
    case "long-line":
      return <span className="h-0.5 w-3 rounded-full bg-metric-average-long" aria-hidden />;
    case "dashed":
      return <span className="w-3 border-t-2 border-dashed border-foreground/70" aria-hidden />;
    case "dotted":
      return <span className="w-3 border-t-2 border-dotted border-foreground/55" aria-hidden />;
    case "marked":
      return <span className="size-2.5 rounded-[2px] ring-1 ring-foreground/20" style={{ backgroundImage: MARKED_HATCH }} aria-hidden />;
  }
}

/**
 * The daily-metric chart (activity plan §3.7): the Activity page's steps, sleep and readiness,
 * the Home Score's days and a domain's XP by day (code review CR86). Bars toned by band, a part
 * stacked on top, a rolling-average line (and a longer one in its own colour: the Food Log's
 * drinks), labelled threshold lines, a step line for a threshold
 * that moves, hatched columns for marked days, and a hatched bar for a day or week still going. Hover or the arrow keys
 * read a bar in words; Enter (or a click) opens it when `onSelect` is given. The card around
 * it owns the range switch and the Table view ({@link MetricTable}).
 */
export function DailyMetricChart({
  label,
  bars,
  average,
  longAverage,
  references = [],
  steps,
  stepsLabel,
  legend,
  onSelect,
  spaced = false,
  days,
  gridStep,
  top: fixedTop,
  formatValue = (n) => n.toLocaleString(),
  className,
}: {
  /** What the chart shows, for screen readers: "Steps by day, last 30 days". */
  label: string;
  bars: MetricBar[];
  /** The rolling average for each bar (null where there's none), drawn as a line. */
  average?: (number | null)[];
  /** A second average over more days, drawn under the first in its own colour. */
  longAverage?: (number | null)[];
  references?: MetricReference[];
  /** A threshold that moves by day, one value per bar (null where there's none): a dashed step line. */
  steps?: (number | null)[];
  /** The step line's latest value as the axis says it ("20", "57.5+"), at its height. */
  stepsLabel?: string;
  legend: MetricLegendItem[];
  onSelect?: (index: number) => void;
  /** Each bar takes 70% of its day's width, so the gap beside it shows at every width. */
  spaced?: boolean;
  /** Each bar's day, where a bar is a day: the axis then marks the weeks (`WeekAxis`), not only its ends and middle. */
  days?: string[];
  /** A faint line across the chart, numbered on the axis, every this many: each whole drink. */
  gridStep?: number;
  /** A fixed axis top (a score's 100); otherwise a clean number above the tallest mark. */
  top?: number;
  /** How the axis says a value: "7,500", or "8 h". */
  formatValue?: (n: number) => string;
  className?: string;
}) {
  const cursor = useChartCursor({ count: bars.length, onSelect });
  const hovered = cursor.at;
  const readoutId = useId();

  const values = bars.map((b) => (b.value ?? 0) + (b.stack?.value ?? 0));
  const averages = [...(average ?? []), ...(longAverage ?? []), ...(steps ?? [])].filter((v): v is number => v != null);
  // A little headroom above the tallest mark, so it never touches the top line.
  const top = fixedTop ?? niceTop(Math.max(...references.map((r) => r.value), ...values, ...averages, 1) * 1.1);
  // Up to three months (92 or 93 days) each day keeps a gap beside it; past that there's no room.
  const dense = bars.length > 93;
  const shown = hovered != null ? bars[hovered] : null;
  // The lines between 0 and the top, which the axis has already. Numbers closer than about 12px
  // would touch, so a tall axis numbers every other line, or fewer.
  const grid = gridStep ? Array.from({ length: Math.ceil(top / gridStep) - 1 }, (_, i) => (i + 1) * gridStep) : [];
  const numberEvery = Math.ceil((grid.length + 1) / 16);
  // Back to front: the longer average lies under the shorter.
  const lines = [
    { testId: "metric-long-average", stroke: "stroke-metric-average-long", runs: lineRuns(longAverage ?? [], top) },
    { testId: "metric-average", stroke: "stroke-metric-average", runs: lineRuns(average ?? [], top) },
  ].filter((l) => l.runs.length > 0);
  const step = steps ? stepPath(steps, top) : "";
  const lastStep = steps?.findLast((v) => v != null) ?? null;

  const middle = bars.length > 2 ? bars[Math.floor(bars.length / 2)] : null;

  return (
    <div className={className}>
      <div className="flex gap-2">
        <div className="relative h-48 w-10 shrink-0 text-right text-[0.625rem] tabular-nums text-muted-foreground" aria-hidden>
          <span className="absolute right-0 top-0 -translate-y-1/2">{formatValue(top)}</span>
          {grid
            .filter((_, i) => (grid.length - i) % numberEvery === 0)
            .map((v) => (
              <span key={v} className="absolute right-0 translate-y-1/2" style={{ bottom: `${(v / top) * 100}%` }}>
                {formatValue(v)}
              </span>
            ))}
          {references.map((r) => (
            <span
              key={r.label}
              className="absolute right-0 translate-y-1/2 font-semibold text-foreground"
              style={{ bottom: `${(r.value / top) * 100}%` }}
            >
              {formatValue(r.value)}
            </span>
          ))}
          {stepsLabel && lastStep != null ? (
            <span className="absolute right-0 translate-y-1/2 font-semibold text-foreground" style={{ bottom: `${(lastStep / top) * 100}%` }}>
              {stepsLabel}
            </span>
          ) : null}
          <span className="absolute bottom-0 right-0 translate-y-1/2">0</span>
        </div>
        <div
          role="group"
          aria-label={`${label}. Use the arrow keys to read a bar${onSelect ? ", and Enter to open it" : ""}.`}
          aria-describedby={readoutId}
          {...cursor.props}
          className={cn(
            "relative h-48 min-w-0 flex-1 touch-pan-y rounded-sm border-b border-foreground/20 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none",
            onSelect && "cursor-pointer",
          )}
        >
          <div className={cn("absolute inset-x-0 top-0 border-t", gridStep ? "border-foreground/15" : "border-foreground/8")} aria-hidden />
          {grid.map((v) => (
            <div
              key={v}
              data-testid="metric-grid"
              className="pointer-events-none absolute inset-x-0 border-t border-foreground/15"
              style={{ bottom: `${(v / top) * 100}%` }}
              aria-hidden
            />
          ))}
          <div className={cn("absolute inset-0 flex items-end", dense || spaced ? "gap-0" : "gap-[2px]")} aria-hidden>
            {bars.map((b, i) => (
              <div
                key={b.key}
                data-testid="metric-column"
                data-marked={b.marked ? "" : undefined}
                className="flex h-full min-w-0 flex-1 flex-col items-center justify-end"
                style={b.marked ? { backgroundImage: MARKED_HATCH } : undefined}
              >
                {b.stack && b.stack.value > 0 ? (
                  <div
                    data-testid="metric-stack"
                    className={cn("w-full max-w-6", !dense && "rounded-t-[4px]", b.stack.tone)}
                    style={{ height: `max(1px, ${(b.stack.value / top) * 100}%)` }}
                  />
                ) : null}
                {b.value != null && b.value > 0 ? (
                  <div
                    data-metric-bar=""
                    data-testid="metric-bar"
                    data-partial={b.partial ? "" : undefined}
                    className={cn(
                      spaced ? "w-[70%]" : "w-full max-w-6",
                      !dense && !(b.stack && b.stack.value > 0) && "rounded-t-[4px]",
                      b.tone,
                      b.partial && "metric-so-far",
                      hovered === i && "brightness-110 ring-2 ring-foreground/40",
                    )}
                    style={{ height: `max(2px, ${(b.value / top) * 100}%)` }}
                  />
                ) : null}
              </div>
            ))}
          </div>
          {references.map((r) => (
            <div
              key={r.label}
              className={cn(
                "pointer-events-none absolute inset-x-0 border-t-2",
                r.pattern === "dashed" ? "border-dashed border-foreground/70" : "border-dotted border-foreground/55",
              )}
              style={{ bottom: `${(r.value / top) * 100}%` }}
              aria-hidden
            />
          ))}
          {step ? (
            <svg
              className="pointer-events-none absolute inset-0 size-full overflow-visible"
              viewBox={`0 0 ${bars.length} ${top}`}
              preserveAspectRatio="none"
              aria-hidden
            >
              <path
                data-testid="metric-steps"
                d={step}
                fill="none"
                className="stroke-foreground/70"
                strokeWidth={2}
                strokeDasharray="5 4"
                vectorEffect="non-scaling-stroke"
              />
            </svg>
          ) : null}
          {lines.map(({ testId, stroke, runs }) => (
            <svg
              key={testId}
              className="pointer-events-none absolute inset-0 size-full overflow-visible"
              viewBox={`0 0 ${bars.length} ${top}`}
              preserveAspectRatio="none"
              aria-hidden
            >
              {runs.map((points) => (
                <g key={points}>
                  <polyline
                    points={points}
                    fill="none"
                    className="stroke-card"
                    strokeWidth={4}
                    strokeLinejoin="round"
                    strokeLinecap="round"
                    vectorEffect="non-scaling-stroke"
                  />
                  <polyline
                    data-testid={testId}
                    points={points}
                    fill="none"
                    className={stroke}
                    strokeWidth={2}
                    strokeLinejoin="round"
                    strokeLinecap="round"
                    vectorEffect="non-scaling-stroke"
                  />
                </g>
              ))}
            </svg>
          ))}
          {shown ? (
            <div
              className="pointer-events-none absolute top-1 z-10 w-max max-w-60 rounded-md bg-popover px-2 py-1 text-xs text-popover-foreground shadow-md ring-1 ring-foreground/10"
              style={{
                left: `${((hovered! + 0.5) / bars.length) * 100}%`,
                transform: `translateX(${hovered! < bars.length / 2 ? "-10%" : "-90%"})`,
              }}
              aria-hidden
            >
              <span className="block font-semibold">{shown.title}</span>
              <span className="block">{shown.text}</span>
              {shown.detail ? <span className="block text-muted-foreground">{shown.detail}</span> : null}
            </div>
          ) : null}
        </div>
      </div>
      <div className="flex gap-2 pt-1 text-[0.625rem] tabular-nums text-muted-foreground" aria-hidden>
        <div className="w-10 shrink-0" />
        {days ? (
          <WeekAxis days={days} lastLabel={bars[bars.length - 1]?.axis ?? ""} />
        ) : (
          <div className="flex min-w-0 flex-1 justify-between">
            <span>{bars[0]?.axis ?? ""}</span>
            <span>{middle?.axis ?? ""}</span>
            <span>{bars.length > 1 ? bars[bars.length - 1].axis : ""}</span>
          </div>
        )}
      </div>
      <p id={readoutId} className="sr-only" aria-live="polite">
        {shown ? `${shown.title}: ${shown.text}${shown.detail ? `; ${shown.detail}` : ""}` : ""}
      </p>
      {legend.length > 0 ? (
        <ul className="mt-2 flex flex-wrap gap-x-4 gap-y-1 text-[0.6875rem] text-muted-foreground" aria-label="Legend">
          {legend.map((item) => (
            <li key={item.label} className="flex items-center gap-1.5">
              <LegendSwatch item={item} />
              {item.label}
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}

export interface MetricColumn {
  key: string;
  label: string;
  /** Numbers sit right. */
  numeric?: boolean;
}

/**
 * The Table view beside a chart: every row, newest first as the caller orders them, the first
 * cell a row header. Focusable, so a keyboard can scroll a year of rows.
 */
export function MetricTable({
  label,
  caption,
  columns,
  rows,
}: {
  label: string;
  caption: string;
  columns: MetricColumn[];
  rows: { key: string; cells: React.ReactNode[] }[];
}) {
  return (
    <div
      tabIndex={0}
      role="region"
      aria-label={label}
      className="max-h-80 overflow-y-auto rounded-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
    >
      <table className="w-full text-sm">
        <caption className="sr-only">{caption}</caption>
        <thead className="sticky top-0 bg-card">
          <tr className="text-left text-xs text-muted-foreground">
            {columns.map((c, i) => (
              <th key={c.key} scope="col" className={cn("py-1 font-medium", i === 0 ? "pr-2" : "pl-2", c.numeric && "text-right")}>
                {c.label}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y">
          {rows.map((r) => (
            <tr key={r.key} data-testid="metric-row">
              {r.cells.map((cell, i) =>
                i === 0 ? (
                  <th key={columns[i].key} scope="row" className="py-1.5 pr-2 text-left font-normal">
                    {cell}
                  </th>
                ) : (
                  <td
                    key={columns[i].key}
                    className={cn("py-1.5 pl-2", columns[i].numeric && "text-right tabular-nums")}
                  >
                    {cell}
                  </td>
                ),
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
