import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TaskTimerPanel } from "@/components/timer/task-timer";
import { mockReads } from "@/lib/mock/api";
import { getState, resetStore, timerFor } from "@/lib/mock/store";

function renderWith(node: ReactNode) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: 0 } } });
  return render(<QueryClientProvider client={client}>{node}</QueryClientProvider>);
}

beforeEach(() => resetStore());
afterEach(() => vi.restoreAllMocks());

// Code review CR160 (R24 in part): a failed timer read showed a stopped timer with Start, though
// the timer might be running.
describe("a Task's timer when its read fails", () => {
  it("says the timer failed to load and offers no Start", async () => {
    vi.spyOn(mockReads, "timer").mockRejectedValue(new Error("offline"));
    renderWith(<TaskTimerPanel taskId="task-shoes" status="Not started" />);

    expect(await screen.findByText("The timer failed to load.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Start" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Retry" })).toBeInTheDocument();
  });

  it("offers Start once the read says the timer is stopped", async () => {
    renderWith(<TaskTimerPanel taskId="task-shoes" status="Not started" />);

    await waitFor(() => expect(screen.getByRole("button", { name: "Start" })).toBeEnabled());
    expect(screen.queryByText("The timer failed to load.")).not.toBeInTheDocument();
  });
});

// TASKS-2 (2027-01-01): the clock starts at once, and the status moves only on a yes.
describe("starting the timer on a Not started Task", () => {
  const status = () => getState().details["task-shoes"]?.status;
  async function start(taskStatus: string) {
    const user = userEvent.setup();
    renderWith(<TaskTimerPanel taskId="task-shoes" title="Buy race shoes" status={taskStatus} />);
    const button = await screen.findByRole("button", { name: "Start" });
    await waitFor(() => expect(button).toBeEnabled());
    await user.click(button);
    return user;
  }

  it("starts it, then moves the Task to In progress on a yes", async () => {
    const user = await start("Not started");
    const ask = await screen.findByRole("alertdialog", { name: "Move Buy race shoes to In progress?" });
    expect(timerFor("task-shoes")?.state).toBe("running");
    expect(status()).toBe("Not started");
    await user.click(within(ask).getByRole("button", { name: "Move to In progress" }));
    await waitFor(() => expect(status()).toBe("In progress"));
  });

  it("leaves the status on a no, with the timer running", async () => {
    const user = await start("Not started");
    await user.click(await screen.findByRole("button", { name: "Leave as is" }));
    expect(status()).toBe("Not started");
    expect(timerFor("task-shoes")?.state).toBe("running");
  });

  it("asks nothing of a Task in another status", async () => {
    await start("Waiting");
    expect(await screen.findByText("Running")).toBeInTheDocument();
    expect(screen.queryByRole("alertdialog")).not.toBeInTheDocument();
  });
});
