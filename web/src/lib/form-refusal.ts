import type { FieldErrors } from "react-hook-form";
import type { SubjectFormValues } from "@/lib/subject-forms";

/**
 * What a refused form says beside Save: every field's message, once each. A field's own error can
 * be out of sight (the New dialog scrolls, and the detail's fields are on one of its tabs), so
 * without this Save looks dead (code review CR233).
 */
export function formRefusal(errors: FieldErrors<SubjectFormValues>): string {
  const messages = collectMessages(errors);
  return messages.length ? messages.join(" ") : "Check the highlighted fields.";
}

function collectMessages(errors: unknown): string[] {
  if (!errors || typeof errors !== "object") return [];
  const out: string[] = [];
  for (const [key, value] of Object.entries(errors as Record<string, unknown>)) {
    // `ref` is the field's DOM node; walking it would recurse through React internals.
    if (key === "ref" || !value || typeof value !== "object") continue;
    const message = (value as { message?: unknown }).message;
    if (typeof message === "string" && message) out.push(message);
    else out.push(...collectMessages(value));
  }
  return [...new Set(out)];
}
