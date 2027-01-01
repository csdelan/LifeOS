import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Editor } from "@tiptap/core";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SubjectDetail } from "@/components/detail/subject-detail";
import { mockReads } from "@/lib/mock/api";
import { CreateActions, type CreateOpts } from "@/components/create/create-context";
import { TooltipProvider } from "@/components/ui/tooltip";
import { getState, mockTaskSeriesHistory, resetStore } from "@/lib/mock/store";
import { tagUniverse } from "@/lib/mock/seed";

// jsdom can't decode a photo, so one picked is sent as it is.
vi.mock("@/lib/photo", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/photo")>()),
  resizePhoto: async (file: Blob) => file,
}));

vi.mock("sonner", () => ({
  toast: Object.assign(vi.fn(), {
    success: vi.fn(),
    error: vi.fn(),
    message: vi.fn(),
  }),
}));

function renderDetail(
  id: string,
  opts: { openNew?: (opts?: CreateOpts) => void; onOpenSubject?: (id: string) => void } = {},
) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false, staleTime: 0 } },
  });
  return render(
    <QueryClientProvider client={client}>
      <TooltipProvider>
        <CreateActions.Provider
          value={{ openNew: opts.openNew ?? (() => {}), openCapture: () => {}, openVoice: () => {} }}
        >
          <SubjectDetail subjectId={id} onOpenSubject={opts.onOpenSubject} />
        </CreateActions.Provider>
      </TooltipProvider>
    </QueryClientProvider>,
  );
}

describe("SubjectDetail edit session", () => {
  beforeEach(() => {
    resetStore();
  });

  it("starts read-only, enables Save only when dirty, and Cancel reverts", async () => {
    expect(getState().details["goal-lifeos"]?.title).toMatch(/Ship LifeOS/);
    const user = userEvent.setup();
    renderDetail("goal-lifeos");
    expect(
      await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 }),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Edit" }));
    const save = screen.getByRole("button", { name: "Save" });
    expect(save).toBeDisabled();

    const description = screen.getByLabelText("Description");
    await user.clear(description);
    await user.type(description, "Hardened for every interface.");
    await waitFor(() => expect(save).toBeEnabled());

    await user.click(screen.getByRole("button", { name: "Cancel" }));
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Edit" })).toBeInTheDocument();
  });
});

// Save on a form its schema refuses wrote nothing and said nothing beside Save: the field's own error
// is on the Overview tab, so on any other the button looked dead (code review CR233).
describe("SubjectDetail Save says why the form was refused", () => {
  beforeEach(() => {
    resetStore();
  });

  it("beside Save, whichever tab is open, and only until the save goes through", async () => {
    const user = userEvent.setup();
    renderDetail("goal-lifeos");
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });
    await user.click(screen.getByRole("button", { name: "Edit" }));
    const target = screen.getByLabelText(/Target date/i);
    const before = (target as HTMLInputElement).value;
    expect(before).not.toBe("");
    await user.clear(target);

    await user.click(screen.getByRole("tab", { name: /History/ }));
    await user.click(screen.getByRole("button", { name: "Save" }));
    expect(await screen.findByRole("alert")).toHaveTextContent(/target date/i);
    expect(getState().details["goal-lifeos"]?.targetDate).toBe(before);
  });
});

// Edit started from the subject alone, and a save writes every attribute and only adds parents, so a
// form opened before its other reads wrote blanks or a second parent (code review CR149).
describe("SubjectDetail Edit waits for the reads its form starts from", () => {
  beforeEach(() => {
    resetStore();
  });
  afterEach(() => vi.restoreAllMocks());

  it("keeps Edit off until the relations have read, and offers none when they fail", async () => {
    let fail: (e: Error) => void = () => {};
    vi.spyOn(mockReads, "relations").mockImplementation(
      () => new Promise((_, reject) => { fail = reject; }),
    );
    renderDetail("goal-lifeos");
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });
    expect(screen.getByRole("button", { name: "Edit" })).toBeDisabled();

    fail(new Error("offline"));
    expect(await screen.findByText(/What Edit starts from failed to load/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Edit" })).not.toBeInTheDocument();
  });
});

