import { describe, expect, it, vi } from "vitest";
import type { SubjectDetail, SubjectType } from "@/lib/production-ui-types";
import {
  emptyFormValues,
  formValuesFromDetail,
  subjectFormSchema,
  type SubjectFormValues,
} from "@/lib/subject-forms";
import { applyRelationshipWrites, relationshipWrites } from "./subject-save";

function form(type: SubjectType, patch: Partial<SubjectFormValues> = {}): SubjectFormValues {
  const base = emptyFormValues(type, "edit");
  return { ...base, ...patch, attrs: { ...base.attrs, ...patch.attrs } };
}

describe("an existing Commitment's Person", () => {
  const directory = [
    { id: "maya", urn: "urn:bsk:person:maya-1" },
    { id: "sam", urn: "urn:bsk:person:sam-2" },
    { id: "jo", urn: "urn:bsk:person:jo-3" },
  ];
  const opened = (...people: { person: string; role: string }[]) =>
    formValuesFromDetail(
      {
        id: "c",
        type: "Commitment",
        title: "Call weekly",
        attributes: JSON.stringify({ people }),
      } as SubjectDetail,
      { people: directory },
    );
  const involves = (person: string) => ({ person, role: "involves" });
  // Through the form's schema, as a real save is: a key it doesn't name would be dropped.
  const saved = (before: SubjectFormValues, patch: Partial<SubjectFormValues>) =>
    relationshipWrites(
      "Commitment",
      "c",
      subjectFormSchema.parse({ ...before, ...patch }) as SubjectFormValues,
      { values: before, edges: [] },
    );

  it("opens showing the Person, ignoring anyone there in another role", () => {
    const values = opened({ person: directory[2].urn, role: "assignee" }, involves(directory[0].urn));
    expect(values.person).toBe("maya");
    expect(values.alsoInvolved).toEqual([]);
  });

  it("replaces the Person with one add and one removal", () => {
    expect(saved(opened(involves(directory[0].urn)), { person: "sam" })).toEqual([
      { kind: "involve", subject: "c", person: "sam", role: "involves" },
      { kind: "involve", subject: "c", person: "maya", role: "involves", remove: true },
    ]);
  });

  it("removes the Person when the field is cleared", () => {
    expect(saved(opened(involves(directory[0].urn)), { person: "" })).toEqual([
      { kind: "involve", subject: "c", person: "maya", role: "involves", remove: true },
    ]);
  });

  it("writes nothing when the field wasn't touched", () => {
    const values = opened(involves(directory[0].urn), involves(directory[1].urn));
    expect(saved(values, {})).toEqual([]);
  });

  it("shows the newest of two and keeps the other through a change", () => {
    const values = opened(involves(directory[0].urn), involves(directory[1].urn));
    expect(values.person).toBe("sam");
    expect(values.alsoInvolved).toEqual(["maya"]);
    expect(saved(values, { person: "jo" })).toEqual([
      { kind: "involve", subject: "c", person: "jo", role: "involves" },
      { kind: "involve", subject: "c", person: "sam", role: "involves", remove: true },
    ]);
  });

  it("takes the other of two away only when asked", () => {
    const values = opened(involves(directory[0].urn), involves(directory[1].urn));
    expect(saved(values, { alsoInvolved: [] })).toEqual([
      { kind: "involve", subject: "c", person: "maya", role: "involves", remove: true },
    ]);
  });

  it("doesn't add someone already on it when the picker moves to them", () => {
    const values = opened(involves(directory[0].urn), involves(directory[1].urn));
    expect(saved(values, { person: "maya" })).toEqual([
      { kind: "involve", subject: "c", person: "sam", role: "involves", remove: true },
    ]);
  });

  it("can still remove a Person who's no longer on the list, by URN", () => {
    const gone = "urn:bsk:person:archived-9";
    const values = opened(involves(gone));
    expect(values.person).toBe(gone);
    expect(saved(values, { person: "maya" })).toEqual([
      { kind: "involve", subject: "c", person: "maya", role: "involves" },
      { kind: "involve", subject: "c", person: gone, role: "involves", remove: true },
    ]);
  });
});

