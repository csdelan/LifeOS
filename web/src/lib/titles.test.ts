import { describe, expect, it } from "vitest";

/**
 * Code review CR201: the detail's rename squeezed a title with its own copy of the kernel's rule
 * (`Titles.Normalize`), split on JavaScript's `\s`, which isn't .NET's whitespace. A title is now
 * squeezed by `normalizeTitle` alone, which `tests/rules/titles.json` holds to the kernel's
 * answers; this finds any other place that squeezes text's whitespace, and lists the ones that
 * aren't a title with why.
 */
const sources = import.meta.glob<string>(["../**/*.ts", "../**/*.tsx", "!../**/*.test.ts", "!../**/*.test.tsx"], {
  query: "?raw",
  import: "default",
  eager: true,
});

const notTitles: Record<string, string> = {
  "./cover.ts": "a cover picker's first search, made from a title and cut to what the server takes; nothing is stored",
  "./mock/covers.ts": "the mock's check of that search's length",
};

// Runs of whitespace made one space: split on them and joined by one, or replaced by one.
const SQUEEZE = /\.split\(\/\\s\+\/\)\.join\(" "\)|\.replace\(\/\\s\+\/g,\s*" "\)/;

describe("an item's title is squeezed by one rule", () => {
  it("finds no other place that squeezes text's whitespace", () => {
    const found = Object.entries(sources)
      .filter(([, text]) => SQUEEZE.test(text))
      .map(([path]) => path)
      .sort();
    expect(found).toEqual(Object.keys(notTitles).sort());
  });

  it("tells a squeeze from a split into words", () => {
    expect(SQUEEZE.test('title.trim().split(/\\s+/).join(" ")')).toBe(true);
    expect(SQUEEZE.test('text.replace(/\\s+/g, " ")')).toBe(true);
    expect(SQUEEZE.test("text.toLowerCase().split(/\\s+/).filter(Boolean)")).toBe(false);
  });
});
