/** The reads of what was done, as TanStack Query hooks. */
import { useQuery } from "@tanstack/react-query";
import { getReads } from "@/lib/client";
import { doneKeys } from "@/lib/features/done/keys";

/** What was logged and the Tasks completed from `from` to `to`, newest first (CAP-7). */
export function useDone(from: string, to: string) {
  return useQuery({ queryKey: doneKeys.doneDays(from, to), queryFn: () => getReads().done(from, to) });
}
