import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { StreakGrid } from "@/components/habits/streak-grid";
import type { HabitOccurrenceRow } from "@/lib/production-ui-types";

const read = vi.hoisted(() => ({ rows: undefined as unknown, failed: false, refetch: () => undefined }));

vi.mock("@/lib/queries", () => ({
  useOccurrences: () => ({ data: read.rows, isError: read.failed, refetch: read.refetch }),
}));
vi.mock("@/lib/home-day", () => ({ useHomeToday: () => "2026-11-20" }));

const row = {
  occurrenceDate: "2026-11-18",
  state: "followed",
  note: "Short walk",
} as HabitOccurrenceRow;

const grid = (onRecord: (date: string, state: string, note?: string) => void) => (
  <StreakGrid habitId="habit-1" allowsPartial onRecord={onRecord} />
);

// A cell took its note once, as it mounted, and on a month not read yet that was before its row:
// correcting the day then wrote it with no note (code review CR166).
describe("a habit day's note", () => {
  beforeEach(() => {
    read.rows = undefined;
    read.failed = false;
  });

  // Code review CR205 (R24): a month whose read failed, or isn't in yet, showed every day as
  // "not due" with a Followed button, and recording one wrote the day without the note it had.
  it("can't be dropped by recording a day whose month failed to read", () => {
    read.failed = true;
    render(grid(vi.fn()));

    expect(screen.getByRole("alert")).toHaveTextContent("This month's days failed to load.");
    // Only the month's Prev and Next and the Retry: no day to record, and none shown as "not due".
    expect(screen.getAllByRole("button").map((b) => b.textContent)).toEqual(["Prev", "Next", "Retry"]);
    expect(screen.queryByRole("img")).toBeNull();
  });

  it("offers no recording until the month has read", () => {
    render(grid(vi.fn()));

    expect(screen.getAllByRole("button").map((b) => b.textContent)).toEqual(["Prev", "Next"]);
    expect(screen.getAllByRole("img")).toHaveLength(30);
  });

  it("is kept when the day is corrected after its month has read", async () => {
    const user = userEvent.setup();
    const onRecord = vi.fn();
    const { rerender } = render(grid(onRecord));
    read.rows = [row];
    rerender(grid(onRecord));

    await user.click(screen.getByRole("button", { name: /followed/i }));
    await user.click(await screen.findByRole("button", { name: "Partial" }));

    expect(onRecord).toHaveBeenCalledWith("2026-11-18", "partial", "Short walk");
  });

  it("takes what was typed over the day's note, and an emptied box clears it", async () => {
    const user = userEvent.setup();
    const onRecord = vi.fn();
    read.rows = [row];
    render(grid(onRecord));

    await user.click(screen.getByRole("button", { name: /followed/i }));
    const box = await screen.findByPlaceholderText("Context…");
    await user.clear(box);
    await user.click(screen.getByRole("button", { name: "Partial" }));

    expect(onRecord).toHaveBeenCalledWith("2026-11-18", "partial", undefined);
  });
});
