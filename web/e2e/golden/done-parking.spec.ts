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

  // CAP-7: something logged is corrected, and taken out of the record after asking.
  test("something logged is edited and removed from Things I did", async ({ page }) => {
    await page.goto("/reviews");
    const things = page.getByRole("region", { name: "Things I did" });
    await things.getByRole("button", { name: "Add something" }).click();
    const capture = page.getByRole("dialog", { name: "Capture" });
    await capture.getByRole("textbox", { name: "What you did" }).fill("Planted the baens");
    await capture.getByRole("button", { name: "Log it" }).click();
    await things.getByRole("button", { name: "Edit Planted the baens" }).click();
    const edit = page.getByRole("dialog", { name: "Edit what you did" });
    await expect(edit.getByRole("textbox", { name: "What you did" })).toHaveValue("Planted the baens");
    await edit.getByRole("textbox", { name: "What you did" }).fill("Planted the beans");
    await edit.getByRole("button", { name: "Save" }).click();
    await expect(edit).toBeHidden();
    await expect(things.getByText("Planted the beans")).toBeVisible();

    await things.getByRole("button", { name: "Remove Planted the beans" }).click();
    await page.getByRole("button", { name: "Keep it" }).click();
    await expect(things.getByText("Planted the beans")).toBeVisible();
    await things.getByRole("button", { name: "Remove Planted the beans" }).click();
    await page.getByRole("alertdialog").getByRole("button", { name: "Remove" }).click();
    await expect(things.getByText("Planted the beans")).toBeHidden();
  });

  // INBOX-5: a Task is parked from the Tasks page and from its own, outside the Inbox.
  test("a Task is parked from its row, and its page moves the day and brings it back", async ({ page }) => {
    await page.goto("/tasks");
    const rowPark = page.getByRole("button", { name: /^Park: / }).first();
    const title = (await rowPark.getAttribute("aria-label"))!.slice("Park: ".length);
    await rowPark.click();
    await page.getByRole("group", { name: "Park until" }).getByRole("button", { name: /^In a month/ }).click();
    const parkedRow = page.getByRole("button", { name: /^Parked until .*: / }).filter({ visible: true });
    await expect(parkedRow).toHaveCount(1);
    await expect(parkedRow).toHaveAttribute("aria-label", new RegExp(`: ${title.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")}$`));

    // Undo leaves it as it was, and not in the Inbox.
    await page.getByRole("button", { name: "Undo" }).click();
    await expect(parkedRow).toHaveCount(0);

    await page.getByRole("button", { name: title }).first().click();
    const detail = page.getByRole("button", { name: "Park", exact: true });
    await detail.click();
    await page.getByRole("group", { name: "Park until" }).getByRole("button", { name: /^Tomorrow/ }).click();
    await page.getByRole("button", { name: /^Parked until [^:]*$/ }).click();
    await page.getByRole("button", { name: "Bring back to Inbox now" }).click();
    await expect(detail).toBeVisible();
  });
});
