/**
 * .NET's `char.IsWhiteSpace`, by code point, which the kernel splits a title on. JavaScript's `\s`
 * differs: it counts U+FEFF and not U+0085, so a title holding either would be sent in one form
 * and stored in the other.
 */
const WHITESPACE_CODES = [
  0x09, 0x0a, 0x0b, 0x0c, 0x0d, 0x20, 0x85, 0xa0, 0x1680,
  0x2000, 0x2001, 0x2002, 0x2003, 0x2004, 0x2005, 0x2006, 0x2007, 0x2008, 0x2009, 0x200a,
  0x2028, 0x2029, 0x202f, 0x205f, 0x3000,
];

const WHITESPACE = new RegExp(`[${String.fromCharCode(...WHITESPACE_CODES)}]+`);

/**
 * An item's title as the kernel stores it (`Titles.Normalize`, code review CR197): trimmed, with
 * each run of whitespace inside it one space. `tests/rules/titles.json` holds the two to the same
 * answers (code review CR201).
 */
export function normalizeTitle(title: string): string {
  return title
    .split(WHITESPACE)
    .filter((part) => part !== "")
    .join(" ");
}
