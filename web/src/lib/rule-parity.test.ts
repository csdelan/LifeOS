import { describe, expect, it } from "vitest";
import { activityPays, exerciseXp, sleepXp, stepsXp } from "@/lib/activity-score";
import { DAY_START_HOUR } from "@/lib/activity-xp";
import {
  caloriesPartFor,
  drinkFactorFor,
  fastingFor,
  guessMealType,
  isScore,
  scoreDay,
} from "@/lib/diet-score";
import { ENVIRONMENT, HEALTH, levelFor, totalFor } from "@/lib/mock/domain-fold";
import { exerciseVerdict } from "@/lib/mock/exercise-rules";
import { fade, partDrag, partValue, ratingPoints, spaceScore } from "@/lib/home-score";
import { PERSON_ROLES, STATUS_BY_TYPE, childTypesFor, inferChildRelation, initialStatus, isTerminal } from "@/lib/production-ui-types";
import { PERSON_KIND_OPTIONS, PRIORITY_OPTIONS, formConfig } from "@/lib/subject-forms";
import type { HomePart, ReviewKind, SubjectType } from "@/lib/production-ui-types";
import { reviewPeriod } from "@/lib/reviews";
import { goalRefusal, habitRefusal } from "@/lib/subject-gates";
import { parkDays } from "@/lib/features/parking/dates";
import { normalizeTitle } from "@/lib/titles";
import { addDays } from "@/lib/dates";
import { isOccurrenceDate, parseRecurrence } from "@/lib/recurrence";
import { DIASTOLIC_KEY, SYSTOLIC_KEY, WEIGHT_KEY } from "@/lib/features/measurements/measurements";
import { METRIC_CATALOG } from "@/lib/mock/metric-catalog";
import { CURRENCIES } from "@/lib/rewards";
import { BROWSE_TYPE_ORDER, type FilterOption } from "@/lib/browse";
import { browsePage } from "@/lib/mock/browse";
import { buildAlignmentForest, type AlignmentEdge, type AlignmentNode } from "@/lib/derive";
import type { BrowseQuery } from "@/lib/features/browse/types";
import type { SubjectListItem } from "@/lib/production-ui-types";

/**
 * The TypeScript copies of kernel rules give the kernel's answers (code review CR8). The cases
 * and the answers are in `tests/rules/*.json`, which `RuleParityTests` checks against the C#
 * rules; a rule changed on one side only fails one of the two.
 */
interface RuleCase {
  rule: string;
  args: unknown[];
  out: unknown;
}

interface RuleFile {
  about: string;
  cases: RuleCase[];
}

const files = import.meta.glob<RuleFile>("../../../tests/rules/*.json", { eager: true, import: "default" });

const n = (v: unknown) => v as number;
const s = (v: unknown) => v as string;
const curve = (domain: unknown) => (domain === "health" ? HEALTH : ENVIRONMENT).curve;
const option = (o: FilterOption) => ({ value: o.value, label: o.label, count: o.count });
const tree = (node: AlignmentNode): unknown => ({ id: node.id, children: node.children.map(tree) });

