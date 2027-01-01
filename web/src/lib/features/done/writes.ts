/** Logging something done (CAP-7): what the write seam offers, how it's sent, and what it refreshes. */
import type { DoneEntry } from "@/lib/features/done/types";
import { api, unwrap } from "@/lib/live/http";
import { qk } from "@/lib/query-keys";
import type { Effect } from "@/lib/write-effects";

export interface DoneWrites {
  /** Logs something Chris did that was never a Task (`POST /api/done`). It earns nothing. */
  logDone(entry: DoneEntry): Promise<void>;
}

export const liveDoneWrites: DoneWrites = {
  async logDone(entry) {
    await unwrap(api().POST("/api/done", { body: entry }));
  },
};

export const doneEffects: { [K in keyof DoneWrites]: Effect<K> } = {
  logDone: { says: () => "Logged in your record", refreshes: () => [qk.done] },
};
