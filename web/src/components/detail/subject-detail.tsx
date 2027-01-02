import { lazy, Suspense, useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import type { Resolver } from "react-hook-form";
import {
  BookOpenIcon,
  HistoryIcon,
  ImagePlusIcon,
  LayoutListIcon,
  Link2Icon,
  PlusIcon,
  RepeatIcon,
  TagIcon,
  XIcon,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { applyRelationshipWrites, relationshipWrites } from "@/lib/subject-save";
import { Input } from "@/components/ui/input";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { DateChip } from "@/components/primitives/date-chip";
import { EmptyState } from "@/components/primitives/empty-state";
import { StatusPill } from "@/components/primitives/status-pill";
import { TypeBadge } from "@/components/primitives/type-badge";
import { ListSkeleton } from "@/components/primitives/skeletons";
import { useCreateActions } from "@/components/create/create-context";
import { BountyChip } from "@/components/rewards/bounty-chip";
import { TaskTimerPanel } from "@/components/timer/task-timer";
import { ParkTaskRow } from "@/components/tasks/park-task";
import { AssignTo } from "@/components/detail/assign-to";
import { CoverBanner } from "@/components/cover/cover-banner";
import { CoverPicker } from "@/components/cover/cover-picker";
import { PersonPhotoControl } from "@/components/people/person-photo";
import { canHaveCover } from "@/lib/cover";
import { DecisionActions, RecordDecisionAction } from "@/components/detail/decision-relationships";
import { canStartDecisionFrom, type LinkedItem } from "@/lib/decisions";
import {
  useHabit,
  useListItem,
  usePeople,
  useRelations,
  useSubject,
  useSubjectTags,
  useWrites,
} from "@/lib/queries";
import { childTypesFor, defaultStatus, isTerminal } from "@/lib/production-ui-types";
import { bountyDirty, bountyProblem, bountyWrites, type BountyDraft } from "@/lib/bounty";
import { targetDirty, targetProblem, targetWrite, type TargetDraft } from "@/lib/establish";
import { parseRecurrence, sameRecurrence } from "@/lib/recurrence";
import { repeatLabel } from "@/lib/task-series";
import {
  changedAttrs,
  emptyFormValues,
  formConfig,
  formParentId,
  formValuesFromDetail,
  hasRecurrenceField,
  isDetailDirty,
  parseAttrBag,
  subjectFormSchema,
  type SubjectFormValues,
} from "@/lib/subject-forms";
import { RelationshipsTab } from "./relationships-tab";
import { TagsTab } from "./tags-tab";
import { HistoryTab } from "./history-tab";
import { OverviewTab } from "./overview-tab";
import { QuickDate, QuickStatus } from "./quick-fields";
import { useWriteAction } from "@/lib/write-action";
import { formRefusal } from "@/lib/form-refusal";
import { normalizeTitle } from "@/lib/titles";
import { ReadFailed } from "@/components/primitives/read-state";
import { useDirty } from "@/components/shell/unsaved-edits";

// The journal (tiptap's editor and its HTML schema) is fetched when the Journal tab is first
// opened, not with every page that shows an item (code review CR23).
const JournalTab = lazy(() => import("./journal-tab").then((m) => ({ default: m.JournalTab })));

/** A save is several writes, so one that fails with no words of its own may have kept some. */
const SAVE_FAILED = "That didn't all save. The item shows what was kept.";

type SubjectDetailProps = {
  subjectId: string;
  onDirtyChange?: (dirty: boolean) => void;
  onClose?: () => void;
  /** Opens another subject here: a repeating Task's series, or one of its repetitions. */
  onOpenSubject?: (id: string) => void;
};

/**
 * One item's detail. A page keeps the panel open and changes the item it shows, so everything
 * typed here (the edit, a bounty, an establish target, a journal entry) belongs to the item and
 * starts afresh with the next: kept, an edit begun on one item was saved onto the next (code
 * review CR91). Only the open tab stays. Discard in the shell's "Unsaved edits" throws the edit
 * away too, when the move it allowed leaves this item open (code review CR92).
 */
export function SubjectDetail(props: SubjectDetailProps) {
  const [tab, setTab] = useState("overview");
  const { discards } = useDirty();
  return <ItemDetail key={`${props.subjectId}:${discards}`} {...props} tab={tab} onTabChange={setTab} />;
}

function ItemDetail({
  subjectId,
  onDirtyChange,
  onClose,
  onOpenSubject,
  tab,
  onTabChange,
}: SubjectDetailProps & { tab: string; onTabChange: (tab: string) => void }) {
  const subjectRead = useSubject(subjectId);
  const { data, isLoading, isError } = subjectRead;
  const listRead = useListItem(subjectId);
  const relsRead = useRelations(subjectId);
  const tagsRead = useSubjectTags(subjectId);
  const { data: list } = listRead;
  const { data: rels } = relsRead;
  const { data: tags } = tagsRead;
  // Its habit row, read only for a habit, where this read every habit to find it (code review CR121).
  const isHabit = (data?.type ?? list?.type) === "Habit";
  const habitRead = useHabit(subjectId, isHabit);
  const { data: habitRow } = habitRead;
  const peopleRead = usePeople();
  const { data: people } = peopleRead;
  const isCommitment = (data?.type ?? list?.type) === "Commitment";
  // The form starts from all of these, and a save writes every attribute the type has and only
  // adds the parents it shows, so Edit waits for each: a form opened early wrote blanks, or gave a
  // Goal a second parent, into the log (code review CR149). A Commitment's Person needs the People
  // list the same way, or a choice would add to whoever it couldn't yet show.
  const formReads = [
    listRead,
    relsRead,
    tagsRead,
    ...(isHabit ? [habitRead] : []),
    ...(isCommitment ? [peopleRead] : []),
  ];
  const formReady = formReads.every((r) => r.isSuccess);
  const formFailed = formReads.some((r) => r.isError);
  const [editing, setEditing] = useState(false);
  const [choosingCover, setChoosingCover] = useState(false);
  const [coverPicks, setCoverPicks] = useState(0);
  const [bountyDraft, setBountyDraft] = useState<BountyDraft>({});
  const [targetDraft, setTargetDraft] = useState<TargetDraft>({});
  // The journal entry being written, here because its tab unmounts when another opens (code review CR167).
  const [journalDraft, setJournalDraft] = useState("");
  const writes = useWrites();
  // A save is many writes in a row; inline runs one save at a time, so a second click or Enter
  // can't send them all again while the first is still going (code review CR60).
  const saving = useWriteAction({ report: "inline", fallback: SAVE_FAILED });
  const { setError: setSaveError } = saving;
  const { openNew } = useCreateActions();

  const habit = habitRow ?? undefined;

  const form = useForm<SubjectFormValues>({
    resolver: zodResolver(subjectFormSchema) as Resolver<SubjectFormValues>,
    defaultValues: emptyFormValues("Task", "edit"),
  });

  useEffect(() => {
    if (!data || editing) return;
    const habitParents = (rels?.parents ?? [])
      .filter((p) => p.type === "Goal" || p.type === "Value")
      .map((p) => p.subjectId);
    form.reset(
      formValuesFromDetail(data, {
        list,
        habit,
        parentId: formParentId(data.type, rels?.parents ?? []),
        parents: habitParents,
        people,
        tags: (tags ?? []).join(", "),
      }),
    );
  }, [data, list, habit, rels, tags, people, editing, form]);

  const bountyLines = data?.bounty ?? [];
  const dirty =
    journalDraft !== "" ||
    isDetailDirty(
      editing,
      form.formState.isDirty ||
        bountyDirty(bountyLines, bountyDraft) ||
        targetDirty(habit?.establishment, targetDraft),
    );
  useEffect(() => {
    onDirtyChange?.(dirty);
  }, [dirty, onDirtyChange]);
  // What was typed goes with the panel, so once it's gone nothing is held: left set, the page
  // would ask about unsaved edits that no longer exist.
  useEffect(() => () => onDirtyChange?.(false), [onDirtyChange]);

  if (isLoading) {
    return (
      <div className="p-5">
        <ListSkeleton rows={6} />
      </div>
    );
  }
  if (isError) {
    return <ReadFailed read={subjectRead} what="This item" size="page" />;
  }
  if (!data) {
    return (
      <EmptyState
        title="Select something"
        description="Detail opens here — not a separate page."
      />
    );
  }

  const subject = data;
  const cfg = formConfig(subject.type);
  const childTypes = childTypesFor(subject.type);

  function save(values: SubjectFormValues) {
    // Checked before anything is written; a problem is said beside Save and nothing runs. A
    // Goal's and a Habit's gates are the form's (lib/subject-forms.ts), which the kernel's match.
    const problem = bountyProblem(bountyDraft) ?? targetProblem(targetDraft);
    if (problem) {
      setSaveError(problem);
      return;
    }
    void saving.run(() => writeSave(values));
  }

  // Each write waits for the one before it, and the first refusal stops the rest and is said
  // beside Save, with the panel left open on what was typed.
  async function writeSave(values: SubjectFormValues) {
    // Each field is compared with what the form opened with, never with the item as it is now: the
    // timer's Complete, an agent or another window can change the item while it's edited, and a
    // field left alone here mustn't put the old value back (BROWSE-2).
    const shown = form.formState.defaultValues as SubjectFormValues | undefined;
    // Rename first, so a refused rename (two Problems can't share a title) stops the
    // save before any other field changes — the same order the Pilot's Edit uses.
    const nextTitle = normalizeTitle(values.title);
    if (nextTitle && nextTitle !== normalizeTitle(shown?.title ?? subject.title)) {
      await writes.rename(subject.id, nextTitle);
    }
    const attrs = changedAttrs(subject.type, values, shown);
    if (Object.keys(attrs).length > 0) {
      await writes.setAttributes(subject.id, attrs);
    }
    // Price before the status moves, so completing in the same save pays the new bounty.
    for (const req of bountyWrites(subject.id, bountyLines, bountyDraft)) {
      await writes.setBounty(req);
    }
    setBountyDraft({});
    const target = subject.type === "Habit" ? targetWrite(subject.id, habit?.establishment, targetDraft) : null;
    if (target) {
      await writes.setHabitTarget(target);
    }
    setTargetDraft({});
    const nextStatus = values.status || defaultStatus(subject.type);
    if (nextStatus && nextStatus !== (shown?.status || subject.status || defaultStatus(subject.type))) {
      await writes.setStatus(subject.id, nextStatus);
    }
    // The repeat pattern is its own write (D8), sent only when it changed. A Task's start
    // (the first date it repeats from) goes with it (TASKS-3).
    const saved = shown?.attrs;
    const patternChanged = !sameRecurrence(values.attrs.recurrence, saved?.recurrence);
    const startChanged =
      subject.type === "Task" && !!values.attrs.recurrence && (values.attrs.start ?? "") !== (saved?.start ?? "");
    if (hasRecurrenceField(subject.type) && (patternChanged || startChanged)) {
      await writes.recur(
        subject.id,
        parseRecurrence(values.attrs.recurrence),
        subject.type === "Task" && values.attrs.start ? { start: values.attrs.start } : undefined,
      );
    }
    // Parents and people as the form now has them, against what it showed: a new item's create
    // makes the same writes (lib/subject-save.ts). An Appointment's attendees are involved, and a
    // Goal's old identity statement is let go.
    await applyRelationshipWrites(
      relationshipWrites(
        subject.type,
        subject.id,
        values,
        shown
          ? { values: shown, edges: (rels?.parents ?? []).map((p) => ({ subjectId: p.subjectId, relation: p.relation })) }
          : null,
      ),
      writes,
    );
    setEditing(false);
  }

  function cancel() {
    if (!data) return;
    const habitParents = (rels?.parents ?? [])
      .filter((p) => p.type === "Goal" || p.type === "Value")
      .map((p) => p.subjectId);
    form.reset(
      formValuesFromDetail(data, {
        list,
        habit,
        parentId: formParentId(data.type, rels?.parents ?? []),
        parents: habitParents,
        people,
        tags: (tags ?? []).join(", "),
      }),
    );
    setBountyDraft({});
    setTargetDraft({});
    setSaveError(null);
    setEditing(false);
  }

  const headline = bountyLines[0];
  const coverable = canHaveCover(subject.type);
  // A repeating Task (TASKS-3): its series holds the pattern; each repetition is the Task done.
  const repeating = subject.repeating ?? null;
  const series = !!repeating?.isSeries;
  // The one date beside the status: the field it's kept in, which a click changes.
  const headDate = cfg.fields.find((f) => ["target_date", "due", "date"].includes(f.key));
  const headDay = headDate?.key === "target_date" ? subject.targetDate : subject.due;
  const repeats = repeating ? repeatLabel(repeating.recurrence) : null;
  // Each opening of the picker starts afresh from the title.
  function chooseCover() {
    setCoverPicks((n) => n + 1);
    setChoosingCover(true);
  }
  const cover = coverable ? subject.cover : null;
  // What a Decision started here, or work created from this Decision, links back to (GEN-13).
  const linked: LinkedItem = {
    id: subject.id,
    title: subject.title,
    type: subject.type,
    status: subject.status || defaultStatus(subject.type),
  };

  return (
    <div className="flex h-full min-h-0 flex-col">
      {cover ? (
        <CoverBanner key={subject.id} subjectId={subject.id} cover={cover} onChangeCover={chooseCover} />
      ) : null}
      {coverable ? (
        <CoverPicker
          key={`${subject.id}-${coverPicks}`}
          open={choosingCover}
          onOpenChange={setChoosingCover}
          subject={{ id: subject.id, title: subject.title }}
        />
      ) : null}
      <header className="shrink-0 border-b px-5 py-4">
        {/* The buttons share the type's row, so the title below has the panel's whole width: beside
            them, on a phone, it wrapped every word or two. When they'd leave the type less than
            8rem (editing, on a phone), they drop to a row of their own. */}
        <div className="flex flex-wrap items-start justify-between gap-x-3 gap-y-2">
          <div className="flex min-h-8 min-w-32 flex-1 flex-wrap items-center gap-x-2 gap-y-1">
            <TypeBadge type={subject.type} className="whitespace-nowrap" />
            {coverable && !cover && !editing ? (
              <Button
                variant="ghost"
                size="xs"
                className="-my-1 text-muted-foreground"
                onClick={chooseCover}
              >
                <ImagePlusIcon aria-hidden /> Add cover
              </Button>
            ) : null}
            {/* Off while editing, so a replacement's Cancelled isn't undone by the Save. */}
            {!editing && subject.type === "Decision" ? (
              <DecisionActions decision={linked} openNew={openNew} />
            ) : null}
            {!editing && canStartDecisionFrom(subject.type) ? (
              <RecordDecisionAction item={linked} openNew={openNew} />
            ) : null}
          </div>
          <div className="ml-auto flex flex-wrap justify-end gap-1.5">
            {childTypes.length > 0 ? (
              <Button
                variant="outline"
                size="sm"
                onClick={() =>
                  openNew({
                    parent: { id: subject.id, title: subject.title, type: subject.type },
                    type: childTypes[0],
                  })
                }
              >
                <PlusIcon /> Child
              </Button>
            ) : null}
            {editing ? (
              <>
                <Button variant="outline" size="sm" onClick={cancel} disabled={saving.pending}>
                  Cancel
                </Button>
                <Button
                  size="sm"
                  onClick={() => void form.handleSubmit(save, (errors) => setSaveError(formRefusal(errors)))()}
                  disabled={!dirty || saving.pending}
                >
                  Save
                </Button>
              </>
            ) : formFailed ? (
              <ReadFailed read={formReads} what="What Edit starts from" />
            ) : (
              <Button variant="outline" size="sm" onClick={() => setEditing(true)} disabled={!formReady}>
                Edit
              </Button>
            )}
            {onClose ? (
              <Button
                variant="destructive"
                size="icon-sm"
                onClick={onClose}
                aria-label="Close panel"
              >
                <XIcon />
              </Button>
            ) : null}
          </div>
        </div>
        {editing ? (
          <div className="mt-2 space-y-1">
            <Input
              aria-label={cfg.titleLabel}
              aria-invalid={form.formState.errors.title ? true : undefined}
              className="h-auto py-0.5 font-heading text-2xl leading-tight md:text-2xl"
              {...form.register("title")}
            />
            {form.formState.errors.title ? (
              <p className="text-xs text-destructive">{form.formState.errors.title.message}</p>
            ) : null}
          </div>
        ) : (
          <h2 className="mt-2 font-heading text-2xl leading-tight">{subject.title}</h2>
        )}
        <div className="mt-2 flex flex-wrap items-center gap-1.5">
          {editing || (isHabit && !habit) ? (
            <StatusPill status={subject.status || defaultStatus(subject.type) || null} />
          ) : (
            <QuickStatus subject={subject} habit={habit} label="Change status" />
          )}
          {!editing && !series && headDate && headDay ? (
            <QuickDate subject={subject} field={headDate} value={headDay} label={`Change ${headDate.label.toLowerCase()}`} />
          ) : (
            <DateChip
              date={series ? repeating?.nextDue : headDay}
              kind={headDate?.key === "target_date" ? "target" : "due"}
              // A series' date is its open repetition's, which a stopped series can still owe.
              closed={!series && isTerminal(subject.status)}
            />
          )}
          {repeats ? (
            <span className="inline-flex items-center gap-1 text-[0.75rem] text-muted-foreground">
              <RepeatIcon className="size-3" aria-hidden />
              {repeats}
            </span>
          ) : null}
          {subject.areaName ? (
            <span className="text-[0.75rem] text-muted-foreground">{subject.areaName}</span>
          ) : null}
          {subject.archived ? (
            <span className="text-[0.75rem] text-muted-foreground">Archived</span>
          ) : null}
          {headline && !isTerminal(subject.status) ? (
            <BountyChip
              amounts={headline.amounts}
              suffix={headline.trigger === "followed" ? "a day" : undefined}
            />
          ) : null}
        </div>
        {subject.type === "Person" ? (
          <PersonPhotoControl
            person={{
              id: subject.id,
              title: subject.title,
              photoArtifactId: subject.photoArtifactId,
              kind: list?.personKind,
            }}
            editing={editing}
          />
        ) : null}
        {editing && saving.error ? (
          <p role="alert" className="mt-2 text-sm text-destructive">
            {saving.error}
          </p>
        ) : null}
        {/* The series is never worked on itself: its repetitions are timed. */}
        {subject.type === "Task" && !series ? (
          <TaskTimerPanel
            taskId={subject.id}
            title={subject.title}
            status={subject.status}
            estimate={parseAttrBag(subject.attributes).estimated_duration}
            className="mt-3"
          />
        ) : null}
        {subject.type === "Task" && !series ? (
          <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-2">
            <AssignTo taskId={subject.id} attributes={subject.attributes} />
            <ParkTaskRow task={subject} />
          </div>
        ) : null}
      </header>

      <Tabs value={tab} onValueChange={onTabChange} className="flex min-h-0 flex-1 flex-col gap-0">
        {/* The tabs' icons show only when the panel has room for them on one row: with them, the
            five tabs wrapped onto two at the panel's usual width. */}
        <div className="@container shrink-0 border-b px-5">
          <TabsList variant="line" className="w-full justify-start [&_svg]:hidden @lg:[&_svg]:block">
            <TabsTrigger value="overview">
              <LayoutListIcon /> Overview
            </TabsTrigger>
            <TabsTrigger value="relationships">
              <Link2Icon /> Relationships
            </TabsTrigger>
            <TabsTrigger value="tags">
              <TagIcon /> Tags
            </TabsTrigger>
            <TabsTrigger value="journal">
              <BookOpenIcon /> Journal
            </TabsTrigger>
            <TabsTrigger value="history">
              <HistoryIcon /> History
            </TabsTrigger>
          </TabsList>
        </div>
        <div className="min-h-0 flex-1 overflow-y-auto px-5 py-4">
          <TabsContent value="overview">
            <OverviewTab
              subject={subject}
              form={form}
              editing={editing}
              habit={habit}
              bountyLines={bountyLines}
              bountyDraft={bountyDraft}
              onBountyDraft={setBountyDraft}
              targetDraft={targetDraft}
              onTargetDraft={setTargetDraft}
              onOpenSubject={onOpenSubject}
            />
          </TabsContent>
          <TabsContent value="relationships">
            <RelationshipsTab subjectId={subject.id} type={subject.type} onOpenSubject={onOpenSubject} />
          </TabsContent>
          <TabsContent value="tags">
            <TagsTab subjectId={subject.id} />
          </TabsContent>
          <TabsContent value="journal">
            <Suspense fallback={<ListSkeleton rows={3} />}>
              <JournalTab subjectId={subject.id} draft={journalDraft} onDraftChange={setJournalDraft} />
            </Suspense>
          </TabsContent>
          <TabsContent value="history">
            <HistoryTab subjectId={subject.id} type={subject.type} />
          </TabsContent>
        </div>
      </Tabs>
    </div>
  );
}
