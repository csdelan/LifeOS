import { useId, useState, type CSSProperties } from "react";
import { DailyMetricChart, MetricTable, type MetricBar } from "@/components/charts/daily-metric-chart";
import { ReadFailed } from "@/components/primitives/read-state";
import { ListSkeleton } from "@/components/primitives/skeletons";
import { ToggleGroup } from "@/components/primitives/toggle-group";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { dayName, formatWeekday } from "@/lib/activity";
import { formatDay } from "@/lib/dates";
import { drinksText } from "@/lib/diet-score";
import {
  averageText,
  drinkAxisTop,
  drinkCardMaxRem,
  drinkTrend,
  drinkTrendFrom,
  LONG_AVERAGE,
  SHORT_AVERAGE,
  type DrinkTrendDay,
  type DrinkTrendTab,
} from "@/lib/features/food/drink-trend";
import { useDrinkDays } from "@/lib/features/food/queries";
import type { DrinkDaysRead } from "@/lib/features/food/types";
import { useHomeToday } from "@/lib/home-day";
import { usePersistedChoice } from "@/lib/view-state";

const VIEW = "food.drinks";

/** "1" to `last`, as a toggle's options. */
function upTo(last: number): { id: string; label: string }[] {
  return Array.from({ length: last }, (_, i) => ({ id: String(i + 1), label: String(i + 1) }));
}

const WEEKS = upTo(4);
const MONTHS = upTo(12);
const TABS: { id: DrinkTrendTab; label: string }[] = [
  { id: "weekly", label: "Weekly" },
  { id: "monthly", label: "Monthly" },
];

/** "last 4 weeks", "last month". */
function rangeWords(tab: DrinkTrendTab, count: number): string {
  const unit = tab === "weekly" ? "week" : "month";
  return count === 1 ? `last ${unit}` : `last ${count} ${unit}s`;
}

/** "7-day average 0.43 · 30-day average 1.1", with only the averages the day has. */
function averagesText(day: DrinkTrendDay): string | undefined {
  const parts = [
    day.shortAverage != null ? `${SHORT_AVERAGE}-day average ${averageText(day.shortAverage)}` : null,
    day.longAverage != null ? `${LONG_AVERAGE}-day average ${averageText(day.longAverage)}` : null,
  ].filter(Boolean);
  return parts.length > 0 ? parts.join(" · ") : undefined;
}

function drinksWords(drinks: number | null, isToday: boolean): string {
  if (drinks == null) return "before the Food Log began";
  return `${drinks === 0 ? "no drinks" : drinksText(drinks)}${isToday ? " so far" : ""}`;
}

/**
 * The drinks chart (FOOD-8, food-log plan §9), under every view of the Food Log: a bar per day of
 * alcoholic drinks with the 7-day and 30-day simple moving averages over them. The Weekly tab shows
 * 1 to 4 weeks and the Monthly tab 1 to 12 months, each up to today and a day a bar; each tab
 * remembers its own range on this device. The card is as wide as its days need (`drinkCardMaxRem`),
 * so a week doesn't stretch across a large screen. A Table view lists the days.
 */
