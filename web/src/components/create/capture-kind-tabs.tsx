import { CAPTURE_KINDS, type CaptureKind } from "@/lib/production-ui-types";
import { cn } from "@/lib/utils";

/** Logging something done sits beside the captures, though it goes in the record and not the Inbox (CAP-7). */
export const DID_IT = "Did it";
export type CaptureTab = CaptureKind | typeof DID_IT;

export function CaptureKindTabs<T extends CaptureTab = CaptureKind>({
  value,
  onChange,
  kinds = CAPTURE_KINDS as readonly CaptureTab[] as readonly T[],
  disabled,
}: {
  value: T;
  onChange: (kind: T) => void;
  kinds?: readonly T[];
  disabled?: boolean;
}) {
  return (
    <div className="flex gap-1" role="tablist" aria-label="Capture type">
      {kinds.map((kind) => (
        <button
          key={kind}
          type="button"
          role="tab"
          aria-selected={value === kind}
          tabIndex={0}
          disabled={disabled}
          onClick={() => onChange(kind)}
          className={cn(
            "min-h-11 rounded-md px-2.5 py-1 text-sm md:min-h-0",
            value === kind
              ? "bg-primary/12 font-medium text-primary"
              : "text-muted-foreground hover:bg-muted",
            disabled && "opacity-50",
          )}
        >
          {kind}
        </button>
      ))}
    </div>
  );
}
