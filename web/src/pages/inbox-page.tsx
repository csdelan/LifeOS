import { useEffect, useState } from "react";
import { useNavigate, useSearch } from "@tanstack/react-router";
import { toast } from "sonner";
import { InboxIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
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
import { EmptyState } from "@/components/primitives/empty-state";
import { ListSkeleton } from "@/components/primitives/skeletons";
import type { InboxItem, ResolvedInboxItem } from "@/lib/production-ui-types";
import { RESOLVED_MAX, RESOLVED_PAGE, useInbox, useParked, useResolvedInbox, useWrites } from "@/lib/queries";
import { formatDay } from "@/lib/dates";
import { cn } from "@/lib/utils";
import { keyBelongsToFocus } from "@/lib/keyboard";
import { saveView } from "@/lib/view-state";
import { useIsDesktop } from "@/lib/media-query";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { useWriteAction } from "@/lib/write-action";
import { ReadFailed } from "@/components/primitives/read-state";
import { InboxPreview, ParkedPreview, ResolvedPreview } from "@/components/inbox/inbox-preview";
import { InboxRow } from "@/components/inbox/inbox-row";
import { type InboxAction, inboxRef, isParked, isResolved, reopenStatus } from "@/lib/inbox";

/** Long enough to reach for Undo; the default 4s is gone before you look. */
const UNDO_MS = 10_000;

type View = "open" | "parked" | "resolved";

/** What each view says when it's empty, and what its list and its failed read are called. */
const VIEWS: Record<View, { hint: string; list: string; what: string; notEmpty: string; title: string; description: string }> = {
  open: {
    hint: "↑↓ select · Enter acts · Drop always confirms",
    list: "Inbox items",
    what: "Inbox",
    notEmpty: "Inbox Zero",
    title: "Inbox is clear",
    description: "Nothing needs a decision. That's the point.",
  },
  parked: {
    hint: "Each comes back to the Inbox on its day.",
    list: "Parked items",
    what: "Parked items",
    notEmpty: "an empty list",
    title: "Nothing parked",
    description: "Park an Inbox item until a day, and it waits here until then.",
  },
  resolved: {
    hint: "Dismissed, promoted and dropped items. Nothing here is deleted.",
    list: "Resolved items",
    what: "Resolved items",
    notEmpty: "an empty list",
    title: "Nothing resolved yet",
    description: "Dismissed, promoted and dropped items land here, so you can bring them back.",
  },
};

export function InboxPage() {
  const search = useSearch({ from: "/inbox" });
  const navigate = useNavigate({ from: "/inbox" });
  const view: View = search.view ?? "open";
  const resolvedView = view === "resolved";
  const words = VIEWS[view];
  const open = useInbox();
  const parked = useParked();
  // Resolved reads the newest few and Load older reads further back (code review CR76).
  const [resolvedLimit, setResolvedLimit] = useState(RESOLVED_PAGE);
  const resolved = useResolvedInbox(resolvedView, resolvedLimit);
  const olderLeft = resolvedView && !!resolved.data && resolved.data.length >= resolvedLimit && resolvedLimit < RESOLVED_MAX;
  const shownRead = resolvedView ? resolved : view === "parked" ? parked : open;
  const { data, isLoading } = shownRead;
  const rows: InboxItem[] | undefined = data;
  const isDesktop = useIsDesktop();
  const selectedId = search.item ?? (isDesktop ? rows?.[0]?.itemId : undefined);
  const selected = rows?.find((i) => i.itemId === selectedId);
  const writes = useWrites();
  const reported = useWriteAction({ report: "toast" });
  const [dropOpen, setDropOpen] = useState(false);
  const [focusAction, setFocusAction] = useState<InboxAction>("promote");

  useEffect(() => {
    if (selected && view === "open") saveView("inbox", { item: selected.itemId });
  }, [selected, view]);

  function select(id: string | undefined) {
    void navigate({ search: (prev) => ({ ...prev, item: id }) });
  }

  function setView(next: View) {
    void navigate({ search: next === "open" ? {} : { view: next } });
  }

  function move(delta: number) {
    if (!rows?.length) return;
    const idx = Math.max(0, rows.findIndex((i) => i.itemId === selected?.itemId));
    const next = rows[Math.min(rows.length - 1, Math.max(0, idx + delta))];
    if (next) select(next.itemId);
  }

  /** After an item leaves the list, select its neighbour (the list is pre-removal). */
  function afterResolve(item: InboxItem) {
    if (!rows) return;
    const idx = rows.findIndex((i) => i.itemId === item.itemId);
    const remaining = rows.filter((i) => i.itemId !== item.itemId);
    select(remaining[Math.min(Math.max(idx, 0), remaining.length - 1)]?.itemId);
  }

  /** Puts a parked item back on its day, which is what undoing a change to one means. */
  function undoPark(item: InboxItem) {
    return isParked(item) ? () => writes.park(inboxRef(item), item.parkedUntil) : undefined;
  }

  async function park(item: InboxItem, until: string) {
    const ref = inboxRef(item);
    await reported.run(() => writes.park(ref, until), {
      key: item.itemId,
      fallback: "It wasn't parked. Nothing changed.",
      onDone: () => {
        toast.success(`Parked until ${formatDay(until)}`, {
          description: "Find it sooner under Parked.",
          duration: UNDO_MS,
          action: {
            label: "Undo",
            onClick: () => void reported.run(undoPark(item) ?? (() => writes.flag(ref)), { fallback: "Undo failed." }),
          },
        });
        if (view === "open") afterResolve(item);
      },
    });
  }

  async function bringBackNow(item: InboxItem) {
    await reported.run(() => writes.flag(inboxRef(item)), {
      key: item.itemId,
      fallback: "It's still parked.",
      onDone: () => void navigate({ search: { item: item.itemId } }),
    });
  }

  async function dismiss(item: InboxItem) {
    const ref = inboxRef(item);
    await reported.run(() => writes.dismiss(ref), {
      key: item.itemId,
      fallback: "Dismiss failed. It is still in your Inbox.",
      onDone: () => {
        toast.success("Dismissed", {
          description: "Find it again under Resolved.",
          duration: UNDO_MS,
          action: {
            label: "Undo",
            onClick: () => void reported.run(undoPark(item) ?? (() => writes.flag(ref)), { fallback: "Undo failed." }),
          },
        });
        afterResolve(item);
      },
    });
  }

  async function drop(item: InboxItem) {
    await reported.run(() => writes.drop(inboxRef(item)), {
      key: item.itemId,
      fallback: "Drop failed. It is still in your Inbox.",
      onDone: () => afterResolve(item),
    });
  }

  async function backToInbox(item: ResolvedInboxItem) {
    const ref = inboxRef(item);
    const reopen = reopenStatus(item);
    await reported.run(
      async () => {
        // The Inbox hides finished subjects, so a bare re-flag would surface nothing.
        if (reopen) await writes.setStatus(ref, reopen);
        await writes.flag(ref);
      },
      { fallback: "Couldn't return it to the Inbox.", onDone: () => void navigate({ search: { item: item.itemId } }) },
    );
  }

  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      // Enter on a button, and any key in a field, a Select or a dialog, is theirs.
      if (keyBelongsToFocus(e) || dropOpen) return;
      if (e.key === "ArrowDown") {
        e.preventDefault();
        move(1);
      }
      if (e.key === "ArrowUp") {
        e.preventDefault();
        move(-1);
      }
      if (e.key === "Enter" && view === "open") {
        if (focusAction === "drop") {
          e.preventDefault();
          setDropOpen(true);
        }
        if (focusAction === "dismiss" && selected) {
          e.preventDefault();
          void dismiss(selected);
        }
      }
    }
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  });

  // Keyed by the item, so what was typed for one (a tag, a title, a subject to relate it to) is
  // never offered for the next (code review CR91).
  function preview(item: InboxItem, onBack?: () => void) {
    if (isResolved(item)) {
      return <ResolvedPreview key={item.itemId} item={item} onBackToInbox={() => backToInbox(item)} onBack={onBack} />;
    }

    return isParked(item) ? (
      <ParkedPreview
        key={item.itemId}
        item={item}
        until={item.parkedUntil}
        onBackNow={() => void bringBackNow(item)}
        onPark={(until) => void park(item, until)}
        onDismiss={() => void dismiss(item)}
        onBack={onBack}
      />
    ) : (
      <InboxPreview
        key={item.itemId}
        item={item}
        focusAction={focusAction}
        setFocusAction={setFocusAction}
        onPark={(until) => void park(item, until)}
        onDismiss={() => void dismiss(item)}
        onDrop={() => setDropOpen(true)}
        onResolved={() => afterResolve(item)}
        onBack={onBack}
      />
    );
  }

  return (
    <div className="flex h-full min-h-0">
      <div className="flex min-w-0 w-full shrink-0 flex-col border-r md:w-[22rem]">
        <header className="border-b px-4 py-3">
          <h1 className="font-heading text-2xl">Inbox</h1>
          <p className="text-xs text-muted-foreground">
            {words.hint}
          </p>
          <div
            role="group"
            aria-label="Inbox view"
            className="mt-2 inline-flex rounded-lg bg-muted p-[3px]"
          >
            {(["open", "parked", "resolved"] as const).map((v) => {
              const active = v === view;
              return (
                <button
                  key={v}
                  type="button"
                  aria-pressed={active}
                  onClick={() => setView(v)}
                  className={cn(
                    "min-h-7 rounded-md px-3 text-xs font-medium transition-colors focus-visible:ring-2 focus-visible:ring-ring/50",
                    active
                      ? "bg-background text-foreground shadow-sm"
                      : "text-muted-foreground hover:text-foreground",
                  )}
                >
                  {v === "open"
                    ? `Open${open.data ? ` · ${open.data.length}` : ""}`
                    : v === "parked"
                      ? `Parked${parked.data?.length ? ` · ${parked.data.length}` : ""}`
                      : "Resolved"}
                </button>
              );
            })}
          </div>
        </header>
        <div className="min-h-0 flex-1 overflow-y-auto">
          {isLoading ? <div className="p-3"><ListSkeleton /></div> : null}
          <ReadFailed
            read={shownRead}
            what={words.what}
            notEmpty={words.notEmpty}
            size="page"
            icon={InboxIcon}
          />
          {!isLoading && rows?.length === 0 ? (
            <EmptyState icon={InboxIcon} title={words.title} description={words.description} />
          ) : null}
          <ul aria-label={words.list} className="divide-y divide-border/60">
            {(rows ?? []).map((item) => (
              <li key={item.itemId}>
                <button
                  type="button"
                  onClick={() => select(item.itemId)}
                  aria-current={selected?.itemId === item.itemId ? "true" : undefined}
                  className={cn(
                    "flex min-h-11 w-full cursor-pointer px-4 py-3 text-left focus-visible:ring-2 focus-visible:ring-ring/50",
                    selected?.itemId === item.itemId ? "bg-primary/8" : "hover:bg-muted/50",
                  )}
                >
                  <InboxRow item={item} />
                </button>
              </li>
            ))}
          </ul>
          {olderLeft ? (
            <div className="p-3">
              <Button
                variant="outline"
                size="sm"
                className="w-full"
                disabled={resolved.isPlaceholderData}
                onClick={() => setResolvedLimit((n) => Math.min(n + RESOLVED_PAGE, RESOLVED_MAX))}
              >
                {resolved.isPlaceholderData ? "Loading older…" : "Load older"}
              </Button>
            </div>
          ) : null}
        </div>
      </div>
      <div className="hidden min-w-0 flex-1 overflow-y-auto p-6 md:block">
        {selected ? (
          preview(selected)
        ) : (
          <EmptyState title="Select an item" description="Preview and triage open here." />
        )}
      </div>
      <Sheet
        open={!isDesktop && !!search.item && !!selected}
        onOpenChange={(next) => {
          if (!next) select(undefined);
        }}
      >
        <SheetContent
          side="right"
          showCloseButton={false}
          className="h-full w-full gap-0 overflow-y-auto p-6 sm:max-w-none data-[side=right]:w-full data-[side=right]:sm:max-w-none"
        >
          <SheetHeader className="sr-only">
            <SheetTitle>Inbox item</SheetTitle>
            <SheetDescription>Triage this capture. Close returns to the list.</SheetDescription>
          </SheetHeader>
          {selected ? preview(selected, () => select(undefined)) : null}
        </SheetContent>
      </Sheet>
      <AlertDialog open={dropOpen} onOpenChange={setDropOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>Drop this item?</AlertDialogTitle>
            <AlertDialogDescription>
              Drop records that it's nothing — a terminal status for subjects, dismiss for
              events. This is not a delete: it stays under Resolved.
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>Cancel</AlertDialogCancel>
            <AlertDialogAction
              variant="destructive"
              onClick={() => {
                if (selected) void drop(selected);
              }}
            >
              Drop
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </div>
  );
}
