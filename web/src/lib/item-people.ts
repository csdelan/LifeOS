import type { PersonRole } from "@/lib/production-ui-types";

/** The URNs of the People on an item in one role, oldest first, read from its attributes' `people`. */
export function personUrnsInRole(attributes: string | null | undefined, role: PersonRole): string[] {
  if (!attributes) return [];
  try {
    const bag: unknown = JSON.parse(attributes);
    const people = bag && typeof bag === "object" ? (bag as { people?: unknown }).people : null;
    if (!Array.isArray(people)) return [];
    return people.flatMap((entry: unknown) => {
      const { person, role: entryRole } = (entry ?? {}) as { person?: unknown; role?: unknown };
      return entryRole === role && typeof person === "string" ? [person] : [];
    });
  } catch {
    return [];
  }
}
