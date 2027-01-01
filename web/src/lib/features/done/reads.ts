/** What was done over some days: what the read seam asks for, and how the live app asks the API. */
import type { DoneItem } from "@/lib/features/done/types";
import { fits } from "@/lib/live/fits";
import { api, unwrap } from "@/lib/live/http";

export interface DoneReads {
  /** What was logged and the Tasks completed from `from` to `to` (at most 62 days), newest first (CAP-7). */
  done(from: string, to: string): Promise<DoneItem[]>;
}

export const liveDoneReads: DoneReads = {
  async done(from, to) {
    return fits<DoneItem[]>()(await unwrap(api().GET("/api/done", { params: { query: { from, to } } })));
  },
};
