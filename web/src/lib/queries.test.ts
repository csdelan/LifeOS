import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, renderHook, waitFor } from "@testing-library/react";
import { createElement, type ReactNode } from "react";
import { toast } from "sonner";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { mockReads } from "@/lib/mock/api";
import { createMockWriteClient } from "@/lib/mock/write-client";
import type { LifeOsWriteClient, TaskTimer } from "@/lib/production-ui-types";
import { useAlignment } from "@/lib/features/browse/queries";
import {
  qk,
  SHELL_READ_FRESH_MS,
  SHELL_READ_REFRESH_MS,
  useAlignmentForest,
  useInboxCount,
  useRefreshShellReads,
  useRunningTimer,
  useSubjects,
} from "@/lib/queries";
import { decorateWrites } from "@/lib/write-effects";

afterEach(() => {
  vi.restoreAllMocks();
});

// Code review CR36: a write refreshes the named groups of reads it moves.

/** A write client whose writes all succeed and do nothing. */
const idle = new Proxy({} as LifeOsWriteClient, {
  get: () => async () => undefined,
});

/** Seeds a cached read for each key, runs the write, and says which reads it left stale. */
async function staleAfter(write: (writes: LifeOsWriteClient) => Promise<unknown>, keys: readonly (readonly unknown[])[]) {
  const qc = new QueryClient();
  for (const key of keys) qc.setQueryData(key, []);
  await write(decorateWrites(idle, qc));
  return keys.filter((key) => qc.getQueryState(key)?.isInvalidated).map((key) => key.join("/"));
}

const archivedListKeys = [
  qk.subjects,
  qk.dashboard,
  qk.subject("s1"),
  qk.listItem("s1"),
  qk.history("s1"),
  qk.inbox,
  qk.habits,
  qk.occurrences,
  qk.people,
  qk.rewards,
  qk.taskSeries,
  qk.timers,
  qk.spaces,
  qk.metrics,
  qk.domains,
];

describe("write invalidation", () => {
  it("archiving a subject refreshes every list that leaves archived ones out, Habits among them", async () => {
    const stale = await staleAfter((w) => w.archive("s1"), archivedListKeys);
    expect(stale).toEqual(archivedListKeys.map((key) => key.join("/")));
  });

  it("restoring a subject refreshes the same reads as archiving it, the Inbox among them", async () => {
    const stale = await staleAfter((w) => w.restore("s1"), archivedListKeys);
    expect(stale).toEqual(archivedListKeys.map((key) => key.join("/")));
  });

  it("an attribute change refreshes the subject's history, since it leaves an event", async () => {
    const stale = await staleAfter((w) => w.setAttributes("s1", {}), [qk.history("s1"), qk.history("s2")]);
    expect(stale).toEqual(["history/s1"]);
  });

  it("a write leaves the reads it doesn't move alone", async () => {
    const stale = await staleAfter((w) => w.appendJournal("s1", "text"), [qk.journal("s1"), qk.habits, qk.wallet]);
    expect(stale).toEqual(["journal/s1"]);
  });
});

// Code review CR55: a write's success is said once, by the decorator, whichever client is under it.
describe("a write's success", () => {
  /** A client whose writes answer `answer`, or refuse when it's an Error. */
  function answering(answer: unknown): LifeOsWriteClient {
    return new Proxy({} as LifeOsWriteClient, {
      get: () => async () => {
        if (answer instanceof Error) throw answer;
        return answer;
      },
    });
  }

  it("is said by the decorator, the same for both clients", async () => {
    const success = vi.spyOn(toast, "success").mockImplementation(() => 1);
    const writes = decorateWrites(idle, new QueryClient());
    await writes.flag("s1");
    await writes.relate("e1", "s1");
    expect(success.mock.calls).toEqual([["Flagged to Inbox"], ["Related"]]);
  });

  it("isn't said by the mock client on its own, so the decorator doesn't say it twice", async () => {
    const success = vi.spyOn(toast, "success").mockImplementation(() => 1);
    await createMockWriteClient().capture("A thought to file later");
    expect(success).not.toHaveBeenCalled();
    await decorateWrites(createMockWriteClient(), new QueryClient()).capture("Another thought");
    expect(success.mock.calls).toEqual([["Captured to Inbox"]]);
  });

  it("reads what the write answered", async () => {
    const success = vi.spyOn(toast, "success").mockImplementation(() => 1);
    const qc = new QueryClient();
    await decorateWrites(answering({ deduplicated: true, subject: null }), qc).captureDocument({
      file: new File(["x"], "a.pdf"),
      description: "",
      type: "Spark",
    });
    await decorateWrites(answering({ changed: false }), qc).rename("s1", "Same title");
    expect(success.mock.calls).toEqual([["That file is already in LifeOS"]]);
  });

  it("isn't said when the write is refused", async () => {
    const success = vi.spyOn(toast, "success").mockImplementation(() => 1);
    await expect(decorateWrites(answering(new Error("No")), new QueryClient()).archive("s1")).rejects.toThrow("No");
    expect(success).not.toHaveBeenCalled();
  });
});

