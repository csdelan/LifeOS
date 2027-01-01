import { AttachmentChip } from "@/components/artifacts/attachment-chip";
import { ViaAgent } from "@/components/primitives/via-agent";
import type { InboxItem } from "@/lib/production-ui-types";
import { inboxItemTitle } from "@/lib/capture";
import { formatDay, formatTimestamp, localDateFromTimestamp, todayIso } from "@/lib/dates";
import { cameBack } from "@/lib/features/parking/dates";
import { inboxKindLabel, isParked, isResolved, resolutionLabel } from "@/lib/inbox";

/**
 * The item's real tags with add / remove. Each write is confirmed by the server
 * before the toast, and a failure says so and keeps the draft for a retry.
 */
/** When it was captured, resolved or parked, and when a parked one is or was back. */
function when(item: InboxItem) {
  if (isResolved(item)) return `${resolutionLabel(item)} ${formatTimestamp(item.resolvedAt)}`;
  if (isParked(item)) return `back ${formatDay(item.parkedUntil)}`;
  if (!item.cameBackOn) return formatTimestamp(item.triagedAt);
  return (
    <>
      <span className="font-medium text-attention">{cameBack(item.cameBackOn, todayIso())}</span>
      {` · parked ${formatDay(localDateFromTimestamp(item.triagedAt))}`}
    </>
  );
}

/**
 * A row of the Inbox list: what it is, its kind, when it was captured or resolved, its tags and
 * any attachment. A plain list, where a table library weighed most of the page's code (code
 * review CR100).
 */
export function InboxRow({ item }: { item: InboxItem }) {
  const tags = item.tags ?? [];
  return (
    <div className="min-w-0 flex-1">
      <p className="truncate text-sm font-medium">{inboxItemTitle(item)}</p>
      <p className="truncate text-[0.6875rem] text-muted-foreground">
        {inboxKindLabel(item)}
        {" · "}
        {when(item)}
        {item.via ? (
          <>
            {" · "}
            <ViaAgent via={item.via} />
          </>
        ) : null}
        {tags.length ? ` · ${tags.map((t) => `#${t}`).join(" ")}` : null}
      </p>
      {item.attachment ? <AttachmentChip artifact={item.attachment} compact /> : null}
    </div>
  );
}
