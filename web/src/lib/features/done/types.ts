/**
 * What Chris did (CAP-7): things he logged that were never a Task, and the Tasks he completed.
 *
 * A type that needs no narrowing is the generated one (`ApiSchema`).
 */
import type { ApiSchema, Retyped, SubjectType } from "@/lib/production-ui-types";

export type DoneAbout = Retyped<ApiSchema<"DoneAbout">, { type: SubjectType }>;
export type DoneItem = Retyped<ApiSchema<"DoneItem">, { kind: "logged" | "task"; about: DoneAbout[] }>;

/** Something to log: the words, the day it was done (today or before) and the items it's about. */
export interface DoneEntry {
  text: string;
  on: string;
  about: string[];
  /** Kept while the same entry is retried, so a lost answer doesn't log it twice. */
  requestId: string;
}

/** What a logged thing becomes when it's corrected: its words, its day and the items it's about. */
export type DoneCorrection = Pick<DoneEntry, "text" | "on" | "about">;
