/** The Food Log's reads: what the read seam asks for, and how the live app asks the API. */
import type { DrinkDaysRead } from "@/lib/features/food/types";
import { fits } from "@/lib/live/fits";
import { api, unwrap } from "@/lib/live/http";
import type { FoodDayRead, FoodDaysRead, MealRow } from "@/lib/production-ui-types";

export interface FoodReads {
  /** One day of the Food Log (today by default): its entries, fasts and diet score (FOOD-4). */
  foodDay(date?: string): Promise<FoodDayRead>;
  /** Every day of a range, at most 62 (the week so far by default): the Week and Month views. */
  foodDays(from?: string, to?: string): Promise<FoodDaysRead>;
  /** The newest version of each recent entry by name, for "Log again". */
  foodRecent(limit?: number): Promise<MealRow[]>;
  /** The drinks on each of the last `days` days, today included, at most 400 (FOOD-8): the drinks chart. */
  drinkDays(days: number): Promise<DrinkDaysRead>;
}

export const liveFoodReads: FoodReads = {
  async foodDay(date) {
    const data = await unwrap(api().GET("/api/food/day", { params: { query: { date } } }));
    return fits<FoodDayRead>()(data);
  },

  async foodDays(from, to) {
    const data = await unwrap(api().GET("/api/food/days", { params: { query: { from, to } } }));
    return fits<FoodDaysRead>()(data);
  },

  async foodRecent(limit) {
    const data = await unwrap(api().GET("/api/food/recent", { params: { query: { limit } } }));
    return fits<MealRow[]>()(data);
  },

  async drinkDays(days) {
    const data = await unwrap(api().GET("/api/food/drinks/days", { params: { query: { days } } }));
    return fits<DrinkDaysRead>()(data);
  },
};
