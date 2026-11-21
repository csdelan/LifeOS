import { describe, expect, it } from "vitest";
import { assigneeUrns, canRequestJob } from "@/lib/features/jobs/jobs";
import type { InboxItem } from "@/lib/production-ui-types";

const capture = (over: Partial<InboxItem> = {}): InboxItem => ({
  itemId: "e-1",
  itemKind: "event",
  triagedAt: "2026-11-21T12:00:00Z",
  eventKind: "note",
  eventContent: "Cancel my 3 PM",
  ...over,
});

describe("assigneeUrns", () => {
  it("reads only the assignees", () => {
    const attributes = JSON.stringify({
      people: [
        { person: "urn:bsk:person:claude-1", role: "assignee" },
        { person: "urn:bsk:person:sam-2", role: "involves" },
      ],
    });
    expect(assigneeUrns(attributes)).toEqual(["urn:bsk:person:claude-1"]);
  });

  it.each([null, "", "not json", "[]", '{"people":"nobody"}', '{"people":[null]}'])("finds none in %s", (raw) => {
    expect(assigneeUrns(raw)).toEqual([]);
  });
});

describe("canRequestJob", () => {
  it("offers Chris's own note or dictation", () => {
    expect(canRequestJob(capture())).toBe(true);
    expect(canRequestJob(capture({ eventKind: "voice" }))).toBe(true);
  });

  it("doesn't offer a document, an agent's capture, an empty one or a subject", () => {
    const attachment = { id: "a" } as NonNullable<InboxItem["attachment"]>;
    const via = { name: "Claude" } as NonNullable<InboxItem["via"]>;
    expect(canRequestJob(capture({ attachment }))).toBe(false);
    expect(canRequestJob(capture({ via }))).toBe(false);
    expect(canRequestJob(capture({ eventContent: "  " }))).toBe(false);
    expect(canRequestJob(capture({ eventKind: "voice", needsTranscription: true }))).toBe(false);
    expect(canRequestJob(capture({ itemKind: "subject" }))).toBe(false);
  });
});