export function DrinkTrendCard() {
  const titleId = useId();
  const read = useDrinkDays();
  const [tab, setTab] = usePersistedChoice<DrinkTrendTab>(VIEW, "tab", TABS, "weekly");
  const [weeks, setWeeks] = usePersistedChoice<string>(VIEW, "weeks", WEEKS, "4");
  const [months, setMonths] = usePersistedChoice<string>(VIEW, "months", MONTHS, "3");
  const [mode, setMode] = useState<"chart" | "table">("chart");
  const weekly = tab === "weekly";
  const homeToday = useHomeToday();
  const today = read.data?.today ?? homeToday;
  const from = drinkTrendFrom(tab, Number(weekly ? weeks : months), today);

  return (
    <section
      aria-labelledby={titleId}
      data-tone="green"
      className="surface min-w-0 p-4 sm:max-w-(--days-width)"
      style={{ "--days-width": `${drinkCardMaxRem(from, today)}rem` } as CSSProperties}
    >
      <Tabs value={tab} onValueChange={(next) => setTab(next as DrinkTrendTab)} className="gap-4">
        {/* The controls start at the left at every width, so the card's edge moving doesn't move them. */}
        <div className="space-y-2">
          <h2 id={titleId} className="type-scale-section text-muted-foreground">
            Alcoholic drinks by day
          </h2>
          <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
            <TabsList aria-label="Drinks history">
              {TABS.map((t) => (
                <TabsTrigger key={t.id} value={t.id} className="min-h-11 px-2.5 md:min-h-0">
                  {t.label}
                </TabsTrigger>
              ))}
            </TabsList>
            <ToggleGroup
              label={weekly ? "Weeks" : "Months"}
              value={weekly ? weeks : months}
              onChange={weekly ? setWeeks : setMonths}
              options={weekly ? WEEKS : MONTHS}
            />
            <ToggleGroup
              label="Show drinks as"
              value={mode}
              onChange={setMode}
              options={[
                { id: "chart", label: "Chart" },
                { id: "table", label: "Table" },
              ]}
            />
          </div>
        </div>

        {TABS.map((t) => (
          <TabsContent key={t.id} value={t.id}>
            {read.isLoading ? <ListSkeleton rows={3} /> : null}
            <ReadFailed read={read} what="The drinks by day" />
            {read.data ? (
              <DrinkTrend read={read.data} tab={t.id} count={Number(t.id === "weekly" ? weeks : months)} mode={mode} />
            ) : null}
          </TabsContent>
        ))}
      </Tabs>
    </section>
  );
}

function DrinkTrend({
  read,
  tab,
  count,
  mode,
}: {
  read: DrinkDaysRead;
  tab: DrinkTrendTab;
  count: number;
  mode: "chart" | "table";
}) {
  const { today, firstDay } = read;
  if (firstDay == null) {
    return <p className="text-sm text-muted-foreground">The chart starts with your first Food Log entry.</p>;
  }

  const days = drinkTrend(read, drinkTrendFrom(tab, count, today));
  const label = `Alcoholic drinks by day, ${rangeWords(tab, count)}`;

  if (mode === "table") {
    return (
      <MetricTable
        label="Alcoholic drinks by day, as a table"
        caption={`${label}, newest first`}
        columns={[
          { key: "day", label: "Day" },
          { key: "drinks", label: "Drinks", numeric: true },
          { key: "short", label: `${SHORT_AVERAGE}-day average`, numeric: true },
          { key: "long", label: `${LONG_AVERAGE}-day average`, numeric: true },
        ]}
        rows={days
          .filter((d) => d.drinks != null)
          .reverse()
          .map((d) => ({
            key: d.day,
            cells: [
              d.day === today ? "Today" : formatWeekday(d.day),
              `${d.drinks}${d.day === today ? " so far" : ""}`,
              d.shortAverage != null ? averageText(d.shortAverage) : "—",
              d.longAverage != null ? averageText(d.longAverage) : "—",
            ],
          }))}
      />
    );
  }

  const bars: MetricBar[] = days.map((d) => ({
    key: d.day,
    value: d.drinks,
    tone: "bg-drinks",
    partial: d.day === today,
    title: dayName(d.day, today),
    text: drinksWords(d.drinks, d.day === today),
    detail: averagesText(d),
    axis: d.day === today ? "Today" : formatDay(d.day),
  }));

  return (
    <>
      <DailyMetricChart
        label={label}
        bars={bars}
        spaced
        gridStep={1}
        days={days.map((d) => d.day)}
        average={days.map((d) => d.shortAverage)}
        longAverage={days.map((d) => d.longAverage)}
        top={drinkAxisTop(Math.max(0, ...days.map((d) => d.drinks ?? 0)))}
        legend={[
          { kind: "bar", tone: "bg-drinks", label: "Drinks" },
          { kind: "so-far", tone: "bg-drinks", label: "Today, so far" },
          { kind: "line", label: `${SHORT_AVERAGE}-day average` },
          { kind: "long-line", label: `${LONG_AVERAGE}-day average` },
        ]}
      />
      <p className="mt-2 text-[0.6875rem] text-muted-foreground">
        The averages count whole days, so today joins them once it&apos;s over. Each starts once the Food Log, begun{" "}
        {formatDay(firstDay)}, holds that many days; a day with no drink logged counts as none.
      </p>
    </>
  );
}
