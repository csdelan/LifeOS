/**
 * Code review CR222 (fifth review R24): a failure a screen shows is one a screen reader is told.
 * Six error paragraphs (a write that failed in the Tasks page's quick entry, the voice capture,
 * an appointment's occurrences, an attachment, a detail section) were red text only, so the
 * failure reached Chris's eyes and no one's ears. Every `<p>` a page or a
 * component styles `text-destructive` is announced: `role="alert"`, or a live region of its own.
 */
import { describe, expect, it } from "vitest";

const sources = import.meta.glob<string>(
  ["/src/components/**/*.tsx", "/src/pages/**/*.tsx", "!/src/**/*.test.tsx"],
  { query: "?raw", import: "default", eager: true },
);

/**
 * The one paragraph in each of these that stays silent, with why: a field's own error in the New
 * and Edit forms. Both forms repeat the first error in an alert next to Save, so an alert on the
 * field too would say it twice.
 */
const fieldErrors: Record<string, string> = {
  "/src/components/create/new-subject-dialog.tsx": "The title's error; the form's alert by Save says it.",
  "/src/components/create/subject-type-fields.tsx": "Each field's error; the form's alert by Save says the first.",
  "/src/components/detail/subject-detail.tsx": "The title's error; the form's alert by Save says it.",
};

/** Each `<p ...>` opening tag in a file that is styled as an error, with its line. */
function errorParagraphs(file: string, source: string): { where: string; tag: string }[] {
  return [...source.matchAll(/<p\b[^>]*>/g)]
    .filter((m) => m[0].includes("text-destructive"))
    .map((m) => ({ where: `${file}:${source.slice(0, m.index).split("\n").length}`, tag: m[0] }));
}

describe("error paragraphs (code review CR222)", () => {
  const found = Object.entries(sources).flatMap(([file, source]) => errorParagraphs(file, source));

  it("finds the screens' error paragraphs", () => {
    expect(found.length).toBeGreaterThan(20);
    expect(found.map((p) => p.where.split(":")[0])).toContain("/src/pages/tasks-page.tsx");
  });

  it("are announced, not only red", () => {
    const silent = found
      .filter((p) => !/role="(alert|status)"|aria-live=/.test(p.tag))
      .map((p) => p.where.split(":")[0]);
    expect(silent.sort()).toEqual(Object.keys(fieldErrors).sort());
  });
});
