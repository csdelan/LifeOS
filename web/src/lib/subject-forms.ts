import { z } from "zod";
import { formatDay, todayIso } from "@/lib/dates";
import { personUrnsInRole } from "@/lib/item-people";
import { goalRefusal, habitRefusal } from "@/lib/subject-gates";
import {
  SERIES_STATUSES,
  STATUS_BY_TYPE,
  defaultStatus,
  initialStatus,
  pickApplicableAttrs,
  type SubjectType,
} from "@/lib/production-ui-types";
import type {
  HabitRow,
  SubjectDetail,
  SubjectListItem,
} from "@/lib/production-ui-types";

export const NONE = "__none__";

/** Read-only until Edit; Save is enabled only while the form is dirty. */
export function isDetailDirty(editing: boolean, formIsDirty: boolean): boolean {
  return editing && formIsDirty;
}

export type FieldKind =
  | "text"
  | "textarea"
  | "date"
  | "time"
  | "select"
  | "toggle"
  | "status"
  | "area"
  | "parent"
  | "parents"
  | "person"
  | "attendees"
  | "recurrence";

/**
 * Where a field sits on an item's Overview: the text about it first, then its details and its
 * dates, a habit's loop, and its repeat pattern together near the end. `fieldGroup` says which
 * a field is in when it doesn't say itself.
 */
export type FieldGroup = "about" | "loop" | "details" | "when" | "repeat";

export interface FieldDef {
  key: string;
  label: string;
  kind: FieldKind;
  /** Its group on the Overview; left out, its kind decides (`fieldGroup`). */
  group?: FieldGroup;
  required?: boolean;
  placeholder?: string;
  hint?: string;
  options?: { value: string; label: string }[];
  /** The types a parent picker offers, and the only ones the form reads for it: a picker without them offers nothing. */
  parentTypes?: SubjectType[];
  createOnly?: boolean;
  editOnly?: boolean;
  hideWhen?: (values: SubjectFormValues) => boolean;
}

export interface TypeFormConfig {
  type: SubjectType;
  titleLabel: string;
  titlePlaceholder?: string;
  hasStatus: boolean;
  hasArea: boolean;
  canArchive: boolean;
  fields: FieldDef[];
}

export type FormMode = "create" | "edit";

/**
 * What an item had when its edit form opened, which the gates compare with what a save would leave
 * (`lib/subject-gates.ts`, code review CR125): its status, whether it had a target date, and how
 * many Goals and Identity Statements it served. A new item has none.
 */
export type ShownForGates = { status: string; targetDate: boolean; parents: number };

export type SubjectFormValues = {
  mode: FormMode;
  type: SubjectType;
  title: string;
  status: string;
  area: string;
  parent: string;
  parents: string[];
  person: string;
  /** A Commitment's other People, whom the one-person picker can't hold. A save keeps them. */
  alsoInvolved: string[];
  tags: string;
  attrs: Record<string, string>;
  shown?: ShownForGates;
};

export const subjectFormSchema = z
  .object({
    mode: z.enum(["create", "edit"]),
    type: z.string(),
    title: z.string(),
    status: z.string(),
    area: z.string(),
    parent: z.string(),
    parents: z.array(z.string()),
    person: z.string(),
    alsoInvolved: z.array(z.string()),
    tags: z.string(),
    attrs: z.record(z.string(), z.string()),
    shown: z.object({ status: z.string(), targetDate: z.boolean(), parents: z.number() }).optional(),
  })
  .superRefine((val, ctx) => {
    const type = val.type as SubjectType;
    if (!val.title.trim()) {
      ctx.addIssue({
        code: "custom",
        path: ["title"],
        message: `${titleLabelFor(type)} is required`,
      });
    }
    if (type === "Person" && !val.attrs.person_kind) {
      ctx.addIssue({
        code: "custom",
        path: ["attrs", "person_kind"],
        message: "Human or AI is required",
      });
    }
    if (type === "Value" && val.mode === "create" && !val.attrs.statement?.trim()) {
      ctx.addIssue({
        code: "custom",
        path: ["attrs", "statement"],
        message: "An Identity Statement needs its statement.",
      });
    }
    // The kernel's gates (code review CR125): said here first, so focus moves to the field.
    const activation =
      type === "Goal"
        ? goalRefusal(val.shown?.status ?? null, val.shown?.targetDate ?? false, val.status, !!val.attrs.target_date?.trim())
        : null;
    if (activation) {
      ctx.addIssue({ code: "custom", path: ["attrs", "target_date"], message: activation });
    }
    if (type === "Goal" && !val.parent) {
      ctx.addIssue({
        code: "custom",
        path: ["parent"],
        message: "Connect this Goal to an Identity Statement, or put it under a Goal.",
      });
    }
    const parentless =
      type === "Habit"
        ? habitRefusal(val.shown ? val.shown.parents : null, selectedParentIds(val as SubjectFormValues).length)
        : null;
    if (parentless) {
      ctx.addIssue({ code: "custom", path: ["parents"], message: parentless });
    }
  });