// The entry being written lived in the Journal tab, which unmounts when another opens, and the
// unsaved-edits guard didn't know it: a click on History lost it (code review CR167).
describe("SubjectDetail journal draft", () => {
  beforeEach(() => {
    resetStore();
  });

  it("survives a change of tab and counts as unsaved until it's appended", async () => {
    const user = userEvent.setup();
    const onDirty = vi.fn();
    const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: 0 } } });
    const { container } = render(
      <QueryClientProvider client={client}>
        <TooltipProvider>
          <CreateActions.Provider value={{ openNew: () => {}, openCapture: () => {}, openVoice: () => {} }}>
            <SubjectDetail subjectId="goal-lifeos" onDirtyChange={onDirty} />
          </CreateActions.Provider>
        </TooltipProvider>
      </QueryClientProvider>,
    );
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });

    await user.click(screen.getByRole("tab", { name: /Journal/ }));
    await user.click(await screen.findByRole("button", { name: "Append" }, { timeout: 4000 }));
    await waitFor(() => expect(container.querySelector(".ProseMirror")).not.toBeNull());
    // jsdom has no layout for typing into TipTap, so the text goes in through its editor.
    const tiptap = (container.querySelector(".ProseMirror") as HTMLElement & { editor: Editor }).editor;
    act(() => {
      tiptap.commands.insertContent("Half a thought");
    });
    await waitFor(() => expect(onDirty).toHaveBeenLastCalledWith(true));

    await user.click(screen.getByRole("tab", { name: /History/ }));
    await user.click(screen.getByRole("tab", { name: /Journal/ }));
    await waitFor(() => expect(container.querySelector(".ProseMirror")?.textContent).toContain("Half a thought"));
    expect(onDirty).toHaveBeenLastCalledWith(true);

    const append = screen.getAllByRole("button", { name: "Append" }).at(-1) as HTMLElement;
    await user.click(append);
    await waitFor(() => expect(onDirty).toHaveBeenLastCalledWith(false));
  });
});

describe("SubjectDetail renames", () => {
  beforeEach(() => {
    resetStore();
  });

  it("renames from Edit, keeps the permanent short id, and shows no full URN", async () => {
    const user = userEvent.setup();
    renderDetail("goal-lifeos");
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });
    expect(screen.getByText("g10002")).toBeInTheDocument();
    expect(screen.queryByText(/urn:bsk:/)).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Edit" }));
    const title = screen.getByLabelText("Title");
    await user.clear(title);
    await user.type(title, "Ship LifeOS everywhere");
    await user.click(screen.getByRole("button", { name: "Save" }));

    expect(
      await screen.findByRole("heading", { name: "Ship LifeOS everywhere" }, { timeout: 4000 }),
    ).toBeInTheDocument();
    expect(getState().details["goal-lifeos"]?.title).toBe("Ship LifeOS everywhere");
    expect(getState().details["goal-lifeos"]?.urn).toMatch(/ship-lifeos-production-ui/);
    expect(screen.getByText("g10002")).toBeInTheDocument();
  });

  it("renames a tag everywhere from the Tags tab", async () => {
    const user = userEvent.setup();
    renderDetail("goal-lifeos");
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });

    await user.click(screen.getByRole("tab", { name: /Tags/ }));
    const lifeosChip = (await screen.findByText("lifeos")).closest("span")!;
    await user.click(within(lifeosChip).getByRole("button", { name: "Rename tag" }));
    const input = screen.getByLabelText("New tag name");
    await user.clear(input);
    await user.type(input, "LifeOS-build");
    await user.click(screen.getByRole("button", { name: "Rename" }));

    expect(await screen.findByText("lifeos-build", {}, { timeout: 4000 })).toBeInTheDocument();
    expect(getState().tagsByItem["goal-lifeos"]).toContain("lifeos-build");
    expect(Object.values(getState().tagsByItem).some((t) => t.includes("lifeos"))).toBe(false);
  });
});

