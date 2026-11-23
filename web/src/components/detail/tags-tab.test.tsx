import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { TagsTab } from "@/components/detail/tags-tab";

const tag = vi.hoisted(() => vi.fn<(id: string, change: { add?: string[] }) => Promise<void>>());

vi.mock("sonner", () => ({
  toast: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock("@/lib/queries", () => ({
  useSubjectTags: () => ({ data: [], isError: false }),
  useTagUniverse: () => ({ data: [] }),
  useWrites: () => ({ tag }),
}));

beforeEach(() => tag.mockReset());

describe("TagsTab: what was typed (code review CR185)", () => {
  it("keeps a tag the write refused, so it can be tried again", async () => {
    tag.mockRejectedValueOnce(new Error("Refused."));
    const user = userEvent.setup();
    render(<TagsTab subjectId="s1" />);
    const input = screen.getByRole("combobox", { name: "Add a tag" });

    await user.type(input, "health{Enter}");

    await waitFor(() => expect(tag).toHaveBeenCalledTimes(1));
    await waitFor(() => expect(input).toHaveValue("health"));
  });

  it("clears the field once the write lands", async () => {
    tag.mockResolvedValueOnce(undefined);
    const user = userEvent.setup();
    render(<TagsTab subjectId="s1" />);
    const input = screen.getByRole("combobox", { name: "Add a tag" });

    await user.type(input, "health{Enter}");

    await waitFor(() => expect(input).toHaveValue(""));
    expect(tag).toHaveBeenCalledWith("s1", { add: ["health"] });
  });
});
