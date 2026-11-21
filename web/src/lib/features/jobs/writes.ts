/**
 * The jobs feature's writes: what the write seam offers, how the live app sends each to the API,
 * and what each does besides itself (`lib/write-effects.ts`).
 */
import { fits } from "@/lib/live/fits";
import { api, unwrap } from "@/lib/live/http";
import type { CreatedSubject } from "@/lib/production-ui-types";
import { qk } from "@/lib/query-keys";
import type { Effect } from "@/lib/write-effects";

export interface JobWrites {
  /**
   * Request to Claude (AGENT-3, `POST /api/jobs/request`): makes a Task from Chris's own dictation
   * or note, assigned to the AI agent `agent`, and clears the capture from the Inbox.
   */
  requestJob(capture: string, agent: string): Promise<CreatedSubject>;
}

export const liveJobWrites: JobWrites = {
  async requestJob(capture, agent) {
    return fits<CreatedSubject>()(await unwrap(api().POST("/api/jobs/request", { body: { capture, agent } })));
  },
};

export const jobEffects: { [K in keyof JobWrites]: Effect<K> } = {
  requestJob: {
    says: (created) => `Assigned: ${created.title}`,
    refreshes: () => [qk.inbox, qk.subjects, qk.dashboard, qk.recap, qk.people],
  },
};
