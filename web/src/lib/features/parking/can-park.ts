import { defaultStatus, isTerminal } from "@/lib/production-ui-types";

/** An archived or finished Task wouldn't come back, so it isn't parked. */
export function canPark(task: { status?: string | null; archived?: boolean }): boolean {
  return !task.archived && !isTerminal(task.status || defaultStatus("Task"));
}
