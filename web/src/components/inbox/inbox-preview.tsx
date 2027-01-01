import { useState } from "react";
import { toast } from "sonner";
import { Undo2Icon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { SubjectSearchCombobox } from "@/components/subject-search-combobox";
import { Tag } from "@/components/primitives/tag";
import { TagInput } from "@/components/primitives/tag-input";
import { TypeBadge } from "@/components/primitives/type-badge";
import { AttachmentChip } from "@/components/artifacts/attachment-chip";
import { ParkChoices } from "@/components/inbox/park-choices";
import { RequestToClaude } from "@/components/inbox/request-to-claude";
import { Badge } from "@/components/ui/badge";
import { CREATABLE_TYPES, typeLabel } from "@/lib/production-ui-types";
import type { InboxItem, ResolvedInboxItem, SubjectListItem, SubjectType } from "@/lib/production-ui-types";
import { inboxItemBody, inboxItemTitle } from "@/lib/capture";
import { useHomeToday } from "@/lib/home-day";
import { useWrites } from "@/lib/queries";
import { formatDay, formatTimestamp, localDateFromTimestamp } from "@/lib/dates";
import { cameBack } from "@/lib/features/parking/dates";
import { ViaAgent } from "@/components/primitives/via-agent";
import { splitTags } from "@/lib/tag-suggest";
import { cn } from "@/lib/utils";
import { useWriteAction } from "@/lib/write-action";
import { type InboxAction, inboxKindLabel, inboxRef, reopenStatus, resolutionLabel } from "@/lib/inbox";

function TagEditor({ item, hint }: { item: InboxItem; hint: string }) {
  const writes = useWrites();
  const [draft, setDraft] = useState("");
  const tagging = useWriteAction({ report: "toast", fallback: "Couldn't save the tag." });
  const pending = tagging.pending;
  const tags = item.tags ?? [];
  const ref = inboxRef(item);

  function apply(opts: { add?: string[]; remove?: string[] }, done: string, after?: () => void) {
    return tagging.run(
      () => writes.tag(ref, opts),
      () => {
        toast.success(done);
        after?.();
      },
    );
  }

  function add(added: string[]) {
    if (added.length === 0 || pending) return;
    const label = added.map((t) => `#${t}`).join(", ");
    void apply({ add: added }, `Tagged ${label}`, () => setDraft(""));
  }

  return (
    <section className="rounded-xl border border-dashed border-border p-4">
      <p className="type-scale-section text-muted-foreground">Tags</p>
      <p className="mt-1 text-xs text-muted-foreground">{hint}</p>
      <div className="mt-2 flex flex-wrap gap-1.5">
        {tags.length === 0 ? (
          <p className="text-sm text-muted-foreground">No tags yet.</p>
        ) : (
          tags.map((t) => (
            <Tag
              key={t}
              onRemove={pending ? undefined : () => void apply({ remove: [t] }, `Removed #${t}`)}
            >
              {t}
            </Tag>
          ))
        )}
      </div>
      <div className="mt-2 flex gap-2">
        <TagInput
          value={draft}
          onValueChange={setDraft}
          exclude={tags}
          onCommit={add}
          disabled={pending}
          placeholder="Add tag"
          aria-label="Add tag"
        />
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={pending || !splitTags(draft).length}
          onClick={() => add(splitTags(draft))}
        >
          {pending ? "Saving…" : "Tag"}
        </Button>
      </div>
    </section>
  );
}

function ItemHeading({ item }: { item: InboxItem }) {
  return (
    <div>
      <div className="flex flex-wrap items-center gap-2">
        {item.subjectType ? <TypeBadge type={item.subjectType} /> : (
          <span className="text-xs text-muted-foreground">{inboxKindLabel(item)} capture</span>
        )}
        {item.needsTranscription ? (
          <Badge variant="outline">Needs transcription</Badge>
        ) : null}
      </div>
      <h2 className="mt-1 font-heading text-3xl leading-tight">
        {inboxItemTitle(item)}
      </h2>
      <p className="mt-3 whitespace-pre-wrap text-sm leading-relaxed">
        {inboxItemBody(item)}
      </p>
      {item.attachment ? (
        <div className="mt-3">
          <AttachmentChip artifact={item.attachment} />
        </div>
      ) : null}
    </div>
  );
}

export function InboxPreview({
  item,
  focusAction,
  setFocusAction,
  onPark,
  onDismiss,
  onDrop,
  onResolved,
  onBack,
}: {
  item: InboxItem;
  focusAction: InboxAction;
  setFocusAction: (a: InboxAction) => void;
  onPark: (until: string) => void;
  onDismiss: () => void;
  onDrop: () => void;
  onResolved: () => void;
  onBack?: () => void;
}) {
  const writes = useWrites();
  const today = useHomeToday();
  const [promoteType, setPromoteType] = useState<SubjectType>("Task");
  // Starts from the item's own title; a new read of the same item (it was tagged) keeps what's typed.
  const [promoteTitle, setPromoteTitle] = useState(() => inboxItemTitle(item));
  // Searched on the server as Chris types (code review CR107), not every subject read here.
  const [relateTo, setRelateTo] = useState<SubjectListItem | null>(null);
  const resolving = useWriteAction({ report: "toast" });

  async function resolveWith(write: () => Promise<unknown>, failure: string) {
    // Keyed by the item: a second click while the first runs would make a second item for good.
    await resolving.run(write, { key: item.itemId, fallback: failure, onDone: () => onResolved() });
  }

  return (
    <div className="mx-auto max-w-xl space-y-6">
      {onBack ? (
        <Button variant="ghost" className="-ml-2" onClick={onBack}>
          Back to list
        </Button>
      ) : null}
      <div>
        <ItemHeading item={item} />
        <p className="mt-2 text-xs text-muted-foreground">
          {item.cameBackOn
            ? `${cameBack(item.cameBackOn, today)}, parked ${formatDay(localDateFromTimestamp(item.triagedAt))}`
            : `Flagged ${formatTimestamp(item.triagedAt)}`}
          {item.via ? (
            <>
              {" "}
              <ViaAgent via={item.via} />
            </>
          ) : null}
        </p>
      </div>

      <TagEditor item={item} hint="Classify here. Tagging keeps it in the Inbox; relating is a separate action." />

      <div className="grid gap-3">
        <RequestToClaude item={item} onResolved={onResolved} />

        <ActionCard
          active={focusAction === "promote"}
          onFocus={() => setFocusAction("promote")}
          title="Promote"
          hint="Turn this into a durable subject. Its tags come along."
        >
          <div className="flex flex-wrap gap-2">
            <Select value={promoteType} onValueChange={(v) => setPromoteType(v as SubjectType)}>
              <SelectTrigger className="w-40" aria-label="Promote to type">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {CREATABLE_TYPES.map((t) => (
                  <SelectItem key={t} value={t}>
                    {typeLabel(t)}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
            <Input
              value={promoteTitle}
              onChange={(e) => setPromoteTitle(e.target.value)}
              className="flex-1"
              aria-label="Promote title"
            />
            <Button
              size="sm"
              onClick={() =>
                void resolveWith(
                  () => writes.promote(inboxRef(item), promoteType, promoteTitle || "Untitled"),
                  "Promote failed.",
                )
              }
            >
              Promote
            </Button>
          </div>
        </ActionCard>

        <ActionCard
          active={focusAction === "relate"}
          onFocus={() => setFocusAction("relate")}
          title="Relate"
          hint="File against an existing subject — still a resolution"
        >
          <div className="flex gap-2">
            <SubjectSearchCombobox
              className="flex-1"
              value={relateTo}
              onChange={setRelateTo}
              ariaLabel="Relate to subject"
              placeholder="Subject…"
            />
            <Button
              size="sm"
              variant="outline"
              disabled={!relateTo}
              onClick={() => {
                if (relateTo) void resolveWith(() => writes.relate(item.itemId, relateTo.id), "Relate failed.");
              }}
            >
              Relate
            </Button>
          </div>
        </ActionCard>

        <ActionCard
          active={focusAction === "park"}
          onFocus={() => setFocusAction("park")}
          title="Park"
          hint="Out of the Inbox now, and back on the day you pick. Nothing about it changes while it's parked."
        >
          <ParkChoices label="Park until" onPark={onPark} />
        </ActionCard>

        <div className="flex gap-2">
          <Button
            variant={focusAction === "dismiss" ? "default" : "outline"}
            className="flex-1"
            onFocus={() => setFocusAction("dismiss")}
            onClick={onDismiss}
          >
            Dismiss
          </Button>
          <Button
            variant={focusAction === "drop" ? "destructive" : "outline"}
            className="flex-1"
            onFocus={() => setFocusAction("drop")}
            onClick={onDrop}
          >
            Drop
          </Button>
        </div>
        <p className="text-xs text-muted-foreground">
          Dismiss clears attention only. Drop moves a subject to a terminal status. Either way
          it stays under Resolved.
        </p>
      </div>
    </div>
  );
}

export function ResolvedPreview({
  item,
  onBackToInbox,
  onBack,
}: {
  item: ResolvedInboxItem;
  onBackToInbox: () => Promise<void>;
  onBack?: () => void;
}) {
  const [pending, setPending] = useState(false);
  const reopen = reopenStatus(item);

  return (
    <div className="mx-auto max-w-xl space-y-6">
      {onBack ? (
        <Button variant="ghost" className="-ml-2" onClick={onBack}>
          Back to list
        </Button>
      ) : null}
      <div>
        <ItemHeading item={item} />
        <p className="mt-2 text-xs text-muted-foreground">
          {resolutionLabel(item)} {formatTimestamp(item.resolvedAt)}
          {item.via ? (
            <>
              {" "}
              <ViaAgent via={item.via} />
            </>
          ) : null}
        </p>
      </div>

      <TagEditor item={item} hint="Tagging here doesn't change where it lives." />

      <section data-tone="ember" className="surface p-4">
        <p className="text-sm font-medium">Back to Inbox</p>
        <p className="mb-3 text-xs text-muted-foreground">
          {reopen
            ? `It's ${item.subjectStatus}, and the Inbox hides finished items, so this reopens it as ${reopen} first.`
            : "Puts it back in the queue to triage again."}
        </p>
        <Button
          disabled={pending}
          onClick={() => {
            setPending(true);
            void onBackToInbox().finally(() => setPending(false));
          }}
        >
          <Undo2Icon /> {reopen ? `Reopen as ${reopen} and return to Inbox` : "Back to Inbox"}
        </Button>
      </section>
    </div>
  );
}

/** An item of the Parked view (INBOX-5): bring it back now, change its day, or dismiss it. */
export function ParkedPreview({
  item,
  until,
  onBackNow,
  onPark,
  onDismiss,
  onBack,
}: {
  item: InboxItem;
  until: string;
  onBackNow: () => void;
  onPark: (until: string) => void;
  onDismiss: () => void;
  onBack?: () => void;
}) {
  return (
    <div className="mx-auto max-w-xl space-y-6">
      {onBack ? (
        <Button variant="ghost" className="-ml-2" onClick={onBack}>
          Back to list
        </Button>
      ) : null}
      <div>
        <ItemHeading item={item} />
        <p className="mt-2 text-xs text-muted-foreground">
          Parked {formatDay(localDateFromTimestamp(item.triagedAt))}
          {item.via ? (
            <>
              {" "}
              <ViaAgent via={item.via} />
            </>
          ) : null}
        </p>
      </div>

      <section data-tone="ember" className="surface space-y-3 p-4">
        <p className="text-sm font-medium">Back in your Inbox on {formatDay(until)}</p>
        <div className="flex flex-wrap gap-2">
          <Button onClick={onBackNow}>
            <Undo2Icon /> Bring back now
          </Button>
          <Button variant="outline" onClick={onDismiss}>
            Dismiss
          </Button>
        </div>
        <p className="text-xs text-muted-foreground">Or change the day:</p>
        <ParkChoices label="Change the day" onPark={onPark} />
      </section>

      <TagEditor item={item} hint="Tagging here doesn't change when it comes back." />
    </div>
  );
}

function ActionCard({
  title,
  hint,
  active,
  onFocus,
  children,
}: {
  title: string;
  hint: string;
  active: boolean;
  onFocus: () => void;
  children: React.ReactNode;
}) {
  return (
    <section
      onFocus={onFocus}
      data-tone="ember"
      className={cn(
        "surface p-4",
        active && "ring-primary/40",
      )}
    >
      <p className="text-sm font-medium">{title}</p>
      <p className="mb-2 text-xs text-muted-foreground">{hint}</p>
      {children}
    </section>
  );
}