describe("SubjectDetail task timer", () => {
  beforeEach(() => {
    resetStore();
  });

  it("starts, pauses and completes the timer on a Task", async () => {
    const user = userEvent.setup();
    renderDetail("task-shoes");
    const panel = await screen.findByRole("region", { name: "Timer" }, { timeout: 4000 });
    expect(within(panel).getByText("No time recorded yet")).toBeInTheDocument();
    const start = within(panel).getByRole("button", { name: "Start" });
    await waitFor(() => expect(start).toBeEnabled(), { timeout: 4000 });

    await user.click(start);
    await user.click(await screen.findByRole("button", { name: "Leave as is" }, { timeout: 4000 }));
    expect(await within(panel).findByText("Running", {}, { timeout: 4000 })).toBeInTheDocument();
    expect(within(panel).getByRole("timer")).toBeInTheDocument();

    await user.click(within(panel).getByRole("button", { name: "Pause" }));
    expect(await within(panel).findByText("Paused", {}, { timeout: 4000 })).toBeInTheDocument();
    expect(within(panel).getByRole("button", { name: "Resume" })).toBeInTheDocument();

    // Complete asks first: it closes the task, where Stop beside it only ends the session.
    await user.click(within(panel).getByRole("button", { name: "Complete" }));
    const ask = await screen.findByRole("alertdialog", { name: /Complete .*\?/ });
    expect(within(ask).getByText(/use Stop instead/)).toBeInTheDocument();
    await user.click(within(ask).getByRole("button", { name: "Cancel" }));
    expect(getState().details["task-shoes"]?.status).not.toBe("Completed");
    expect(within(panel).getByText("Paused")).toBeInTheDocument();

    await user.click(within(panel).getByRole("button", { name: "Complete" }));
    await user.click(
      within(await screen.findByRole("alertdialog")).getByRole("button", { name: "Complete" }),
    );
    await waitFor(() => expect(getState().details["task-shoes"]?.status).toBe("Completed"), {
      timeout: 4000,
    });
    // A closed task isn't timed: no Start until it's reopened (staging, 2026-10-28).
    expect(
      await within(panel).findByText("Reopen the task to time it.", {}, { timeout: 4000 }),
    ).toBeInTheDocument();
    expect(within(panel).queryByRole("button", { name: "Start" })).not.toBeInTheDocument();
  });

  it("offers only Stop for a timer left running on a closed task", async () => {
    const state = getState();
    const at = new Date().toISOString();
    state.timerEvents = [...state.timerEvents, { subjectId: "task-shoes", action: "start", occurredAt: at }];
    state.subjects = state.subjects.map((s) => (s.id === "task-shoes" ? { ...s, status: "Completed" } : s));
    state.details["task-shoes"] = { ...state.details["task-shoes"]!, status: "Completed" };
    const user = userEvent.setup();
    renderDetail("task-shoes");
    const panel = await screen.findByRole("region", { name: "Timer" }, { timeout: 4000 });
    await within(panel).findByText("Running", {}, { timeout: 4000 });
    expect(within(panel).getByText(/This task is Completed\. Stop the timer/)).toBeInTheDocument();
    expect(within(panel).queryByRole("button", { name: "Pause" })).not.toBeInTheDocument();
    expect(within(panel).queryByRole("button", { name: "Complete" })).not.toBeInTheDocument();

    await user.click(within(panel).getByRole("button", { name: "Stop" }));
    expect(
      await within(panel).findByText("Reopen the task to time it.", {}, { timeout: 4000 }),
    ).toBeInTheDocument();
  });

  it("shows no timer on other types", async () => {
    renderDetail("goal-lifeos");
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });
    expect(screen.queryByRole("region", { name: "Timer" })).not.toBeInTheDocument();
  });
});

