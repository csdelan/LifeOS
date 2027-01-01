import { useState, type FormEvent } from "react";
import { ChevronDownIcon } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { DateCalendar } from "@/components/primitives/date-calendar";
import { DateChip } from "@/components/primitives/date-chip";
import { EmptyValue } from "@/components/primitives/detail-section";
import { FormDialog } from "@/components/primitives/form-dialog";
import { StatusPill } from "@/components/primitives/status-pill";
import { EstablishDialog } from "@/components/habits/establish-dialog";
import { addDays, formatDay, startOfWeekMonday } from "@/lib/dates";
import { useHomeToday } from "@/lib/home-day";
import { useWrites } from "@/lib/queries";
import { defaultStatus, isTerminal, type HabitRow, type SubjectDetail } from "@/lib/production-ui-types";
import { NONE, areaSelectValue, dateKind, formValuesFromDetail, statusOptionsFor, type FieldDef } from "@/lib/subject-forms";
import { GOAL_NEEDS_TARGET_DATE, goalRefusal } from "@/lib/subject-gates";
import { statusMessage, statusToastId } from "@/lib/write-effects";
import { useWriteAction } from "@/lib/write-action";
import { cn } from "@/lib/utils";

/**
 * The fields of an item's detail that change without Edit (BROWSE-2): its status, its dates, its
 * area and its priority. Each is one pick and one write, saved at once. Everything typed, and what
 * is saved as a set (the repeat, the bounty, the parents), still goes through Edit. While the item
 * is edited these show as they did, so the form is the one place its fields change.
 */

/** A value that looks like text or a chip until it's pointed at, then like the control it is. */
const QUIET =
  "-my-1 -ml-1.5 h-7 border-transparent bg-transparent px-1.5 hover:border-input hover:bg-muted/60 dark:bg-transparent dark:hover:bg-muted/60";

/** Long enough to reach for Undo, as the Inbox's Dismissed. */
const UNDO_MS = 10_000;

/** One attribute's write, showing what was picked until the item is read again. */
function useAttributeWrite(subjectId: string, key: string) {
  const writes = useWrites();
  const saving = useWriteAction({ report: "toast", fallback: "That didn't save." });
  const [picked, setPicked] = useState<string | null>(null);
  async function save(value: string) {
    setPicked(value);
    await saving.run(() => writes.setAttributes(subjectId, { [key]: value }));
    setPicked(null);
  }
  return { save, picked, pending: saving.pending };
}

