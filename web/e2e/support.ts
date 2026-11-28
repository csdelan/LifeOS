import AxeBuilder from "@axe-core/playwright";
import { expect, type Page } from "@playwright/test";

// What more than one spec uses. The specs are split by feature (code review CR56) so two workers
// can run them side by side: each test opens its own page, and the mock store lives in the page.

/** The time `beforeActivityXp` fixes the page's clock at. A spec works out its days from this, not the real date. */
export const ACTIVITY_XP_NOW = new Date("2026-10-21T12:00:00");

/**
 * The mock pays activity XP from Oura from 2026-10-22 by the page's date (activity plan A9), and
 * the Food Log and Character pages ask for that sync on opening, so Health's numbers would move
 * with the real date. The paths that read them run on the day before activity XP started.
 */
export async function beforeActivityXp(page: Page) {
  await page.clock.install({ time: ACTIVITY_XP_NOW });
}

/** A 2400 x 1600 PNG, as a phone might take: the browser shrinks it to 1,200 px. */
export async function bigPng(page: Page): Promise<Buffer> {
  return Buffer.from(
    await page.evaluate(() => {
      const canvas = document.createElement("canvas");
      canvas.width = 2400;
      canvas.height = 1600;
      const g = canvas.getContext("2d")!;
      g.fillStyle = "#c2410c";
      g.fillRect(0, 0, 2400, 1600);
      g.fillStyle = "#fde68a";
      g.beginPath();
      g.arc(1200, 800, 500, 0, Math.PI * 2);
      g.fill();
      return canvas.toDataURL("image/png").split(",")[1];
    }),
    "base64",
  );
}

// The page starts dark and next-themes switches it to light after it mounts. Under reduced
// motion every element still takes a 0.01ms transition, and the colour reaches each level of
// the page a frame after its parent, so for a moment deep text sits halfway between the
// themes. Wait until no transition is running before a scan, or axe reads that moment.
export async function settled(page: Page) {
  await expect
    .poll(() =>
      page.evaluate(
        () => document.getAnimations().filter((a) => a.effect?.getComputedTiming().endTime !== Infinity).length,
      ),
    )
    .toBe(0);
}

/**
 * Waits until a page has drawn what it's for (code review CR223): its heading is up, no skeleton
 * is left, and it isn't the failed page. Mock mode has no network, so `networkidle` comes at
 * once, and a scan made then could pass on a page still showing its skeleton, or on "Something
 * broke", with every real control unseen. `skeletons` is how many the page shows by design.
 */
export async function drawn(page: Page, { skeletons = 0 }: { skeletons?: number } = {}) {
  await expect(page.getByRole("heading", { level: 1 }).first()).toBeVisible();
  await expect(page.locator('[aria-busy="true"]')).toHaveCount(skeletons);
  await expect(page.getByRole("heading", { name: /^(Something broke|LifeOS was updated)$/ })).toHaveCount(0);
}

/**
 * Closes a sheet with something typed in it: Escape, then Discard in the Unsaved edits it asks
 * (code review CR96).
 */
export async function discardSheet(page: Page) {
  await page.keyboard.press("Escape");
  const asked = page.getByRole("alertdialog", { name: "Unsaved edits" });
  await asked.getByRole("button", { name: "Discard" }).click();
  await expect(asked).toBeHidden();
}

/**
 * Checks the page against WCAG 2.1 AA once it has settled, and fails on anything axe calls
 * serious or critical, naming each (code review CR104). `exclude` leaves a part of the page out
 * of the scan; say why beside the call.
 */
export async function expectAccessible(page: Page, { exclude }: { exclude?: string } = {}) {
  await settled(page);
  let axe = new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21aa"]);
  if (exclude) axe = axe.exclude(exclude);
  const { violations } = await axe.analyze();
  const blocking = violations.filter((v) => v.impact === "critical" || v.impact === "serious");
  expect(blocking, JSON.stringify(blocking, null, 2)).toEqual([]);
}

/**
 * The Map's graph lays out in a worker, and with covers it loads each photo: its first draw can
 * take longer than a check's usual wait (`expect.timeout` in playwright.config.ts).
 */
export const GRAPH_DRAWN = { timeout: 20_000 };
