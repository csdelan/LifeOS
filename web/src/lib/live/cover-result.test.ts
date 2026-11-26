import { describe, expect, it } from "vitest";

import { coverResult } from "@/lib/live/write-client";
import type { CoverResult } from "@/lib/production-ui-types";

const answer: CoverResult = {
  subject: { id: "goal-1", urn: "urn:bsk:goal:run", type: "Goal", title: "Run" } as CoverResult["subject"],
  cover: {
    source: "unsplash",
    photoId: "p1",
    url: "https://images.unsplash.com/photo-1",
    color: "#ABCDEF",
    width: 4000,
    height: 3000,
    photographer: "Ada",
    photographerLink: "https://unsplash.com/@ada",
    photoLink: "https://unsplash.com/photos/p1",
    unsplashLink: "https://unsplash.com",
    positionY: 140,
    setAt: "2026-11-26T10:00:00Z",
  },
  downloadCounted: true,
};

// Code review CR206: the cover is set by the time its answer is read, so the answer is never
// thrown away as a failure.
describe("a cover write's answer", () => {
  it("has its cover normalized", () => {
    const result = coverResult(answer);
    expect(result.cover.color).toBe("#abcdef");
    expect(result.cover.positionY).toBe(100);
  });

  it("is passed on as it came when its cover can't be shown, not thrown", () => {
    const blank = { ...answer, cover: { ...answer.cover, photographer: " " } };
    expect(coverResult(blank)).toBe(blank);
  });
});
