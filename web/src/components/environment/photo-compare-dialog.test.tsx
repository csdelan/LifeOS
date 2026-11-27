import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { PhotoCompareDialog } from "@/components/environment/photo-compare-dialog";
import type { HomeSpaceRow } from "@/lib/production-ui-types";

const read = vi.hoisted(() => ({
  data: undefined as unknown,
  failed: false,
  loading: false,
  refetch: () => undefined,
}));

vi.mock("@/lib/queries", () => ({
  useSpacePhotos: () => ({ data: read.data, isError: read.failed, isLoading: read.loading, refetch: read.refetch }),
  useWrites: () => ({}),
}));
vi.mock("@/components/food/meal-photo", () => ({ MealPhoto: () => null }));

// A shot whose row carries no Then or Now, so the sides come only from the photos' read.
const space = {
  id: "space-1",
  name: "Kitchen",
  shots: [{ id: "shot-1", name: "Counter", baseline: null, newest: null }],
} as unknown as HomeSpaceRow;

const dialog = () =>
  render(
    <PhotoCompareDialog open onOpenChange={() => undefined} space={space} shotId="shot-1" start="then" today="2026-11-20" />,
  );

// Code review CR212 (R24): a photos read that failed showed as "No photos of this shot left.", as
// if they had been removed, and the filmstrip went missing without a word.
describe("the photo compare dialog's read", () => {
  beforeEach(() => {
    read.data = undefined;
    read.failed = false;
    read.loading = false;
  });

  it("says it failed, never that the shot has no photos", () => {
    read.failed = true;
    dialog();

    expect(screen.getByRole("alert")).toHaveTextContent("This shot's photos failed to load.");
    expect(screen.getByRole("button", { name: "Retry" })).toBeInTheDocument();
    expect(screen.queryByText("No photos of this shot left.")).toBeNull();
  });

  it("says a shot with no photos has none", () => {
    read.data = { shots: space.shots, photos: [] };
    dialog();

    expect(screen.getByText("No photos of this shot left.")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).toBeNull();
  });
});