export function titleLabelFor(type: SubjectType): string {
  if (type === "Person" || type === "Area") return "Name";
  if (type === "Value") return "Title";
  return "Title";
}

/** A Task's priorities: the kernel's `AttributeValues.Priorities`, held to it by tests/rules/catalogs.json. */
export const PRIORITY_OPTIONS = [
  { value: "Low", label: "Low" },
  { value: "Medium", label: "Medium" },
  { value: "High", label: "High" },
];

export const PERSON_KIND_OPTIONS = [
  { value: "human", label: "Human" },
  { value: "ai", label: "AI agent" },
];

function statusField(): FieldDef {
  return { key: "status", label: "Status", kind: "status" };
}
function areaField(): FieldDef {
  return { key: "area", label: "Area", kind: "area" };
}

const CONFIG: Partial<Record<SubjectType, TypeFormConfig>> = {
  Goal: {
    type: "Goal",
    titleLabel: "Title",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      {
        key: "desired_end_state",
        label: "Desired end state",
        kind: "textarea",
        placeholder: "What is true when this is done?",
      },
      // A Goal serves an Identity Statement, or a Goal it's a milestone of (a sub-goal, focus plan G2).
      {
        key: "parent",
        label: "Identity Statement or Goal",
        kind: "parent",
        parentTypes: ["Value", "Goal"],
        required: true,
      },
      { key: "target_date", label: "Target date", kind: "date" },
      areaField(),
      statusField(),
      { key: "description", label: "Description", kind: "textarea" },
      { key: "motivation", label: "Motivation", kind: "textarea" },
    ],
  },
  Project: {
    type: "Project",
    titleLabel: "Title",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "description", label: "Description / scope", kind: "textarea" },
      { key: "start_date", label: "Start date", kind: "date" },
      { key: "target_date", label: "Target / due date", kind: "date" },
      areaField(),
      statusField(),
      { key: "notes", label: "Notes", kind: "textarea" },
      {
        key: "parent",
        label: "Parent Goal",
        kind: "parent",
        parentTypes: ["Goal"],
        createOnly: true,
        hint: "Optional. A Project may stand alone.",
      },
    ],
  },
  Task: {
    type: "Task",
    titleLabel: "Title",
    titlePlaceholder: "Title, then Enter",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "description", label: "Description", kind: "textarea" },
      statusField(),
      // A repeating Task's dates are its repetitions' (TASKS-3): each is dated from the pattern.
      {
        key: "due",
        label: "Due date",
        kind: "date",
        hint: "A real deadline. Independent of Scheduled.",
        hideWhen: isSeriesForm,
      },
      {
        key: "scheduled",
        label: "Scheduled / do date",
        kind: "date",
        hint: "When you intend to work on it. Never copies Due.",
        hideWhen: isSeriesForm,
      },
      // One repetition takes its series' pattern; the pattern is changed on the series.
      { key: "recurrence", label: "Repeat", kind: "recurrence", hideWhen: isRepetitionForm },
      {
        key: "start",
        label: "Repeats from",
        kind: "date",
        group: "repeat",
        hint: "The first date it repeats from. Empty: its due date, or today.",
        hideWhen: (v) => !isSeriesForm(v),
      },
      areaField(),
      {
        key: "priority",
        label: "Priority",
        kind: "select",
        options: PRIORITY_OPTIONS,
        editOnly: true,
      },
      { key: "estimated_duration", label: "Estimated duration", kind: "text", placeholder: "45m" },
      {
        key: "parent",
        label: "Parent Goal / Project",
        kind: "parent",
        parentTypes: ["Project", "Goal"],
        createOnly: true,
        hint: "Optional. Standalone Tasks are allowed.",
      },
    ],
  },
  Value: {
    type: "Value",
    titleLabel: "Title",
    titlePlaceholder: "A name for this identity",
    hasStatus: false,
    hasArea: true,
    canArchive: true,
    fields: [
      {
        key: "statement",
        label: "Statement",
        kind: "textarea",
        required: true,
        placeholder: "I'm the type of person who…",
      },
      { key: "why_it_matters", label: "Why it matters", kind: "textarea" },
      areaField(),
      { key: "notes", label: "Notes", kind: "textarea" },
    ],
  },
  Problem: {
    type: "Problem",
    titleLabel: "Title",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "description", label: "Description", kind: "textarea" },
      { key: "date_identified", label: "Date identified", kind: "date" },
      areaField(),
      statusField(),
      { key: "impact", label: "Impact", kind: "textarea", hint: "Free text — not a rating." },
    ],
  },
  Decision: {
    type: "Decision",
    titleLabel: "Title",
    titlePlaceholder: "The conclusion that was reached",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "description", label: "Description", kind: "textarea", placeholder: "Context, reasoning, consequences" },
      { key: "decision_date", label: "Decision date", kind: "date", hint: "Does not default to today." },
      areaField(),
      statusField(),
    ],
  },
  Idea: {
    type: "Idea",
    titleLabel: "Title",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "description", label: "Text", kind: "textarea", placeholder: "The captured thought" },
      statusField(),
    ],
  },
  Person: {
    type: "Person",
    titleLabel: "Name",
    hasStatus: false,
    hasArea: true,
    canArchive: true,
    fields: [
      {
        key: "person_kind",
        label: "Human / AI",
        kind: "select",
        required: true,
        options: PERSON_KIND_OPTIONS,
      },
      { key: "role", label: "Role or relationship", kind: "text" },
      { key: "contact", label: "Contact / reference", kind: "text" },
      { key: "description", label: "Description", kind: "textarea" },
      { key: "notes", label: "Notes", kind: "textarea" },
    ],
  },
  Area: {
    type: "Area",
    titleLabel: "Name",
    hasStatus: false,
    hasArea: false,
    canArchive: false,
    fields: [
      { key: "description", label: "Description", kind: "textarea" },
      { key: "notes", label: "Notes", kind: "textarea" },
    ],
  },
  Appointment: {
    type: "Appointment",
    titleLabel: "Title",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "date", label: "Date", kind: "date" },
      { key: "all_day", label: "All day", kind: "toggle", group: "when" },
      {
        key: "start",
        label: "Start",
        kind: "time",
        hideWhen: (v) => v.attrs.all_day === "true",
      },
      {
        key: "end",
        label: "End",
        kind: "time",
        hideWhen: (v) => v.attrs.all_day === "true",
      },
      { key: "location", label: "Location", kind: "text" },
      { key: "meeting_link", label: "Meeting link", kind: "text", placeholder: "https://" },
      { key: "attendees", label: "Attendees", kind: "attendees" },
      { key: "recurrence", label: "Recurrence", kind: "recurrence" },
      areaField(),
      statusField(),
      { key: "notes", label: "Notes", kind: "textarea" },
    ],
  },
  Habit: {
    type: "Habit",
    titleLabel: "Title",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "cue", label: "Cue", kind: "text", placeholder: "When the kettle boils…", group: "loop" },
      { key: "routine", label: "Routine", kind: "text", group: "loop" },
      { key: "reward", label: "Reward", kind: "text", group: "loop" },
      { key: "recurrence", label: "Recurrence", kind: "recurrence" },
      { key: "start", label: "Start date", kind: "date", group: "repeat" },
      { key: "end", label: "End date", kind: "date", group: "repeat" },
      { key: "allows_partial", label: "Allow partial credit", kind: "toggle" },
      {
        key: "parents",
        label: "Parents (Goal or Identity Statement)",
        kind: "parents",
        parentTypes: ["Goal", "Value"],
        required: true,
        hint: "A Habit needs at least one parent.",
      },
      areaField(),
      // New habits start Planned (not tracked yet); Building starts tracking one and
      // Established graduates it (REWARD-2).
      { ...statusField(), editOnly: true },
    ],
  },
  Commitment: {
    type: "Commitment",
    titleLabel: "Title",
    hasStatus: true,
    hasArea: true,
    canArchive: true,
    fields: [
      { key: "description", label: "Description", kind: "textarea" },
      { key: "person", label: "Person or AI agent", kind: "person" },
      { key: "due", label: "Due date", kind: "date" },
      { key: "recurrence", label: "Recurrence", kind: "recurrence" },
      areaField(),
      statusField(),
    ],
  },
};

