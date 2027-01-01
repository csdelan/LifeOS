import { expect, test } from "@playwright/test";

test.describe("golden paths: logging what was done, and parking", () => {
  // CAP-7: logged from Capture, it's in the review's Things I did beside completed Tasks, not the Inbox.
  test("Did it goes in the record, and the review lists it", async ({ page }) => {
    await page.goto("/reviews");
    await page.getByRole("button", { name: "Capture", exact: true }).click();
    const dialog = page.getByRole("dialog", { name: "Capture" });
    await dialog.getByRole("tab", { name: "Did it" }).click();
    await expect(dialog.getByText("Goes in your record, not your Inbox.")).toBeVisible();
    await dialog.getByRole("textbox", { name: "What you did" }).fill("Fixed the side gate latch");
    await dialog.getByRole("button", { name: "Log it" }).click();
    await expect(dialog).toBeHidden();
    await expect(page.getByText("Logged in your record")).toBeVisible();
    const things = page.getByRole("region", { name: "Things I did" });
    await expect(things.getByText("Fixed the side gate latch")).toBeVisible();

    // From the review itself, about an item, for yesterday: this day's list doesn't gain it.
    await things.getByRole("button", { name: "Add something" }).click();
    await dialog.getByRole("textbox", { name: "What you did" }).fill("Helped a neighbor move a couch");
    await dialog.getByRole("button", { name: "Yesterday" }).click();
    await dialog.getByRole("button", { name: "Log it" }).click();
    await expect(dialog).toBeHidden();
    await expect(things.getByText("Helped a neighbor move a couch")).toBeHidden();
    await page.getByRole("button", { name: "Previous" }).click();
    await expect(things.getByText("Helped a neighbor move a couch")).toBeVisible();
  });

  // INBOX-5: parked until a day, it waits under Parked; one whose day has come is in the Inbox.
  test("an Inbox item is parked, its day is changed, and it's brought back", async ({ page }) => {
    await page.goto("/inbox");
    const inbox = page.getByRole("list", { name: "Inbox items" });
    await expect(inbox.getByText(/^Back today/)).toBeVisible();
    await inbox.getByRole("button").filter({ hasText: "Back today" }).click();
    await page.getByRole("group", { name: "Park until" }).getByRole("button", { name: /^In a month/ }).click();
    await expect(page.getByText(/^Parked until/)).toBeVisible();
    await expect(inbox.getByText(/^Back today/)).toBeHidden();

    await page.getByRole("button", { name: "Parked · 2" }).click();
    const parked = page.getByRole("list", { name: "Parked items" });
    await parked.getByRole("button").filter({ hasText: "sharpen the kitchen knives" }).click();
    await page.getByRole("group", { name: "Change the day" }).getByRole("button", { name: /^Tomorrow/ }).click();
    await expect(parked.getByRole("button").first()).toContainText("sharpen the kitchen knives");
    await page.getByRole("button", { name: "Bring back now" }).click();
    await expect(inbox.getByText("Learn to sharpen the kitchen knives.")).toBeVisible();
  });
});