describe("SubjectDetail repeating tasks (TASKS-3)", () => {
  beforeEach(() => {
    resetStore();
  });

  function openTrash() {
    const open = mockTaskSeriesHistory("task-trash")!.repetitions.find((r) => !r.closed)!;
    return open.id;
  }

  it("says how a repetition repeats, lists the history, and marks it missed", async () => {
    const user = userEvent.setup();
    const id = openTrash();
    renderDetail(id);
    const panel = await screen.findByRole("region", { name: "Repeats" }, { timeout: 4000 });
    expect(within(panel).getByText("Every Wednesday")).toBeInTheDocument();
    expect(within(panel).getByText(/of \d+ done/)).toBeInTheDocument();
    const list = await within(panel).findByRole("list", { name: "Repetitions" }, { timeout: 4000 });
    expect(within(list).getByText("This one")).toBeInTheDocument();
    expect(within(list).getAllByText("Missed").length).toBeGreaterThanOrEqual(1);
    // Its price is the series'.
    expect(screen.getByText(/The repeating task's price/)).toBeInTheDocument();

    await user.click(within(panel).getByRole("button", { name: "Mark missed" }));
    await waitFor(() => expect(getState().details[id]?.status).toBe("Missed"), { timeout: 4000 });
    // The next one was made.
    expect(mockTaskSeriesHistory("task-trash")!.repetitions.filter((r) => !r.closed)).toHaveLength(1);
  });

  it("offers Stop repeating on the series, which has no timer", async () => {
    const user = userEvent.setup();
    renderDetail("task-trash");
    const panel = await screen.findByRole("region", { name: "Repeats" }, { timeout: 4000 });
    expect(screen.queryByRole("region", { name: "Timer" })).not.toBeInTheDocument();
    expect(screen.getByText(/Every repetition pays this/)).toBeInTheDocument();

    await user.click(within(panel).getByRole("button", { name: "Stop repeating" }));
    await waitFor(() => expect(getState().details["task-trash"]?.status).toBe("Cancelled"), { timeout: 4000 });
    expect(await within(panel).findByRole("button", { name: "Repeat again" }, { timeout: 4000 })).toBeInTheDocument();
  });

  it("keeps everything about the repeat in its one group, read and edited", async () => {
    const user = userEvent.setup();
    renderDetail("task-trash");
    const panel = await screen.findByRole("region", { name: "Repeats" }, { timeout: 4000 });
    // The pattern and its start sit with the history, not among the other fields.
    expect(within(panel).getByText("Every Wednesday")).toBeInTheDocument();
    expect(within(panel).getByText("Repeats from")).toBeInTheDocument();
    expect(screen.getAllByText("Repeats from")).toHaveLength(1);
    expect(within(screen.getByRole("region", { name: "Details" })).queryByText(/Repeat/)).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Edit" }));
    expect(within(panel).getByRole("group", { name: "Repeat" })).toBeInTheDocument();
    expect(within(panel).getByLabelText("Repeats from")).toBeInTheDocument();
    expect(await within(panel).findByRole("list", { name: "Repetitions" }, { timeout: 4000 })).toBeInTheDocument();
    // A status changed here while editing would be undone by the Save, so it waits.
    expect(within(panel).queryByRole("button", { name: "Stop repeating" })).not.toBeInTheDocument();
  });
});

describe("SubjectDetail Overview groups", () => {
  beforeEach(() => {
    resetStore();
  });

  it("puts details and dates in groups of their own, labels beside values, and leaves out empty text", async () => {
    renderDetail("task-shoes");
    const details = await screen.findByRole("region", { name: "Details" }, { timeout: 4000 });
    expect(within(details).getByText("Priority")).toBeInTheDocument();
    expect(within(details).getByText("High")).toBeInTheDocument();
    const dates = screen.getByRole("region", { name: "Dates" });
    expect(within(dates).getByText("Due date")).toBeInTheDocument();
    expect(within(dates).queryByText("Priority")).not.toBeInTheDocument();
    // A plain Task has no repeat to show until Edit.
    expect(screen.queryByRole("region", { name: "Repeats" })).not.toBeInTheDocument();
    // How to fill a field in is said only while editing.
    expect(screen.queryByText(/A real deadline/)).not.toBeInTheDocument();
  });
});

describe("SubjectDetail tag autocomplete", () => {
  beforeEach(() => {
    resetStore();
  });

  it("suggests existing tags and adds the one picked", async () => {
    const own = getState().tagsByItem["task-longrun"] ?? [];
    const target = tagUniverse(getState()).find((t) => !own.includes(t.tag))!.tag;
    const user = userEvent.setup();
    renderDetail("task-longrun");
    await screen.findByRole("heading", { name: /long run/i }, { timeout: 4000 });

    await user.click(screen.getByRole("tab", { name: /Tags/ }));
    const input = await screen.findByRole("combobox", { name: "Add a tag" });
    await user.type(input, target.slice(0, 3));
    const listbox = await screen.findByRole("listbox", { name: "Existing tags" });
    for (const tag of own) {
      expect(within(listbox).queryByText(tag)).not.toBeInTheDocument();
    }
    await user.click(within(listbox).getByText(target));

    await waitFor(() => expect(getState().tagsByItem["task-longrun"]).toContain(target), {
      timeout: 4000,
    });
    // The box clears once the write has landed, so a refused tag stays to try again (CR185).
    await waitFor(() => expect(input).toHaveValue(""));
  });
});

describe("SubjectDetail covers", () => {
  beforeEach(() => {
    resetStore();
  });

  function storedPosition(id: string): unknown {
    const attrs = JSON.parse(getState().details[id]?.attributes ?? "{}") as { cover?: { position_y?: unknown } };
    return attrs.cover?.position_y;
  }

  it("shows a cover across the top with its credit, linked with Unsplash's referral", async () => {
    renderDetail("goal-lifeos");
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });
    const banner = screen.getByTestId("cover-banner");
    expect(banner).toHaveTextContent("Photo by Mina Cho on Unsplash");
    const links = within(banner).getAllByRole("link");
    expect(links.map((a) => a.textContent)).toEqual(["Mina Cho", "Unsplash"]);
    for (const link of links) {
      expect(link).toHaveAttribute("href", expect.stringContaining("utm_source=lifeos&utm_medium=referral"));
      expect(link).toHaveAttribute("target", "_blank");
    }
    // Decorative: the title beside it says what it's about.
    expect(banner.querySelector("img")).toHaveAttribute("alt", "");
    expect(screen.queryByRole("button", { name: "Add cover" })).not.toBeInTheDocument();
  });

  it("adds a cover from the picker, searched with the title", async () => {
    const user = userEvent.setup();
    renderDetail("goal-half");
    await screen.findByRole("heading", { name: /Run a half-marathon/i }, { timeout: 4000 });
    expect(screen.queryByTestId("cover-banner")).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Add cover" }));
    const picker = await screen.findByRole("dialog", { name: "Choose a cover" });
    expect(within(picker).getByRole("searchbox", { name: "Search Unsplash" })).toHaveValue("Run a half-marathon");
    await within(picker).findByRole("button", { name: /Use the photo by Ada Hollis/ }, { timeout: 4000 });

    const search = within(picker).getByRole("searchbox", { name: "Search Unsplash" });
    await user.clear(search);
    await user.type(search, "lake{Enter}");
    await user.click(await within(picker).findByRole("button", { name: /Use the photo by Noor Haddad/ }, { timeout: 4000 }));

    await waitFor(() => expect(screen.getByTestId("cover-banner")).toHaveTextContent("Photo by Noor Haddad on Unsplash"), {
      timeout: 4000,
    });
    await waitFor(() => expect(screen.queryByRole("dialog", { name: "Choose a cover" })).not.toBeInTheDocument());
  });

  it("repositions with the arrow keys and saves, then removes the cover", async () => {
    const user = userEvent.setup();
    renderDetail("proj-web");
    await screen.findByRole("heading", { name: /Production web UI/i }, { timeout: 4000 });
    expect(storedPosition("proj-web")).toBe(50);

    screen.getByRole("button", { name: "Cover options" }).focus();
    await user.keyboard("{Enter}");
    await user.click(await screen.findByRole("menuitem", { name: "Reposition" }));
    const slider = await screen.findByRole("slider", { name: /Cover position/ });
    await waitFor(() => expect(slider).toHaveFocus());
    await user.keyboard("{ArrowUp}{ArrowUp}");
    expect(slider).toHaveAttribute("aria-valuenow", "60");
    expect(slider).toHaveAttribute("aria-valuetext", "Showing the photo 60% of the way down");
    await user.click(screen.getByRole("button", { name: "Save position" }));
    await waitFor(() => expect(storedPosition("proj-web")).toBe(60));
    await waitFor(() => expect(screen.queryByRole("slider")).not.toBeInTheDocument());

    screen.getByRole("button", { name: "Cover options" }).focus();
    await user.keyboard("{Enter}");
    await user.click(await screen.findByRole("menuitem", { name: "Remove cover" }));
    expect(await screen.findByRole("button", { name: "Add cover" }, { timeout: 4000 })).toBeInTheDocument();
    expect(screen.queryByTestId("cover-banner")).not.toBeInTheDocument();
  });

  it("offers no cover on a Task", async () => {
    renderDetail("task-longrun");
    await screen.findByRole("heading", { level: 2 }, { timeout: 4000 });
    expect(screen.queryByRole("button", { name: "Add cover" })).not.toBeInTheDocument();
    expect(screen.queryByTestId("cover-banner")).not.toBeInTheDocument();
  });
});

