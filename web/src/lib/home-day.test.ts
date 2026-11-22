import { act, render, renderHook } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { createElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { HomeDayRollover } from "@/components/shell/home-day-rollover";
import { HOME_DAY_CHECK_MS, useHomeToday } from "@/lib/home-day";

const screens = import.meta.glob<string>(
  ["../pages/**/*.tsx", "../components/**/*.tsx", "!../**/*.test.tsx"],
  { query: "?raw", import: "default", eager: true },
);

/**
 * Screens that both write and read `todayIso()`, each with why its writes don't carry that day.
 * Everything else that writes with today's date takes it from `useHomeToday()` (AGENTS.md).
 */
const todayOnlyShown: Record<string, string> = {
  "../components/appointments/materialize-panel.tsx":
    "today bounds the horizon it offers; what it writes is a day months ahead that the picker clamps, never today",
  "../components/measurements/metric-list.tsx": "today only labels when a reading was taken; its writes carry no day",
  "../pages/focus-page.tsx": "today only decides which items read as overdue; its writes carry no day",
  "../pages/food-page.tsx":
    "a fallback while the day's read loads; the Food Log's writes take the day from the read's own today, the API's",
  "../pages/tasks-page.tsx": "today only groups the list by due date; the new-task entry writes a title, no day",
};

// Code review CR181: the Reviews page opened today's review from `todayIso()` read during render,
// which was right only because HomeDayRollover happens to re-render every page at midnight.
describe("a screen that writes with today's date (AGENTS.md)", () => {
  it("finds the screens", () => {
    expect(Object.keys(screens).length).toBeGreaterThan(100);
    expect(Object.keys(screens)).toContain("../pages/reviews-page.tsx");
    for (const file of Object.keys(todayOnlyShown)) expect(screens[file], file).toBeDefined();
  });

  it("takes it from useHomeToday, or says why today is only shown", () => {
    const found = Object.entries(screens)
      .filter(([file]) => !(file in todayOnlyShown))
      .filter(([, source]) => /\btodayIso\(/.test(source) && /\buseWrites\(|\buseWriteAction\(/.test(source))
      .map(([file]) => file);
    expect(found).toEqual([]);
  });

  it("keeps the list to screens that still read todayIso and write", () => {
    const stale = Object.keys(todayOnlyShown).filter(
      (file) => !(/\btodayIso\(/.test(screens[file]) && /\buseWrites\(|\buseWriteAction\(/.test(screens[file])),
    );
    expect(stale).toEqual([]);
  });
});

// Code review CR58: a page left open overnight moves to the new home day by itself.
describe("the home day on a page that stays open", () => {
  beforeEach(() => {
    window.__LIFEOS_PUBLIC_CONFIG__ = { homeTimeZone: "UTC" };
    vi.useFakeTimers();
    vi.setSystemTime(new Date("2026-11-12T23:59:50Z"));
  });

  afterEach(() => {
    delete window.__LIFEOS_PUBLIC_CONFIG__;
    vi.useRealTimers();
  });

  it("turns at midnight while the page is in view", () => {
    const { result } = renderHook(() => useHomeToday());
    expect(result.current).toBe("2026-11-12");

    act(() => vi.advanceTimersByTime(HOME_DAY_CHECK_MS));

    expect(result.current).toBe("2026-11-13");
  });

  it("turns the moment a tab that slept overnight comes back into view", () => {
    const { result } = renderHook(() => useHomeToday());
    // A hidden tab's timers don't run: the clock moves on, and nothing fires until it's shown.
    vi.setSystemTime(new Date("2026-11-13T07:30:00Z"));
    expect(result.current).toBe("2026-11-12");

    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });

    expect(result.current).toBe("2026-11-13");
  });

  it("drops yesterday's cached reads when the day turns, and only then", () => {
    const client = new QueryClient();
    client.setQueryData(["dashboard"], { todayHabits: [{ occurrenceDate: "2026-11-12" }] });
    render(createElement(QueryClientProvider, { client }, createElement(HomeDayRollover)));

    act(() => {
      window.dispatchEvent(new Event("focus"));
    });
    expect(client.getQueryData(["dashboard"])).toBeDefined();

    vi.setSystemTime(new Date("2026-11-13T07:30:00Z"));
    act(() => {
      window.dispatchEvent(new Event("focus"));
    });

    expect(client.getQueryData(["dashboard"])).toBeUndefined();
  });
});
