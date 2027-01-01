/** The Food Log's read shapes that need no narrowing (`ApiSchema`); the others are in `production-ui-types.ts`. */
import type { ApiSchema } from "@/lib/production-ui-types";

/**
 * The drinks on each day from `from` to `today` (FOOD-8, `GET /api/food/drinks/days`): only the
 * days with a drink, oldest first. Any other from `firstDay`, the Food Log's first day, had none.
 */
export type DrinkDaysRead = ApiSchema<"DrinkDaysRead">;
