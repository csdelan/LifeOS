import { useState } from "react";
import { Button } from "@/components/ui/button";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { canRequestJob } from "@/lib/features/jobs/jobs";
import type { InboxItem } from "@/lib/production-ui-types";
import { usePeople, useWrites } from "@/lib/queries";
import { useWriteAction } from "@/lib/write-action";

/**
 * Request to Claude (agent-access plan §6.2, AGENT-3): Chris's own dictation or note becomes a Task
 * assigned to an AI agent. Shown only for what can become one, and only when he has an AI agent.
 */
export function RequestToClaude({ item, onResolved }: { item: InboxItem; onResolved: () => void }) {
  const writes = useWrites();
  const { data: people } = usePeople();
  const agents = (people ?? []).filter((p) => p.personKind === "ai");
  const [picked, setPicked] = useState<string | null>(null);
  const requesting = useWriteAction({ report: "toast", fallback: "Couldn't make that request." });

  if (!canRequestJob(item) || agents.length === 0) return null;
  const agent = agents.find((a) => a.id === picked) ?? agents.find((a) => /claude/i.test(a.title)) ?? agents[0];

  return (
    <section data-tone="ember" className="surface p-4">
      <p className="text-sm font-medium">Request to Claude</p>
      <p className="mb-2 text-xs text-muted-foreground">
        Makes a Task from your words and puts it in the agent's job queue.
      </p>
      <div className="flex flex-wrap gap-2">
        {agents.length > 1 ? (
          <Select value={agent.id} onValueChange={setPicked}>
            <SelectTrigger className="w-48" aria-label="Agent to request">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {agents.map((a) => (
                <SelectItem key={a.id} value={a.id}>
                  {a.title}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        ) : null}
        <Button
          size="sm"
          disabled={requesting.pending}
          onClick={() =>
            void requesting.run(() => writes.requestJob(item.itemId, agent.id), () => onResolved())
          }
        >
          {requesting.pending ? "Requesting…" : `Request to ${agent.title}`}
        </Button>
      </div>
    </section>
  );
}
