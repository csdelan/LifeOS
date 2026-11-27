import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ReviewEditor } from "@/components/reviews/review-editor";
import type { ReviewDoc } from "@/lib/production-ui-types";

const read = vi.hoisted(() => ({ data: undefined as unknown, failed: false, refetch: () => undefined }));

vi.mock("@/lib/queries", () => ({
  useDashboard: () => ({ data: read.data, isError: read.failed, refetch: read.refetch }),
}));
vi.mock("@/components/create/voice-capture-dialog", () => ({ VoiceCaptureDialog: () => null }));

const doc = {
  id: "review-1",
  kind: "weekly",
  date: "2026-11-22",
  planStart: "2026-11-23",
  planEnd: "2026-11-29",
  status: "Not started",
  keepFocus: false,
  missed: false,
  reflection: null,
} as unknown as ReviewDoc;

const dash = {
  primaryFocus: null,
  activeGoals: [{ id: "goal-1", title: "Run a 10k", targetDate: null }],
  objectives: [],
};

function editor(onChooseFocus = vi.fn(async () => ({ written: true }))) {
  render(
    <ReviewEditor
      doc={doc}
      onDirty={() => undefined}
      onSave={async () => undefined}
      onChooseFocus={onChooseFocus}
      onComplete={async () => undefined}
    />,
  );
  return onChooseFocus;
}

// Code review CR211: the picker listed the Active Goals from the dashboard read and always ended
// with "No focus". A read that failed, or wasn't in yet, left "No focus" the only choice, as if
// there were no Active Goals; picking it and saving cleared the primary focus, in the log.
describe("a review's New focus picker", () => {
  beforeEach(() => {
    read.data = undefined;
    read.failed = false;
  });

  it("says a failed read and offers nothing to pick", () => {
    read.failed = true;
    editor();

    expect(screen.getByRole("alert")).toHaveTextContent("Your focus and Active Goals failed to load.");
    expect(screen.getByRole("button", { name: "Retry" })).toBeInTheDocument();
    expect(screen.queryByRole("combobox")).toBeNull();
    expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
  });

  it("offers nothing to pick until the read is in", () => {
    editor();

    expect(screen.getByText("Loading your Active Goals…")).toBeInTheDocument();
    expect(screen.queryByRole("combobox")).toBeNull();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("offers the Active Goals and No focus once it has read", async () => {
    const user = userEvent.setup();
    read.data = dash;
    const onChooseFocus = editor();

    await user.click(screen.getByRole("combobox"));
    expect(await screen.findByRole("option", { name: "Run a 10k" })).toBeInTheDocument();
    await user.click(screen.getByRole("option", { name: "No focus" }));
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(onChooseFocus).toHaveBeenCalledWith(null);
  });
});
