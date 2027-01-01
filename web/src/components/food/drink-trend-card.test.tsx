import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import { DrinkTrendCard } from "@/components/food/drink-trend-card";
import { addMonths, dayNumber, todayIso } from "@/lib/dates";
import { drinkTrendFrom } from "@/lib/features/food/drink-trend";
import { mockLogFood } from "@/lib/mock/food-store";
import { resetStore } from "@/lib/mock/store";

beforeEach(() => {
  resetStore();
  localStorage.clear();
});

function renderCard() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <DrinkTrendCard />
    </QueryClientProvider>,
  );
}

const columns = () => screen.getAllByTestId("metric-column");

describe("the drinks chart (FOOD-8)", () => {
  it("shows a bar a day over 1 to 4 weeks, and 1 to 12 months, and remembers each tab's range", async () => {
    const user = userEvent.setup();
    const { unmount } = renderCard();
    await screen.findByRole("group", { name: /^Alcoholic drinks by day, last 4 weeks\./ });
    expect(columns()).toHaveLength(28);

    const weeks = screen.getByRole("group", { name: "Weeks" });
    expect(within(weeks).getAllByRole("button").map((b) => b.textContent)).toEqual(["1", "2", "3", "4"]);
    await user.click(within(weeks).getByRole("button", { name: "1" }));
    expect(columns()).toHaveLength(7);

    await user.click(screen.getByRole("tab", { name: "Monthly" }));
    const months = screen.getByRole("group", { name: "Months" });
    expect(within(months).getAllByRole("button")).toHaveLength(12);
    await user.click(within(months).getByRole("button", { name: "12" }));
    const today = todayIso();
    expect(columns()).toHaveLength(dayNumber(today) - dayNumber(drinkTrendFrom("monthly", 12, today)) + 1);
    expect(columns().length).toBeGreaterThanOrEqual(365);
    expect(addMonths(today, -12) < drinkTrendFrom("monthly", 12, today)).toBe(true);

    unmount();
    renderCard();
    expect(await screen.findByRole("tab", { name: "Monthly", selected: true })).toBeInTheDocument();
    await screen.findByRole("group", { name: /, last 12 months\./ });
    await user.click(screen.getByRole("tab", { name: "Weekly" }));
    expect(columns()).toHaveLength(7);
  });

  it("reads today's drinks so far, and lists the days in the Table view", async () => {
    for (let i = 0; i < 2; i++) mockLogFood({ name: "Lager", score: 1, calories: 150, alcoholic: true });
    const user = userEvent.setup();
    renderCard();
    const chart = await screen.findByRole("group", { name: /^Alcoholic drinks by day/ });
    act(() => chart.focus());
    const readout = document.getElementById(chart.getAttribute("aria-describedby")!)!;
    expect(readout).toHaveTextContent("Today: 2 drinks so far");
    expect(screen.getAllByTestId("metric-bar")).toHaveLength(1);
    await user.keyboard("{Home}");
    expect(readout).toHaveTextContent("before the Food Log began");

    await user.click(screen.getByRole("button", { name: "Table" }));
    const table = screen.getByRole("table", { name: "Alcoholic drinks by day, last 4 weeks, newest first" });
    expect(within(table).getAllByRole("columnheader").map((h) => h.textContent)).toEqual([
      "Day",
      "Drinks",
      "7-day average",
      "30-day average",
    ]);
    expect(within(table).getByRole("row", { name: /^Today/ })).toHaveTextContent("Today2 so far——");
  });
});
