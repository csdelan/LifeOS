import { lazy, Suspense, useState } from "react";
import { CheckCircle2Icon, PencilIcon, PlusIcon, SparklesIcon, Trash2Icon } from "lucide-react";
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { ListSkeleton } from "@/components/primitives/skeletons";
import { ReadFailed } from "@/components/primitives/read-state";
import { ViaAgent } from "@/components/primitives/via-agent";
import { useDone } from "@/lib/features/done/queries";
import type { DoneItem } from "@/lib/features/done/types";
import { useWrites } from "@/lib/queries";
import { reviewDay, type ReviewPeriod } from "@/lib/reviews";
import { useWriteAction } from "@/lib/write-action";

const QuickCaptureDialog = lazy(() =>
  import("@/components/create/quick-capture-dialog").then((m) => ({ default: m.QuickCaptureDialog })),
);
const EditDoneDialog = lazy(() => import("@/components/reviews/edit-done-dialog").then((m) => ({ default: m.EditDoneDialog })));

/** What was logged and the Tasks completed over the days a review looks back on, by day (CAP-7). */
export function ThingsIDid({ period, today }: { period: ReviewPeriod; today: string }) {
  const last = today < period.end ? today : period.end;
  const done = useDone(period.start, last);
  const [adding, setAdding] = useState(false);
  const [opened, setOpened] = useState(false);
  const days = new Map<string, DoneItem[]>();
  for (const item of done.data ?? []) days.set(item.day, [...(days.get(item.day) ?? []), item]);

  return (
    <section className="mt-8" aria-labelledby="things-i-did">
      <div className="flex items-center justify-between gap-2">
        <h2 id="things-i-did" className="font-heading text-xl">
          Things I did
        </h2>
        <Button
          variant="outline"
          size="sm"
          onClick={() => {
            setOpened(true);
            setAdding(true);
          }}
        >
          <PlusIcon aria-hidden /> Add something
        </Button>
      </div>
      <p className="mt-1 text-sm text-muted-foreground">Tasks you completed and things you logged, together.</p>
      {done.isLoading ? <ListSkeleton rows={3} /> : null}
      <ReadFailed read={done} what="Things I did" notEmpty="an empty list" size="page" className="py-6" />
      {done.data?.length === 0 ? (
        <p className="mt-3 text-sm text-muted-foreground">Nothing yet for {period.kind === "daily" ? "this day" : "this week"}.</p>
      ) : null}
      {[...days].map(([day, items]) => (
        <div key={day} data-tone="violet" className="surface mt-3 p-4">
          {period.kind === "weekly" ? <h3 className="type-scale-section mb-2 text-muted-foreground">{reviewDay(day)}</h3> : null}
          <ul aria-label={`Done on ${reviewDay(day)}`} className="space-y-2">
            {items.map((item) => (
              <DoneRow key={`${item.kind}-${item.id}`} item={item} />
            ))}
          </ul>
        </div>
      ))}
      {opened ? (
        <Suspense fallback={null}>
          <QuickCaptureDialog open={adding} onOpenChange={setAdding} didIt={{ day: last }} />
        </Suspense>
      ) : null}
    </section>
  );
}

function DoneRow({ item }: { item: DoneItem }) {
  const Icon = item.kind === "task" ? CheckCircle2Icon : SparklesIcon;
  const about = item.about.map((a) => a.title).join(", ");
  return (
    <li className="flex gap-2 text-sm">
      <Icon aria-hidden className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
      <div className="min-w-0 flex-1">
        <p className="whitespace-pre-wrap break-words">{item.title}</p>
        <p className="text-xs text-muted-foreground">
          {item.kind === "task" ? "Task completed" : "Logged"}
          {about ? ` · ${about}` : null}
          {item.via ? (
            <>
              {" · "}
              <ViaAgent via={item.via} />
            </>
          ) : null}
        </p>
      </div>
      {item.kind === "logged" ? <LoggedActions item={item} /> : null}
    </li>
  );
}

/** Edit and Remove, for something logged; a completed Task is changed on its own page. */
function LoggedActions({ item }: { item: DoneItem }) {
  const [editing, setEditing] = useState(false);
  const [removing, setRemoving] = useState(false);
  const writes = useWrites();
  const { run, pending } = useWriteAction({ report: "toast", fallback: "It wasn't removed." });
  return (
    <div className="flex shrink-0 items-start">
      <Button variant="ghost" size="icon-sm" aria-label={`Edit ${item.title}`} onClick={() => setEditing(true)}>
        <PencilIcon aria-hidden />
      </Button>
      <Button
        variant="ghost"
        size="icon-sm"
        aria-label={`Remove ${item.title}`}
        disabled={pending}
        onClick={() => setRemoving(true)}
      >
        <Trash2Icon aria-hidden />
      </Button>
      {editing ? (
        <Suspense fallback={null}>
          <EditDoneDialog entry={item} onClose={() => setEditing(false)} />
        </Suspense>
      ) : null}
      <AlertDialog open={removing} onOpenChange={setRemoving}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>Remove this from your record?</AlertDialogTitle>
            <AlertDialogDescription className="break-words">{item.title}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>Keep it</AlertDialogCancel>
            <AlertDialogAction onClick={() => void run(() => writes.removeDone(item.id))}>Remove</AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </div>
  );
}