const FALLBACK: TypeFormConfig = {
  type: "Constraint",
  titleLabel: "Title",
  hasStatus: false,
  hasArea: true,
  canArchive: true,
  fields: [
    { key: "description", label: "Description", kind: "textarea" },
    { key: "notes", label: "Notes", kind: "textarea" },
    areaField(),
  ],
};

/** The form is a repeating Task's series (D16): a Task with a pattern that isn't one repetition. */
export function isSeriesForm(values: SubjectFormValues): boolean {
  return values.type === "Task" && !!values.attrs.recurrence && !values.attrs.series;
}

/** The form is one repetition of a repeating Task: it carries its series' urn. */
export function isRepetitionForm(values: SubjectFormValues): boolean {
  return values.type === "Task" && !!values.attrs.series;
}

/**
 * The statuses the form offers: a repeating Task is Not started while it repeats or Cancelled
 * to stop it, its repetitions being the ones done or missed. The status it has stays listed.
 */
export function statusOptionsFor(type: SubjectType, values: SubjectFormValues): string[] {
  const all = STATUS_BY_TYPE[type] ?? [];
  if (!isSeriesForm(values)) return all;
  const series: string[] = [...SERIES_STATUSES];
  return values.status && !series.includes(values.status) ? [...series, values.status] : series;
}

