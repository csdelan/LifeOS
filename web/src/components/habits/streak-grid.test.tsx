import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { StreakGrid } from "@/components/habits/streak-grid";
import type { HabitOccurrenceRow } from "@/lib/production-ui-types";

const read = vi.hoisted(() => ({ rows: undefined as unknown }));

vi.mock("@/lib/queries", () => ({
  useOccurrences: () => ({ data: read.rows }),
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
