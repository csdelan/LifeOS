/** The Food Log's reads, as TanStack Query hooks. */
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { getReads } from "@/lib/client";
import { DRINK_TREND_DAYS } from "@/lib/features/food/drink-trend";
import { foodKeys } from "@/lib/features/food/keys";

/**
 * One day of the Food Log (FOOD-4), today in the home zone when `date` is left out; the last
 * day stays up while the next loads.
 */
export function useFoodDay(date?: string) {
  return useQuery({
    queryKey: foodKeys.foodDay(date ?? "today"),
    queryFn: () => getReads().foodDay(date),
    placeholderData: keepPreviousData,
  });
}

/** Every day from `from` to `to`: the Food Log's Week and Month views. */
export function useFoodDays(from: string, to: string, enabled = true) {
  return useQuery({
    queryKey: foodKeys.foodDays(from, to),
    queryFn: () => getReads().foodDays(from, to),
    enabled,
    placeholderData: keepPreviousData,
  });
}

/** Recent entries by name, for "Log again". */
export function useFoodRecent(enabled = true) {
  return useQuery({
    queryKey: foodKeys.foodRecent,
    queryFn: () => getReads().foodRecent(30),
    enabled,
  });
}

/**
 * The drinks by day for the drinks chart (FOOD-8): its longest range at once, since it's a row per
 * day with a drink, so changing the range reads nothing.
 */
export function useDrinkDays() {
  return useQuery({
    queryKey: foodKeys.drinkDays(DRINK_TREND_DAYS),
    queryFn: () => getReads().drinkDays(DRINK_TREND_DAYS),
  });
}
