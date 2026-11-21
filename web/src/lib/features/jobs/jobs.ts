/**
 * Handing Claude a job (agent-access plan §6.2, AGENT-3): who a Task is assigned to, and which
 * Inbox items can become a request. The API holds the rule; this only decides what to offer.
 */
import type { InboxItem } from "@/lib/production-ui-types";

/** The URNs of the People assigned to an item, read from its attributes' `people`. */
export function assigneeUrns(attributes?: string | null): string[] {
  if (!attributes) return [];
  try {
    const bag: unknown = JSON.parse(attributes);
    const people = bag && typeof bag === "object" ? (bag as { people?: unknown }).people : null;
    if (!Array.isArray(people)) return [];
    return people.flatMap((entry: unknown) => {
      const { person, role } = (entry ?? {}) as { person?: unknown; role?: unknown };
      return role === "assignee" && typeof person === "string" ? [person] : [];
    });
  } catch {
    return [];
  }
}

/**
 * Whether Request to Claude is offered: Chris's own dictation or typed note with words in it. A
 * captured document, an agent's capture and an item that's already a subject are not.
 */
export function canRequestJob(item: InboxItem): boolean {
  if (item.itemKind !== "event" || item.via || item.needsTranscription) return false;
  const spoken = item.eventKind === "voice";
  const typed = item.eventKind === "note" && !item.attachment;
  return (spoken || typed) && !!item.eventContent?.trim();
}