describe("relationshipWrites", () => {
  it("involves an edited Appointment's new attendees and lets go of the removed ones", () => {
    // Edit used not to involve attendees at all; create did.
    const before = form("Appointment", { attrs: { attendees: "ann, bo" } });
    const after = form("Appointment", { attrs: { attendees: "bo,cy" } });
    expect(relationshipWrites("Appointment", "appt", after, { values: before, edges: [] })).toEqual([
      { kind: "involve", subject: "appt", person: "cy", role: "attendee" },
      { kind: "involve", subject: "appt", person: "ann", role: "attendee", remove: true },
    ]);
  });

  it("moves a Goal to another identity statement, taking the old link away", () => {
    const before = form("Goal", { parent: "v1" });
    const after = form("Goal", { parent: "v2" });
    expect(
      relationshipWrites("Goal", "g", after, { values: before, edges: [{ subjectId: "v1", relation: "serves" }] }),
    ).toEqual([
      { kind: "link", from: "g", relation: "serves", to: "v2" },
      { kind: "link", from: "g", relation: "serves", to: "v1", remove: true },
    ]);
  });

  it("moves a Goal from its identity statement to under a Goal, as a sub-goal (focus plan G2)", () => {
    const before = form("Goal", { parent: "v1" });
    const after = form("Goal", { parent: "goal-half" });
    expect(
      relationshipWrites("Goal", "g", after, { values: before, edges: [{ subjectId: "v1", relation: "serves" }] }),
    ).toEqual([
      { kind: "link", from: "g", relation: "serves", to: "goal-half" },
      { kind: "link", from: "g", relation: "serves", to: "v1", remove: true },
    ]);
  });

  it("leaves a Goal's statement alone when the form didn't change it", () => {
    const values = form("Goal", { parent: "v1" });
    expect(
      relationshipWrites("Goal", "g", values, { values, edges: [{ subjectId: "v1", relation: "serves" }] }),
    ).toEqual([]);
  });

  it("links a Habit's ticked parents and unlinks an unticked one", () => {
    const before = form("Habit", { parent: "goal-a", parents: ["goal-a", "value-b"] });
    const after = form("Habit", { parent: "goal-a", parents: ["goal-a", "goal-c"] });
    const edges = [
      { subjectId: "goal-a", relation: "serves" as const },
      { subjectId: "value-b", relation: "serves" as const },
    ];
    expect(relationshipWrites("Habit", "h", after, { values: before, edges })).toEqual([
      { kind: "link", from: "h", relation: "serves", to: "goal-c" },
      { kind: "link", from: "h", relation: "serves", to: "value-b", remove: true },
    ]);
  });

  it("makes the same writes for a new item, less the parent its create already linked", () => {
    const habit = form("Habit", { parent: "goal-a", parents: ["goal-a", "goal-c"] });
    expect(relationshipWrites("Habit", "h", habit, null, "goal-a")).toEqual([
      { kind: "link", from: "h", relation: "serves", to: "goal-c" },
    ]);
    const appointment = form("Appointment", { attrs: { attendees: "ann" } });
    expect(relationshipWrites("Appointment", "appt", appointment, null)).toEqual([
      { kind: "involve", subject: "appt", person: "ann", role: "attendee" },
    ]);
    const commitment = form("Commitment", { person: "sam" });
    expect(relationshipWrites("Commitment", "c", commitment, null)).toEqual([
      { kind: "involve", subject: "c", person: "sam", role: "involves" },
    ]);
  });
});

describe("applyRelationshipWrites", () => {
  it("sends each write in order", async () => {
    const calls: string[] = [];
    const client = {
      link: vi.fn(async (from: string, relation: string, to: string, remove?: boolean) => {
        calls.push(`link ${from} ${relation} ${to}${remove ? " remove" : ""}`);
      }),
      involve: vi.fn(async (subject: string, person: string, role: string, remove?: boolean) => {
        calls.push(`involve ${subject} ${person} ${role}${remove ? " remove" : ""}`);
      }),
    };
    await applyRelationshipWrites(
      [
        { kind: "link", from: "g", relation: "serves", to: "v2" },
        { kind: "involve", subject: "a", person: "p", role: "attendee", remove: true },
      ],
      client,
    );
    expect(calls).toEqual(["link g serves v2", "involve a p attendee remove"]);
  });
});