export function formConfig(type: SubjectType): TypeFormConfig {
  return CONFIG[type] ?? { ...FALLBACK, type, hasStatus: (STATUS_BY_TYPE[type]?.length ?? 0) > 0 };
}

/** True when the type's form has a repeat pattern, written with `recur` (D8). */
export function hasRecurrenceField(type: SubjectType): boolean {
  return formConfig(type).fields.some((f) => f.kind === "recurrence");
}

export function visibleFields(type: SubjectType, mode: FormMode, values: SubjectFormValues): FieldDef[] {
  return formConfig(type).fields.filter((f) => {
    if (f.createOnly && mode !== "create") return false;
    if (f.editOnly && mode !== "edit") return false;
    if (f.hideWhen?.(values)) return false;
    return true;
  });
}

/** A field's group on the Overview: its own, or by its kind (free text is "about", a date or time "when"). */
export function fieldGroup(field: FieldDef): FieldGroup {
  if (field.group) return field.group;
  if (field.kind === "textarea") return "about";
  if (field.kind === "date" || field.kind === "time") return "when";
  if (field.kind === "recurrence") return "repeat";
  return "details";
}

/** How a date field's chip reads (`DateChip`): a deadline, a do-date, a target, or only a day. */
export function dateKind(key: string): "due" | "scheduled" | "target" | "plain" {
  if (key === "due" || key === "scheduled") return key;
  return key === "target_date" ? "target" : "plain";
}

/**
 * The fields the detail changes without Edit (BROWSE-2), each one pick and one write: the status,
 * the dates, the area and a Task's priority. A repeat's dates aren't: they go with its pattern.
 */
export function isQuickField(field: FieldDef): boolean {
  if (field.kind === "status" || field.kind === "area" || field.key === "priority") return true;
  return field.kind === "date" && fieldGroup(field) === "when";
}

/**
 * The fields in each group, in the order the type lists them, but for the details: those open
 * with the status and end with the area, whatever the type. A group with none is left out.
 */
