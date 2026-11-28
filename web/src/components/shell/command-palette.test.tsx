import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { mockReads } from "@/lib/mock/api";
import { CommandPalette } from "@/components/shell/command-palette";

const navigate = vi.fn();

vi.mock("@tanstack/react-router", () => ({
  useNavigate: () => navigate,
}));

beforeEach(() => {
  navigate.mockClear();
});

function renderPalette() {
  const onOpenChange = vi.fn();
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <CommandPalette open onOpenChange={onOpenChange} onNew={() => {}} onCapture={() => {}} onVoice={() => {}} />
    </QueryClientProvider>,
  );
  return { onOpenChange };
}

describe("Command palette: finding subjects", () => {
  it("finds an item past the first twenty, and opens a Decision in Browse", async () => {
    // The Blazor decision sits well past the twenty the search box used to look through.
    const all = await mockReads.listSubjects({ includeArchived: true });
    expect(all.findIndex((s) => s.id === "dec-blazor")).toBeGreaterThanOrEqual(20);

    const user = userEvent.setup();
    const { onOpenChange } = renderPalette();
    await user.type(screen.getByRole("combobox"), "blazor");
    const option = await screen.findByRole("option", { name: /Blazor for Production UI/ });
    expect(option).toHaveTextContent("Decision");

    await user.click(option);
    expect(onOpenChange).toHaveBeenCalledWith(false);
    expect(navigate).toHaveBeenCalledWith({
      to: "/browse",
      search: { type: "Decision", selected: "dec-blazor" },
    });
  });

  it("matches the words typed in any order, and lists nothing before anything is typed", async () => {
    const user = userEvent.setup();
    renderPalette();
    expect(screen.queryByRole("group", { name: "Subjects" })).not.toBeInTheDocument();

    await user.type(screen.getByRole("combobox"), "production react");
    expect(await screen.findByRole("option", { name: /React \+ Vite for Production UI/ })).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole("option", { name: /Blazor/ })).not.toBeInTheDocument());
  });

  it("asks the server, not a download of every subject (code review CR76)", async () => {
    const list = vi.spyOn(mockReads, "listSubjects");
    const search = vi.spyOn(mockReads, "searchSubjects");
    try {
      const user = userEvent.setup();
      renderPalette();
      await user.type(screen.getByRole("combobox"), "blazor");
      await screen.findByRole("option", { name: /Blazor for Production UI/ });

      expect(list).not.toHaveBeenCalled();
      expect(search).toHaveBeenLastCalledWith("blazor", expect.objectContaining({ types: expect.any(Array) }));
      // One search once typing paused, not one a key.
      expect(search.mock.calls.length).toBeLessThan("blazor".length);
    } finally {
      list.mockRestore();
      search.mockRestore();
    }
  });

  it("forgets the matches when the search box is cleared", async () => {
    const user = userEvent.setup();
    renderPalette();
    const box = screen.getByRole("combobox");
    await user.type(box, "blazor");
    await screen.findByRole("option", { name: /Blazor for Production UI/ });
    await user.clear(box);
    expect(screen.queryByRole("group", { name: "Subjects" })).not.toBeInTheDocument();
  });

  it("says a search that failed, never that nothing matches (code review CR221)", async () => {
    const search = vi.spyOn(mockReads, "searchSubjects").mockRejectedValue(new Error("API 502"));
    try {
      const user = userEvent.setup();
      renderPalette();
      // Nothing in Navigate or Actions matches this, so only the search could answer.
      await user.type(screen.getByRole("combobox"), "qzxv");
      expect(await screen.findByRole("alert")).toHaveTextContent("The search failed to load.");
      expect(screen.queryByText("Nothing matches.")).not.toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Retry" })).toBeInTheDocument();
    } finally {
      search.mockRestore();
    }
  });

  it("still opens a Goal on the Map", async () => {
    const user = userEvent.setup();
    renderPalette();
    await user.type(screen.getByRole("combobox"), "half-marathon");
    await user.click(await screen.findByRole("option", { name: /Run a half-marathon/ }));
    expect(navigate).toHaveBeenCalledWith({ to: "/map", search: { selected: expect.any(String) } });
  });
});
