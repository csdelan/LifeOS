/** The Food Log's cached reads (`lib/query-keys.ts` holds every feature's). */
export const foodKeys = {
  // Every Food Log read sits under ["food"], so a food write refreshes them all.
  food: ["food"] as const,
  foodDay: (date: string) => ["food", "day", date] as const,
  foodDays: (from: string, to: string) => ["food", "days", from, to] as const,
  foodRecent: ["food", "recent"] as const,
  drinkDays: (days: number) => ["food", "drink-days", days] as const,
};
