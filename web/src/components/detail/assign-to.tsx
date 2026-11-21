import { ReadFailed } from "@/components/primitives/read-state";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { assigneeUrns } from "@/lib/features/jobs/jobs";
import { usePeople, useWrites } from "@/lib/queries";
import { useWriteAction } from "@/lib/write-action";

const NOBODY = "__nobody__";

/**
 * Who a Task is assigned to (agent-access plan §6.2, AGENT-3). People and AI agents share the one
 * list (GEN-15); assigning an AI agent hands it the Task as a job.
 */
export function AssignTo({ taskId, attributes }: { taskId: string; attributes?: string | null }) {
  const writes = useWrites();
  const peopleRead = usePeople();
  const people = peopleRead.data;
  const saving = useWriteAction({ report: "toast", fallback: "Couldn't change who it's assigned to." });
  // Until the list is here it can't say who, and "Nobody" would be a wrong answer.
  if (peopleRead.isError && !people) {
    return <ReadFailed read={peopleRead} what="Who it's assigned to" className="mt-3" />;
  }
  if (!people) return null;
  const urns = assigneeUrns(attributes);
  const assigned = people.filter((p) => urns.includes(p.urn));

  function choose(value: string) {
    void saving.run(async () => {
      // The new assignee first, so a failure part way never leaves the Task with nobody.
      if (value !== NOBODY && !assigned.some((p) => p.id === value)) {
        await writes.involve(taskId, value, "assignee");
      }
      for (const person of assigned) {
        if (person.id !== value) await writes.involve(taskId, person.id, "assignee", true);
      }
    });
  }

  return (
    <div className="mt-3 flex items-center gap-2">
      <span className="text-xs text-muted-foreground">Assigned to</span>
      <Select value={assigned[0]?.id ?? NOBODY} onValueChange={choose} disabled={saving.pending}>
        <SelectTrigger size="sm" className="min-w-40" aria-label="Assign to">
          <SelectValue />
        </SelectTrigger>
        <SelectContent>
          <SelectItem value={NOBODY}>Nobody</SelectItem>
          {people.map((p) => (
            <SelectItem key={p.id} value={p.id}>
              {p.title}
              {p.personKind === "ai" ? " (AI)" : ""}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </div>
  );
}
