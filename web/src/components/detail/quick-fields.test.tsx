import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { toast } from "sonner";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { SubjectDetail } from "@/components/detail/subject-detail";
import { CreateActions } from "@/components/create/create-context";
import { TooltipProvider } from "@/components/ui/tooltip";
import { addDays, formatDayFull, startOfWeekMonday, todayIso } from "@/lib/dates";
import { getState, resetStore, setStatus } from "@/lib/mock/store";

vi.mock("sonner", () => ({
  toast: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn(), message: vi.fn(), warning: vi.fn() }),
}));

const SLOW = { timeout: 4000 };
const attrs = (id: string) => JSON.parse(getState().details[id]?.attributes ?? "{}") as Record<string, string>;
const statusOf = (id: string) => getState().details[id]?.status;

async function open(id: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: 0 } } });
  render(
    <QueryClientProvider client={client}>
      <TooltipProvider>
        <CreateActions.Provider value={{ openNew: () => {}, openCapture: () => {}, openVoice: () => {} }}>
          <SubjectDetail subjectId={id} />
        </CreateActions.Provider>
      </TooltipProvider>
    </QueryClientProvider>,
  );
  await waitFor(() => expect(screen.getByRole("button", { name: "Edit" })).toBeEnabled(), SLOW);
  return { user: userEvent.setup(), client };
}

async function choose(user: ReturnType<typeof userEvent.setup>, menu: string, option: string) {
  await user.click(await screen.findByRole("combobox", { name: menu }, SLOW));
  await user.click(await screen.findByRole("option", { name: option }));
}

/** The Undo of the last toast that had one. */
function undo() {
  const calls = vi.mocked(toast.success).mock.calls.filter(([, o]) => (o as { action?: unknown } | undefined)?.action);
  return calls.at(-1)?.[1] as unknown as { id: string; description?: string; action: { label: string; onClick: () => void } } | undefined;
}

beforeEach(() => {
  resetStore();
  vi.clearAllMocks();
});

describe("a status changed without Edit (BROWSE-2)", () => {
  it("saves on the pick, from the header or the Overview, and offers no Undo for an open one", async () => {
    const { user } = await open("task-shoes");
    await choose(user, "Change status", "In progress");
    await waitFor(() => expect(statusOf("task-shoes")).toBe("In progress"), SLOW);
    await waitFor(() => expect(screen.getByRole("combobox", { name: "Status" })).toBeEnabled(), SLOW);
    await choose(user, "Status", "Waiting");
    await waitFor(() => expect(statusOf("task-shoes")).toBe("Waiting"), SLOW);
    expect(undo()).toBeUndefined();
  });

  it("offers Undo when it closes the item, which puts the old status back", async () => {
    const { user } = await open("task-shoes");
    await choose(user, "Status", "Completed");
    await waitFor(() => expect(undo()).toBeDefined(), SLOW);
    expect(statusOf("task-shoes")).toBe("Completed");
    // It replaces the status toast rather than adding a second.
    const ids = vi.mocked(toast.success).mock.calls.filter(([m]) => m === "Status → Completed").map(([, o]) => o?.id);
    expect(new Set(ids)).toEqual(new Set(["status:task-shoes"]));

    act(() => undo()!.action.onClick());
    await waitFor(() => expect(statusOf("task-shoes")).toBe("Not started"), SLOW);
  });

  it("asks before it establishes a habit", async () => {
    const { user } = await open("habit-mobility");
    const before = statusOf("habit-mobility");
    await choose(user, "Status", "Established");
    const ask = await screen.findByRole("alertdialog", { name: /^Establish / });
    await user.click(within(ask).getByRole("button", { name: "Not yet" }));
    expect(statusOf("habit-mobility")).toBe(before);
  });

  it("asks an undated Goal for its target date before making it Active", async () => {
    const state = getState();
    const { target_date: _gone, ...rest } = attrs("goal-lifeos");
    state.details["goal-lifeos"] = {
      ...state.details["goal-lifeos"]!,
      status: "New",
      targetDate: null,
      attributes: JSON.stringify(rest),
    };
    state.subjects = state.subjects.map((s) => (s.id === "goal-lifeos" ? { ...s, status: "New", targetDate: null } : s));
    const { user } = await open("goal-lifeos");
    await choose(user, "Status", "Active");
    const ask = await screen.findByRole("dialog", { name: "Pick a target date" });
    expect(statusOf("goal-lifeos")).toBe("New");
    await user.click(within(ask).getByRole("button", { name: formatDayFull(todayIso()) }));
    await waitFor(() => expect(statusOf("goal-lifeos")).toBe("Active"), SLOW);
    expect(attrs("goal-lifeos").target_date).toBe(todayIso());
  });
});