describe("SubjectDetail Decisions (GEN-13)", () => {
  beforeEach(() => {
    resetStore();
  });

  const stack = {
    id: "dec-stack",
    title: "React + Vite for Production UI",
    type: "Decision",
    status: "Implementing",
  };

  it("shows a Decision's links as Context and Resulting work, with Replaces, not Parents and Children", async () => {
    const user = userEvent.setup();
    const onOpenSubject = vi.fn();
    renderDetail("dec-stack", { onOpenSubject });
    await screen.findByRole("heading", { name: stack.title }, { timeout: 4000 });
    await user.click(screen.getByRole("tab", { name: /Relationships/ }));

    const context = await screen.findByRole("region", { name: "Context" }, { timeout: 4000 });
    expect(context).toHaveTextContent(/Nothing yet/);
    const work = screen.getByRole("region", { name: "Resulting work" });
    await within(work).findByRole("button", { name: "Ship LifeOS production UI" }, { timeout: 4000 });
    expect(work).toHaveTextContent(/doesn't move this Decision's status/);
    const replaces = screen.getByRole("region", { name: "Replaces" });
    expect(within(replaces).getByRole("button", { name: "Blazor for Production UI" })).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Replaced by" })).not.toBeInTheDocument();
    // Links outside the two groups still show, in words.
    const other = screen.getByRole("region", { name: "Other links" });
    expect(other).toHaveTextContent(/Served by.*Production web UI/);
    expect(screen.queryByRole("heading", { name: "Parents" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Children" })).not.toBeInTheDocument();
    // A Decision adds to a group, not by naming a relation.
    expect(screen.getByRole("combobox", { name: "Group" })).toHaveTextContent("Context");
    expect(screen.queryByRole("combobox", { name: "Relation" })).not.toBeInTheDocument();

    await user.click(within(replaces).getByRole("button", { name: "Blazor for Production UI" }));
    expect(onOpenSubject).toHaveBeenCalledWith("dec-blazor");
  });

  it("shows the Decision that replaced one", async () => {
    const user = userEvent.setup();
    renderDetail("dec-blazor");
    await screen.findByRole("heading", { name: "Blazor for Production UI" }, { timeout: 4000 });
    await user.click(screen.getByRole("tab", { name: /Relationships/ }));
    const replacedBy = await screen.findByRole("region", { name: "Replaced by" }, { timeout: 4000 });
    expect(replacedBy).toHaveTextContent("React + Vite for Production UI");
  });

  it("creates resulting work of a chosen type, or a replacement, from the Decision", async () => {
    const user = userEvent.setup();
    const openNew = vi.fn();
    renderDetail("dec-stack", { openNew });
    await screen.findByRole("heading", { name: stack.title }, { timeout: 4000 });
    expect(screen.queryByRole("button", { name: "Record decision" })).not.toBeInTheDocument();

    screen.getByRole("button", { name: "Resulting work" }).focus();
    await user.keyboard("{Enter}");
    const menu = await screen.findByRole("menu");
    expect(within(menu).getAllByRole("menuitem").map((i) => i.textContent?.trim())).toEqual([
      "Goal",
      "Project",
      "Task",
      "Habit",
      "Commitment",
      "Appointment",
    ]);
    await user.click(within(menu).getByRole("menuitem", { name: "Project" }));
    expect(openNew).toHaveBeenLastCalledWith({ type: "Project", link: { kind: "resulting-work", decision: stack } });

    await user.click(screen.getByRole("button", { name: "Replacement" }));
    expect(openNew).toHaveBeenLastCalledWith({ type: "Decision", link: { kind: "replacement", decision: stack } });
  });

  it("hides the Decision's actions while editing", async () => {
    const user = userEvent.setup();
    renderDetail("dec-stack");
    await screen.findByRole("heading", { name: stack.title }, { timeout: 4000 });
    await user.click(screen.getByRole("button", { name: "Edit" }));
    expect(screen.queryByRole("button", { name: "Resulting work" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Replacement" })).not.toBeInTheDocument();
  });

  it("records a Decision from a Problem with the Problem as its Context", async () => {
    const user = userEvent.setup();
    const openNew = vi.fn();
    renderDetail("prob-sleep", { openNew });
    await screen.findByRole("heading", { name: "How do I sleep through the night?" }, { timeout: 4000 });

    await user.click(screen.getByRole("button", { name: "Record decision" }));
    expect(openNew).toHaveBeenCalledWith({
      type: "Decision",
      link: {
        kind: "context",
        item: { id: "prob-sleep", title: "How do I sleep through the night?", type: "Problem", status: "Working" },
      },
    });
    // A Problem's Relationships stay Parents and Children.
    await user.click(screen.getByRole("tab", { name: /Relationships/ }));
    expect(await screen.findByRole("heading", { name: "Parents" }, { timeout: 4000 })).toBeInTheDocument();
  });
});

describe("A Person's photo (GEN-15)", () => {
  beforeEach(() => {
    resetStore();
  });

  it("adds a photo to a Person, changes it, and takes it off; nothing but a Person offers one", async () => {
    const user = userEvent.setup();
    const { unmount } = renderDetail("person-sam");
    await screen.findByRole("heading", { name: "Sam" }, { timeout: 4000 });
    expect(screen.getByText("Optional.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Remove photo" })).not.toBeInTheDocument();

    await user.upload(screen.getByLabelText("Photo of Sam"), new File([new Uint8Array(500)], "sam.png", { type: "image/png" }));
    expect(await screen.findByRole("button", { name: /Change photo/ }, { timeout: 4000 })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "View the photo of Sam" })).toBeInTheDocument();
    const photo = getState().details["person-sam"]?.attributes;
    expect(JSON.parse(photo ?? "{}").photo).toEqual(expect.any(String));

    // Editing the Person leaves the photo alone: its buttons wait for Save or Cancel.
    await user.click(screen.getByRole("button", { name: "Edit" }));
    expect(screen.queryByRole("button", { name: /Change photo/ })).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Cancel" }));

    await user.click(screen.getByRole("button", { name: "Remove photo" }));
    expect(await screen.findByRole("button", { name: /Add photo/ }, { timeout: 4000 })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "View the photo of Sam" })).not.toBeInTheDocument();
    unmount();

    renderDetail("goal-lifeos");
    await screen.findByRole("heading", { name: /Ship LifeOS production UI/i }, { timeout: 4000 });
    expect(screen.queryByRole("button", { name: /Add photo/ })).not.toBeInTheDocument();
  });

  it("says why a photo didn't save, and keeps the Person as it was", async () => {
    const user = userEvent.setup({ applyAccept: false });
    renderDetail("person-sam");
    await screen.findByRole("heading", { name: "Sam" }, { timeout: 4000 });

    await user.upload(screen.getByLabelText("Photo of Sam"), new File(["GIF89a"], "sam.gif", { type: "image/gif" }));
    expect(await screen.findByRole("alert", {}, { timeout: 4000 })).toHaveTextContent(
      "That isn't a photo: send a JPEG, PNG or WebP image.",
    );
    expect(screen.getByRole("button", { name: /Add photo/ })).toBeInTheDocument();
  });
});
