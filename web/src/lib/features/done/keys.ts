/** The cached reads of what was done (`lib/query-keys.ts` holds every feature's). */
export const doneKeys = {
  // Under ["recap"], which every write that completes, renames or archives a Task refreshes.
  done: ["recap", "done"] as const,
  doneDays: (from: string, to: string) => ["recap", "done", from, to] as const,
};
