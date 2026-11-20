/**
 * Code review CR161: a page that shows the item detail lets it open the items it links to. The
 * detail's repeat panel links a repetition to its series and its Relationships tab a Decision to
 * what it serves, but only through `onOpenSubject`; Rewards and Habits passed none, so from there
 * those links didn't render. Every page that renders `<SubjectDetail` passes it, unless it's
 * listed here with why.
 */
import { describe, expect, it } from "vitest";

const sources = import.meta.glob<string>(["./*.tsx", "!./*.test.tsx"], {
  query: "?raw",
  import: "default",
  eager: true,
});

/** Pages that show the detail and needn't open what it links to, with why. */
const exempt: Record<string, string> = {
  "./gallery-page.tsx": "The component gallery shows a detail of made-up data, with nowhere to open.",
};

/** Each `<SubjectDetail ... />` element's props in a page's source. */
function details(source: string): string[] {
  return [...source.matchAll(/<SubjectDetail\b(.*?)\/>/gs)].map((m) => m[1]);
}

describe("the item detail on every page (code review CR161)", () => {
  it("finds the pages that show it", () => {
    expect(Object.entries(sources).filter(([, s]) => details(s).length > 0).length).toBeGreaterThan(4);
  });

  it("can open the items it links to", () => {
    const missing = Object.entries(sources)
      .filter(([file]) => !(file in exempt))
      .filter(([, source]) => details(source).some((props) => !/\bonOpenSubject=/.test(props)))
      .map(([file]) => file);
    expect(missing).toEqual([]);
  });
});
