/** Parking an item until a day (INBOX-5): what the write seam offers, how it's sent, and what it refreshes. */
import { api, unwrap } from "@/lib/live/http";
import { qk } from "@/lib/query-keys";
import type { Effect } from "@/lib/write-effects";

export interface ParkingWrites {
  /**
   * Takes an item out of the Inbox and Focus until a day after today, when it's in the Inbox again
   * (`POST /api/park`). Its status and dates don't change; `flag` brings it back sooner.
   */
  park(item: string, until: string): Promise<void>;
}

export const liveParkingWrites: ParkingWrites = {
  async park(item, until) {
    await unwrap(api().POST("/api/park", { body: { item, until } }));
  },
};

export const parkingEffects: { [K in keyof ParkingWrites]: Effect<K> } = {
  // Says nothing here: the Inbox shows "Parked until" with an Undo action.
  park: { refreshes: () => [qk.inbox, qk.dashboard] },
};
