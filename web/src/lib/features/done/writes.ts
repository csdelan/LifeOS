/** Logging something done (CAP-7): what the write seam offers, how it's sent, and what it refreshes. */
import type { DoneCorrection, DoneEntry } from "@/lib/features/done/types";
import { api, unwrap } from "@/lib/live/http";
import { qk } from "@/lib/query-keys";
import type { Effect } from "@/lib/write-effects";

export interface DoneWrites {
  /** Logs something Chris did that was never a Task (`POST /api/done`). It earns nothing. */
  logDone(entry: DoneEntry): Promise<void>;
  /** Corrects something logged (`POST /api/done/{id}`): it reads as this from now on. */
  correctDone(id: string, entry: DoneCorrection): Promise<void>;
  /** Takes something logged out of the record (`POST /api/done/{id}/delete`). */
  removeDone(id: string): Promise<void>;
}

export const liveDoneWrites: DoneWrites = {
  async logDone(entry) {
    await unwrap(api().POST("/api/done", { body: entry }));
  },
  async correctDone(id, entry) {
    await unwrap(api().POST("/api/done/{id}", { params: { path: { id } }, body: entry }));
  },
  async removeDone(id) {
    await unwrap(api().POST("/api/done/{id}/delete", { params: { path: { id } } }));
  },
};

export const doneEffects: { [K in keyof DoneWrites]: Effect<K> } = {
  logDone: { says: () => "Logged in your record", refreshes: () => [qk.done] },
  correctDone: { says: () => "Corrected in your record", refreshes: () => [qk.done] },
  removeDone: { says: () => "Removed from your record", refreshes: () => [qk.done] },
};
