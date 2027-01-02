import { expect, test } from "@playwright/test";
import { drawn, expectAccessible } from "../support";

const routes = [
  "/",
  "/inbox",
  "/inbox?view=parked",
  "/map",
  "/browse",
  "/tasks",
  "/habits",
  "/rewards",
  "/rewards?view=history",
  "/vision",
  "/reviews",
  "/people",
  "/areas",
  "/gallery",
] as const;

test.describe("accessibility: every page, habits and tasks", () => {
  for (const route of routes) {
    test(`axe serious/critical: ${route}`, async ({ page }) => {
      await page.goto(route);
      await page.waitForLoadState("networkidle");
      // The Gallery shows the three skeleton loaders as samples; every other page is done loading.
      await drawn(page, { skeletons: route === "/gallery" ? 3 : 0 });
      // The Map's graph is scanned on its own, laid out and with its covers, in covers.spec.ts.
      await expectAccessible(page, { exclude: ".react-flow" });
    });
  }

  // Repeating Tasks (TASKS-3): the Tasks page's Repeating view with a repeating task open,
  // its history listed, then one of its repetitions with Mark missed, in both themes.
  for (const theme of ["dark", "light"] as const) {
    test(`axe serious/critical: /tasks repeating view and a repetition, ${theme} theme`, async ({ page }) => {
      await page.emulateMedia({ reducedMotion: "reduce" });
      await page.addInitScript((t) => localStorage.setItem("theme", t), theme);
      await page.goto("/tasks");
      await expect(page.locator("html")).toHaveClass(new RegExp(theme));
      await page.getByRole("combobox", { name: "Status" }).click();
      await page.getByRole("option", { name: "Repeating", exact: true }).click();
      await page.getByRole("button", { name: /Take out trash/ }).click();
      const repeats = page.getByRole("region", { name: "Repeats" });
      await expect(repeats.getByRole("list", { name: "Repetitions" })).toBeVisible();
      await expectAccessible(page);

      await repeats.getByRole("list", { name: "Repetitions" }).getByRole("button").first().click();
      await expect(repeats.getByRole("button", { name: "Mark missed" })).toBeVisible();
      // Start fades in once the Task's timer is read; scanned half-way, its contrast is too low.
      await expect(page.getByRole("region", { name: "Timer" }).getByRole("button", { name: "Start" })).toHaveCSS("opacity", "1");
      await expectAccessible(page);
    });
  }

  // Did it (CAP-7): the capture dialog's fourth choice, with its month of days open.
  test("axe serious/critical: logging something done", async ({ page }) => {
    await page.goto("/reviews");
    await page.getByRole("button", { name: "Add something" }).click();
    const dialog = page.getByRole("dialog", { name: "Capture" });
    await expect(dialog.getByRole("textbox", { name: "What you did" })).toBeVisible();
    await expectAccessible(page);
    await dialog.getByRole("button", { name: "Pick a day" }).click();
    await expect(page.getByRole("button", { name: "Previous month" })).toBeVisible();
    await expectAccessible(page);
  });

  // States the routes above don't reach: an Established habit checked off on the Habits
  // page, and Today's Maintaining group open (REWARD-2 maintenance).
  test("axe serious/critical: maintained habits", async ({ page }) => {
    await page.goto("/habits");
    await page.getByRole("button", { name: "Ready to establish Morning mobility" }).click();
    await page.getByRole("alertdialog").getByRole("button", { name: "Establish" }).click();
    const graduated = page.getByRole("region", { name: "Established" });
    await graduated.getByRole("button", { name: "Morning mobility: followed today" }).click();
    await expect(graduated.getByText("Done today")).toBeVisible();
    await expectAccessible(page);

    await page.getByRole("link", { name: "Focus" }).first().click();
    await page.getByRole("button", { name: /Maintaining/ }).click();
    await expect(page.getByRole("list", { name: "Maintaining" }).getByText("Done today")).toBeVisible();
    await expectAccessible(page);
  });

  // Sub-goals (focus plan G2): the New Sub-goal dialog with its late-date warning, then Focus
  // with the focus Goal's milestones, which the seed doesn't have.
  test("axe serious/critical: a sub-goal's form and the Focus milestones", async ({ page }) => {
    await page.goto("/map?selected=goal-lifeos");
    await page.getByRole("button", { name: "Child", exact: true }).click();
    const dialog = page.getByRole("dialog");
    await dialog.getByRole("combobox", { name: "Subject type" }).click();
    await page.getByRole("option", { name: "Sub-goal" }).click();
    await dialog.getByLabel("Title").fill("Ship the focus plan");
    await dialog.getByLabel("Target date").fill("2099-01-01");
    await expect(dialog.getByText("After Ship LifeOS production UI's target date")).toBeVisible();
    await expectAccessible(page, { exclude: ".react-flow" });

    await dialog.getByRole("combobox", { name: "Status" }).click();
    await page.getByRole("option", { name: "Active" }).click();
    await dialog.getByRole("button", { name: "Save" }).click();
    await expect(dialog).toBeHidden();
    await page.getByRole("link", { name: "Focus" }).first().click();
    await expect(page.getByRole("heading", { name: "Milestones" })).toBeVisible();
    await expectAccessible(page);
  });

  test("axe serious/critical: a date's month, open without Edit", async ({ page }) => {
    await page.emulateMedia({ reducedMotion: "reduce" });
    await page.goto("/browse?type=Task&selected=task-shoes");
    await page.getByRole("button", { name: /^Due date:/ }).click();
    await expect(page.getByRole("dialog", { name: "Due date" })).toBeVisible();
    await expectAccessible(page);
  });

  test("axe serious/critical: a task's timer, and Complete asking first", async ({ page }) => {
    await page.emulateMedia({ reducedMotion: "reduce" });
    await page.goto("/browse?type=Task&selected=task-shoes");
    const timer = page.getByRole("region", { name: "Timer", exact: true });
    await timer.getByRole("button", { name: "Start" }).click();
    const offer = page.getByRole("alertdialog", { name: /to In progress\?$/ });
    await expect(offer).toBeVisible();
    await expectAccessible(page);
    await offer.getByRole("button", { name: "Leave as is" }).click();
    await expect(timer.getByText("Running", { exact: true })).toBeVisible();
    await timer.getByRole("button", { name: "Complete" }).click();
    await expect(page.getByRole("alertdialog")).toBeVisible();
    await expectAccessible(page);
  });
});