export function groupFields(fields: FieldDef[]): Partial<Record<FieldGroup, FieldDef[]>> {
  const rank = (f: FieldDef) => (f.kind === "status" ? 0 : f.kind === "area" ? 2 : 1);
  const out: Partial<Record<FieldGroup, FieldDef[]>> = {};
  for (const field of fields) (out[fieldGroup(field)] ??= []).push(field);
  out.details?.sort((a, b) => rank(a) - rank(b));
  return out;
}

/** A group's title on the Overview. A Habit's repeat is its schedule; an Appointment's dates are when it is. */
export function groupTitle(group: FieldGroup, type: SubjectType): string {
  if (group === "loop") return "Habit loop";
  if (group === "when") return type === "Appointment" ? "When" : "Dates";
  if (group === "repeat") return type === "Habit" ? "Schedule" : "Repeats";
  if (group === "about") return "About";
  return "Details";
}

export function emptyFormValues(type: SubjectType, mode: FormMode = "create"): SubjectFormValues {
  const attrs: Record<string, string> = {};
  if (type === "Task") attrs.priority = "Medium";
  if (type === "Person") attrs.person_kind = "human";
  if (type === "Problem") attrs.date_identified = todayIso();
  if (type === "Habit") {
    attrs.allows_partial = "true";
    attrs.recurrence = JSON.stringify({ freq: "daily" });
  }
  return {
    mode,
    type,
    title: "",
    status: initialStatus(type),
    area: "",
    parent: "",
    parents: [],
    person: "",
    alsoInvolved: [],
    tags: "",
    attrs,
  };
}

export function parseAttrBag(raw?: string | null): Record<string, string> {
  if (!raw) return {};
  try {
    const parsed = JSON.parse(raw) as Record<string, unknown>;
    const out: Record<string, string> = {};
    for (const [k, v] of Object.entries(parsed)) {
      if (typeof v === "string") out[k] = v;
      else if (typeof v === "boolean" || typeof v === "number") out[k] = String(v);
      // A repeat pattern is an object (D8); the form carries it as its JSON text.
      else if (k === "recurrence" && v && typeof v === "object") out[k] = JSON.stringify(v);
    }
    return out;
  } catch {
    return {};
  }
}

/**
 * Who a Commitment's Person field holds when it opens. The item stores URNs and the picker
 * chooses ids, so each is matched to the People list; one not on it (an archived Person) stays as
 * its URN, which a removal can still name. The picker shows the newest, because a replacement is
 * added last and so is still the one shown after its save. Anyone else goes in `alsoInvolved`.
 */
export function involvedPeople(
  attributes: string | null | undefined,
  people: readonly { id: string; urn: string }[] | undefined,
): { person: string; alsoInvolved: string[] } {
  const urns = people ? personUrnsInRole(attributes, "involves") : [];
  const ids = [...new Set(urns.map((urn) => people?.find((p) => p.urn === urn)?.id ?? urn))];
  return { person: ids[ids.length - 1] ?? "", alsoInvolved: ids.slice(0, -1) };
}

