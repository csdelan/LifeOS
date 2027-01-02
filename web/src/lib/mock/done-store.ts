/** The mock's half of what was done (CAP-7): logged things are `activity` events, with their items beside them. */
import type { DoneCorrection, DoneEntry, DoneItem } from "@/lib/features/done/types";
import { homeInstant, localDateFromTimestamp, nowIso, todayIso } from "@/lib/dates";
import { byRef, emit, getState, newId } from "@/lib/mock/store";

interface Logged {
  id: string;
  title: string;
  doneAt: string;
  about: string[];
}

let logged: Logged[] = [];

function written(entry: DoneCorrection): Omit<Logged, "id"> {
  if (entry.on > todayIso()) throw new Error(`${entry.on} hasn't come yet.`);
  return {
    title: entry.text.trim(),
    doneAt: entry.on === todayIso() ? nowIso() : new Date(homeInstant(entry.on, "12:00")).toISOString(),
    about: entry.about.flatMap((ref) => byRef(ref)?.id ?? []),
  };
}

/** `POST /api/done`. */
export function mockLogDone(entry: DoneEntry) {
  if (logged.some((l) => l.id === entry.requestId)) return;
  logged = [{ id: entry.requestId || newId(), ...written(entry) }, ...logged];
  emit();
}

/** `POST /api/done/{id}`. */
export function mockCorrectDone(id: string, entry: DoneCorrection) {
  const next = written(entry);
  logged = logged.map((l) => (l.id === id ? { id, ...next } : l));
  emit();
}

/** `POST /api/done/{id}/delete`. */
export function mockRemoveDone(id: string) {
  logged = logged.filter((l) => l.id !== id);
  emit();
}

/** `GET /api/done`: the logged things and the Tasks that are Completed now, newest first. */
export function mockDone(from: string, to: string): DoneItem[] {
  const s = getState();
  const row = (id: string, kind: DoneItem["kind"], title: string, doneAt: string, about: string[] = []): DoneItem => ({
    id,
    kind,
    title,
    doneAt,
    day: localDateFromTimestamp(doneAt),
    about: about.flatMap((ref) => {
      const item = byRef(ref);
      return item ? [{ id: item.id, type: item.type, title: item.title }] : [];
    }),
    via: null,
  });
  const tasks = s.subjects
    .filter((t) => t.type === "Task" && !t.archived && t.status === "Completed")
    .flatMap((t) => {
      const at = (s.history[t.id] ?? [])
        .filter((h) => h.status === "Completed")
        .map((h) => h.occurredAt)
        .sort()
        .at(-1);
      return at ? [row(t.id, "task", t.title, at)] : [];
    });
  return [...logged.map((l) => row(l.id, "logged", l.title, l.doneAt, l.about)), ...tasks]
    .filter((d) => d.day >= from && d.day <= to)
    .sort((a, b) => b.doneAt.localeCompare(a.doneAt));
}