/** The status as a menu. Closing the item offers Undo, since it pays and stops a timer at once. */
export function QuickStatus({
  subject,
  habit,
  label = "Status",
}: {
  subject: SubjectDetail;
  habit?: HabitRow;
  /** Its name, where a second one is on the page. */
  label?: string;
}) {
  const writes = useWrites();
  const changing = useWriteAction({ report: "toast", fallback: "The status did not change." });
  const today = useHomeToday();
  const [establishing, setEstablishing] = useState(false);
  const [dating, setDating] = useState(false);
  const { id, type } = subject;
  const status = subject.status || defaultStatus(type);
  const options = statusOptionsFor(type, formValuesFromDetail(subject));
  if (!status || options.length === 0) return <StatusPill status={status || null} />;

  const repeating = subject.repeating ?? null;
  // Stopping a repeating Task and starting it again would count it from today, so that isn't an undo.
  const canUndo = (next: string) => isTerminal(next) && !isTerminal(status) && !repeating?.isSeries;

  function move(next: string) {
    void changing.run(
      () => writes.setStatus(id, next),
      () => {
        if (!canUndo(next)) return;
        toast.success(statusMessage(next), {
          id: statusToastId(id),
          duration: UNDO_MS,
          description: repeating ? "Undo leaves any next repetition this made." : undefined,
          action: {
            label: "Undo",
            onClick: () => void changing.run(() => writes.setStatus(id, status), { fallback: "Undo failed." }),
          },
        });
      },
    );
  }

  function choose(next: string) {
    if (next === status) return;
    if (type === "Habit" && next === "Established" && habit) return setEstablishing(true);
    const dated = !!subject.targetDate;
    if (type === "Goal" && goalRefusal(status, dated, next, dated)) return setDating(true);
    move(next);
  }

  return (
    <>
      <Select value={status} onValueChange={choose} disabled={changing.pending}>
        <SelectTrigger size="sm" aria-label={label} className={QUIET}>
          <StatusPill status={status} />
        </SelectTrigger>
        <SelectContent position="popper" align="start">
          {options.map((s) => (
            <SelectItem key={s} value={s}>
              {s}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
      {type === "Habit" && habit ? (
        <EstablishDialog habit={habit} open={establishing} onOpenChange={setEstablishing} />
      ) : null}
      {type === "Goal" ? (
        <FormDialog open={dating} onOpenChange={setDating} guard={false} className="sm:max-w-xs">
          <DialogHeader>
            <DialogTitle>Pick a target date</DialogTitle>
            <DialogDescription>{GOAL_NEEDS_TARGET_DATE} Picking one saves it and makes this Goal Active.</DialogDescription>
          </DialogHeader>
          <DateCalendar
            today={today}
            onPick={(day) => {
              setDating(false);
              void changing.run(async () => {
                await writes.setAttributes(id, { target_date: day });
                await writes.setStatus(id, "Active");
              });
            }}
          />
        </FormDialog>
      ) : null}
    </>
  );
}

/** A day someone could mean: a year half typed ("0002") isn't one. */
const isWholeDay = (day: string) => /^\d{4}-\d{2}-\d{2}$/.test(day) && day >= "1900-01-01";

/**
 * A date as a chip that opens a month to pick from. A day, a shortcut or Clear saves at once; a
 * typed date waits for Enter or Set, since the browser reports every half-typed year as a date.
 */
export function QuickDate({
  subject,
  field,
  value,
  label = field.label,
}: {
  subject: SubjectDetail;
  field: Pick<FieldDef, "key" | "label">;
  value?: string | null;
  /** Its name, where a second one is on the page. */
  label?: string;
}) {
  const today = useHomeToday();
  const { save, picked, pending } = useAttributeWrite(subject.id, field.key);
  const [open, setOpen] = useState(false);
  const [typed, setTyped] = useState("");
  const shown = picked ?? value ?? "";
  const kind = dateKind(field.key);
  // A date something was noticed or decided on is today or before, so nothing ahead is offered.
  const shortcuts = [
    { name: "Today", day: today },
    ...(kind === "plain" && subject.type !== "Appointment" && field.key !== "start_date"
      ? []
      : [
          { name: "Tomorrow", day: addDays(today, 1) },
          { name: "Next week", day: addDays(startOfWeekMonday(today), 7) },
        ]),
  ];
  // The kernel refuses an Active Goal with no target date, so it isn't offered.
  const clearable =
    !!shown &&
    !(subject.type === "Goal" && field.key === "target_date" && goalRefusal(subject.status ?? null, true, subject.status ?? null, false));

  function pick(day: string) {
    setOpen(false);
    if (day !== shown) void save(day);
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    if (isWholeDay(typed)) pick(typed);
  }

  return (
    <Popover
      open={open}
      onOpenChange={(next) => {
        setTyped(shown);
        setOpen(next);
      }}
    >
      <PopoverTrigger asChild>
        <Button type="button" variant="ghost" size="sm" disabled={pending} className={cn(QUIET, "relative font-normal")}>
          <span className="sr-only">{label}: </span>
          {shown ? (
            <DateChip date={shown} kind={kind} closed={isTerminal(subject.status)} />
          ) : (
            <span className="text-muted-foreground">Add date</span>
          )}
          <ChevronDownIcon className="text-muted-foreground" aria-hidden />
        </Button>
      </PopoverTrigger>
      <PopoverContent align="start" aria-label={label} className="w-auto">
        <div className="flex flex-wrap gap-1.5">
          {shortcuts.map((s) => (
            <Button key={s.name} type="button" variant="outline" size="xs" title={formatDay(s.day)} onClick={() => pick(s.day)}>
              {s.name}
            </Button>
          ))}
          {clearable ? (
            <Button type="button" variant="ghost" size="xs" onClick={() => pick("")}>
              Clear
            </Button>
          ) : null}
        </div>
        <DateCalendar value={shown} today={today} onPick={pick} autoFocus />
        <form className="flex items-center gap-1.5" onSubmit={submit}>
          <Input
            type="date"
            aria-label={`Type the ${label.toLowerCase()}`}
            value={typed}
            onChange={(e) => setTyped(e.target.value)}
          />
          <Button type="submit" size="sm" variant="outline" disabled={!isWholeDay(typed) || typed === shown}>
            Set
          </Button>
        </form>
      </PopoverContent>
    </Popover>
  );
}

/** A field with a short list to choose from: the area, or a Task's priority. */
export function QuickSelect({
  subjectId,
  field,
  value,
  options,
}: {
  subjectId: string;
  field: Pick<FieldDef, "key" | "label">;
  value: string;
  options: { value: string; label: string }[];
}) {
  const { save, picked, pending } = useAttributeWrite(subjectId, field.key);
  return (
    <Select value={picked ?? value} onValueChange={(v) => void save(v)} disabled={pending}>
      <SelectTrigger size="sm" aria-label={field.label} className={QUIET}>
        <SelectValue placeholder={<EmptyValue />} />
      </SelectTrigger>
      <SelectContent position="popper" align="start">
        {options.map((o) => (
          <SelectItem key={o.value} value={o.value}>
            {o.label}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}

/** The area, with None to take it off. */
export function QuickArea({
  subject,
  field,
  value,
  areas,
}: {
  subject: SubjectDetail;
  field: Pick<FieldDef, "key" | "label">;
  value: string;
  areas: { id: string; urn: string; name: string }[];
}) {
  const { save, picked, pending } = useAttributeWrite(subject.id, field.key);
  const shown = picked ?? value;
  const known = areas.find((a) => a.urn === shown || a.id === shown);
  return (
    <Select
      value={known?.urn ?? areaSelectValue(shown)}
      onValueChange={(v) => void save(v === NONE ? "" : v)}
      disabled={pending}
    >
      <SelectTrigger size="sm" aria-label={field.label} className={QUIET}>
        {known?.name ?? (shown ? (subject.areaName ?? shown) : <EmptyValue />)}
      </SelectTrigger>
      <SelectContent position="popper" align="start">
        <SelectItem value={NONE}>None</SelectItem>
        {areas.map((a) => (
          <SelectItem key={a.id} value={a.urn}>
            {a.name}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}
