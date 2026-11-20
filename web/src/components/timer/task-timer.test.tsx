import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TaskTimerPanel } from "@/components/timer/task-timer";
import { mockReads } from "@/lib/mock/api";
import { resetStore } from "@/lib/mock/store";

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