// Code review CR37 and CR120: the Map's outline and its graph fold the one read of what the Map draws.
describe("the Map's reads", () => {
  it("ask for what the Map draws once, and for no subject list besides", async () => {
    const alignment = vi.spyOn(mockReads, "alignment");
    const subjects = vi.spyOn(mockReads, "listSubjects");
    const client = new QueryClient();
    const wrapper = ({ children }: { children: ReactNode }) => createElement(QueryClientProvider, { client }, children);
    const { result } = renderHook(
      () => ({ forest: useAlignmentForest(false, "all"), graph: useAlignment(false) }),
      { wrapper },
    );

    await waitFor(() => expect(result.current.forest.data?.length).toBeGreaterThan(0));
    expect(alignment).toHaveBeenCalledTimes(1);
    expect(subjects).not.toHaveBeenCalled();
    // A repeating Task is drawn once, as its series, and none of its repetitions (TASKS-3).
    const drawn = result.current.graph.data!.subjects;
    expect(drawn.some((s) => s.isSeries)).toBe(true);
    expect(drawn.filter((s) => s.seriesId && !s.isSeries)).toEqual([]);
  });

  it("a subject list that isn't enabled isn't read, as the palette's while it's closed", async () => {
    const subjects = vi.spyOn(mockReads, "listSubjects");
    const client = new QueryClient();
    const wrapper = ({ children }: { children: ReactNode }) => createElement(QueryClientProvider, { client }, children);
    const { result } = renderHook(() => useSubjects(undefined, true, false, { enabled: false }), { wrapper });

    expect(result.current.fetchStatus).toBe("idle");
    expect(subjects).not.toHaveBeenCalled();
  });
});

const runningTimer = { subjectId: "t1", state: "running" } as TaskTimer;

// What the shell always shows, each with what it reads before and after another door changes it.
const shellReads = [
  {
    name: "Inbox badge",
    useRead: () => useInboxCount().data,
    before: 1 as number | TaskTimer | null,
    after: 0 as number | TaskTimer | null,
    answer: (changed: boolean) => vi.spyOn(mockReads, "inboxCount").mockResolvedValue(changed ? 0 : 1),
  },
  {
    name: "running timer",
    useRead: () => useRunningTimer().data,
    before: runningTimer as number | TaskTimer | null,
    after: null as number | TaskTimer | null,
    answer: (changed: boolean) => vi.spyOn(mockReads, "timers").mockResolvedValue(changed ? [] : [runningTimer]),
  },
];

// The shell never remounts, and the nightly sweep clears the Inbox hours after the midnight reset,
// so what it always shows has to read again by itself or it keeps yesterday's answer.
describe.each(shellReads)("the shell's $name, after another door changes it", ({ useRead, before, after, answer }) => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  async function openShell(thenWait = SHELL_READ_FRESH_MS + 1) {
    answer(false);
    // The app's own defaults (main.tsx).
    const client = new QueryClient({ defaultOptions: { queries: { staleTime: 2_000, refetchOnWindowFocus: false } } });
    const wrapper = ({ children }: { children: ReactNode }) => createElement(QueryClientProvider, { client }, children);
    const view = renderHook(
      ({ pathname }) => {
        useRefreshShellReads(pathname);
        return useRead();
      },
      { wrapper, initialProps: { pathname: "/focus" } },
    );
    await act(() => vi.advanceTimersByTimeAsync(0));
    expect(view.result.current).toEqual(before);

    answer(true);
    await act(() => vi.advanceTimersByTimeAsync(thenWait));
    expect(view.result.current).toEqual(before);
    return view;
  }

  it("reads again on a move to another page", async () => {
    const { result, rerender } = await openShell();

    rerender({ pathname: "/tasks" });
    await act(() => vi.advanceTimersByTimeAsync(0));

    expect(result.current).toEqual(after);
  });

  it("doesn't read again on a quick move, while its last answer stands", async () => {
    const { result, rerender } = await openShell(1_000);

    rerender({ pathname: "/tasks" });
    await act(() => vi.advanceTimersByTimeAsync(0));

    expect(result.current).toEqual(before);
  });

  it("reads again when the tab comes back into view", async () => {
    const { result } = await openShell();

    document.dispatchEvent(new Event("visibilitychange", { bubbles: true }));
    await act(() => vi.advanceTimersByTimeAsync(0));

    expect(result.current).toEqual(after);
  });

  it("reads again by itself on a page left in view", async () => {
    const { result } = await openShell();

    await act(() => vi.advanceTimersByTimeAsync(SHELL_READ_REFRESH_MS));

    expect(result.current).toEqual(after);
  });
});
