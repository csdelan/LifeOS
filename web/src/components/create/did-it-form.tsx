import { useRef, useState } from "react";
import { MicIcon, SquareIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/textarea";
import { PickDay } from "@/components/primitives/pick-day";
import { Tag } from "@/components/primitives/tag";
import { SubjectSearchCombobox } from "@/components/subject-search-combobox";
import { addDays, formatDay } from "@/lib/dates";
import { useHomeToday } from "@/lib/home-day";
import type { DoneItem } from "@/lib/features/done/types";
import { useWrites } from "@/lib/queries";
import { PICKED_DAY } from "@/lib/features/done/picked-day";
import { cn } from "@/lib/utils";
import { useDictation } from "@/lib/use-dictation";
import { useWriteAction } from "@/lib/write-action";

/**
 * Logs something Chris did that was never a Task (CAP-7): the words, typed or spoken, the day and
 * the items it's about. It goes in the record, not the Inbox. Given an `entry`, it corrects that one.
 */
export function DidItForm({
  text,
  onText,
  initialDay,
  entry,
  onDone,
  onDiscard,
}: {
  /** Held by the dialog, so switching between Spark and Did it keeps what was typed. */
  text: string;
  onText: (text: string) => void;
  /** The day to start on, when it's opened from a day that isn't today. */
  initialDay?: string;
  /** Something logged already, to correct. */
  entry?: DoneItem;
  onDone: () => void;
  onDiscard: () => void;
}) {
  const today = useHomeToday();
  const yesterday = addDays(today, -1);
  const [picked, setPicked] = useState<string | undefined>(entry?.day ?? initialDay);
  const day = picked ?? today;
  const [about, setAbout] = useState<Pick<DoneItem["about"][number], "id" | "title">[]>(entry?.about ?? []);
  const writes = useWrites();
  const { run, pending, error, setError } = useWriteAction({
    fallback: entry ? "It wasn't changed. Retry without retyping." : "It wasn't logged. Retry without retyping.",
  });
  const dictation = useDictation(text, onText);
  // Kept while the same entry is retried, so a lost answer doesn't log it twice.
  const request = useRef<{ key: string; id: string } | null>(null);

  async function submit() {
    if (pending) return;
    const body = text.trim();
    if (!body) {
      setError("Say what you did first.");
      return;
    }
    dictation.cancel();
    const ids = about.map((a) => a.id);
    if (entry) {
      await run(() => writes.correctDone(entry.id, { text: body, on: day, about: ids }), onDone);
      return;
    }
    const key = [body, day, ...ids].join("\n");
    if (request.current?.key !== key) request.current = { key, id: crypto.randomUUID() };
    await run(() => writes.logDone({ text: body, on: day, about: ids, requestId: request.current!.id }), onDone);
  }

  const shownError = error ?? dictation.error;
  const elsewhen = day !== today && day !== yesterday;
  return (
    <>
      <Textarea
        autoFocus
        rows={3}
        value={text}
        placeholder="What did you do?"
        aria-label="What you did"
        onChange={(e) => onText(e.target.value)}
        onKeyDown={(e) => {
          if (e.key === "Enter" && !e.shiftKey && !e.ctrlKey && !e.metaKey) {
            e.preventDefault();
            void submit();
          }
        }}
      />
      <div role="group" aria-label="When" className="flex flex-wrap items-center gap-2">
        {[
          { name: "Today", day: today },
          { name: "Yesterday", day: yesterday },
        ].map((d) => (
          <Button
            key={d.name}
            type="button"
            size="sm"
            variant="outline"
            className={cn(day === d.day && PICKED_DAY)}
            aria-pressed={day === d.day}
            onClick={() => setPicked(d.day)}
          >
            {d.name}
          </Button>
        ))}
        <PickDay
          name={elsewhen ? formatDay(day) : undefined}
          value={day}
          today={today}
          max={today}
          pressed={elsewhen}
          onPick={setPicked}
        />
      </div>
      <div className="space-y-2">
        <SubjectSearchCombobox
          value={null}
          onChange={(item) => {
            if (item) setAbout((now) => (now.some((a) => a.id === item.id) ? now : [...now, item]));
          }}
          ariaLabel="About"
          placeholder="About a goal, project, task or person (optional)"
        />
        {about.length ? (
          <div className="flex flex-wrap gap-1.5">
            {about.map((a) => (
              <Tag key={a.id} onRemove={() => setAbout((now) => now.filter((x) => x.id !== a.id))}>
                {a.title}
              </Tag>
            ))}
          </div>
        ) : null}
      </div>
      {shownError ? (
        <p role="alert" className="text-xs text-destructive">
          {shownError}
        </p>
      ) : null}
      <div className="flex justify-end gap-2">
        {dictation.available ? (
          <Button
            type="button"
            variant="ghost"
            className="mr-auto"
            aria-pressed={dictation.listening}
            onClick={dictation.listening ? dictation.stop : dictation.start}
          >
            {dictation.listening ? <SquareIcon aria-hidden /> : <MicIcon aria-hidden />}
            {dictation.listening ? "Stop" : "Speak"}
          </Button>
        ) : null}
        <Button type="button" variant="outline" onClick={onDiscard}>
          {entry ? "Cancel" : "Discard"}
        </Button>
        <Button type="button" onClick={() => void submit()} disabled={pending}>
          {entry ? (pending ? "Saving…" : "Save") : pending ? "Logging…" : "Log it"}
        </Button>
      </div>
    </>
  );
}