const rules: Record<string, Record<string, (...args: unknown[]) => unknown>> = {
  activity: {
    stepsXp: (steps) => stepsXp(n(steps)),
    sleepXp: (score) => sleepXp(n(score)),
    exerciseXp: (seconds) => exerciseXp(n(seconds)),
    exerciseVerdict: (source, activity) => exerciseVerdict(source as string | null, activity as string | null),
    // The first day activity pays, and the hour Oura's day ends, which live screens project XP by (CR202).
    pays: (day) => activityPays(s(day)),
    dayStartHour: () => DAY_START_HOUR,
  },
  home: {
    points: (rating) => ratingPoints(n(rating)),
    fade: (part, pace, days) => fade(s(part) as HomePart, n(pace), n(days)),
    partValue: (part, rating, pace, days) => partValue(s(part) as HomePart, n(rating), n(pace), n(days)),
    spaceScore: (t, c, a) => spaceScore(n(t), n(c), n(a)),
    partDrag: (weight, part, value, total) => partDrag(n(weight), s(part) as HomePart, n(value), n(total)),
  },
  reviews: {
    period: (kind, day) => {
      const { date, start, end, planStart, planEnd } = reviewPeriod(s(kind) as ReviewKind, s(day));
      return { date, start, end, planStart, planEnd };
    },
  },
  levels: {
    totalFor: (domain, level) => totalFor(curve(domain), n(level)),
    levelFor: (domain, xp) => levelFor(curve(domain), n(xp)),
  },
  diet: {
    isScore: (score) => isScore(n(score)),
    caloriesPart: (calories) => caloriesPartFor(n(calories)),
    fasting: (seconds) => fastingFor(n(seconds)),
    drinkFactor: (drinks) => drinkFactorFor(n(drinks)),
    score: (calories, scoreCalories, fast, drinks) => {
      const day = scoreDay({
        calories: n(calories),
        scoreCalories: n(scoreCalories),
        longestFastSeconds: fast as number | null,
        drinks: n(drinks),
      });
      return { foodAward: day.foodAward, fastAward: day.fastAward, fastAwardUncut: day.fastAwardUncut, total: day.total };
    },
    mealType: (hour) => guessMealType(new Date(2026, 0, 5, n(hour), 30)),
  },
  recurrence: {
    // The kernel answers with bsk.recurrence_occurrences (RecurrenceTests); the web says day by
    // day whether each date is one.
    occurrences: (recur, anchor, from, to) => {
      const spec = parseRecurrence(JSON.stringify(recur));
      if (!spec) throw new Error(`tests/rules/recurrence.json has a pattern the web can't read: ${JSON.stringify(recur)}.`);
      const dates: string[] = [];
      for (let day = s(from); day <= s(to); day = addDays(day, 1)) {
        if (isOccurrenceDate(spec, day, s(anchor))) dates.push(day);
      }
      return dates;
    },
  },
  catalogs: {
    // The keys, labels and order the web copies; the symbols and hints are its own.
    currencies: () =>
      CURRENCIES.map((c) => ({ key: c.key, label: c.label, spendable: c.spendable, lifeDomain: c.group === "domain" })),
    // The mock's copy: the live app reads the kernel's from GET /api/measurements/catalog.
    metricCatalog: () =>
      METRIC_CATALOG.map((t) => ({
        key: t.key,
        name: t.name,
        unit: t.unit,
        decimals: t.decimals,
        better: t.better,
        low: t.low,
        high: t.high,
        panel: t.panel,
      })),
    // The roles a Person can have on an item, and a Task's priorities, as the forms offer them (CR195).
    personRoles: () => [...PERSON_ROLES],
    priorities: () => PRIORITY_OPTIONS.map((o) => o.value),
    // The kinds a Person can be, as the form offers them (CR202).
    personKinds: () => PERSON_KIND_OPTIONS.map((o) => o.value),
    // A field an agent may set on a type is one the type's form has (CR217): the kernel's
    // AgentItemWrites.FieldTypes names fields by the keys the forms use.
    agentField: (key, type) => formConfig(s(type) as SubjectType).fields.some((f) => f.key === s(key)),
  },
  // The mock's copy of GET /api/browse (code review CR120).
  browse: {
    typeOrder: () => [...BROWSE_TYPE_ORDER],
    page: (query, today, items) => {
      const read = browsePage(items as SubjectListItem[], query as BrowseQuery, s(today));
      return {
        types: read.types.map((t) => ({ type: t.type, count: t.count })),
        total: read.total,
        matching: read.matching,
        options: {
          statuses: read.options.statuses.map(option),
          areas: read.options.areas.map(option),
          tags: read.options.tags.map(option),
        },
        columns: read.columns,
        rows: read.rows.map((r) => r.id),
      };
    },
  },
  // The Map's outline, as the alignment tool folds it (code review CR120).
  alignment: {
    forest: (subjects, edges, includeArchived) =>
      buildAlignmentForest(subjects as SubjectListItem[], edges as AlignmentEdge[], {
        includeArchived: includeArchived as boolean,
      }).map(tree),
    // What a child made under a parent is linked by, and what may be made under each type (GEN-7,
    // focus plan G2): PARENT_MAP is the kernel's ParentChildRelations.
    childRelation: (child, parent) => inferChildRelation(s(child) as SubjectType, s(parent) as SubjectType) ?? null,
    childTypes: (parent) => childTypesFor(s(parent) as SubjectType),
  },
  // The Goal and Habit gates the forms say first (code review CR125).
  gates: {
    goal: (statusBefore, targetBefore, statusAfter, targetAfter) =>
      goalRefusal(statusBefore as string | null, targetBefore as boolean, statusAfter as string | null, targetAfter as boolean),
    habit: (before, after) => habitRefusal(before as number | null, n(after)),
  },
  // An item's title as a rename from the detail sends it (code review CR201).
  parking: {
    parkDays: (today) => parkDays(s(today)),
  },
  titles: {
    normalize: (title) => normalizeTitle(s(title)),
  },
  statuses: {
    statuses: (type) => STATUS_BY_TYPE[s(type) as SubjectType] ?? [],
    initial: (type) => initialStatus(s(type) as SubjectType),
    terminal: (status) => isTerminal(status as string | null),
  },
};

function answer(file: string, c: RuleCase): unknown {
  const rule = rules[file]?.[c.rule];
  if (!rule) throw new Error(`tests/rules/${file}.json names a rule this test doesn't know: ${c.rule}.`);
  try {
    return rule(...c.args);
  } catch (e) {
    if (e instanceof RangeError) return { throws: true };
    throw e;
  }
}

describe("the web's copies of kernel rules", () => {
  it("finds the shared cases", () => {
    expect(Object.keys(files).map((path) => path.split("/").pop()).sort()).toEqual(
      [
        "activity.json",
        "alignment.json",
        "browse.json",
        "catalogs.json",
        "diet.json",
        "gates.json",
        "home.json",
        "levels.json",
      "parking.json",
        "recurrence.json",
        "reviews.json",
        "statuses.json",
        "titles.json",
      ],
    );
  });

  it("names only keys on the kernel's starter list", () => {
    const doc = Object.entries(files).find(([path]) => path.endsWith("/catalogs.json"))![1];
    const kernel = doc.cases.find((c) => c.rule === "metricCatalog")!.out as { key: string }[];
    expect([WEIGHT_KEY, SYSTOLIC_KEY, DIASTOLIC_KEY].filter((key) => !kernel.some((t) => t.key === key))).toEqual([]);
  });

  for (const [path, doc] of Object.entries(files)) {
    const file = path.split("/").pop()!.replace(/\.json$/, "");
    it(`gives the kernel's answers in tests/rules/${file}.json`, () => {
      const wrong = doc.cases
        .map((c) => ({ c, actual: answer(file, c) }))
        .filter(({ c, actual }) => JSON.stringify(actual) !== JSON.stringify(c.out))
        .map(({ c, actual }) => `${c.rule}(${JSON.stringify(c.args)}) is ${JSON.stringify(actual)}, not ${JSON.stringify(c.out)}`);
      expect(wrong).toEqual([]);
    });
  }
});
