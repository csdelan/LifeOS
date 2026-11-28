/**
 * Code review CR131 (fifth review R24, for the item detail): a read that fails in the detail says
 * so. The History, Journal, Relationships and Tags tabs read their data and showed a failure as
 * the empty answer ("No journal yet", "No parents — unaligned for now"), so Chris could take a
 * Goal for unaligned or a journal for empty. Every file of the detail that reads through a hook
 * from `@/lib/queries` handles the read failing (`ReadFailed`, or its own `isError`), unless it's
 * listed here with why.
 */
import { describe, expect, it } from "vitest";

// The detail's own files, and the timer's and the habits', whose panels the detail shows (code
// review CR160, CR205: the streak grid showed a failed month as days "not due", and recorded over it).
const sources = import.meta.glob<string>(
  [
    "./*.tsx",
    "!./*.test.tsx",
    "../timer/*.tsx",
    "!../timer/*.test.tsx",
    "../habits/*.tsx",
    "!../habits/*.test.tsx",
    // A review's focus picker showed a failed read as no Active Goals (code review CR211).
    "../reviews/*.tsx",
    "!../reviews/*.test.tsx",
    // The photo compare showed a failed read as a shot with no photos (code review CR212).
    "../environment/*.tsx",
    "!../environment/*.test.tsx",
    // The palette said "Nothing matches." for a search that failed, and a repeating Task's
    // panel dropped its repetitions without a word (code review CR221).
    "../shell/*.tsx",
    "!../shell/*.test.tsx",
    "../tasks/*.tsx",
    "!../tasks/*.test.tsx",
  ],
  { query: "?raw", import: "default", eager: true },
);

/** Files that read and needn't say a failure, with why. */
const exempt: Record<string, string> = {
  "../timer/running-timer.tsx":
    "The shell's running-timer chip, shown only while a timer runs; the Task's own timer panel says a failed read.",
  "../habits/establish-dialog.tsx":
    "Its read only adds what establishing pays to the question; without it the sentence leaves the amount out.",
  "../shell/app-shell.tsx":
    "Its reads are the Inbox's badge and the signed-in name in the nav: a failed one leaves the badge or the name out, and the Inbox page says its own failure.",
};

/** The read hooks a file imports from `@/lib/queries` (the write seam isn't a read). */
function readHooks(source: string): string[] {
  const imports = [...source.matchAll(/import\s*\{([^}]*)\}\s*from\s*"@\/lib\/queries"/g)].flatMap((m) =>
    m[1].split(",").map((name) => name.replace(/^\s*type\s+/, "").trim()),
  );
  return imports.filter((name) => /^use[A-Z]/.test(name) && name !== "useWrites");
}

describe("the item detail's reads (code review CR131)", () => {
  it("finds the detail's files", () => {
    expect(Object.keys(sources).length).toBeGreaterThan(5);
    expect(Object.keys(sources)).toContain("../habits/streak-grid.tsx");
    for (const file of Object.keys(exempt)) expect(sources[file], file).toBeDefined();
  });

  it("say when a read failed, never show it as empty", () => {
    const silent = Object.entries(sources)
      .filter(([file, source]) => !(file in exempt) && readHooks(source).length > 0)
      .filter(([, source]) => !/ReadFailed|isError/.test(source))
      .map(([file, source]) => `${file} (${readHooks(source).join(", ")})`);
    expect(silent).toEqual([]);
  });
});
