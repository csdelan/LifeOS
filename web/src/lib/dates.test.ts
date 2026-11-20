import { afterEach, describe, expect, it, vi } from "vitest";
import { homeDayAt, homeInstant, isOverdue, searchDay, todayIso } from "@/lib/dates";

// 06:30 UTC on 15 February 2003: 10:30 pm on the 14th in Pacific time. UTC+14 (Kiritimati)
// and UTC−11 (Pago Pago) are a day apart, as in the kernel's HomeCalendarTests.
const instant = new Date("2003-02-15T06:30:00Z");

describe("the home zone's day (code review CR22)", () => {
  afterEach(() => {
    delete window.__LIFEOS_PUBLIC_CONFIG__;
    vi.useRealTimers();
  });

  it.each([
    ["America/Los_Angeles", "2003-02-14"],
    ["UTC", "2003-02-15"],
    ["Pacific/Kiritimati", "2003-02-15"],
    ["Pacific/Pago_Pago", "2003-02-14"],
  ])("reads an instant on %s's date", (zone, expected) => {
    expect(homeDayAt(instant, zone)).toBe(expected);
  });

  it("counts today in the API's home zone, whatever zone the browser is in", () => {
    vi.useFakeTimers();
    vi.setSystemTime(instant);

    window.__LIFEOS_PUBLIC_CONFIG__ = { homeTimeZone: "Pacific/Kiritimati" };
    expect(todayIso()).toBe("2003-02-15");
    window.__LIFEOS_PUBLIC_CONFIG__ = { homeTimeZone: "Pacific/Pago_Pago" };
    expect(todayIso()).toBe("2003-02-14");
  });

  it("falls back to the browser's own day without a home zone, or with one it doesn't know", () => {
    const local = `${instant.getFullYear()}-${String(instant.getMonth() + 1).padStart(2, "0")}-${String(instant.getDate()).padStart(2, "0")}`;

    expect(homeDayAt(instant, "Mars/Olympus")).toBe(local);
    vi.useFakeTimers();
    vi.setSystemTime(instant);
    expect(todayIso()).toBe(local);
  });
});

// Code review CR158: a day and a wall-clock time typed on a page are the home zone's, whatever
// zone the browser is in, so what the kernel files lands on the day the page showed.
describe("the instant a home day and time name", () => {
  it.each([
    ["America/Los_Angeles", "2026-11-08", "12:00", "2026-11-08T20:00:00.000Z"],
    ["America/Los_Angeles", "2026-07-08", "08:15", "2026-07-08T15:15:00.000Z"],
    ["Asia/Tokyo", "2026-11-08", "12:00", "2026-11-08T03:00:00.000Z"],
    ["Pacific/Kiritimati", "2026-11-08", "00:30", "2026-11-07T10:30:00.000Z"],
    ["UTC", "2026-11-08", "23:59", "2026-11-08T23:59:00.000Z"],
  ])("reads %s's %s at %s", (zone, day, time, expected) => {
    expect(new Date(homeInstant(day, time, zone)).toISOString()).toBe(expected);
    expect(homeDayAt(new Date(homeInstant(day, time, zone)), zone)).toBe(day);
  });

  it("holds across a change of the clocks", () => {
    // Pacific springs forward at 2 AM on 8 March 2026 and falls back at 2 AM on 1 November.
    expect(new Date(homeInstant("2026-03-08", "12:00", "America/Los_Angeles")).toISOString()).toBe(
      "2026-03-08T19:00:00.000Z",
    );
    expect(new Date(homeInstant("2026-11-01", "12:00", "America/Los_Angeles")).toISOString()).toBe(
      "2026-11-01T20:00:00.000Z",
    );
  });

  it("falls back to the browser's own clock with a zone it doesn't know", () => {
    expect(homeInstant("2026-11-08", "12:00", "Mars/Olympus")).toBe(new Date(2026, 10, 8, 12, 0).getTime());
  });
});

describe("overdue (code review CR74)", () => {
  it("is a due date passed on an item not finished", () => {
    expect(isOverdue("2026-10-25", false, "2026-10-27")).toBe(true);
    expect(isOverdue("2026-10-25", true, "2026-10-27")).toBe(false);
    expect(isOverdue("2026-10-27", false, "2026-10-27")).toBe(false);
    expect(isOverdue("2026-10-28", false, "2026-10-27")).toBe(false);
    expect(isOverdue(null, false, "2026-10-27")).toBe(false);
  });
});

// Code review CR156: a route reads a day as a real yyyy-MM-dd date or not at all.
describe("a day from a URL", () => {
  it("takes a real yyyy-MM-dd date and nothing else", () => {
    expect(searchDay("2026-11-19")).toBe("2026-11-19");
    expect(searchDay("2028-02-29")).toBe("2028-02-29");
    for (const bad of ["2026-02-30", "2026-13-01", "11/19/2026", "2026-11-19T00:00", "", "today", 20261119, undefined]) {
      expect(searchDay(bad)).toBeUndefined();
    }
  });
});
