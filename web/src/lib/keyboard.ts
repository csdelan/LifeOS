/** Where focus does its own typing. */
const FIELD = 'input, textarea, select, [contenteditable=""], [contenteditable="true"]';

/** Popups that use the arrow keys and Enter themselves (Radix Select, menus, dialogs). */
const POPUP =
  '[role="dialog"], [role="alertdialog"], [role="listbox"], [role="menu"], [role="combobox"]';

/** Controls that Enter activates natively. */
const CONTROL =
  'button, a[href], [role="button"], [role="link"], [role="option"], [role="menuitem"], [role="tab"], [role="checkbox"], [role="switch"]';

/**
 * True when a page-wide shortcut should leave this key alone: something already handled it,
 * focus is in a field or a popup, or the key is Enter on a control that activates itself. A held
 * Enter is left alone too: it's one press, and each repeat would act on whatever item came next
 * (code review CR184). Held arrows still move.
 */
export function keyBelongsToFocus(
  e: Pick<KeyboardEvent, "key" | "target" | "defaultPrevented"> & { repeat?: boolean },
): boolean {
  if (e.defaultPrevented) return true;
  if (e.key === "Enter" && e.repeat) return true;
  if (!(e.target instanceof Element)) return false;
  if (e.target.closest(FIELD) || e.target.closest(POPUP)) return true;
  return e.key === "Enter" && e.target.closest(CONTROL) !== null;
}