export function formValuesFromDetail(
  detail: SubjectDetail,
  extra?: {
    list?: SubjectListItem | null;
    habit?: HabitRow | null;
    parentId?: string;
    parents?: string[];
    /** The People list, which a Commitment's Person is matched against. */
    people?: readonly { id: string; urn: string }[];
    tags?: string;
  },
): SubjectFormValues {
  const attrs = parseAttrBag(detail.attributes);
  if (detail.statement && !attrs.statement) attrs.statement = detail.statement;
  if (detail.type === "Goal") {
    if (!attrs.desired_end_state && detail.scope) attrs.desired_end_state = detail.scope;
    if (!attrs.target_date && detail.targetDate) attrs.target_date = detail.targetDate;
  } else if (detail.scope && !attrs.description) {
    attrs.description = detail.scope;
  }
  if (detail.due && !attrs.due) attrs.due = detail.due;
  if (detail.targetDate && !attrs.target_date) attrs.target_date = detail.targetDate;
  if (extra?.list?.scheduled && !attrs.scheduled) attrs.scheduled = extra.list.scheduled;
  if (extra?.list?.personKind && !attrs.person_kind) attrs.person_kind = extra.list.personKind;
  if (extra?.habit) {
    if (extra.habit.cue && !attrs.cue) attrs.cue = extra.habit.cue;
    if (extra.habit.routine && !attrs.routine) attrs.routine = extra.habit.routine;
    if (extra.habit.reward && !attrs.reward) attrs.reward = extra.habit.reward;
    if (extra.habit.startDate && !attrs.start) attrs.start = extra.habit.startDate;
    if (extra.habit.endDate && !attrs.end) attrs.end = extra.habit.endDate;
    attrs.allows_partial = extra.habit.allowsPartial ? "true" : "false";
    if (extra.habit.recurrence && !attrs.recurrence) attrs.recurrence = extra.habit.recurrence;
  }
  if (detail.type === "Appointment" && detail.due && !attrs.date) attrs.date = detail.due;
  const parents = extra?.parents ?? [];
  const involved =
    detail.type === "Commitment" ? involvedPeople(detail.attributes, extra?.people) : { person: "", alsoInvolved: [] };
  return {
    mode: "edit",
    type: detail.type,
    title: detail.title,
    status: detail.status || defaultStatus(detail.type),
    area: detail.area ?? extra?.list?.area ?? "",
    parent: extra?.parentId ?? "",
    parents,
    person: involved.person,
    alsoInvolved: involved.alsoInvolved,
    tags: extra?.tags ?? "",
    attrs,
    shown: {
      status: detail.status ?? "",
      targetDate: !!attrs.target_date?.trim(),
      parents: new Set([extra?.parentId, ...parents].filter((id) => id && id !== NONE)).size,
    },
  };
}

export function attrsToWrite(
  type: SubjectType,
  values: SubjectFormValues,
  opts?: { omitEmpty?: boolean },
): Record<string, string> {
  const merged: Record<string, string> = { ...values.attrs };
  if (values.area && values.area !== NONE) merged.area = values.area;
  else merged.area = "";
  const picked = pickApplicableAttrs(type, merged);
  if (!opts?.omitEmpty) return picked;
  const out: Record<string, string> = {};
  for (const [k, v] of Object.entries(picked)) {
    if (v !== "") out[k] = v;
  }
  return out;
}

/**
 * What a save of an open form writes: only the attributes changed from what it `shown`, a cleared
 * one as a blank, which removes it. A key the form didn't touch is left to whatever another door
 * set while Edit was open (code review CR164).
 */
export function changedAttrs(
  type: SubjectType,
  values: SubjectFormValues,
  shown: SubjectFormValues | undefined,
): Record<string, string> {
  const next = attrsToWrite(type, values);
  if (!shown) return next;
  const before = attrsToWrite(type, shown);
  return Object.fromEntries(Object.entries(next).filter(([key, value]) => value !== (before[key] ?? "")));
}

/**
 * The parent an item's form shows when it's edited: its Identity Statement, or for a Goal that
 * serves none, the Goal it's a sub-goal of (focus plan G2).
 */
export function formParentId(
  type: SubjectType,
  parents: readonly { type: SubjectType; subjectId: string }[],
): string | undefined {
  const value = parents.find((p) => p.type === "Value");
  return (type === "Goal" ? (value ?? parents.find((p) => p.type === "Goal")) : value)?.subjectId;
}

/**
 * Said under a sub-goal's target date when it falls after its parent Goal's (focus plan G2): a
 * milestone that lands after what it's a milestone of is likely a slip, but not refused.
 */
export function subGoalDateWarning(
  targetDate: string | undefined,
  parent: { type: SubjectType; title: string; targetDate?: string | null } | undefined,
): string | undefined {
  if (!targetDate || parent?.type !== "Goal" || !parent.targetDate || targetDate <= parent.targetDate) return undefined;
  return `After ${parent.title}'s target date, ${formatDay(parent.targetDate)}.`;
}

export function selectedParentIds(values: SubjectFormValues): string[] {
  const ids = [values.parent, ...values.parents].filter((id) => id && id !== NONE);
  return [...new Set(ids)];
}

export function areaSelectValue(area?: string): string {
  return area && area !== NONE ? area : NONE;
}
