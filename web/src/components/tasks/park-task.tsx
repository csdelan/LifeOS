import { useState } from "react";
import { CalendarClockIcon } from "lucide-react";
import { toast } from "sonner";
import { ParkChoices } from "@/components/inbox/park-choices";
import { ReadFailed } from "@/components/primitives/read-state";
import { Button } from "@/components/ui/button";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { formatDay } from "@/lib/dates";
import { useInbox, useParked, useWrites } from "@/lib/queries";
import { canPark } from "@/lib/features/parking/can-park";
import { cn } from "@/lib/utils";
import { useWriteAction } from "@/lib/write-action";

/** Long enough to reach for Undo, as in the Inbox. */
const UNDO_MS = 10_000;

interface ParkableTask {
  id: string;
  urn: string;
  title: string;
  status?: string | null;
  archived?: boolean;
}

/**
 * Park on a Task outside the Inbox (INBOX-5): out of Focus until the day, then in the Inbox again.
 * A row's is an icon alone; a parked Task's says until when, and offers to bring it back.
 */
export function ParkTask({ task, until, compact }: { task: ParkableTask; until?: string; compact?: boolean }) {
  const [open, setOpen] = useState(false);
  const name = until ? `Parked until ${formatDay(until)}` : "Park";
  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <Button
          type="button"
          variant={compact ? "ghost" : "outline"}
          size={compact ? "icon-sm" : "sm"}
          aria-label={compact ? `${name}: ${task.title}` : undefined}
          className={cn(compact && "size-11 shrink-0 md:size-8", compact && !until && "text-muted-foreground")}
        >
          <CalendarClockIcon aria-hidden />
          {compact ? null : name}
        </Button>
      </PopoverTrigger>
      <PopoverContent align="end" aria-label={`Park ${task.title}`} className="w-[22rem] max-w-[calc(100vw-1rem)]">
        <ParkPicker task={task} until={until} onClose={() => setOpen(false)} />
      </PopoverContent>
    </Popover>
  );
}

function ParkPicker({ task, until, onClose }: { task: ParkableTask; until?: string; onClose: () => void }) {
  const writes = useWrites();
  const { data: inbox } = useInbox();
  const { run, pending } = useWriteAction({ report: "toast" });

  /** Puts it back as it was: on its earlier day, in the Inbox, or in neither. */
  function undo() {
    if (until) return writes.park(task.urn, until);
    // Until the Inbox is read it can't say, and back in the Inbox loses nothing.
    const wasOut = inbox && !inbox.some((i) => i.subjectUrn === task.urn);
    return wasOut ? writes.dismiss(task.urn) : writes.flag(task.urn);
  }

  function park(day: string) {
    void run(() => writes.park(task.urn, day), {
      fallback: "It wasn't parked. Nothing changed.",
      onDone: () => {
        toast.success(`Parked until ${formatDay(day)}`, {
          description: "It's out of Focus until then, and then back in your Inbox.",
          duration: UNDO_MS,
          action: { label: "Undo", onClick: () => void run(undo, { fallback: "Undo failed." }) },
        });
        onClose();
      },
    });
  }

  return (
    <>
      <p className="text-xs text-muted-foreground">
        {until ? "Move it to another day, or bring it back." : "Out of Focus until the day you pick, then back in your Inbox."}
      </p>
      <ParkChoices label={until ? "Change the day" : "Park until"} disabled={pending} onPark={park} />
      {until ? (
        <Button
          type="button"
          variant="outline"
          disabled={pending}
          onClick={() => void run(() => writes.flag(task.urn), { fallback: "It's still parked.", onDone: onClose })}
        >
          Bring back to Inbox now
        </Button>
      ) : null}
    </>
  );
}

/** Park on a Task's own page, which reads what's parked itself. */
export function ParkTaskRow({ task }: { task: ParkableTask }) {
  const read = useParked();
  const { data: parked } = read;
  if (read.isError && !parked) return <ReadFailed read={read} what="Whether it's parked" />;
  // Until it's read, Park would hide that it's parked already.
  if (!parked || !canPark(task)) return null;
  const until = parked.find((p) => p.subjectUrn === task.urn)?.parkedUntil ?? undefined;
  return <ParkTask task={task} until={until} />;
}