describe("a date changed without Edit (BROWSE-2)", () => {
  it("saves the day clicked, and an unset date is there to add", async () => {
    const { user } = await open("task-shoes");
    await user.click(screen.getByRole("button", { name: /^Scheduled \/ do date:\s*Add date$/ }));
    await user.click(await screen.findByRole("button", { name: "Next week" }));
    const monday = addDays(startOfWeekMonday(todayIso()), 7);
    await waitFor(() => expect(attrs("task-shoes").scheduled).toBe(monday), SLOW);
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });

  it("clears one, but never an Active Goal's target", async () => {
    const { user } = await open("task-shoes");
    await user.click(screen.getByRole("button", { name: /^Due date:/ }));
    await user.click(await screen.findByRole("button", { name: "Clear" }));
    await waitFor(() => expect(attrs("task-shoes").due ?? "").toBe(""), SLOW);
  });

  it("offers an Active Goal no Clear", async () => {
    expect(statusOf("goal-lifeos")).toBe("Active");
    const { user } = await open("goal-lifeos");
    await user.click(screen.getByRole("button", { name: /^Target date:/ }));
    expect(await screen.findByRole("button", { name: "Today" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Clear" })).not.toBeInTheDocument();
  });

  it("writes a typed date only on Enter, so no half-typed year reaches the log", async () => {
    const before = attrs("task-shoes").due;
    const { user } = await open("task-shoes");
    await user.click(screen.getByRole("button", { name: /^Due date:/ }));
    const input = await screen.findByLabelText("Type the due date");
    await user.clear(input);
    await user.type(input, "0002-03-04");
    expect(screen.getByRole("button", { name: "Set" })).toBeDisabled();
    await user.clear(input);
    await user.type(input, "2031-03-04");
    expect(attrs("task-shoes").due).toBe(before);
    await user.keyboard("{Enter}");
    await waitFor(() => expect(attrs("task-shoes").due).toBe("2031-03-04"), SLOW);
  });

  it("moves by the keyboard, across a month's end", async () => {
    const { user } = await open("task-shoes");
    await user.click(screen.getByRole("button", { name: /^Scheduled \/ do date:\s*Add date$/ }));
    await waitFor(() => expect(screen.getByRole("button", { name: formatDayFull(todayIso()) })).toHaveFocus());
    await user.keyboard("{ArrowDown>5/}{ArrowRight}{Enter}");
    await waitFor(() => expect(attrs("task-shoes").scheduled).toBe(addDays(todayIso(), 36)), SLOW);
  });
});

describe("the area and priority changed without Edit (BROWSE-2)", () => {
  it("save on the pick", async () => {
    const { user } = await open("task-shoes");
    await choose(user, "Priority", "Low");
    await waitFor(() => expect(attrs("task-shoes").priority).toBe("Low"), SLOW);
    await waitFor(() => expect(screen.getByRole("combobox", { name: "Area" })).toBeEnabled(), SLOW);
    await choose(user, "Area", "None");
    await waitFor(() => expect(getState().details["task-shoes"]?.area ?? "").toBe(""), SLOW);
  });
});

describe("Edit and the quick fields", () => {
  it("leaves the form the one place a field changes while it's open", async () => {
    const { user } = await open("task-shoes");
    await user.click(screen.getByRole("button", { name: "Edit" }));
    expect(screen.queryByRole("combobox", { name: "Change status" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^Change due date/ })).not.toBeInTheDocument();
  });

  // Save compared the form with the item as it was by then, so a status moved meanwhile (the
  // timer's Complete, an agent) was put back: a completed Task reopened and its reward reversed.
  it("doesn't put back a status that changed while the item was edited", async () => {
    const { user, client } = await open("task-shoes");
    await user.click(screen.getByRole("button", { name: "Edit" }));
    await user.type(screen.getByLabelText("Description"), " Size 11.");
    act(() => void setStatus("task-shoes", "Completed"));
    await act(() => client.invalidateQueries());
    await screen.findByText("Reopen the task to time it.", {}, SLOW);

    await user.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(screen.getByRole("button", { name: "Edit" })).toBeInTheDocument(), SLOW);
    expect(attrs("task-shoes").description).toMatch(/Size 11\.$/);
    expect(statusOf("task-shoes")).toBe("Completed");
  });
});
