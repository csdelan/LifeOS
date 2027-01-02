# Pilot UI & Workflow Requirements

The tracked source of truth for what the pilot's UI should let a user *do*, and how
each of those needs maps onto the Life Kernel ontology. Every requirement has a stable
ID so it can be referenced from chat, commits, and the kernel backlog without being
re-litigated.

## How we work

Two roles, one document:

- **Workflow / UI (Chris)** — describes what a human user wants to do: the goal, the
  steps, the UI expectations. Owns the **Workflow** half of each requirement.
- **Ontology / schema (Claude)** — maps each requirement onto subjects, events,
  relations, and attributes; names the schema/verb cost and the user-facing
  consequences. Owns the **Ontology fit** half.

### Guiding tenet: the UI model is not the storage model

The most intuitive user workflow and the most efficient database representation will
**frequently diverge**, and that is expected — not a smell to be engineered away. The
**application layer translates** between them. So an "Ontology fit" entry is allowed to
say *"the UI presents X, the app layer stores Y and reconstructs X on read."* The user
should never be made to think in storage terms to get their workflow, and the store
should never be bent out of shape to mirror a screen. When the two pull apart, the
translation lives in the application layer, and the requirement records both sides.

That being said, the ontology may need to evolve as well.  Do not try to FORCE a user
workflow requirement into an ontology that does not easily support it.  If needed,
evolve the ontology in a careful, future proof way.  

> THIS IS THE MAIN PURPOSE OF THE PILOT: 
> To Prove out and evolve the Ontology to real user workflows.


### Anatomy of a requirement

```
### <ID> — <title>
Horizon:    <Pilot | Pilot phase 2 | Production | Someday Maybe>
Definition: <drafting | active>
Build:      <unmapped | mapped | needs-kernel | building | built>

**Workflow (Chris):**
- Goal / job-to-be-done, steps, UI expectations.

**Ontology fit (Claude):**
- Maps to: subjects / events / relations / attributes.
- Kernel delta: verbs, migrations, projections — or "none".
- Implications & constraints: what the model forces or forbids the user.
- Open decisions: unresolved forks.
```

**ID scheme** — area prefix + number, tracking the locked five-screen map so related
requirements cluster and the ID says where it lives:

| Prefix | Area |
|---|---|
| `CAP-` | Capture capability |
| `INBOX-` | Inbox / triage |
| `BROWSE-` | Browse (type → list → detail navigator) |
| `TODAY-` | Today (due / overdue / recurring) |
| `REVIEW-` | Review (diagnostics, the manual coach) |
| `JOURNAL-` | Journal & Timeline |
| `DASHBOARD-` | Dashboard view |
| `TASKS-` | Tasks working view |
| `CAL-` | Calendar / Appointments |
| `REWARD-` | Rewards: currencies, redeeming, reward history, life-domain progression |
| `FOOD-` | Food Log: food entries, fasts, diet XP |
| `ACTIVITY-` | Activity: Oura steps, exercise, sleep and readiness, activity XP, tags |
| `COVER-` | Cover images: Unsplash photos on identity statements, goals and projects |
| `HOME-` | Home environment: spaces, ratings, the Home Score |
| `MEASURE-` | Measurements: weight, body measurements, lab results, charts beside Oura |
| `CHECKLIST-` | Checklists: reusable procedures, run alone or inside reviews |
| `OPS-` | Operations: backups and restores of the life record |
| `AGENT-` | AI agents: reading LifeOS, writing to it, and working jobs Chris assigns |
| `NAV-` | Navigation shell |
| `GEN-` | Cross-cutting conventions **and** per-subject-type object specs (Goals, Projects, Tasks, Identity Statements, Commitments, Decisions, Problems, People, Vision, …) |

> Organization note: `GEN-` has become a grab-bag of two different things — cross-cutting UI
> conventions (GEN-1 Tags, GEN-4/5/6/7) and per-type object specs (GEN-8..16). A future tidy
> could split the object specs into their own `OBJ-` prefix; deferred to avoid renumbering
> live references.

**Three status fields, each answering one question.** Nothing here is ever "final" — this
is a living spec, iterated as Pilot use reveals better behavior. The old single `Status`
tried to be two things at once; these split it so no field has to mean "finished".

**Definition** — *is the thinking settled enough to act?* (Chris's axis)
- `drafting` — Chris is still shaping it; Claude holds off, the Ontology fit stays _pending_.
- `active` — settled enough to map / build against **now**. *Not* frozen: an `active`
  requirement stays open to iteration forever. This is the resting state — there is no
  terminal "done".

**Build** — *where is the implementation?* (Claude's axis; may move **backward** when a
requirement changes)
- `unmapped` → `mapped` (fits existing kernel, no change) → `needs-kernel` (requires a
  schema / verb change; see backlog) → `building` → `built` (live in the Pilot — which is
  not "finished forever" either).

So "shipped but still evolving" is `Definition: active` + `Build: built`, and reworking it
drops Build back toward `mapped` while Definition stays `active`.

**Handoff rule:** Claude does not write an Ontology fit until Chris moves a requirement's
**Definition** off `drafting`. Give the fullest workflow picture first — no jumping into
solution space before it has settled.

**High Level Context Rule:** Whenever you process new changes in a requirement, you need to do a quick assessment of whether your entire ontology solution still works with no alterations. Since this is an iterative process, and the UI set and solution sets are interweaving, new or modified requirements added on CAN, and sometimes WILL require adjustments in previous decisions.

**Horizon** — which milestone a requirement belongs to, not its urgency:

| Value | Meaning |
|---|---|
| `Pilot` | In scope for the current throwaway pilot. |
| `Pilot phase 2` | A later pilot iteration — still throwaway, not the first cut. |
| `Production` | For the eventual real system, beyond the pilot. |
| `Someday Maybe` | Unscheduled; captured so it isn't lost (GTD someday/maybe). |

**Other Vocabulary**
An `item` is any trackable thing, including any subject or event.
An `identity statement` is aka `Value`.  I am using this concept as a statement in the typical form of "I am the type of person who Does XYZ in ABC situation." rather than a single word value like `honesty`.


## Visual references

Wireframes and spatial layout live in the published artifacts, not in this markdown —
these are the canonical picture; this doc is the traceable requirement list beside them.

- **Pilot Screen Map** — the 23 capabilities across 5 screens + capture bar, wireframed,
  each traced to its reads/writes:
  https://claude.ai/code/artifact/d4302007-1eda-4a3d-b6e6-a7d704d40306
- **Pilot Capability List** — the locked short-term scope (A–F productivity loop +
  "see & trust" band), 23 capabilities tagged Ready/Build/Deferred:
  https://claude.ai/code/artifact/5423121a-9951-4a1a-89b9-2b6b809fbec9
- **Life Kernel Use-Case Map** (mechanics layer) — low-level use cases → ontology
  mechanics → `bsk` verb → coverage:
  https://claude.ai/code/artifact/9b8f4c97-369b-4b8d-9e94-11341edf1705
- **What BlueSkies Does For You** (human/brochure layer) — jargon-free promises tracing
  down to the mechanics IDs:
  https://claude.ai/code/artifact/a650b1e8-3000-45e3-92ed-2a6245f52fdd

---

## Requirements


### GEN-0 — LifeOS is a prioritization command center, not a second brain
Horizon:    Pilot
Definition: active
Build:      mapped

**Workflow (Chris):**
- LifeOS is primarily a command center for prioritizing my life. Its most important job is
  helping me decide what deserves my attention and effort now.
- It also helps me organize the parts of my life that make those priorities meaningful,
  including my vision, identity statements, Goals, Projects, Tasks, Commitments, and Habits.
- LifeOS is explicitly not intended to be a second brain or a general-purpose repository
  for everything I know. That will be a separate system.
- The Pilot should be optimized for rapid development in WinForms and for proving whether
  the workflows and ontology survive real daily use. Pilot phase 2 remains WinForms but
  expands into richer workflows. Production will probably be web-centric and place much
  greater emphasis on polish, aesthetics, accessibility, and fit for long-term use.
- The long-term direction is for AI to understand my life in real time and guide me toward
  the highest-return areas of focus. The Pilot must still be useful before that intelligence
  exists, so I need to be able to manage priorities myself.
- The most important product-level success test for the Pilot is whether I feel compelled
  to use it. Feature completeness does not validate the Pilot if I do not voluntarily make
  it part of my daily routine.

**Ontology fit (Claude):**
- No direct schema mapping — this is **product intent that shapes priorities**, worth
  recording as an ontology *boundary*: "prioritization command center, not a second brain"
  means the **alignment graph (`serves` / `results_in`) + diagnostics are the core**, and
  general knowledge storage is explicitly **out of scope**. That bounds what Tags, captures,
  and references are for — attention management, not a knowledge base.
- Kernel delta: none.
- Implications: when a later requirement pulls toward general-purpose note/knowledge
  storage, this is the line to check it against.


### NAV-1 — The Pilot uses persistent top-tab navigation and opens on Dashboard
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Use a persistent top tab strip as the primary navigation model for the WinForms Pilot.
- The initial top-level destinations are **Dashboard**, **Inbox**, **Browse**, **Vision**,
  **Reviews**, **People / Agents**, and **Areas**.
- Also provide dedicated navigation destinations for **Goals**, **Projects**, **Tasks**, and
  **Habits**. These may participate in the same top-tab navigation while the Pilot reveals
  whether grouping is needed to keep the strip manageable.
- Use this provisional common-work-first order: **Dashboard**, **Inbox**, **Tasks**,
  **Projects**, **Goals**, **Habits**, **Reviews**, **Vision**, **Browse**, **Areas**, and
  **People / Agents**. The order may be refined through Pilot use.
- When the available width is insufficient, wrap the tabs onto additional rows while
  preserving their left-to-right sequence. Do not replace them with horizontal scrolling or
  an overflow menu in the Pilot.
- Goals, Projects, Tasks, and Habits should also be available as preset Browse filters. The
  dedicated destinations and Browse presets are two ways to reach the same underlying
  objects, not separate copies or separate management workflows.
- Keep the top tabs visible while navigating and show one primary destination in the main
  content region at a time.
- Each dedicated tab should remember its own active filters, sorting, and selected item when
  I switch away and return. Persist that view state across application restarts.
- Open on Dashboard every time LifeOS starts. Do not restore the last-opened destination in
  place of Dashboard.
- Opening an item from Dashboard, a dedicated destination, Vision, or another summary should
  take me to its normal detail view and preserve a clear path back to the source context.
- Global and contextual object-creation forms should open as modal dialogs over the current
  main screen. Save or Cancel closes the dialog and returns me to the invoking screen.
- Ordinary browsing, read-only detail, and explicit editing should remain within the main
  application window following BROWSE-2 rather than opening a new window for every item.
- If I switch tabs while the current screen has unsaved edits, prompt me to **Save**,
  **Discard**, or **Stay**. Save should complete validation before navigation; a failed save
  or Stay should leave me on the current editor with my values preserved.
- Do not add Back or Forward navigation-history buttons to either WinForms phase. That
  behavior belongs to Production under NAV-2.
- The independent quick-capture and voice-capture windows are exceptions governed by CAP-1
  and CAP-2; they must retain their previously defined system-wide behavior.

**Ontology fit (Claude):**
- Maps to: **pure app shell — no ontology mapping.** Tab strip, tab order, open-on-Dashboard,
  per-tab remembered filters / sort / selection, modal create dialogs, and the unsaved-edit
  prompt are all app concerns. The dedicated Goals / Projects / Tasks / Habits tabs and their
  Browse presets are the **same subjects seen through different filtered reads** — one source,
  many views (the "many readers" principle), not separate stores.
- Kernel delta: none. Per-tab view state is app-local (like BROWSE-2's remembered filters).
- Implications: a dedicated tab and its Browse preset must never diverge — both are reads over
  the same subjects.
- Open decisions: none blocking (pure UI).


### NAV-2 — Production supports Back and Forward navigation history
Horizon:    Production
Definition: active
Build:      mapped

**Workflow (Chris):**
- Production should provide Back and Forward controls for moving through recently viewed
  screens and objects.
- Navigation history should restore the prior destination and enough view context to remain
  useful, including the selected item and applicable filters or scroll position.
- Moving Back or Forward must not create duplicate objects, repeat commands, or silently
  discard unsaved edits.
- This is a Production goal and is not required in the Pilot or Pilot phase 2 WinForms UI.

**Ontology fit (Claude):**
- Maps to: **pure app-side** navigation history (Back / Forward). No ontology involvement;
  restoring a prior destination + view context is app state.
- Kernel delta: none. Production horizon.
- Implications: "must not duplicate objects or repeat commands" is an app guarantee — history
  navigation only re-reads, never re-writes.
- Open decisions: none blocking.


### DASHBOARD-1 — The opening screen is a daily prioritization command center
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- On opening LifeOS, I want to understand what deserves my attention within roughly 30
  seconds. Starting in Pilot phase 2, this includes my current Primary focus and my top one
  to three objectives for the day.
- The opening screen should contain Active Goals and Projects, suggested next actions,
  due and overdue Tasks, an Inbox summary, and the Habits I should focus on today.
- In Pilot phase 2, my Primary focus and today's objectives should be visually dominant.
  Counts, navigation, history, and general reference information should not compete with
  them for attention.
- The Inbox should appear only as a compact summary and entry point. The full Inbox and its
  triage actions belong on the separate Inbox screen.
- Active Goals and Projects, suggested next actions, due and overdue Tasks, and today's
  Habits should also appear as compact summaries rather than full management screens.
- Today's Habit summary should show each applicable occurrence's current state and provide
  the one-click followed / not followed / partial-credit action defined by GEN-3 without
  requiring me to open the full Habit detail screen.
- Each summary should provide an obvious path to the corresponding focused screen or
  filtered list. The Dashboard should not duplicate every object editor.
- Each empty state should distinguish a genuinely clear category, such as having no
  overdue Tasks, from information that failed to load or is not configured yet.
- In Pilot phase 2, the Dashboard should provide an obvious path into the appropriate
  review or planning session where I can set or revise the manually controlled parts of my
  plan. Inline editing on the Dashboard is not required.
- The Active Goals and Projects summary should use a combination of items connected to my
  Primary focus, items I have manually pinned, recent activity, and system prioritization.
  The exact weighting is expected to improve through use.
- Future AI agents should be able to apply broader context and real intelligence to which
  Goals and Projects deserve attention, without changing the basic Dashboard workflow.
- Due and overdue Tasks or Commitments should appear in their own clearly labeled section,
  separate from next actions associated with my current focus. Both sections deserve strong
  visual emphasis; one must not hide the other.
- Dashboard is always the default opening view, following NAV-1. The app should not replace
  it with the last-opened screen on startup.

**Ontology fit (Claude):**
- Maps to: **almost entirely reads / projections** composed from things mapped elsewhere —
  Active Goals & Projects (status + focus), suggested next actions (the diagnostics / derived
  layer + TODAY-2), due / overdue Tasks (the TASKS-1 projection), Inbox summary (a `v_inbox`
  count), today's Habits (the Habit occurrence projection, GEN-3), and Primary focus +
  objectives (D6). One-click Habit recording writes an adherence event (GEN-3).
- Kernel delta: none structural of its own — rides D6 (focus / objectives), GEN-3 (habits),
  TASKS-1, and INBOX-1. The only new bit is a **`pinned` flag** for manually-pinned Goals /
  Projects — a small boolean attribute.
- Implications: the Dashboard stores essentially nothing; it composes reads. "Genuinely clear
  vs failed-to-load" empty states are app-side.
- Open decisions: `pinned` as a simple per-item boolean attribute (recommended).


### TODAY-1 — I want to set a Primary focus and one to three objectives for today
Horizon:    Pilot phase 2
Definition: active
Build:      needs-kernel

**Workflow (Chris):**
- Each day can have one prominent **Primary focus** and between one and three **objectives**.
- These should be the first things I see when orienting myself in LifeOS.
- Primary focus represents where I intend to invest most of my mental energy. Examples
  include finishing a home-improvement project, finishing a BlueSkies development release,
  or improving my overall health.
- Primary focus and daily objectives should be flexible: each may select an existing Area
  of Focus or Goal, or may be entered as free text when no existing item is the right fit.
- Choosing an existing item should be quick and searchable, while the free-text path should
  not force me to create a permanent Goal or Area merely to plan today.
- Primary focus persists for an arbitrary length of time until I deliberately change it. It
  does not expire or reset merely because a new day, week, or month begins.
- I expect to set or change Primary focus and daily objectives mainly during daily, weekly,
  or monthly review and planning sessions, when I assess priorities and plan upcoming Goals,
  Projects, and Tasks.
- During Pilot phase 2 I need to manage them manually. Later recommendations may propose
  or pre-populate them, but I must remain able to override the plan.
- Daily objectives express the outcomes or areas of emphasis for the day. They should not
  automatically be treated as the same thing as every Task that happens to be due today.
- The UI should allow the Primary focus to be set, replaced, or cleared and objectives to
  be added, reordered, replaced, or removed.
- The normal UI should enforce a maximum of three active objectives. It should not silently
  discard an existing objective if a fourth is proposed.
- The UI should clearly distinguish priorities I selected from suggestions made by the
  system or a future AI.
- At the end of the day, each unfinished objective should be flagged into the Inbox for
  manual triage so it cannot be silently ignored. It should not automatically remain on the
  next day's plan.
- Objective scoring or outcomes such as achieved, partial, missed, or abandoned are extra
  credit rather than part of the initial workflow. Their definition is deferred until the
  daily-review workflow has been exercised.

**Ontology fit (Claude):**
- Maps to (D6): **Monthly focus + Weekly focus** = two persistent **Goal pointers**, each set
  in its review; record each change as an event so history falls out of the append-only log.
  **Daily objectives** = an **optional, ephemeral** per-day list (free text or a pointer to a
  Task / Goal) — *not* subjects, and not necessarily in the kernel at all (no history needed);
  the only durable write is that **unfinished objectives become Inbox items** (the triage
  marker) at day's end.
- Kernel delta (needs-kernel): a home for the **current Monthly / Weekly focus** (a Goal
  pointer with change history) — cleanest as `focus-set` events (current = latest) or a
  lightweight **Season** (the D6 alignment note). Daily objectives can stay app-local.
- Implications: the "weekly advances monthly" alignment is **read from the `serves` /
  `results_in` Goal graph** (D6), not stored. Max-3-objectives is an app rule.
- Open decisions: focus stored as events vs a Season vs a setting; **reconcile TODAY-1's
  free-text / set-on-the-Today-screen bullets** with the resolved "Goal-linked, review-set"
  model.

**Update (2026-11-17 — planned, [focus plan](focus-plan.md)):** until now Focus picked the
Active Goal with the nearest target date, and the review's *Keep focus* switch saved a flag
nothing read. G1 makes the Primary focus a Goal you choose in the daily or weekly review, kept as
events until you change it, with the date rule as a labelled suggestion when none is chosen. The
open decisions above are settled there: events, not a Season or a setting, and Goal-linked, not
free text. Daily objectives stay later.

**Update (2026-11-17 — built, [focus plan](focus-plan.md) G1):** turning *Keep focus* off in a
daily or weekly review offers the Active Goals and *No focus*; saving makes the Goal the
Primary focus until a review changes it. Focus says "Chosen in your weekly review, Sun Nov 22."
or, with none chosen or the chosen Goal ended, "Suggested: the Active Goal with the nearest target
date.", and says when a chosen focus has ended. `bsk focus` sets it too, and `life_snapshot`
shows it.

**Update (2027-01-02 — daily objectives, on the desktop strip):** Chris finds the day's objectives more
important than the focus list, which can fall into a collapsed section he opens when he wants it.
- Up to three Tasks are starred for today, in the focus list, by searching open Tasks, or by naming a
  new one (planned for today). They lead the strip's panel, the strip counts how many are done, and the
  focus list is folded under them. A fourth is refused in words.
- A star is the day's, not the Task's: nothing on the Task changes, and a new day starts with none.
  A finished objective stays, done; one parked, cancelled or archived makes room.
- From 10 AM Windows asks once if none is picked, until 5 PM. The strip's Settings change the hour or
  turn it off, per computer.
- Kept as `day_objectives` events, the newest per day (`v_day_objectives`, migration 0082), so each
  computer shows the same ones. `GET` and `POST /api/focus/today`.
- This differs from the workflow above: an unfinished objective drops off quietly overnight and isn't
  flagged into the Inbox, and an objective is a Task, not a Goal, an Area or free text. Reordering and
  the web's Focus page aren't built.

**Update (2026-11-17 — built, [focus plan](focus-plan.md) G2):** the Focus card lists the focus
Goal's Active sub-goals and their target dates as its milestones, and its projects are the
Active Projects that result in the focus or in any of its Active sub-goals, nearest date first.


### TODAY-2 — Today's priorities combine manual planning with explainable suggestions
Horizon:    Pilot
Definition: drafting
Build:      unmapped

**Workflow (Chris):**
- The Pilot should combine priorities I manage myself with useful system suggestions.
- The long-term goal is for AI to understand my life in real time and recommend the
  highest-return things for me to focus on.
- Suggestions should draw attention to valuable action without taking control away from me.
- The UI should visually separate **My plan** from **Suggested next actions** while keeping
  both available from the same command-center screen.
- For the Pilot, suggested next actions should include anything due and the identified next
  action for an active Project or Goal. In Pilot phase 2, Primary focus should help determine
  which of those Project or Goal actions are most relevant.
- Due and overdue Tasks or Commitments should be presented separately from focus-aligned
  next actions. Both categories should be highlighted rather than allowing focus-aligned
  recommendations to obscure an urgent obligation, or vice versa.
- A suggestion should offer a direct next step appropriate to its type, such as opening the
  item, accepting it into today's plan, scheduling it, or dismissing it.
- Each suggestion should show a concise reason, such as overdue, serves the Primary Goal,
  commitment at risk, or neglected Project. More detailed explanation can be available on
  demand without overwhelming the main screen.
- My manual order and overrides win for the current day. The system may warn me about a
  conflict or risk, but it should not silently reorder my declared objectives.
- Open decision: whether accepting a suggested next action normally makes it one of today's
  objectives, leaves it as a separate recommended action, or depends on the suggestion.

**Ontology fit (Claude):**
- pending


### BROWSE-1 — I want an object graph view similar to Obsidian
Horizon:    Production
Definition: drafting
Build:      building

**Update (2026-09-20 — Production fast-tracked):** an Obsidian-style **Map** view shipped in the
Production web UI against mock data — an alignment outline (tree over `serves` / `results_in`)
plus a graph view, with a distinct node shell per subject type, Pilot-style relationship/type
filters, and click-to-open detail. Build moves `unmapped → building`. Definition stays
`drafting` (still Chris's to settle — the shipped prototype can inform it, and the "orphans
only / omit orphans" filter is not yet confirmed built), so the Ontology fit remains pending
per the handoff rule.

**Update (2026-10-24 — Show filter):** the Map (outline and graph) hides finished work by
default. A **Show** dropdown offers **Open** (default: a finished item is hidden with
everything under it), **Open + done steps** (also a finished item directly under an open
parent, greyed) and **All**. A finished item stays, greyed, while open work sits under it, and
the selected item stays whatever its status. "Finished" is the terminal-status set (D7). A
"N finished hidden" note sits beside the dropdown, and the choice is remembered with the Map's
other view settings.

**Workflow (Chris):**
- Object graph very similar to obsidian
- Filters to show orphans only, or omit orphans.
- Filter for "Area", or only certain types.
- Clicking on any node opens up the detail editor for that subject.
- Completed work hidden by default, at least when its parent is completed (completed children
  can still show), through a status filter dropdown — just show what's relevant (2026-10-24).

**Ontology fit (Claude):**
- pending


### BROWSE-2 — Browse uses filters, a context-sensitive item list, and read-only detail
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-29 — New only where it makes something):** Chris's LifeOS task "New
button on some browse subpages (in upper right) is generic": "There is no point to have
another 'New' button… if it does not specifically default to that specific subject type."
The header's New now shows on a type New can make ("New Decision") and on All types (a
plain New, any type). Seasons, Constraints and Rewards, which New doesn't make, get none.

**Update (2026-10-29 — every column sorts):** Chris's LifeOS task "Tag columns should be
sortable too": "Other columns like status are sortable, so why not tags?" Tags now sorts
from its header, by the tags as the column shows them, untagged items last either way. Type
(on All types) sorts too, in the type list's order (Identity Statement, Goal, Project,
Task…), as Status runs in the type's own order. The narrow list's sort menu offers Title and
the columns shown.

**Workflow (Chris):**
- Use a three-pane Browse layout: a generalized filter pane, an item list, and a selected-
  item detail pane.
- Object type should be one filter within the filter pane rather than the pane being only a
  fixed list of types. The design should allow additional filters to be added as the Pilot
  reveals what is useful.
- The item-list columns should change according to what is being viewed rather than forcing
  every kind of item into one column set.
- For workflow objects such as Goals, Projects, Tasks, and other subjects, the list should
  initially support Title, Status, Due date, Area, and Tags where those fields apply.
- When viewing Events, show event-appropriate fields instead of empty or irrelevant workflow-
  object columns.
- The initial Pilot filters and sorting choices should include Status, Due date, Entered
  date, Area, and Title where applicable.
- Combine different filter categories with AND. For example, `Status = Active` and
  `Area = Trading` should return items satisfying both categories.
- When multiple values are selected inside one category, combine those values with OR. For
  example, selecting two Areas should return items in either selected Area while still
  respecting the other active filter categories.
- Apply filter changes immediately as I make them; do not require a separate Apply action.
- Remember the active Browse filters when I leave and return, and restore them after LifeOS
  restarts.
- Global object creation follows GEN-6. After creation, show and select the new object in
  Browse only when it matches the active filters; otherwise preserve the filtered results
  and confirm creation without changing the filters.
- Treat the initial columns, filters, and sorting choices as a starting point that can be
  refined iteratively during Pilot use.
- Selecting an item should show it in read-only mode first. Editing must be an explicit
  opt-in action rather than making every selection immediately editable.
- The detail pane should show an Edit action only when the selected item is editable.
- Edit mode should provide explicit Save and Cancel actions. Do not save automatically as
  individual fields change.
- The status, the dates, the area and a Task's priority change without Edit: each is a click and
  a pick, saved at once (2027-01-01: "this takes 4-5 clicks to set a date. Editing a date or
  status should not require 'edit' mode, as these are just quick, frequent changes"). Edit stays
  for what is typed and for what is saved as a set (the repeat, the bounty, the parents).
- If I try to select another item, leave Browse, or close the window while edits are unsaved,
  prompt me to **Save**, **Discard**, or **Cancel** the navigation.
- Saving should return the detail pane to read-only mode and refresh the item list with any
  changed display fields. Cancelling should discard the unsaved changes and return to the
  prior read-only values.
- When no item is selected, the detail pane should show a neutral empty state rather than a
  stale previously selected item's content.
- Organize the detail pane into clear sections or tabs for **Overview**, **Relationships**,
  **Tags**, **Journal**, and **History** where those sections apply to the selected item.
- Keep Tags and Relationships visually separate according to GEN-1. Journal and History
  should follow JOURNAL-1 and GEN-4 respectively rather than introducing Browse-specific
  versions of those interactions.

**Ontology fit (Claude):**
- Maps to: almost entirely **reads** over the existing `v_subject` / `v_event` /
  `v_subject_relation` views, plus the new Tag (GEN-1) and Area (GEN-2) dimensions. Filters
  (Status, Due, Entered, Area, Tags, Title) are query predicates; the tenet — **AND across
  categories, OR within a category** — is straightforward SQL.
- Context-sensitive columns = different projections for subjects vs events (a subject list
  shows Title / Status / Due / Area / Tags; an event list shows event-appropriate fields).
- Edit mode (read-only-first, explicit Save / Cancel) writes through `bsk`: the title via
  `bsk rename` (a first-class column, so not settable through `bsk set`; the URN is left
  unchanged, so a rename never breaks a link), other attribute changes via `bsk set`, and
  status via `state_change`. Renaming a reuse-by-title type (e.g. a Problem) onto an existing
  title is rejected. The dirty-nav prompt is pure app state.
- Kernel delta: none beyond Tags (GEN-1) and Area (GEN-2); the detail sections (Overview /
  Relationships / Tags / Journal / History) each read an existing edge / event source.
- Open decisions: none blocking — this rides on GEN-1 and GEN-2 landing.
- Web (2026-10-27): `/browse`, after Map in the side navigation. The filter pane lists every
  type with its count (All types first; every type New can make even at zero), then Status,
  Due date, Entered, Area and Tags (each offering only what the type's items hold, with
  counts) and Include archived; on a phone the type is a menu and the filters a sheet. Picked
  values combine OR within a category and AND across; one the current type doesn't offer is
  ignored. The list's columns follow the type (Status when it has statuses; Due, Area and
  Tags when its items carry them; Type across all types; Entered always), as a grid with
  sortable headers when the list is wide and stacked rows when it's narrow. Sorts: Title,
  Status (in the type's own order), Due date, Entered, Area. The type, the open item and the
  filters are remembered across visits. The detail is the shared `SubjectDetail` (read-only
  first, Edit / Save / Cancel, unsaved-edit prompt). New makes the type looked at and selects
  the new item when the filters show it, else confirms it without changing them. An open item
  the filters hide says so, with Show it. Opening an item from another (a series and its
  repetitions) switches to its type, as the Pilot does. Events are not listed yet. Reads only
  `GET /api/subjects`; no API or kernel change.
- Search box (web, 2026-10-27): the command palette now searches every subject, archived ones
  too (it used to look only at the first 20). Each word typed must appear in the title, type,
  URN, Area or tags, in any order; titles starting with it come first, archived items last;
  the best 50 show. Identity Statements, Goals, Projects and Tasks open on the Map as before;
  every other type opens in Browse on its type.
- Quick fields (web, 2027-01-01): while the item isn't being edited, its status and its date are
  controls in the header, and its status, area, priority and Dates are on the Overview
  (`quick-fields.tsx`, `isQuickField`). A date opens a month with Today, Tomorrow, Next week and
  Clear; a typed one waits for Enter or Set, since the browser reports half-typed years and every
  change stays in the log. Closing an item offers Undo for ten seconds. Undo puts the status back,
  so what it paid is reversed, but a stopped timer stays stopped and a repetition already made
  stays; stopping a repeating Task offers none, since starting it again counts from today.
  Established still asks first, and a Goal made Active with no target date asks for one. A
  repeat's own dates (Repeats from, a Habit's start and end) stay in Edit with the pattern. Chris
  weighed removing Edit altogether and kept it: text that saves itself has no Cancel, and a half
  set repeat would re-date the open repetition. Save writes only what was changed in the form, so
  a status or title changed meanwhile (the timer, an agent) isn't put back.
- Overview layout (web, 2026-11-15): the detail's Overview is in titled groups. Free text
  (description, statement, notes) comes first as prose, left out while empty until Edit; then
  Details (status first, area last), Dates (When for an Appointment) and a Habit's loop, each a
  card of label and value with the label in a column of its own once the panel is about 24rem
  wide, above the value when narrower. The detail cards sit side by side when the panel is wider
  still. Then Establishing and Streak (a Habit), Bounty, and Repeats near the end: a repeating
  Task's pattern, its start, how it has gone and its repetitions in one card (a Habit's is
  Schedule; an Appointment's holds Make occurrences, which had sat in the header). Edit uses the
  same groups with the inputs in them; a hint or the required mark shows only while editing, and
  Stop repeating, Repeat again and Mark missed wait until the edit is saved. The ID and Archive
  close the tab. Relationships uses the same cards. Each group's title names it as a region.
- Section colours (web, 2026-11-15): every card on every page, and every group on a detail, is
  coloured by what it holds, so it stands out against the page in the dark and its colour says
  something. Chris chose this from five looks (a lighter surface, a teal tint, a teal line along
  the top, a teal bar down the left, and colour by section). Each card has a light tint, an edge
  and a line along its top in its colour, and a detail's group puts its icon on a tile of it.
  Teal is the item and its purpose (Details, Goals, the primary focus, and any card with no other
  colour); blue when things happen and how they connect (Dates, appointments, Parents and
  Children, the Timer, Environment); amber rewards and money (Bounty, the wallet's spendable
  currencies, treats, the ledger); violet what repeats and reflection (Repeats, reviews,
  exception days); green health and growth (a Habit's loop, Establishing, habits, food,
  measurements, Character, the XP currencies, savings goals); ember what needs attention
  (Streak, the Inbox, Due & overdue); rose people. The Activity page's cards keep their own
  colours. The dark theme's red is lighter, so small red text on its tint still reads at 4.5:1
  on a tinted card.



### GEN-1 — I want tags as a ubiquitous classification mechanism
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Everything created by hand should be taggable. From notes to first class objects like decisions or projects.
- Do not include tagging in the "capture" popup UI, but I should be able to add/remove tags during inbox triage.
- Tag scope is universal. As long as a tag is currently added to at least 1 item, it is part of the tag universe.
- Use tag autocomplete control, for easy add/delete of tags.
- Tags are separate from relations.  They are a flexible classification scheme, not a relation scheme.  So any user interface needs to separate out these 2 things clearly "Relate to" vs "Tag" so that the user understands they are separate.

**Ontology fit (Claude):**
- Maps to: a **new tag primitive**, deliberately separate from `subject_relation`. The
  kernel has no general tags today — the closest is the `attributes.focus` string the
  Season/neglect logic already treats as a life-area tag (see GEN-2). Tags attach to *items*
  (subjects *and* events), so a raw capture can be tagged before it's ever a subject.
- Kernel delta (needs-kernel): a tag store (a normalized `item_tag` table is cheapest for
  the "tag universe" + autocomplete, vs a `tags` array per row), a `bsk tag <item> +x -y`
  verb kept distinct from `bsk relate` / `link`, and a reader for the live tag set.
- Implications & constraints: keeping Tags in their own store + own verb is what makes the
  UI's "Tag" vs "Relate to" separation real rather than cosmetic. "Universal" = one shared
  tag space across subjects and events.
- Open decisions: normalized table vs per-row array; whether the reserved `focus` attribute
  becomes just another tag or stays special for Season parking. **Settled (kernel Phase 3):**
  a normalized table, `bsk.item_tag`, one row per tag on a subject or an event, lower-cased
  and trimmed. The `focus` question is still open.
- Autocomplete (web, 2026-10-20): every tag field — the New dialog, the detail Tags tab (add
  and rename), and Inbox triage — uses one autocomplete box over the tag universe. Focus
  lists the most-used tags; typing narrows them, prefix matches first; tags already on the
  item are not offered; a new tag is still allowed.



### GEN-2 — Area of Focus should be a property of goals, tasks, projects (at a minimum)
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Use the short user-facing term **Area**. An Area may represent either an ongoing domain of
  my life or an enduring responsibility; examples include Trading, Family, Health, and Dev
  Career.
- The UI should provide a master Areas list.
- The Area creation and edit form should include **Name**, **Description**, and **Notes**.
  Name is required; Description and Notes are optional.
- Color and icon fields are not required for the Pilot.
- Areas are permanent. Do not provide Archive or Delete actions for them.
- Do not add a separate prominence or emphasis field in the Pilot. An Area may naturally
  become less prominent when it is not my Primary focus and has less prominent active work;
  this does not change the Area itself.
- Pilot only needs zero-or-one Area per item. Multiple Areas on one item may be considered
  later but are not required.
- Goals, Projects, and Tasks must support an optional Area property at minimum.
- Identity Statements and Habits should also be visible from an Area detail screen when they
  are associated with that Area.
- The Area detail screen should show its related Identity Statements, Goals, Projects, Tasks,
  and Habits in clearly separated groups, with each item opening its normal detail view.
- Creating a Goal, Project, Task, Identity Statement, or Habit from an Area detail screen
  should prepopulate that Area when the selected object type supports it.
- Area editing should follow BROWSE-2: read-only detail first, explicit Edit, and explicit
  Save or Cancel.

**Ontology fit (Claude):**
- Maps to (D1): **Area = a new durable subject type.** The master "Areas" list is
  `bsk new Area "Trading"` etc.; an item names its Area via an attribute (`attributes.area`),
  a soft reference to the Area subject — kept as a *property*, not an alignment edge, so the
  `serves` / `results_in` graph stays about work, not classification.
- **Pre-existing overlap worth surfacing:** the kernel already has a `focus` axis — subjects
  carry an `attributes.focus` tag and Seasons park out-of-focus subjects by matching it.
  "Area of Focus" is conceptually that same axis — a strong candidate to **unify Area with
  `focus`** rather than add a parallel dimension.
- Kernel delta: add the `Area` subject type (a careful, future-proofed type extension); a
  master-list reader; `attributes.area` on items (settable via `bsk set`).
- Open decisions: unify with `focus` or keep separate; single vs multi-Area (`attributes.area`
  scalar vs array); attribute-reference (recommended) vs a graph edge if BROWSE-1 wants Area
  as a first-class graph node.

### GEN-3 — The UI should support habits as a first class concept, including occurrences of the habit.
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Each habit should have start date, end date, last date I confirmed the habit, streak, recurrence, cue, routine, reward
- The recurrence pattern of a habit can be daily, weekly, other interval, or set by trigger/cue
- A UI component/viewer should exist just for habits, because of the unique properties.
- I should be able to open a habit and view its streak/adherence history.  You can also do this in the review views (see REVIEW sections)
- Every expected Habit occurrence begins as unrecorded. It should not immediately be treated
  as **not followed** merely because no adherence has been entered yet.
- Keep occurrence deadlines simple: a daily Habit remains unrecorded until end-of-day, and
  a weekly Habit remains unrecorded until end-of-week. Configurable time-of-day windows are
  not required.
- Once the applicable daily or weekly period ends, an occurrence with no recorded adherence
  may be shown as **not followed**.
- I should be able to record an occurrence from the Dashboard/Today screen, Habit detail
  screen, daily review, or weekly review.
- Recording should be a one-click choice between **followed**, **not followed**, and
  **partial credit**, with an optional note available when I want to add context.
- The same occurrence and current state should be shown consistently from every entry point;
  recording it in one place must prevent another screen from presenting it as unrecorded.
- Partial credit should break the normal binary streak, but its distinct result must remain
  in history. I may later define a more granular streak or adherence score that gives some
  weight to both full and partial credit.
- I should be able to backfill or correct a past occurrence when I followed a Habit but
  forgot to record it, or when I previously selected the wrong result.
- Correcting an occurrence should automatically recalculate the streak and every displayed
  adherence summary affected by the correction. The chronological history should retain the
  original result and the later correction according to GEN-4.
- Habit adherence follows a **scout's honor** principle. For most Habits, I assess whether
  the cue occurred and how well I adhered; the system should not pretend it can determine
  that answer from missing data.
- Some objective Habits, such as reaching Inbox Zero at least once during a day, may be
  scored automatically when an algorithm can determine the result reliably. The UI should
  distinguish an automatically determined result from one I assessed manually.
- Habits should always be related to one or more parents, such as a Goal or identity
  statement (aka Value). This should be a validation rule when editing a Habit, and multiple
  parent relationships should be supported.
- SIDE NOTE:  Depending on how habits are represented in the ontology, it could relate to commitment also.

**Ontology fit (Claude):**
- **Revised (2026-09-13, D2):** a Habit is **its own subject type**, not a Commitment
  (kernel Phase 9). It composes the shared recurrence and adherence mechanism (D8):
  recurrence is `attributes.recurrence` (D8's patterns), and a recorded day is an `activity`
  event naming the habit and the day with a `result` (followed, partial or missed), which
  `evidences` the habit, or `violates` it for a miss (`AdherenceResults`). Where the
  bullets below say Commitment or `expected_cadence`, read Habit and `attributes.recurrence`;
  the rest holds.
- Maps to (D2): a Habit **is a Commitment** with habit attributes (cue / routine / reward,
  start / end, `expected_cadence` for recurrence). Occurrences are **not stored** — they're a
  projection over cadence + adherence events: followed = an activity `evidences` it,
  not-followed = `violates`, **partial = fixed half-credit** (per D2), gated by an
  `allows_partial` attribute. Streak = derived. "Unrecorded until end of period, then
  not-followed" is a projection rule, not a stored fact. Parents (Goal / Value) = `serves`
  edges, with ≥1 enforced by the kernel at every door (code review CR125): a Habit is made only
  serving a Goal or Identity Statement, and its last one can't be unlinked. A Habit made before
  that with none is left alone. Backfill / correct = append a corrective adherence event.
- Kernel delta: (1) the **partial-credit** third state (backlog); (2) an **occurrence +
  streak projection** over cadence & adherence events; (3) present Habit-Commitment misses
  as a gentle streak break — **exclude them from the confrontational breach report**;
  (4) habit fields are just attributes (free).
- Implications: ~~"Habit" never appears in storage — it's a Commitment the UI dresses up.~~
  (Superseded: Habit is its own type, above.) A missed day is an absence / `violates`, shown
  as a broken streak, not a breach.
- A day can be missed only when the habit has it: its pattern schedules it, or something is
  already recorded on it, which the miss corrects. A day that hasn't come takes no recording.
  On a day that isn't one of its occurrences, a session done anyway can still be logged as
  followed. A habit with no pattern has no scheduled days. The app offers only the kernel's
  days (code review CR105).
- Open decisions: partial as a new edge relation vs an activity-event attribute; materialize
  "not-followed at window close" or leave it purely projected. **Settled by what's built
  (Phases 9–10):** partial is the `result` on the day's `activity` event, which `evidences`
  the habit as a followed day does, not an edge of its own; and a
  miss is projected, never stored: `habit_occurrence_source` reads a scheduled day with no
  recording as missed once it's over (migration 0018, `v_habit_occurrence`).


### GEN-4 — History views show chronological change with progressive detail
Horizon:    Pilot phase 2
Definition: active
Build:      mapped

**Workflow (Chris):**
- Any history view should present changes in chronological order so I can understand how
  the item, review, or activity evolved over time.
- The initial history view may use a straightforward chronological presentation without
  advanced filtering.
- Production should add flexible filters so I can narrow history by the kinds of records,
  changes, or activity relevant to the question I am investigating.
- A history row should expose additional detail according to the amount and complexity of
  its content: concise supporting information may appear in a tooltip, while substantial
  content should open in a drill-down page or detail view.
- The default presentation should remain readable and focused on meaningful information;
  access to more detail should not require showing every field in the main chronology.

**Ontology fit (Claude):**
- Maps to: the append-only **event log is already the chronology** — `v_event`,
  `state_change` history, concerning events, plus D3 review edit-events. A history view is a
  time-ordered query over these for the item in question.
- Kernel delta: none for the Pilot (reads exist). Production's flexible filters are richer
  queries, not schema.
- Implications: "progressive detail" (tooltip vs drill-down) is pure UI over existing event
  rows; nothing new to store.
- Open decisions: none blocking.


### GEN-5 — Self-assessed adherence uses scout's honor and remains correctable
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- For Habits and Commitments that cannot be measured objectively, I am the authority on
  whether I adhered. LifeOS should support honest self-assessment rather than claim certainty
  from the absence of automatically collected evidence.
- A missed or failed result must be correctable when I actually adhered but forgot to record
  it, recorded it late, or selected the wrong result.
- A correction should update the current status, streak, score, and other summaries that
  depend on that result while retaining a chronological history of the original result and
  correction.
- When adherence can be measured reliably, such as reaching Inbox Zero at least once in a
  day, LifeOS may score it automatically.
- The UI should make the source of an adherence result understandable: manually assessed or
  automatically determined. I should still be able to inspect and correct an automated
  result when its inputs were incomplete or wrong.
- The initial workflow should favor simple, transparent rules over elaborate scheduling or
  confidence logic.

**Ontology fit (Claude):**
- Maps to: the **provenance axis already carries this** — manual self-assessment =
  `declared`; auto-scored (e.g. Inbox Zero) = `derived`. A correction is a newer adherence
  event the projection prefers; append-only keeps the original *and* the correction in
  history.
- Kernel delta: none beyond GEN-3's partial-credit; a **latest-wins-per-occurrence**
  convention (or an explicit supersede) so a correction overrides the earlier result.
- Implications: "was this manual or automatic?" is answered by reading provenance — no new
  field. Pairs directly with GEN-3.
- Open decisions: correction via latest-wins-by-occurrence-key vs an explicit `supersedes`
  edge on adherence events.


### GEN-6 — Object creation is globally available and uses type-specific forms
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Provide a global **New** action from the main LifeOS application shell so I can create an
  object from any primary screen. Creation must not be limited to Browse.
- A keyboard shortcut for global **New** is not important for the Pilot.
- Activating **New** should first ask me to select the object type.
- Global **New** should create subjects of every supported subject type. Notes, Ideas, and
  other event-style entries should continue through the Capture workflow rather than being
  mixed into this object-creation flow.
- Problems are available through both paths: Capture provides minimal title-first intake,
  while global **New** opens the full Problem form defined by GEN-14.
- Because the supported type vocabulary is small, a simple visible type list is sufficient
  for the Pilot. Search, recent types, and favorites are not required.
- After I select a type, show a creation form designed for that type rather than one generic
  form containing every possible field.
- If I change the selected type before saving, update the form without an additional warning.
  Preserve values that remain applicable and discard values belonging only to the prior type.
- Require only the fields that are mandatory for the selected type. Other applicable fields
  should remain optional.
- Allow Tags and Relationships to be assigned during creation.
- Tags and Relationships must also remain editable after creation; choosing not to assign
  them initially must not limit the object later.
- Keep Tags and Relationships visually and conceptually separate according to GEN-1.
- Provide explicit Save and Cancel actions. Saving creates the object; cancelling returns me
  to the screen where I invoked **New** without creating anything.
- When creation is invoked from Browse, preserve the active filters. The new object should
  appear in the item list only when it matches those filters; do not clear or relax filters
  merely to reveal it.
- If the new object matches the active Browse filters, refresh the list and select it. If it
  does not match, leave the filtered list unchanged and provide clear confirmation that the
  object was created successfully.
- Parent-first child creation follows GEN-7 and should be the preferred path when I am
  creating work beneath an existing object.

**Ontology fit (Claude):**
- Maps to: `bsk new <Type> "<title>"` creates a subject of the chosen type; the kernel is
  **type-agnostic at write time**, so "pick a type, then a type-specific form" is entirely
  app-side. Initial attributes → `bsk set`; Tags → `bsk tag` (GEN-1); Relationships →
  `bsk link` / `bsk relate`. Notes / Ideas stay on the Capture path (D4), not here. A Problem
  opened via **New** creates the *same* `Problem` subject that capture would (GEN-14 / D4).
- Kernel delta: none of its own — rides `bsk new` + `bsk set` + Tags (GEN-1) + the new types
  (Area / Appointment, D1 / D10). Changing type before save is app-only (the kernel sees only
  the final create).
- Implications: "Save creates it / Cancel creates nothing" is a single `bsk new` at the end,
  not incremental writes. Tags & relationships are assignable at creation *and* later — same
  verbs either way.
- Open decisions: whether `bsk new` should accept attributes + tags + an initial parent link
  in **one atomic call** (cleaner for GEN-7's all-or-nothing guarantee) vs the app composing
  several `bsk` calls — see GEN-7.


### GEN-7 — Create a child from its parent and relate it automatically
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- A common creation workflow begins from an existing parent object: I create the parent,
  open it, and then create a child object from that context.
- The dominant Pilot hierarchy is **Value -> Goal -> Project -> Task**.
- A Task may also be created directly beneath a Goal when a Project would add unnecessary
  structure. These combinations cover the vast majority of initial parent-first creation.
- The parent detail view should provide an obvious **New child** or equivalent action from
  the area where related children are displayed.
- Starting creation from a parent should retain that parent context while I select the child
  type and complete the type-specific form from GEN-6.
- Limit the child-type chooser to types that are valid beneath the selected parent. Do not
  show every subject type in this contextual creation flow.
- Show the pending parent relationship clearly in the child form so I understand where the
  new object will be connected.
- Saving the child should create the child and automatically relate it to the parent. I
  should not have to reopen the new child and add the relationship manually.
- The initiating parent should be the child's only parent by default. I may add other parent
  relationships later through the normal Relationships UI.
- The UI should infer the appropriate parent/child relationship from the selected parent and
  child types when the relationship is unambiguous.
- If more than one relationship meaning is valid, ask me to choose the relationship as part
  of creation rather than silently selecting an arbitrary one.
- Cancelling child creation should return me to the unchanged parent detail view.
- Group related children by type on the parent detail screen so Goals, Projects, and Tasks
  remain easy to distinguish.
- After saving, keep focus on the parent, refresh its related-child section, and show the new
  child in the appropriate type group. Do not navigate automatically to the child.
- Other active Browse filters should remain authoritative and should not be cleared.
- If the child cannot be related successfully, do not present the workflow as successfully
  completed; preserve the entered child data so I can retry or cancel.

**Ontology fit (Claude):**
- Maps to: create the child (`bsk new <ChildType>`), then add a parent edge on the existing
  alignment graph. **Canonical parent→child relation map** for the Pilot hierarchy (the child
  is the edge's `from`, the parent the `to`):
  - Goal → Value: `serves`
  - Project → Goal: `results_in`
  - Task → Project: `serves`
  - Task → Goal (direct): `serves`
  - Goal → Goal (a sub-goal, [focus plan](focus-plan.md) G2): `serves`
  These pairs are unambiguous, so the UI infers the relation silently; only a genuinely
  ambiguous pair prompts. The **leaf invariant** (nothing serves a Task) makes the child-type
  chooser under a Task empty for free.
- Kernel delta: an **atomic create-and-link** (child + parent edge in one transaction) so "if
  the relate fails, don't report success and keep my child data" holds without leaving an
  orphan — important under the no-delete policy (D9). Plus recording the relation map above.
  **Shipped** (kernel Phase 6).
- Implications: the child defaults to a **single** parent; more are added later via normal
  Relationships. Grouping children by type on the parent screen is a read over incoming edges.
- Open decisions: atomic create+link as a `bsk` flag (e.g. `bsk new Task "…" --serves <p>`)
  vs app-composed with rollback; whether the relation map lives in the kernel or the app.
  **Settled (Phase 6):** in the kernel. `bsk new <Type> "…" --parent <p>` and `POST
  /api/subjects` with a parent make the child and its edge in one transaction
  (`SubjectCreationService`, `ChildCreationService`), and the map is `ParentChildRelations` in
  Domain; a pair it doesn't know needs the relation named.


### GEN-8 — Goals use a type-specific form and must be developed before activation
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- The Goal creation and edit form should include **Title**, **Desired end state**,
  **Target date**, **Area**, **Status**, **Description**, and **Motivation**.
- Title is required. Other fields may remain incomplete while the Goal is still being
  developed, subject to the activation rules below.
- For now, every Goal should connect to at least one Value / identity statement. The Value
  relationship is a provisional rule that may be reconsidered after Pilot use.
- When a Goal is created as a child of a Value through GEN-7, prepopulate that Value
  relationship automatically.
- A target date is optional while a Goal is still inactive or being developed.
- A Goal cannot become **Active** without a target date. If I attempt to activate it without
  one, keep the form open, explain what is missing, and move focus to the Target date field.
- Do not add a Goal progress percentage, progress bar, or calculated completion score in the
  Pilot. The KISS principle is more important than an imprecise progress metric.
- The Goal detail view should show its related Values, child Projects, and any Tasks created
  directly beneath it, using the grouped parent/child behavior in GEN-7.
- Completing or abandoning a Goal should be an explicit Status change.
- When changing a Goal to a completed or abandoned status, allow optional notes but do not
  require a formal outcome or reflection before saving.
- Goal editing should follow BROWSE-2: read-only detail first, explicit Edit, and explicit
  Save or Cancel.

**Ontology fit (Claude):**
- Maps to: the existing **Goal** subject. Fields are attributes — `desired_end_state`,
  `target_date`, `motivation`, `description`, `area` (D1) — set via `bsk set`. Status moves by
  `state_change` (D7 vocab: New → Active → Completed / Abandoned). The "≥1 Value" link
  is a `serves` edge Goal→Value (the ontology's canonical Goal-serves-Value); GEN-7
  prepopulates it when the Goal is created under a Value.
- Kernel delta: the activation gate (`SubjectGates`, code review CR125); otherwise it rides D7
  (status vocab + terminal set) and D1 (Area). "No progress %/bar" = nothing stored.
- Implications: **target date required to activate** is the kernel's: the Application services
  every door shares refuse a status of Active for a Goal with no `target_date`, and clearing the
  date of an Active Goal, so `bsk`, the web and agents all meet it. Only the change that breaks it
  is refused: a Goal that was Active without a date before the gate can still be edited and set
  Active again. The web's form says it first, on the Target date field, from a copy that
  `tests/rules/gates.json` ties to the kernel's. **≥1 Value** stays a form rule, since the
  workflow above calls it provisional; the kernel still accepts a Goal without one. Completion /
  abandonment notes ride the `state_change` event.
- Decided (2026-11-15, fifth code review's choice D, CR125): the activation gate is
  kernel-enforced, not app-side. The Pilot is frozen and keeps its own copy.

**Update (2026-11-17 — sub-goals, planned in the [focus plan](focus-plan.md) G2):** Chris:
"I can't create subgoals from those (short term goals as milestones of long term goals)." A
Goal will take sub-goals: Goals that `serves` it, made from its page like a Project. A
sub-goal satisfies the Identity Statement rule through its parent, and no link may close a loop.

**Update (2026-11-17 — built, [focus plan](focus-plan.md) G2):** a Goal's *Child* and the Map
offer a *Sub-goal*, which `serves` the Goal. The form's parent is "Identity Statement or Goal",
and a sub-goal dated after its parent Goal says so without refusing. A Goal's Relationships tab
lists its sub-goals with their statuses and target dates. The kernel refuses a `serves` or
`results_in` link that would close a loop, from every door, naming the path.


### GEN-9 — Projects use a type-specific form and may stand alone
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- The Project creation and edit form should include **Title**, **Description / scope**,
  **Start date**, **Target / due date**, **Area**, **Status**, and **Notes**.
- Do not include a separate Desired outcome field in the Pilot Project form.
- Title is required. Start date, Target / due date, Area, Description / scope, and Notes
  may remain empty unless a later workflow introduces a specific reason to require them.
- A Project may be created as a child of a Goal through GEN-7, but it may also exist as a
  standalone Project without a parent Goal.
- When a Project is created from a Goal, prepopulate that Goal relationship automatically.
  Do not require the user to reselect the initiating Goal.
- A Project does not need to have a next Task before it can become Active. The UI may call
  attention to an Active Project that has no next action, but it must not prevent activation
  or saving.
- A Target / due date is optional for both New and Active Projects.
- The Project detail view should show any parent Goals and its child Tasks using the grouped
  parent/child behavior in GEN-7. A standalone Project should remain fully usable when the
  parent-Goal group is empty.
- Completing or abandoning a Project should be an explicit Status change.
- When changing a Project to a completed or abandoned status, allow optional notes but do
  not require a formal outcome or reflection before saving.
- Project editing should follow BROWSE-2: read-only detail first, explicit Edit, and explicit
  Save or Cancel.

**Ontology fit (Claude):**
- Maps to: the existing **Project** subject. Attributes — `description` / scope, `start_date`,
  `target_date`, `area` (D1), `notes` — via `bsk set`. Status by `state_change` (D7:
  New → Active → Completed / Abandoned). Parent Goal = a `results_in` edge Project→Goal
  (GEN-7), **optional** — a standalone Project simply has no parent edge.
- Kernel delta: none of its own — rides D7 + D1.
- Implications: a standalone Project is an **intentional orphan** in the alignment graph — the
  BROWSE-1 "orphans" filter will surface it, which is correct, not an error. "Active without a
  next Task" is allowed (no blocking validation; the UI may nudge, per GEN-9).
- Open decisions: none blocking.


### GEN-10 — Tasks support title-only quick entry and optional planning detail
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- The Task creation and edit form should include **Title**, **Description / Notes**,
  **Status**, **Due date**, **Scheduled / Do date**, **Area**, **Priority**,
  **Estimated duration**, and **Relationships**, subject to the simplified Priority behavior
  below.
- Task creation must be extremely fast for the common case. Open with the Title field
  focused so I can type only a title and press Enter to create the Task immediately.
- Title is the only required field. Every other Task field may remain empty.
- The title-only path should not force me through the remaining fields, a second confirmation,
  or a separate Save action.
- After a title-only Task is created successfully, close the entry form and return me to the
  context from which I opened it. Do not keep the form open for another Task.
- Keep the full set of optional fields available in the same creation workflow so I can add
  planning detail before saving when needed.
- A Task may be created as a child of a Project or directly beneath a Goal through GEN-7,
  but it may also exist as a standalone Task without either parent.
- Global Task entry should create a standalone Task by default and must not guess or reuse a
  Goal or Project relationship from a prior creation.
- When Task entry is launched from a contextual Goal, Project, or other object screen, link
  the Task to that initiating object automatically when that relationship is valid. Show the
  pending relationship in the form, but do not require me to reselect the object.
- **Due date** and **Scheduled / Do date** are separate fields and must remain independently
  editable. Entering one must not silently populate or replace the other.
- Due date represents a genuine deadline. Scheduled / Do date represents when I intend to
  work on the Task; scheduling it does not create or imply a deadline.
- Do not ask me to choose a Priority during Pilot Task creation. Assign **Medium** by default
  so quick entry remains simple. The manual Priority choices may be reconsidered later.
- The initial Task statuses are **Not started**, **In progress**, **Waiting**,
  **Completed**, and **Cancelled**.
- New Tasks default to **Not started** unless their creation context explicitly supplies a
  different status.
- Completing or cancelling a Task should be an explicit Status change.
- When changing a Task to Completed or Cancelled, allow optional notes but do not require a
  note or an additional completion dialog.
- Open decision: whether selecting **Waiting** should offer a Person or AI agent and a
  follow-up date, and whether either field should be required.
- Task editing should follow BROWSE-2: read-only detail first, explicit Edit, and explicit
  Save or Cancel.

**Ontology fit (Claude):**
- Maps to: the existing **Task** subject (a **leaf** — nothing serves a Task). Attributes:
  `due` and `scheduled` (do-date) as **two independent keys**, plus `priority` (default
  Medium), `estimated_duration`, `area` (D1), `description`. Status by `state_change` (D7:
  Not started / In progress / Waiting / Completed / Cancelled). Title-only quick create = a
  bare `bsk new Task "<title>"`. Parent (Project or Goal) via GEN-7's `serves`, optional.
- Kernel delta: none structural — all fields are jsonb attributes (free); the only work is
  standardizing keys (`due` exists; add `scheduled`, `priority`, `estimated_duration`) plus
  D7 status.
- Implications: `due` (a real deadline) and `scheduled` (intent-to-work) stay separate and are
  never cross-populated. **Priority re-enters here** (default Medium) after being deferred
  earlier — harmless as a latent attribute, but note it against the earlier "let AI infer
  priority" stance. The leaf rule blocks children under a Task (GEN-7).
- Open decisions: **Waiting** → an optional `waiting_for` Person edge + a follow-up-date
  attribute (GEN-10's open question); final key name (`scheduled` vs `do_date`).


### TASKS-1 — The Tasks tab optimizes daily execution and quick entry
Horizon:    Pilot
Definition: active
Build:      built

**Update (2027-01-02 — from the strip to the web):** Chris wants to open a Task in the browser
from the desktop strip, to edit it. A Task's title is a link there, in today's list, on the timer,
under Done today and on the strip itself while it's being timed. It opens `/tasks?selected=<id>`.

**Update (2026-10-24, with TASKS-3):** Chris agreed that a Task whose do-date has arrived
stays in **Today** until it's done or its due date passes, then moves to Overdue. Before
this, a Task was in Today only on the exact day:

- A do-date that had passed, with a future due date, showed under Upcoming.
- A do-date that had passed, with no due date, dropped into Unscheduled.

The rule covers every Task, not only repetitions. TASKS-3's once-each-week chore needs it
(do-date Monday, due Sunday). The Focus page's Due & overdue section follows the same rule
(DASHBOARD-1). It's a change to the web's grouping (`web/src/lib/task-groups.ts`,
`lib/derive.ts`) with no kernel change, built in RT1b the same day. The frozen Pilot's
Tasks view keeps the old rule.

**Fix (2026-10-28):** the web grouped by dates alone, so a finished Task shown through a
Status filter (All, Completed, Missed, Cancelled) with a past due date showed under Overdue.
Chris saw a "Take out trash" done in September read "42 days overdue" beside this week's
repetition, due today. Finished Tasks now show under a fifth section, **Closed**, after
Unscheduled. A finished item's dates show as plain days, never "overdue" or "Today", wherever
a row or the detail shows them (as Browse already did). The Due filter's Overdue skips them
too. Web only, no kernel change.

**Workflow (Chris):**
- Provide the dedicated **Tasks** destination defined by NAV-1 as a focused working view,
  not merely a generic list with a Task filter applied visibly.
- Group the default active view into **Overdue**, **Today**, **Upcoming**, and
  **Unscheduled** sections.
- Overdue contains incomplete Tasks whose Due date is before today.
- Today contains incomplete Tasks whose Due date is today, or whose Scheduled / Do date is
  today or earlier, unless they already appear in Overdue. A Task whose do-date has arrived
  stays in Today until it's done or its Due date passes, then it moves to Overdue.
- Upcoming contains incomplete Tasks with a future Due date or Scheduled / Do date.
- Unscheduled contains incomplete Tasks with neither date.
- Show each Task only once in the first applicable group, using the group order above as
  precedence. Completed and Cancelled Tasks are hidden from the default active view but
  remain available through Status filters, under a **Closed** section after Unscheduled,
  never under Overdue.
- Provide an always-visible title-only quick-entry row at the top of the Tasks tab. Focused
  entry should allow me to type a Title and press Enter to create a standalone Task with the
  defaults from GEN-10.
- After successful inline creation, clear the entry row and leave it ready for another Task.
  This is intentionally different from the modal quick-entry form, which closes after save.
- Provide an obvious way to expand the inline entry into the full Task form before saving
  when I want to enter optional planning detail.
- If inline creation fails, preserve the typed Title in place and show an actionable error
  without creating a duplicate Task.
- Status changes happen through the selected Task's **Change status…** action (BROWSE-2 /
  GEN-10), the same path as other types. Do not add shortcut Complete / In progress buttons
  on the Tasks toolbar; they duplicate Change status… and mix item actions with list filters.
- Include filters for **Status**, **Due date**, **Scheduled / Do date**, **Area**,
  **Goal / Project**, and **Tags**. Apply changes immediately and remember this tab's filter
  state following NAV-1.
- Selecting a Task should show its read-only detail, with explicit Edit and Save / Cancel
  behavior following BROWSE-2, whose quick fields change its status and dates without Edit.
- Multi-select and bulk actions are not required for Pilot. They may be reconsidered for a
  later phase after single-item workflows have been validated.

**Ontology fit (Claude):**
- Maps to: pure **reads** over Task subjects. The four groups are a derived projection over
  the two date attributes vs today — Overdue (incomplete, `due` < today), Today (`due` =
  today, or `scheduled` ≤ today), Upcoming (future `due` / `scheduled`), Unscheduled
  (neither) — with
  "show once, first group wins" as app precedence. Inline quick-entry = `bsk new Task`;
  status via Change status… = `state_change`.
- Kernel delta: none — rides GEN-10's attribute keys, D7 status, Tags (GEN-1), Area (D1), and
  the alignment edges for the Goal / Project filter.
- Implications: the groups are computed, not stored; Completed / Cancelled Tasks drop out of
  the default view but remain reachable via Status filters. This is the Task-scoped sibling of
  BROWSE-2.
- Open decisions: none blocking.


### TASKS-2 — Tasks carry an optional, Toggl-style timer
Horizon:    Pilot
Definition: active
Build:      built

**Update (2027-01-02 — a timer left running):** Chris asked the strip to nudge him about one. Once a
timer has run 90 minutes without a pause, Windows shows a notification with **Stop the timer** and
**Still on it**, and again each 90 minutes after. The strip's Settings change that to an hour, two
hours or never, per computer. It waits while he's away from the PC, reads the timer again first, and
goes away when that timer stops.

**Workflow (Chris):**
- "I'd like a Toggl-like timer widget to start/stop/pause/complete a timer on a task, and it
  will record total duration. This is optional per task, just like with a tool like
  ClickUp – Toggl integration." (2026-10-20)
- Every Task offers the timer, but it stays quiet until used: one row with **Start**.
- **Start** begins a session. **Pause** keeps the session open and **Resume** continues it.
  **Stop** closes the session. **Complete** stops the timer and marks the Task Completed.
- **Start** on a Not started Task starts the clock, then asks "Move <task> to In progress?"
  (2027-01-01). Leave as is keeps the status, and the next Start asks again. Resume doesn't ask,
  nor does Start on a Task in any other status (Waiting stays Waiting).
- **Complete** asks first ("Complete <task>? … To stop for now and come back to it later,
  use Stop instead."), since it closes the Task and pays its reward, while **Stop** beside it
  only ends the session (2026-10-28: a Complete clicked for a Stop closed a task Chris meant
  to come back to).
- A closed Task (Completed, Cancelled, Missed, …) isn't timed. Its panel has no **Start**
  and says "Reopen the task to time it."; the kernel refuses Start and Resume until it's
  reopened. Closing a Task through Change status stops its timer first, so its time is
  recorded up to then. A timer left running on a task closed before this rule offers only
  **Stop**.
- Recorded time is the sum of every session. The Task's existing Estimated duration stays and
  is compared with it (time left, or time over).
- One timer runs at a time: starting or resuming one pauses whichever was running, and says so.
- The running timer is visible from every screen, with Pause and Stop, and opens its Task:
  the web sidebar (a pill in the mobile header), the Pilot's top bar.
- Task lists show each Task's recorded time: a chip on web rows, a **Tracked** column in the
  Pilot grid.
- Not yet: adding or correcting time by hand, timers on types other than Task, time reports.

**Ontology fit (Claude):**
- Maps to: each action is an append-only `activity` event with `payload.timer` =
  `start | pause | resume | stop` and a `concerns` edge to the Task. Totals are folded, never
  stored: `bsk.v_task_timer` pairs each start / resume with the next action and leaves a
  running segment out (clients add it live). Complete = `stop` + the ordinary `state_change`
  to Completed.
- Kernel delta: migration 0024 (`v_task_timer` + a partial index on timer events);
  `TimerService` (transition rules, the one-running rule, writes serialized by an advisory
  lock with an expected-state check, so a stale write from another window is refused with
  409); `bsk timer <start|pause|resume|stop|complete|show> <task>`; `GET /api/timers`;
  `POST /api/timer`.
- Implications: starting a timer does not change Status by itself, in the kernel or `bsk timer`;
  the web asks, and a yes is an ordinary status change. Complete is the one action that moves it
  without a second write, and it sits on the timer in the Task detail,
  not on the Tasks toolbar (TASKS-1). Events are append-only, so a mistaken start or stop
  stays in history; a correction would be a new kind of event.
- Recorded time can pay: a Task priced for time on the timer (REWARD-1's `timed` trigger)
  earns once per X minutes the timer recorded before it was completed.
- Open decisions: manual time entry / correction.


### TASKS-3 — Tasks repeat on calendar dates, once a week, or after the last completion
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "I probably just need simple recurrence like: 'Take out trash' every Wednesday afternoon;
  'Clean fridge' every 30 days (calculated from completion date of last instance)."
  (2026-10-24)
- "If I miss taking out the trash 1 week, that instance is missed, and I close out the task
  without getting rewards. Whereas the Clean Fridge instance doesn't need to be done on a
  specific day, but rather just routinely."
- "Keep currency awards consistent across each repetition."
- A Task can repeat three ways:
  - on calendar dates: every Wednesday, or rent on the 1st;
  - once each week on any day, Monday to Sunday, due Sunday;
  - a number of days after the last one was done: the fridge, every 30 days.
- Each repetition is its own Task in my lists, due on its date.
- Nothing closes by itself: "Sometimes it will be Thursday morning that I take it out. … I
  just need the ability to close out a missed task myself. It should not be automatic."
  (2026-10-24)
- A late repetition stays under Overdue until I do one of three things:
  - complete it: the full reward;
  - cancel it: a skip, no reward, not counted as missed;
  - mark it **Missed**: no reward.
- A Missed one can be corrected to Completed, and then it pays.
- Completing one early counts for its date.
- A calendar date stays open when late. If the next date arrives first, both are open (rent).
- Dates only: the time of day isn't kept.
- The fridge's first one is due on a date I pick, default today. A late one shows under
  Overdue. Skipping it restarts the count from the skip.
- Every repetition pays the same reward: the repeating task's price. One repetition can be
  given its own. Changing the repeating task changes the repetitions still open, never a
  reward already paid.
- Not needed now: Nth weekday of a month, yearly dates, seasonal, pausing, ending after a
  count, streak bonuses, steps or checklists, a count per period, assigning to someone,
  reminders.
- A once-each-week repetition shows in Today all week, from its Monday do-date until it's
  done or Sunday passes, then under Overdue. That's TASKS-1's do-date rule (2026-10-24).

**Ontology fit (Claude):**
- Maps to (D16): a repeating Task is a **series**: a Task subject carrying
  `attributes.recurrence` (D8) and `attributes.start`. It never shows in the Task lists.
- **Repetitions:** each is its own Task subject:
  - `attributes.series` = the series' urn;
  - `attributes.occurrence` = the date it stands for;
  - `due` on that date, or for once-each-week `scheduled` = the Monday and `due` = the
    Sunday.
- **What a repetition copies** from the series when it's made: title, description, area,
  priority, estimated duration, tags and the parent link. It does **not** copy the bounty:
  `RewardService` falls back to the series' bounty, so every repetition pays the series'
  price unless it has one of its own.
- **Repeat shapes:**
  - calendar dates use the existing daily / weekly / every-N / monthly shapes;
  - once each week is `{"freq":"each","period":"week"}`;
  - after the last completion is every-N with `"from":"completion"`.
- **Lifecycle (`TaskSeriesService`):**
  - the first repetition is made when the pattern is set;
  - the next is made when one closes (Completed, Cancelled or Missed), from `StatusService`;
  - for the two calendar kinds, the next is also made when its date passes. Settle does that
    (`POST /api/tasks/settle` when Tasks and Focus open, `bsk tasks settle`).
  - Settle only creates; nothing changes a status by itself.
  - Each (series, occurrence) is unique: an index, plus an advisory lock per series.
- **Status:** Task gains **Missed**, already terminal in `is_terminal_status`. Cancelling
  the series stops it repeating, and setting it back to Not started restarts it; archiving
  stops it too.
- **Edits:** a series edit follows to the open repetitions that still carry the series' old
  value. A new pattern re-dates the open repetition whose date hasn't passed.
- **Rewards:** each repetition earns under its own `completed:` / `timed:` key, so the
  engine, undo and the timer work unchanged (D11).
- Kernel delta:
  - migration 0041: the repair of patterns stored as text (RT1);
  - migration 0042: the `each` branch of `recurrence_occurrences`, `v_task_series` and
    the unique index;
  - Task's Missed;
  - the two shapes in `Recurrence`;
  - `TaskSeriesService` and its repository;
  - the `StatusService` hook and the bounty fallback;
  - `RenameService` for Task series;
  - `bsk recur --each week | --from completion` and `bsk tasks settle`;
  - `POST /api/recur`, `POST /api/tasks/settle` and the series on subject reads.
- Implications:
  - A weekly chore leaves 52 Tasks a year, hidden once closed.
  - A calendar series can have several open, and after a gap each passed date has its own.
  - Reopening a repetition never removes the next one.
- Open decisions: none.


### GEN-11 — Identity Statements are timeless rather than status-driven work
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Use **Identity Statement** as the user-facing term throughout the UI. This is the concept
  represented as a Value in the ontology and in older requirements.
- An Identity Statement expresses a property of who I am, not an outcome I am trying to
  complete.
- An example is: **I'm the type of person who treats others how I would like to be treated
  myself.** The UI should present Identity Statements as first-person declarations rather
  than as Tasks, aspirations, or performance measures.
- The Identity Statement creation and edit form should include **Title**,
  **Statement / description**,
  **Why it matters**, **Area**, and **Notes**. Title is required; the other fields are
  optional.
- Do not give Identity Statements a Status field or workflow states. An identity is not Active,
  In progress, Completed, or otherwise status-driven; it simply is.
- Do not give Identity Statements target dates, due dates, scheduled dates, or other
  lifecycle dates. They are intended to be timeless and potentially eternal.
- Do not add adherence, compliance, or divergence state to an Identity Statement. Times when
  my behavior diverges from it should be reflected in Journals, reviews, or other activity
  records without changing what the Identity Statement is.
- Area is an optional property. An Identity Statement may describe who I am across my whole
  life without being forced into one Area.
- If an Identity Statement no longer represents me, I may archive it or delete it rather
  than changing a status.
- Archiving is reversible. Archived Identity Statements should be hidden from normal views
  but available through an explicit Archived filter, where I can restore them.
- Permanent deletion should require confirmation before the Identity Statement is removed.
- Sort Identity Statements alphabetically by Title in the Pilot. Manual ordering is not
  required in the general Identity Statement list; the composed Vision view has its own
  manual ordering under GEN-16.
- The Identity Statement detail view should prominently show all Goals connected to and
  supported by it, using the grouped parent/child behavior in GEN-7.
- Creating a Goal from an Identity Statement should use GEN-7 and automatically prepopulate
  the initiating relationship.
- Identity Statement editing should follow BROWSE-2: read-only detail first, explicit Edit,
  and explicit Save or Cancel.

**Ontology fit (Claude):**
- Maps to: the existing **Value** subject — "Identity Statement" is just the UI label. Value
  already carries a `statement` column (migration 0010), an exact home for the first-person
  declaration; "Why it matters", Notes, and `area` (D1) are attributes. **No status** — Value
  has no `state_change` workflow, which is precisely the status-less case D9 was built for: it
  uses the **universal archive flag** instead.
- Kernel delta: none of its own — Value + `statement` exist; the rest are attributes; archive
  is D9. Goals attach via the canonical `serves` edge (Goal→Value), prepopulated by GEN-7.
- Implications: Value is the one type with a first-class `statement` and no status. "Behavior
  diverging from an identity" is recorded via Journals / activity (GEN-11), never as a status
  on the Value.
- Open decisions: **reconcile with D9** — GEN-11 still mentions permanent *delete*, but D9 is
  archive-only (never delete); archive should be the mechanism. Also the `why_it_matters`
  attribute key.


### GEN-12 — Commitments support promises to myself and others
Horizon:    Pilot
Definition: drafting
Build:      unmapped

**Workflow (Chris):**
- This is an intentionally provisional first pass. Commitments are currently the object type
  I am least confident about in the LifeOS architecture, so the Pilot should keep this UI
  simple and easy to revise through use.
- A Commitment may represent a promise to myself or a promise involving another person or
  an AI agent.
- The Commitment creation and edit form should initially include **Title**,
  **Description / Notes**, **Person or AI agent**, **Due date**, **Recurrence**, **Area**,
  and **Status**.
- Title is required. The other fields are optional unless a particular recurring workflow
  later establishes a stronger rule.
- Use the same form for one-time and recurring Commitments. Selecting a recurrence should
  reveal only the additional recurrence controls that are needed; it should not switch to a
  different object-creation workflow.
- The provisional Commitment statuses are **Open**, **Fulfilled**, **Missed**, and
  **Cancelled**.
- New Commitments default to Open.
- Fulfilling, missing, or cancelling a Commitment should be an explicit Status change.
- When marking a Commitment Missed, allow me to record an optional reason. A missed
  Commitment must remain correctable when it was fulfilled but recorded late or incorrectly.
- Person or AI agent should use the same selector and should not treat virtual AI agents as
  free-text notes or second-class assignees.
- Commitment editing should follow BROWSE-2: read-only detail first, explicit Edit, and
  explicit Save or Cancel.
- Open decision: the durable distinction between a Commitment and a Task, and which user
  actions should create one versus the other, remains to be refined through Pilot use.

**Ontology fit (Claude):**
- pending


### GEN-13 — Decisions record conclusions already made and remain editable with history
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- A Decision represents a decision that has already been made. It is not primarily a
  workspace for comparing options or tracking a question that still needs an answer.
- The Decision creation and edit form should include **Title**, **Description**,
  **Decision date**, **Area**, **Status**, and **Relationships**.
- Title is required. The remaining fields should be easy to add without making the initial
  form cumbersome.
- Title should state the conclusion that was reached, such as **Use SQLite for local
  storage**, rather than restating the unresolved question.
- Description should provide the available context, reasoning, and consequences without
  requiring separate structured fields for each in the Pilot.
- Decision date is optional and should not default automatically to today or another date.
- The Decision statuses are **Open**, **Implementing**, **Cancelled**, and **Closed**.
- Open means the decision has been made but implementation has not started.
- Implementing means the actions that carry out the decision are underway.
- Closed means implementation is complete or the decision needs no further attention.
- Cancelled means the decision was reversed or I chose not to carry it out.
- All Decision status changes are manual. Creating, starting, completing, or cancelling
  related work must not silently move the Decision to Implementing, Closed, or Cancelled.
- Decisions remain editable after creation. Editing must preserve chronological history so
  I can see what changed and when, following GEN-4.
- The Decision detail screen should separate relationships into two clear groups:
  **Context** and **Resulting work**.
- Context contains the Problems, Ideas, Goals, Projects, or other objects that prompted or
  informed the Decision.
- Resulting work contains the Goals, Projects, Tasks, or other trackable objects created or
  affected to carry out the Decision.
- When Decision creation is launched from another object's detail screen, show and
  prepopulate that initiating object in Context without requiring me to select it again.
- From a Decision detail screen, provide a contextual action to create resulting work. Ask
  me for the valid object type, open its normal type-specific form, and show the pending
  Decision relationship before saving.
- Support both directions as normal workflows: I may create a Decision from a contextual
  object, or create resulting work from an existing Decision.
- Do not force Decisions into the Value -> Goal -> Project -> Task parent hierarchy. The two
  relationship groups express the thought and implementation flow without pretending that
  the Decision is a structural parent or child.
- Allow Relationships to be added both during creation and later editing so the thought
  workflow can evolve without requiring a rigid creation order.
- When a Decision is reversed, the normal workflow is to change the original Decision to
  Cancelled and create a linked replacement Decision containing the new conclusion.
- Provide a **Create replacement Decision** action that opens a new Decision form, preserves
  a visible link to the original Decision, and lets me enter the replacement conclusion.
  Do not overwrite the original conclusion or its history.
- Decision editing should follow BROWSE-2: read-only detail first, explicit Edit, and
  explicit Save or Cancel.

**Ontology fit (Claude):**
- Maps to: the existing **Decision** subject — and the ontology **already anticipated this**:
  Decision ships with the `supersedes` relation ("a Decision supersedes an earlier one"), which
  is exactly the reversal flow. `decision_date` and `area` (D1) are attributes; Status via
  `state_change` (D7: Open / Implementing / Cancelled / Closed; terminal = Cancelled / Closed),
  **all manual** — an app rule that related work never auto-moves the Decision.
- The two relationship groups are **one `results_in` chain split by direction**: **Context** =
  *incoming* `results_in` (the Problems / Ideas / Goals that led to the Decision), **Resulting
  work** = *outgoing* `results_in` (the Goals / Projects / Tasks the Decision produces). This
  slots Decision into the same chain as Problem → Idea → work (GEN-14 / CAP-6):
  Problem / Idea → **Decision** → work.
- **Reversal** = the purpose-built `supersedes`: a replacement Decision `supersedes` the
  original and the original moves to `Cancelled`; append-only + `supersedes` means the original
  conclusion and its history are never overwritten.
- Kernel delta: none of its own — Decision, `results_in`, and `supersedes` all exist; rides D7
  (status), D1 (Area), GEN-4 (history), and GEN-7's atomic create-and-link for
  create-resulting-work. Decision is deliberately **outside** the Value→Goal→Project→Task
  hierarchy, so it uses generic create + `results_in`, not GEN-7's parent map.
- Open decisions: Context-via-incoming-`results_in` fits Problems / Ideas (causal) cleanly but
  is a looser "informed by" for a Goal that merely informed without causing — fine for the
  Pilot, or allow a generic association later if it grates.
- Web (2026-10-27): a Decision's Relationships tab shows **Context** (incoming `results_in`)
  and **Resulting work** (outgoing `results_in`) instead of Parents / Children, plus
  **Replaces** / **Replaced by** (`supersedes`) when it reversed or was reversed, and any other
  link under Other links in words ("Serves", "Served by"). Each item opens in the panel. Its
  Add relationship adds an existing item to Context, Resulting work or Replaces, with the
  edge's direction chosen for it. Beside the type badge, a Decision offers **Resulting work**
  (Goal, Project, Task, Habit, Commitment or Appointment, then that type's normal New form)
  and **Replacement** (a New Decision form); any other item except an Area, Person or Reward
  offers **Record decision** (a New Decision form). Each form shows the pending link before
  Save ("Resulting work of", "Context", "Replaces"). A replacement is created already
  superseding the original in one write (`POST /api/subjects` with `parent` and `relation:
  supersedes`), then the original is set Cancelled unless it already is; its title,
  description and history are untouched. Resulting work and Context are linked right after
  the create (`POST /api/link`). These actions are hidden while editing, so a Save can't undo
  the replacement's Cancelled. Nothing else moves a Decision's status: finishing or
  cancelling its work or context leaves it where it is. Linking an earlier Decision as
  Replaces from Add relationship is only a link; its status is moved by hand. No API or kernel
  change. Not in the Pilot yet.


### GEN-14 — Problems track unresolved situations that need thought or action
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- A Problem is a durable object representing an unresolved situation or question that needs
  thought or action.
- The Problem creation and edit form should include **Title**, **Description**,
  **Date identified**, **Area**, **Status**, **Impact**, and **Relationships**.
- Title is required. The remaining fields are optional unless later Problem workflows
  establish a reason to require them.
- Date identified should default to the Problem's capture or creation date and remain
  editable afterward.
- Impact is a free-text field rather than a fixed Low / Medium / High rating.
- The Problem statuses are **Open**, **Working**, and **Resolved**.
- New Problems default to Open. Working means I am actively investigating or addressing the
  Problem. Resolved means it no longer needs further thought or action.
- A Problem may be created independently or contextually from another object.
- From a Problem detail screen, I should be able to create a related Decision, Goal,
  Project, or Task when that is the appropriate outcome or next step.
- Creating one of those objects from a Problem should automatically prepopulate the Problem
  relationship and show it in the new object's form.
- Creating related work or recording a Decision must not silently mark the Problem Resolved.
  Resolution remains an explicit Status change because the new object may represent only
  one part of the response.
- When changing a Problem to Resolved, allow optional resolution notes but do not require
  them or show an additional mandatory completion dialog.
- Problems remain editable after creation, with chronological change history following
  GEN-4.
- Problem editing should follow BROWSE-2: read-only detail first, explicit Edit, and
  explicit Save or Cancel.
- Problem must be available from global **New**, which opens the full type-specific form.
- A Problem created through the full global **New** form should also be flagged for Inbox
  triage. Deliberately entering its details does not bypass the Inbox decision workflow.
- Selecting Problem in quick capture immediately creates the same durable Problem object
  with Status Open, Date identified set from the capture date, and its other optional fields
  initially empty. It is also flagged for Inbox triage.
- Quick capture and global **New** are two entry paths into the same Problem type, not two
  different Problem concepts and not a later promotion from one object into another.

**Ontology fit (Claude):**
- Maps to: the existing **Problem** subject (the ontology's reuse-by-title anchor, §6). Fields
  are attributes — `date_identified` (default = capture / creation date), `impact` (free
  text), `area` (D1) — plus Description; Status by `state_change` (D7: Open / Working /
  Resolved). Both entry paths create the *same* Problem type: quick capture (D4 / CAP-1) makes
  it with Status Open + date-from-capture, and global **New** opens the full form — both
  flagged for Inbox triage.
- Kernel delta: none structural of its own — Problem exists; rides D4 (capture), D7 (status),
  D1 (Area), INBOX-1 (triage marker). The one soft spot is the Problem→work relation (below).
- Implications: creating a related Decision / Goal / Project / Task from a Problem must **not**
  auto-resolve it — resolution stays an explicit `state_change`; the new object relates back to
  the Problem.
- **Resolved (2026-09-14) — it's a `results_in` chain:** a Problem **`results_in`** Ideas that
  might solve it, and an Idea **`results_in`** (a.k.a. "promotes to") a new Project / Task /
  Goal. A Problem may also `results_in` a Project / Task / Goal **directly**, skipping Ideas,
  when it's simple enough. So "addresses" = the existing `results_in` (from = the source that
  led to it, to = the produced work) — no new edge type. Resolution of the Problem itself stays
  an explicit `state_change`.
- Open decision: does capture **reuse** an existing same-title Problem (the reuse-by-title
  anchor, §6) or always create new?


### GEN-15 — People and AI agents share one filterable directory
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Humans and virtual AI agents should appear together in one **People / Agents** directory
  rather than requiring separate navigation or management screens.
- Provide a clear filter for **All**, **Humans**, and **AI agents**. Filtering should update
  the list immediately and retain the selected filter when I leave and return.
- The creation and edit form should include **Name**, **Human / AI type**,
  **Role or relationship**, **Description**, **Contact / reference information**,
  **Notes**, **Tags**, and **Relationships**.
- Name and Human / AI type are required. The other fields are optional.
- Use type-appropriate labels or hints where helpful, but keep the common form and directory
  structure consistent between humans and AI agents.
- People and AI agents should be archived when they are no longer active or relevant. Pilot
  does not need permanent deletion as the normal removal workflow.
- Archived records should be hidden from the normal directory and selection controls but
  available through an Archived filter, where they can be reviewed or restored.
- A Person or Agent detail screen should group related Commitments, Tasks, Appointments,
  delegated work, and other related objects so I can understand the context at a glance.
- Selectors used by Commitments, Appointments, delegation, and Relationships should search
  the same combined directory and visually distinguish humans from AI agents.
- In Pilot, AI agents are tracked as records only. LifeOS should not attempt to launch,
  message, control, or monitor an agent from this UI.
- AI agents will query LifeOS through their own integration path; the Pilot UI should not
  imply that LifeOS initiates those interactions.
- People / Agent editing should follow BROWSE-2: read-only detail first, explicit Edit, and
  explicit Save or Cancel.

**Ontology fit (Claude):**
- Maps to: the existing **Person** subject; an **AI agent is a Person with a type attribute**
  (`person_kind` = human | ai), not a new type. Role, contact / reference, description, and
  notes are attributes; Tags (GEN-1) and Relationships as usual. Archive via D9 (no delete).
  The directory + All / Humans / AI filter are reads; the detail screen's grouped Commitments /
  Tasks / Appointments / delegated work are reads over incoming relations.
- Kernel delta: none of its own — Person exists; the human / AI split is one attribute;
  archive is D9.
- A Person's photo (added 2026-11-13, Chris's ask): optional, for a human or an AI agent. It's
  an artifact with bytes, as a food photo is, and `attributes.photo` holds its id. Only its own
  verb writes it (`bsk person photo`, `POST /api/people/{id}/photo`, the Person's page), so
  `ReservedAttributes` refuses it to `bsk set` and the edit form. It shows on the People page,
  the Person's page and the Connected agents card of an agent acting as that Person.
- Implications: one directory backs every Person selector — Commitment owner (GEN-12), Inbox
  Delegate (INBOX-3), Appointment attendees (CAL-1), and AI-authored captures (CAP-3) all point
  here. Contact details are plain attributes (fine for a single-user local Pilot). AI agents
  are records only in the Pilot; the integration path is out of scope.
- Open decisions: the `person_kind` attribute key; whether agents grow distinct fields later.


### GEN-16 — Vision is composed from Identity Statements and long-term Goals
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Vision is not a separate entity, editable document, or object type in LifeOS.
- Do not offer Vision in global **New** and do not build a Vision creation or edit form.
- When the UI presents my Vision, compose it from my Identity Statements and long-term
  Goals. Identity Statements describe who I am; long-term Goals describe the outcomes I am
  working toward.
- Treat a Goal as long-term when its Target date is more than two years beyond the current
  date. Use this as a rolling threshold rather than a hard-coded calendar year.
- Provide Vision as a top-level navigation destination in the Pilot.
- A Vision presentation should link each included Identity Statement and Goal to its normal
  detail view rather than copying it into separately editable Vision content.
- Changes to Vision happen by editing the underlying Identity Statements and Goals. There is
  no separate Vision status, lifecycle, save action, or change history.
- History remains attached to the underlying Identity Statements and Goals so the composed
  Vision always reflects their current state while preserving their individual histories.
- Reviews may surface this composed Vision as higher-horizon context, especially during
  monthly and yearly reflection and planning, without creating a new Vision record.
- The Pilot may use a simple grouped presentation: **Who I am** for Identity Statements and
  **Where I am going** for long-term Goals. Additional visual polish belongs to Production.
- Hide archived Identity Statements and completed, cancelled, or otherwise inactive Goals
  from the default Vision presentation. Provide an explicit way to include them when I want
  historical context without mixing them into the normal view.
- Allow me to arrange the Identity Statements and long-term Goals in my own persistent order
  within their respective Vision groups. Do not replace my order with alphabetical or
  target-date sorting.
- Journal entries should not appear inline in Vision. They remain available through the
  linked Identity Statement and Goal detail screens.

**Ontology fit (Claude):**
- Maps to: **not a subject** — a composed, derived **read**. "Who I am" = non-archived Values
  (GEN-11); "Where I am going" = long-term Goals, i.e. Goals whose `target_date` is more than
  ~2 years out (a rolling query predicate, not a stored flag) and still active. Each shown item
  links to its normal detail view; there is no Vision entity, status, or history.
- Kernel delta: none structural — a query over Values + Goals. The only stored bit is the
  **manual Vision ordering** you set within each group — a small per-item attribute
  (`vision_order`) or a tiny ordered-list setting.
- Implications: Vision always reflects the current Values / Goals (edit those to change it);
  archived Values and inactive Goals drop out by default via D9 + status. Journals never appear
  inline (they stay on the item's detail).
- Open decisions: where the manual ordering lives (per-item `vision_order` attribute vs one
  ordered-list setting) — a "view-ordering" question that may recur.

**Update (2026-11-13 — Vision in two tabs):** Chris, from his phone: "separate out Identity
and Goals as different tabs at the top. by default, the 'Identity Statements' are shown, but I
can click goals to see my goals instead." The page's two groups are now tabs, **Identity
statements** (the default) and **Goals**, each the same gallery as before. The tab is in the
address (`/vision?view=goals`), so coming back from a goal's detail lands on the goals again.


### GEN-17 — Combine in-system relations and external links in one "Connections" section
Horizon:    Production
Definition: active
Build:      mapped

**Workflow (Chris):**
- On an item's detail pane, present a single section that groups the two ways an item is
  connected to other things: **relationships to other LifeOS subjects** (internal) and
  **external URL links** (outward). They answer the same question — "what is this connected
  to?" — so I want them under one heading rather than scattered.
- Name the section for the container, not for either half — e.g. **Connections** — with two
  clearly-labeled subsections beneath it: **Relationships** (in-system) and **Links**
  (external). Order relationships first, links second.
- The **Relationships** subsection is the existing relation edges to other subjects (the
  `serves` / `results_in` / `supersedes` graph).
- The **Links** subsection is a list of external URLs. Each entry has a **name** and a
  **URL** (plus an optional **type** hint like `notion`, `supabase`, `github`). It must
  support **multiple entries** on one item — e.g. a "Notion" link and a separate "Supabase
  project" link on the same Project.
- Keep the two subsections visually and conceptually distinct, the same discipline GEN-1
  applies to Tags vs Relations. A URL is not "serving" anything, and the UI must never let
  that blur: adding a *relationship* opens a subject picker + relation-type choice; adding a
  *link* is just name + URL + optional type — no picker, no graph.
- Adding, editing, and removing links is available at creation and later, the same as Tags
  and Relationships (GEN-6 / GEN-7).
- Activating a link opens it in the OS default browser (same behavior as CAP-5).
- People-association is **not** part of this section — it stays its own thing (GEN-15).

**Ontology fit (Claude):**
- Maps to: two existing primitives shown together, plus one new attribute. **Relationships**
  = `bsk.subject_relation` edges (read through `v_subject_relation`), unchanged. **Links** =
  a new **`attributes.references[]`** array on the subject — a list of `{ "type", "name",
  "url" }` objects. This is a *soft-reference property*, mirroring the People-association
  (`attributes.people[]`, migration 0019): stored in the typed-jsonb subject table, owned by
  the parent item, stateless, and supporting several entries per item. **Zero DDL.**
- **Boundary vs CAP-4 / CAP-5 (the other "reference item"):** those are *captures* — an
  event + artifact that enters the Inbox and can be promoted/related as a standalone item
  with its own identity. `attributes.references[]` is the opposite shape: an **inert property
  of an existing subject**, a pinned link in that item's detail pane, never an Inbox capture.
  The same URL on two items is two independent copies here, by design.
- Kernel delta: **none for storage** — writing `attributes.references[]` rides the existing
  `bsk set` write path. *Optional, non-blocking:* a `bsk.v_reference` flattening view
  (parallel to `v_person_association`) if reverse lookup is ever wanted — "every item that
  links to this URL" or "every item with a `supabase` link" — for a UI list or a diagnostic.
- Implications & constraints: combining the *presentation* is fine; combining the *primitives*
  is not. Relations are typed, directional, provenanced edges that are load-bearing for the
  alignment graph and diagnostics; references are inert external pointers that drive nothing.
  The shared "Connections" header must keep the two subsections unmistakably separate — the
  same reason GEN-1 keeps Tag and Relate distinct. A `references[]` entry has **no identity
  of its own**; if reuse-by-identity ever matters ("what all points at this URL?"), that is
  the signal to promote references to a first-class `Reference` **subject** (with a URN and
  `concerns` edges) — the same "earn your table" path Problem took.
- Open decisions: (1) **`type` as open free-text string vs a controlled `ReferenceTypes`
  enum + CHECK** — start open (it's a rendering hint, not an invariant that keeps the record
  honest); graduate to an enum only if a subtype must *drive behavior* (special opener,
  link-rot checking). (2) Whether to later let a captured URL (CAP-5) be *attached into* an
  item's `references[]`, unifying capture-then-pin. (3) Whether People-association eventually
  joins the same "Connections" umbrella or stays separate (lean: separate).


### CAL-1 — Appointments support manual calendar-style scheduling
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-11-08 — on the web):** Focus has a *Today's appointments* card (`GET
/api/appointments?on=`, the home-zone day by default): all-day first, then by start time, each
with its time, title, location and status; choosing one opens it in Browse. An occurrence
shows its series' times and place when it has none of its own, and a series template never
shows as an appointment of its own. A repeating Appointment's detail has **Make occurrences**
through a day, three months ahead by default (`POST /api/appointments/{id}/materialize`, the
twin of `bsk materialize`); running it again only makes the dates still missing. Occurrences
are anchored on the series' `start_date`, or the day it was made, not its `date`.

**Update (2026-11-13, code review CR65):** each new occurrence carries `attributes.occurrence`,
the date of the pattern it stands for, beside `attributes.date`, the day it's on. Moving an
occurrence to another day keeps its slot, so Make occurrences doesn't make that date again;
`series` and `occurrence` are set only by Materialize. One run reaches at most two years past
today and makes at most 750; occurrences are made under a lock per series, and migration 0064
keys (series, occurrence), so two runs at once make each date once. Occurrences made before
this have no `occurrence` and stand for their `date`.

**Workflow (Chris):**
- Pilot Appointments are entered and maintained manually. Synchronization with an external
  calendar is deferred to a later phase.
- Use a familiar calendar-style creation and edit form with **Title**, **Date**,
  **Start time**, **End time**, **All day**, **Location**, **Meeting link**,
  **People / attendees**, **Recurrence**, **Area**, **Status**, **Notes**, and
  **Relationships**.
- Title, date, and the applicable start/end values are required. The other fields are
  optional.
- Selecting All day should replace or disable the time controls rather than requiring
  meaningless start and end times.
- Start and end values should use the local time zone by default and validate that the end
  does not precede the start.
- One-time and recurring Appointments should use the same form. Recurrence controls should
  appear only when recurrence is enabled.
- The Appointment statuses are **Scheduled**, **Completed**, **Cancelled**, and **Missed**.
- New Appointments default to Scheduled.
- Do not change an Appointment automatically to Missed merely because its end time has
  passed. I will set Completed, Cancelled, or Missed myself.
- Status changes remain editable with chronological history following GEN-4.
- Each occurrence of a recurring Appointment should have its own editable Status so one
  missed or cancelled occurrence does not rewrite the status of the entire series.
- Today's Appointments should appear prominently on the Dashboard in chronological order,
  with their time, title, and current status visible at a glance.
- Activating an Appointment from the Dashboard should open its normal detail view without
  requiring me to find it again in Browse.
- Appointment creation should be available through global **New** and may prepopulate Area
  or Relationships when invoked from a valid contextual object screen.
- Dashboard and Browse are sufficient for Pilot Appointment access. Do not build a dedicated
  day, week, month, or agenda Calendar screen in the Pilot.
- Appointment-focused views should contain Appointments rather than mixing Scheduled Tasks
  or dated Commitments into a calendar-style presentation.
- Do not require reminders in Pilot or Pilot phase 2. Reminder behavior is deferred to a
  later phase.
- Appointment editing should follow BROWSE-2: read-only detail first, explicit Edit, and
  explicit Save or Cancel.

**Ontology fit (Claude):**
- Maps to (D10): a new **Appointment** subject type. Time fields (`date`, `start`, `end`,
  `all_day`, `location`, `meeting_link`), `area` (D1), and notes are attributes. Status is
  per-**occurrence** (D7: Scheduled / Completed / Cancelled / Missed). Recurrence via D8.
- Kernel delta (needs-kernel): the **Appointment type** (D10) + **materialized recurring
  occurrences** — each occurrence its own status-bearing record (the deliberate D10 divergence
  from Habit's *projected* occurrences) + recurrence (D8). **Attendees** link to `Person`
  subjects, but "attendee" isn't a `serves` / `results_in` / `supersedes` meaning — see the
  People-association item.
- Implications: no dedicated calendar screen in the Pilot (Dashboard + Browse only); an
  Appointment view shows only Appointments, never dated Tasks / Commitments. Status is never
  auto-advanced to Missed — the user sets it.
- Open decisions: **how People links meaning "attendee / involves" are modeled** — a generic
  association relation vs a Person-ref attribute (recurs across Appointments, Commitments,
  delegation, Task `waiting_for`). Lean: a Person-ref attribute for the Pilot. **Settled
  (kernel Phase 11):** the attribute. `attributes.people` holds Person references with a role
  (attendee, owner, assignee, waiting_for or involves), written by `bsk involve`
  (`PeopleService`), not a relation.



### CAP-1 — I want to be able to quickly capture a note, idea, problem from anywhere in the app
Horizon:    Pilot phase 2
Definition: active
Build:      built

**Update (2027-01-01 — Spark):** Chris renamed the plain capture from Note to **Spark**; a Note
is now a lasting page that agents write (the second-brain plan). The web, `bsk`, `/mcp` and the
desktop strip all say Spark. Its event is still a `note` in the log, which can't change and which
other streams share, and a caller that still sends `Note` gets a Spark. The strip has a Spark box
too: typed in the top bar or the panel, with the same choice and keys. Below, "note" is the older
word for a Spark.

**Update (2026-11-15 — what's built):** the web's Capture does this. Alt+N, the Capture
button in the top bar and the command palette open one dialog with the cursor in a multi-line
box and a tabbable Spark / Idea / Problem choice (Spark first). Enter submits, Ctrl+Enter breaks
the line, Escape discards, a blank capture is refused, and a failure stays in the dialog with
the text and type kept, so a retry needs no retyping (it sends the same request id, so a
retry whose first try landed doesn't capture twice; code review CR108). A Note is a `note`
event flagged to the Inbox; an Idea or a Problem is made at once with the capture concerning
it and flagged, in one write (`InboxFilingService`, CR114), titled by the text's first line.
The same path serves `bsk capture`, the API and an agent's `capture`. **Not built**, since a
web page can't: the system-wide hotkey while LifeOS isn't focused, capture while it's
minimized to the tray, and several capture dialogs open at once, tiled. The WinForms Pilot
has only its Inbox's New note (a note, through `bsk capture`).

**Workflow (Chris):**
- A system-wide global hotkey brings up the capture dialog even when LifeOS is not the
  focused application.
- Use Alt+N as the provisional Pilot hotkey. The final shortcut has not been decided yet.
- Keep system-wide capture available while the main LifeOS window is minimized to the
  system tray.
- Always visible button on the UI does the same thing (eg in a top banner/frame)
- auto focus cursor in the text box so I can just start typing immediately
- The most ubiquitous action that I want to make quick and easy.
- the dialog can have a simply 1 click selector (tabbable also) to choose what type it is. Default: note
- Note, Idea, and Problem should all use the same simple text box during quick capture. Do
  not introduce type-specific fields into this popup.
- A captured Problem immediately creates the durable Problem defined by GEN-14 rather than
  a temporary capture that must later be promoted. Derive its Title from the captured text,
  preserve the full text as its Description, default Status to Open, and default Date
  identified to the capture date.
- The additional Problem fields remain available through its normal detail editor after
  capture; they must not slow down the quick-capture dialog.
- All captures default to the inbox. There must be an initial triage (but by design, it can be in the future)
- Many capture notes are just 1 liners, but the text box should be multi-line just in case, so I can see the entire message as I type.
- Pressing Enter should submit the capture. I should also be able to Tab to the Submit button
  and activate it with Enter.
- Ctrl+Enter should insert a line break within the multiline text box rather than submitting.
- Tabbing to the Note / Idea / Problem selector is sufficient. Direct per-type keyboard
  shortcuts are not required.
- Pressing Escape should immediately discard the current draft and close that capture
  dialog without an additional warning.
- If the global hotkey is pressed while another capture dialog is open, create another
  independent capture dialog rather than focusing or replacing the existing one.
- Place concurrent capture dialogs using window tiling so they do not open in the same
  location and I can see each draft at the same time.
- Submitting or cancelling one capture dialog must not affect the content or selected type
  in any other open capture dialog.
- On successful capture, close the popup immediately. Do not show an additional confirmation
  dialog; closing the popup is sufficient feedback.
- Do not require a separate title. Derive the display title automatically from the entered
  text while preserving the complete original content.
- Do not submit blank or whitespace-only content.
- If saving fails, keep the popup open, preserve everything I entered and the selected type,
  and show the error within the dialog so I can retry without retyping.

**Ontology fit (Claude):**
- Maps to (D4 — capture bifurcates by type):
  - **Note** → a `note` event + artifact (the plain, reference-ish capture), flagged for the
    Inbox via the triage marker (INBOX-1).
  - **Problem** → **immediately a `Problem` subject** (GEN-14): Title derived from the text,
    full text as Description, Status `Open`, Date identified = capture date; flagged for triage.
  - **Idea** → **immediately an `Idea` subject** (CAP-6): full text, derived Title, Status
    `New`; flagged for triage.
  (Document / URL flavors are CAP-4 / CAP-5 — events + reference.) All land in the Inbox.
- Kernel delta: the **bifurcated capture path** (D4) — create an *event* (note) or a
  *subject* (idea / problem) from the same dialog — plus **flag-on-create** so a freshly
  created capture subject enters the triage queue (the INBOX-1 marker on a subject, not only an
  event). **Shipped:** kernel Phase 7, and since code review CR114 one write for the Idea or
  Problem, its edge from the capture and its flag (`InboxFilingService`,
  `SubjectService.CreateFromCaptureAsync`), the same from every door.
- Implications: **"promote" now splits** — a `note` (event) promotes *into* a subject, while an
  `Idea` (already a subject) "promotes" *to another type* by creating it, adding a `results_in`
  edge from the Idea, and setting the Idea `Promoted` (CAP-6). Concurrency, hotkeys, and
  title-derivation stay app-side.
- Open decisions: does capturing a Problem **reuse an existing same-title Problem** (the
  ontology's reuse-by-title anchor, §6) or always create new? **Settled by what's built:** it
  reuses it. A Problem's title is unique (migration 0006), so a captured Problem of a title
  already there files the capture to that Problem and flags it. Does a plain `note` keep any
  flavor tag at all now that idea / problem are their own subjects? *(Supersedes the earlier
  A / B / C flavored-note mapping, now retired.)*


### CAP-2 — I want Voice mode for captures. 
Horizon:    Pilot phase 2
Definition: active
Build:      built

**Update (2027-01-01 — the desktop strip):** the strip records too, by the same rules: live words,
a review before it's sent, Keep audio off unless it's asked for or the words are missing. The
words come from speech models that run on the PC itself, so the audio isn't sent anywhere to be
written down. A small one shows them every second or so while Chris talks, and they may change
as he goes on; when he stops, a more careful one writes down the whole recording in their
place. Each is downloaded once, the first time (60 and 190 MB).

**Update (2026-11-16 — a phone dictates with its keyboard):** on a phone or tablet the dialog
doesn't record: it opens the transcript box, the keyboard's own mic (Gboard's voice typing) writes
the words, and they go as a voice capture with no audio. Capture waits for words. Chrome on
Android gives the microphone to one listener at a time, so while the page recorded, its speech
recognition heard nothing: Chris's first daily reflection dictated on his phone (2026-11-15) kept
only its recording, and the nightly sweep files only words. Chris chose this over recording only
on the phone (Chrome on Android stops listening at every pause) and transcription on a server (an
outside service and a key). On a laptop it records and transcribes as before, and a recording
with no words now says so in review instead of saving silently, adding for a review's reflection
that the sweep needs the words typed in.

**Update (2026-11-08 — live on the web):** `POST /api/capture/voice` takes the transcript and,
only when **Keep audio** is on or there's no transcript, the recording (multipart). A
transcript-only note is a `voice` event with no audio; one with no transcript keeps its audio
and shows in the Inbox as *Needs transcription*. Idea and Problem are made at once (D4) with the
voice event concerning them, so a kept recording shows in their Files. Still not possible from a
web page: Alt+V while the app is minimized to the tray (it works while LifeOS has focus), and the
WinForms Pilot has no voice capture.

**Update (2026-09-20 — kernel landed):** the `voice` write path and managed binary-artifact
storage shipped (`bsk voice`; migration 0022 `artifact_blob`, bytea + `IArtifactBlobStore`
port), closing this requirement's two `needs-kernel` deltas. A mock-first voice capture also
exists in the Production web UI (wired onto the quick-capture seam). Build moves
`needs-kernel → building`: the kernel dependency is done, but the end-to-end voice-capture UI
(live transcription, review mode, keep-audio) is not yet live in either surface.

**Workflow (Chris):**
- Alt+V is the system-wide hotkey for voice capture. It should remain available while the
  main LifeOS window is minimized to the system tray.
- Invoking voice capture should begin microphone recording immediately without requiring a
  separate Record action.
- Show an unmistakable recording indicator so I can tell that the microphone is active.
- Show a live volume/audio-level bar while recording so I can tell at a glance whether the
  microphone is detecting my speech.
- Transcribe speech live in real time and display the growing transcript in the capture
  window.
- While recording, pressing Enter or selecting a visible Stop button should stop the
  microphone and move the capture into review mode.
- Stopping recording should not submit automatically. I should be able to review and edit
  the transcript before explicitly submitting the capture.
- Review mode should provide audio playback so I can compare the recording with the live
  transcript before making corrections.
- Keep the recording available temporarily for review and playback even when **Keep audio**
  is not selected. After successful submission, discard it unless retention is required by
  **Keep audio** or transcription failure.
- Pressing Escape should immediately cancel the voice capture and discard its transcript
  and temporary audio without an additional warning.
- If Alt+V is pressed while a voice-capture window is already open, do not start another
  recording. Focus the existing voice-capture window instead.
- Voice capture should provide the same tabbable Note / Idea / Problem selector as keyboard
  capture, with Note selected by default.
- The default behavior is **transcript only**. Do not retain the audio recording after a
  successful transcription unless I select a **Keep audio** checkbox for that capture.
- When **Keep audio** is selected, save the original recording with the transcript so it can
  be retrieved later.
- If transcription fails, preserve the audio and place it in the Inbox for later processing
  even when **Keep audio** was not selected. The transcript-only default must not cause the
  only usable copy of a failed capture to be discarded.
- Clearly identify a failed-transcription Inbox item as needing transcription or manual
  processing.
- A successful voice capture should enter the same Inbox triage workflow as a keyboard
  capture.

**Ontology fit (Claude):**
- Maps to: the **`voice` event kind** — which already exists in the ontology but has **no
  `bsk` write path today** (one of the 4 unreachable kinds). Audio = a binary artifact; the
  transcript = the event's text content. Note / Idea / Problem flavor per D4. Enters the
  same inbox via the triage marker (INBOX-1).
- Kernel delta: a `bsk` write verb for `voice` events (closes an unreachable kind);
  **managed binary artifact storage** for the audio (shared with CAP-4 / JOURNAL-2 — see
  backlog). The transcription itself is app-side, not kernel.
- Implications: "Keep audio" = retain the binary artifact; transcript-only = discard it
  after success; failed transcription = keep audio + flag to inbox as needing processing.
- Open decisions: where audio bytes live (DB large object vs a managed file dir) — one
  decision shared across all binary attachments. **Settled:** neither. Migration 0022 kept
  bytes in Postgres (`bsk.artifact_blob`, bytea, deduped by content hash), and since 0035 they
  go to Supabase Storage (`artifacts/<sha256>`, never overwritten) wherever it's configured,
  as on staging; only a database on this machine keeps them in Postgres
  ([binary-artifacts.md](binary-artifacts.md)).

### CAP-3 - I want AI assist mode for captures
Horizon:    Production
Definition: active
Build:      mapped

**Workflow (Chris):**
- Voice activated wake up AI (if needed), then I just speak freely to give an AI instructions on what to capture.
- The AI will interpret my intent and capture the necessary content from its own interpretation.

**Ontology fit (Claude):**
- Maps to: an **AI-authored capture** — provenance `derived` / `observed`, written through
  `bsk` by an agent (the single-writer invariant already treats agents as callers). The AI
  may emit a note / idea / problem or a structured subject; provenance keeps it
  distinguishable from `declared` human capture.
- Kernel delta: none to the ontology (provenance + agent-as-caller exist); needs the AI
  integration and, for attribution, the agent modeled as a (virtual) `Person` the event can
  reference. Production horizon.
- Implications: ties to INBOX-3 delegation-to-AI (virtual-agent People) and CAP-2's voice
  front-end.
- Open decisions: how "who captured this" is attributed (a virtual `Person` vs a provenance
  source string).

### CAP-4 — I want to capture "documents" (represented as attachments)
Horizon:    Pilot phase 2
Definition: active
Build:      built

**Update (2026-11-08 — live on the web):** Capture's file picker sends `POST
/api/capture/document` (multipart: the file, the description, Note / Idea / Problem). The same
file captured twice is one capture. The Inbox shows the file on its row and in the preview, an
Idea or Problem made from it lists it under Files (`GET /api/subjects/{id}/files`), and Open or
Download fetches the managed copy (`GET /api/artifacts/{id}/content`); a browser can't hand it to
an OS app on double-click. The WinForms Pilot has no document capture.

**Update (2026-09-20 — kernel landed):** managed binary-artifact storage and the `bsk attach`
document/reference write path shipped (migration 0022 `artifact_blob`; note event + binary
artifact, deduped by content hash, flagged to the Inbox per D4), closing this requirement's
`needs-kernel` delta. A mock-first attachment capture also exists in the Production web UI
(Inbox + subject Files). Build moves `needs-kernel → building`: the kernel + copy-into-managed-
store semantics are done; the file-picker capture UI and OS-open-on-double-click are not yet
live.

**Workflow (Chris):**
- Documents should be stored intact for later retrieval workflows
- Attachments should just be an add-on feature to the normal capture flow introduced in pilot phase. So it is in ADDITION to any text description.  For example, I can upload a bank statement PDF, along with a title describing the relevance of it (eg disputed Comcast charge reference statement)
- these captures that have attachments become a "document", which essentially serves as a reference item.
- Use a standard file picker to select the attachment. Drag-and-drop and clipboard paste are
  not required for the Pilot phases.
- Support one attachment per capture for simplicity. Capturing another file creates another
  reference item rather than adding it to the existing capture.
- Copy the selected file into LifeOS-managed storage so the reference remains usable if the
  original file is moved, renamed, or deleted.
- Embedded file preview is not required for Pilot or Pilot phase 2.
- Double-clicking the attachment should open the managed copy in the operating system's
  associated application.
- Production or Someday/Maybe may add in-app previews for common formats such as images and
  PDFs, but the Pilot workflow must not depend on them.


**Ontology fit (Claude):**
- Maps to (D4): a capture-with-attachment is a **`document` / reference flavor** of the one
  capture model — the text description is the event content / title; the file is a **binary
  artifact** copied into managed storage. "Reference item" = a filed capture, not a new
  subject type.
- Kernel delta: **managed binary artifact storage** (shared with CAP-2 audio / JOURNAL-2
  media — one backlog item); the reference flavor (D4); copy-into-managed-store semantics.
- Implications: today's artifact table holds *text* content; binary / large-file handling is
  genuinely new infra. One attachment per capture keeps it simple (another file = another
  reference item).
- Open decisions: blob-in-DB vs managed-file-dir + stored path; retention / dedup.
  **Settled:** as CAP-2's: object storage (Supabase Storage, migration 0035) where configured,
  Postgres (0022) only on a database on this machine. Bytes are deduped by content hash, so the
  same file captured twice is one capture, and kept for good, like the rest of the record.


### CAP-5 — I want to capture URL reference
Horizon:    Pilot phase 2
Definition: active
Build:      mapped

**Update (2026-09-20 — resolved via GEN-17):** a URL reference is **not** its own subject and
is not captured as a standalone item. It is added to an **existing durable subject** as an
`attributes.references[]` entry — the **Links** subsection of that subject's Connections
section (see GEN-17). This resolves the old "distinct `url` flavor vs note-with-url-attribute"
open decision — it is neither; it is a property on a subject — and supersedes the "enter the
Inbox as its own item" workflow bullet below. Because the link rides the existing `bsk set`
write path with no schema change, the D4 `url`-flavor kernel work is no longer needed and
Build moves `needs-kernel → mapped`.

**Workflow (Chris):**
- Capture and retain the live URL as a reference item.
- Storing a snapshot or archived copy of the referenced page is not required for Pilot
  phase 2.
- The URL capture may include descriptive text so I can record why the link matters rather
  than relying only on the address.
- Double-clicking or activating the URL should open it in the operating system's default
  browser.
- URL references should enter the Inbox for normal tagging, relating, editing, and explicit
  triage resolution.


**Ontology fit (Claude):**
- Maps to (GEN-17): an **`attributes.references[]` entry** on an existing durable subject —
  `{ "type": "url", "name", "url" }` — *not* its own subject and *not* a standalone capture
  artifact. The lightest reference type: no snapshot (deferred), no binary storage, no new
  subject, so **no new infra** unlike CAP-4.
- Kernel delta: **none** — writing the link rides the existing `bsk set` write path (the old
  D4 `url`-flavor artifact is no longer used); opening in the default browser is app-side.
- Implications: a URL reference belongs *to* a subject as an inert property; it does not enter
  the Inbox on its own (that was the pre-GEN-17 model). It has no identity of its own — see
  GEN-17 for when a link would instead earn a first-class `Reference` subject.
- Open decisions: resolved — see the GEN-17 update above (URL references are a subject
  property, not a subject or a standalone capture). The remaining sub-question is deferred to
  GEN-17: `type` as an open string vs a controlled enum.


### CAP-6 — Ideas remain lightweight until promoted or rejected
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- An Idea is a lightweight captured thought, not a durable work object with a large
  type-specific form or lifecycle.
- Quick capture should create an Idea with the complete original text, a display Title
  derived from that text, its capture timestamp, and Status New.
- New Ideas enter the Inbox and remain available until I explicitly decide what to do with
  them. Age alone must not close, delete, or promote an Idea.
- The Idea statuses are **New**, **Promoted**, and **Rejected**.
- New means I have not yet converted the Idea into a durable, actionable, or otherwise
  trackable object.
- Promoted means I converted it into a Goal, Project, Task, Problem, Decision, or another
  supported trackable object.
- Rejected means I decided against the Idea. Rejection should preserve the Idea and its
  history while hiding it from normal active views; it is the Idea's archival outcome, not
  permanent deletion.
- Provide explicit Promote and Reject actions during Inbox triage and from the Idea's detail
  view.
- Promote should ask me for the destination object type, open that type's normal creation
  form with applicable Idea content prepopulated, and allow me to review or edit it before
  saving.
- A successful promotion should automatically relate the resulting object to the source
  Idea, set the Idea to Promoted, and resolve its Inbox triage state.
- If creation or relationship saving fails, keep the Idea New and in the Inbox, preserve my
  entered values, and do not report the promotion as successful.
- Reject should set the Idea to Rejected and resolve its Inbox triage state without deleting
  the captured content.
- Editing, tagging, or relating a New Idea without using Promote or Reject must not remove it
  from the Inbox, following INBOX-4.
- Global **New** does not need a separate full Idea form; Capture is the Pilot entry path for
  Ideas.
- Idea content and status remain editable with chronological change history following GEN-4.

**Ontology fit (Claude):**
- Maps to: the existing **Idea** subject, created on capture (CAP-1 / D4) with Status `New`.
  Statuses New / Promoted / Rejected (D7). **Promote** = create the target subject
  (Goal / Project / Task / Problem / Decision), add a **`results_in`** edge from the Idea to it,
  and set the Idea `Promoted` — the subject→subject "promote" from D4 (Problem→Idea→work is one
  `results_in` chain; see GEN-14). **Reject** = set the terminal `Rejected` status, which — like
  Completed / Cancelled — drops the Idea from default active views while preserving it.
- Kernel delta: none of its own — Idea exists; rides D4 (capture + split promote), D7 (status),
  D9 (Rejected = archived), INBOX-1 (triage marker).
- Implications: an Idea stays deliberately lightweight — no big form, a 3-status lifecycle;
  Capture is its only entry path (no global-New Idea form). Editing / tagging / relating a New
  Idea does not resolve it (INBOX-4); only Promote or Reject does.
- **Resolved (2026-09-14): Rejected is a (terminal) status** (D7), not the archive flag — like
  Completed / Cancelled it hides the Idea from default active views; the universal archive flag
  (D9) stays a separate, orthogonal mechanism. No blocking open decisions.


### CAP-7 — Log something I did that was never a Task
Horizon:    Pilot
Definition: drafting
Build:      building

**Workflow (Chris, 2027-01-01):**
- Things I've just done that were never a Task should be logged too, to build a more complete
  record of my life.

**Status (2027-01-01):** built in the kernel, the API, `bsk`, the agent tool, the web and the
desktop strip, as Chris found the drawings reasonable. On the web it's Capture's **Did it** (typed or spoken, with its
day and the items it's about) and the reviews' **Things I did**, which takes the recap's Completed tasks.
On the strip it's the Spark box's **Did it** (typed or spoken, with its day; what it's about is
picked on the web) and **Done today** under today's tasks.

**Ontology fit (Claude):**
- Maps to: an `activity` event whose payload has the words as `text`, with a `concerns` edge to
  each item it's about. `ActivityService` writes it, as `bsk log activity "..." [--on <day>]
  [--about <item>]`, `POST /api/done` and the agents' `log_done`.
- Kernel delta: none. Only the day is known, so one logged for an earlier day is stored at noon of
  it. A day ahead is refused.
- It's a record, so it isn't flagged into the Inbox.
- `GET /api/done?from=&to=` reads what was logged and the Tasks completed over some days together,
  for Done today and the reviews. An activity that breached a Commitment is left out.
- **Corrected or removed (Chris asked for it, 2027-01-02):** the log is append-only, so a correction
  is a new `activity` event whose payload's `done` names the entry, with the new words, day and
  items; a removal's says `voided` and has no words (migration 0081). The newest is how the entry
  reads, everywhere it's read. On the web each logged entry in **Things I did** has Edit and Remove,
  which asks first. Also `bsk log correct|remove <id>`, `POST /api/done/{id}` and `/{id}/delete`, and
  the agents' `correct_done`, which changes only what that agent wrote. An entry that's evidence for
  a Commitment, or a breach of one, is refused.
- Open decisions: whether it earns rewards (it earns nothing until Chris says so).


### CAP-8 — Do it: capture a task and start it at once
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris, 2027-01-01):**
- A quick **Do it** beside **Did it**: capture a new task and put it in focus, to do it, time it and
  complete it very efficiently. Only on the desktop strip.

**Built (2027-01-01):**
- **Do it** is a choice in the strip's Spark box (typed or spoken; no recording is kept), and a button on the
  strip. On the top bar it starts what's in the box, or waits there for the words; on a rail it
  opens the panel with the cursor ready.
- **Start** makes the Task, titled by the first line with the rest as its description, planned for
  today so it's in the focus list, In progress, with its timer running. It's what the strip
  shows while it runs. The timer that was running is paused (TASKS-2), and the strip says which.
- The strip has **Complete** beside Stop. A Task that Do it started completes at once, without TASKS-2's
  question; any other still asks. The strip remembers which ones until it's quit.

**Ontology fit (Claude):**
- Kernel delta: none. It's `POST /api/subjects`, `/api/status` and `/api/timer` in turn, and trying
  again after a failure carries on where it stopped. The Primary focus stays a Goal and doesn't change.

### JOURNAL-1 — Support append-only plain-text journals on subjects
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- A Journal can be associated with a subject of any type, including Goals, Problems,
  Projects, and Habits.
- Each subject has one Journal that accumulates entries over time.
- Display the Journal as a chronological series of individually timestamped entries.
- Journal entries are append-only. Once an entry is appended, it becomes permanently
  read-only; a correction or clarification must be added as a new entry.
- Plain text is sufficient for the Pilot. Rich formatting and inline media belong to the
  Production requirement JOURNAL-2.
- On the subject detail screen, show the existing Journal history first. Keep editor controls
  hidden in the normal read view.
- Provide an obvious **Append** action that reveals a plain-text editor at the bottom of the
  history, near where the new entry will appear.
- After appending, return to the clean read view and show the new timestamped entry in the
  chronology.
- Journaling about a subject will be a common action because it records evolving thoughts
  about that subject over time.
- Creating a separate Note and relating it to the subject remains a different valid workflow;
  the UI should not imply that every thought concerning a subject must be appended to its
  Journal.

**Ontology fit (Claude):**
- Maps to: **`journal` events, each `concerns` the subject** — and append-only immutability
  is an *exact* fit for "entries are permanently read-only; a correction is a new entry."
  "One Journal per subject" is a **projection** (all journal-kind events concerning that
  subject, chronological), not a stored container.
- Kernel delta: minimal — `bsk journal <subject>` journals and relates atomically through
  `JournalService`, as the API and `/mcp` do (code review CR44, CR63). No ontology change.
- Implications: the cleanest fit in the batch — the append-only spine was built for exactly
  this. "Journal vs a related Note" is a flavor distinction (D4); both are events that
  `concern` the subject.
- Open decisions: a dedicated journal-append verb vs composing the existing two.
  **Settled:** a dedicated verb, `bsk journal <item>`, which writes the entry and its edge in
  one write through `JournalService`, as the API and `/mcp`'s `add_journal_entry` do.


### JOURNAL-2 — Production journals support rich formatting and inline media
Horizon:    Production
Definition: active
Build:      needs-kernel

**Update (2026-09-20):** the shared managed binary-artifact storage this requirement depends
on (also CAP-2 / CAP-4) has landed (migration 0022 `artifact_blob`), so inline-media storage is
now available. Build stays `needs-kernel` because the rich-content format (markdown/HTML) and
the rich-text journal editor itself are still unbuilt.

**Workflow (Chris):**
- Production Journal entries should support headings, lists, bold, italic, and hyperlinks.
- Production Journal entries should support inline images and video.
- A single Journal entry may contain multiple inline images or other media items.
- Rich content should appear in the intended position within the entry rather than being
  collected only as a separate attachment list.
- The read view should render rich content cleanly while continuing to hide editing controls
  until I choose Append.
- The append-only rule from JOURNAL-1 still applies to rich entries: after an entry is saved,
  corrections are made through a new entry rather than editing history.

**Ontology fit (Claude):**
- Maps to: same as JOURNAL-1 (append-only `journal` events) with **rich artifact content**
  (markdown / HTML + inline media artifacts). Append-only is unchanged.
- Kernel delta: rich content format + **inline media storage** (shares the managed binary
  artifact infra with CAP-2 / CAP-4). Production horizon.
- Implications: media items are artifacts referenced inline; no new relation or subject.
- Open decisions: content format (markdown vs HTML); media storage (the shared infra call).




### INBOX-1 — The Inbox is a source-agnostic triage queue, not a capture log
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- The Inbox is **manual triage for anything that needs a processing decision** —
  GTD-style: review an item, then Do / Delegate / Defer / File / Drop. You can also think of the inbox as anything that requires my attention.  This will probably be the 2nd or 3rd most used view of the user interface, because the goal is to keep it to "Inbox Zero" (empty inbox) as much as possible.
> A corrollary to this "Inbox Zero" framing, is that the average number of items in the inbox can itself become a decent measure (though not a complete one) of how well I am keeping on top of concerns in my life.
- Membership is defined by *"this needs a human decision,"* independent of **what** the
  item is (note, idea, email, a nudge) or **where it came from** (I typed it, or — in the
  future — an AI agent read my email and dropped it here for me to triage).
- Membership can ALSO include a notification that results from missed commitments, or other diagnostics, rule breaks, etc. (again, anything that should require my attention is the goalpost)
- An unfinished daily objective should be flagged into the Inbox at the end of the day. It
  remains there until I explicitly decide what to do with it through the normal triage
  workflow; it must not roll into the next day's plan silently.
- Permitted actions depend on the item's type. The UI should show only appropriate actions,
  using the triage behavior specified by INBOX-3.


**Ontology fit (Claude):**
- Maps to: an **explicit triage marker** on an item (asserted membership), *not* the
  current negative inference. Today's pilot query defines the inbox as
  `kind IN ('note','journal') AND not-yet-promoted AND not-yet-related` — every clause is
  wrong under this definition: it filters by kind (should be kind-agnostic), it infers
  membership (a source can't *assert* it), and its only exits are promote/relate.
- Resolution: an item leaves when it's **promoted** (organize → subject), **related**
  (file → `concerns` an existing subject), or **dropped**. Project `v_inbox` =
  *flagged AND not resolved*.
- Most GTD outcomes already have kernel homes; only Drop is a missing primitive:

  | GTD decision | Kernel home |
  |---|---|
  | Do | promote → Task (due today), or log an activity |
  | Defer | promote → Task/Project + due/do-on date (`bsk set`) |
  | Delegate | promote → Commitment/Task + a Person relation ("waiting-for") |
  | File / reference | `bsk relate` (concerns an existing subject) |
  | **Drop** | ⬅ missing — needs a marker |

- Kernel delta: a first-class **triage-flag primitive** (entry), a **Drop** outcome
  (exit), and a `v_inbox` projection. This deliberately reopens the earlier "option (a):
  no dismiss state" simplification — a real triage queue needs "I looked, it's nothing"
  as a recordable outcome, which pure inference cannot express.
- Implications & constraints: append-only means **Drop is a marker, not a delete**;
  membership becomes an *assertable property*, which is exactly the seam a future
  email-reading agent plugs into (it flags; it doesn't need to be a `bsk capture`).
- Open decisions: is resolution **recorded explicitly** (a triage-resolved event with an
  outcome) or **inferred** from promote/relate/drop? (Hybrid: explicit flag on entry +
  explicit Drop; promote/relate stay untouched and count as resolution.) **Settled by
  migration 0021 (the update below):** a hybrid, but not that one. Entry is an explicit
  `flagged` marker; Dismiss and Promote write an explicit marker too; a subject also leaves
  when its status turns terminal (Drop sets it), which `v_inbox` reads rather than a marker.
  Relating doesn't resolve an item (INBOX-4).

**Update (2026-09-16 — attention vs. status, migration 0021):** the built model refines the
above. The Inbox encodes **attention only**; an item's *resolution* lives in its **Status**,
not in the triage marker. So `v_inbox` = flagged **AND non-terminal-status AND non-archived**,
and the two exits split across the axes: **Dismiss** (the former "File" — an attention-only
clear, no status change) and **Drop** (a *subject's* Status → its terminal "it's nothing";
an event has no status, so Drop degrades to Dismiss). Re-flagging is manual, from **Browse →
right-click → Flag to Inbox** (which re-opens a resolved subject first). Full reasoning:
[inbox-attention-vs-status.md](inbox-attention-vs-status.md).


### INBOX-2 — Reaching Inbox Zero is a recurring commitment to myself
Horizon:    Pilot phase 2
Definition: drafting
Build:      unmapped

**Workflow (Chris):**
- Clearing the Inbox should be represented as a recurring Commitment I make to myself,
  rather than as a mandatory step embedded in the daily-review workflow.
- The Commitment is satisfied by reaching Inbox Zero during its applicable period.
- Once the required tracking logic exists, LifeOS should recognize that Inbox Zero was
  reached and satisfy the Commitment automatically; I should not also have to check off a
  separate completion control.
- The automatically determined result should remain inspectable and correctable according
  to the scout's-honor behavior in GEN-5.
- If I do not reach Inbox Zero by the Commitment's deadline, it should use the same missed-
  Commitment tracking and reminder behavior as other Commitments.
- The Dashboard Inbox summary may show both the current Inbox count and the state of this
  Commitment without displaying the full triage queue.
- Open decision: the recurrence and deadline for the Inbox Zero Commitment.

**Ontology fit (Claude):**
- pending


### INBOX-3 — The Inbox provides prioritized, type-specific triage with a selected-item preview
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Present the Inbox as a list with a selected-item preview. I should be able to scan the
  queue while seeing enough content and context to make a processing decision without
  opening every item in a separate window.
- Sort items by interpreted priority when LifeOS can determine a meaningful priority.
  Items whose priority cannot be determined must remain visible in a consistent fallback
  order rather than being hidden or treated as unimportant.
- When an item has no due date, other meaningful date, or determinable priority, sort it
  newest first.
- Do not add manual Inbox ordering, pinning, or priority overrides. The goal is Inbox Zero,
  so managing the queue's sort order should not become a workflow of its own.
- When priority is interpreted rather than manually declared, the preview should provide a
  concise explanation of why the item appears where it does when that explanation is
  available.
- Show the selected item's full content in the preview rather than an abbreviated snippet.
- Every editable item should provide an Edit action that opens the appropriate type-specific
  editor so I can modify its fields. Closing the editor should return me to the same Inbox
  context and refresh the preview with the saved changes.
- Editing an item, including changing its type or fields, must not resolve it or remove it
  from the Inbox. I must still choose an explicit resolution action such as Do, Defer,
  Delegate, File, or Drop.
- Show only the actions appropriate to the selected item's type. The screen should not
  present every theoretical Inbox action when an action would be invalid or meaningless for
  that item.
- **Do** should offer **Mark in progress** or **Mark completed** when those states make
  sense for the selected type. Other item types may expose a different type-appropriate Do
  action rather than being forced into Task-style states.
- **Defer** should support a specific date, a relative number of days, a relative number of
  minutes or hours, **Someday/Maybe**, or open-ended **Postponed** with no date.
- Relative defer choices should be fast to enter, while a specific date remains available
  when precision matters.
- **Delegate** is expected to be used less frequently because I am a solopreneur and will
  mostly delegate to AI agents. It should not dominate the primary triage controls.
- Delegation should allow me to select or update the responsible Person and add or update
  notes. The Person selector must support virtual AI agents as well as human people once AI
  delegation is available.
- After any action, remove the item from the active Inbox when that action resolves the need
  for triage, select the next prioritized item, and provide clear feedback about what
  happened.
- The Pilot should support keyboard-efficient processing. Up and Down arrow keys should move
  the selected item through the Inbox list, and Enter should activate the currently focused
  action or control.
- Keyboard behavior must not bypass required confirmation, including the confirmation for
  Drop.
- Open decision: the phase in which delegation to virtual AI agents first becomes available.

**Ontology fit (Claude):**
- Maps to: composes INBOX-1's **triage marker** with type-specific actions. The GTD exits
  reuse existing verbs — Do = promote→Task / `state_change`; Defer = `attributes.due` (+ the
  Defer variants below); Delegate = an owner link to a `Person` (incl. virtual AI agents as
  People); File = `bsk relate`; Drop = the triage-marker Drop outcome.
- Priority ordering = the diagnostics / derived layer (due-ness, neglect, breach-risk), with
  a newest-first fallback when no priority is computable — a read-only ranking, no stored
  order (matches "no manual pinning").
- Kernel delta: Defer needs richer date semantics — a specific date, relative (+N days /
  hours), **Someday/Maybe**, and open-ended **Postponed (no date)** — likely a small
  `defer_state` attribute alongside `due`. Virtual-agent People = `Person` subjects flagged
  as agents.
- Implications: editing an item (even changing its type) must **not** clear the triage
  marker — only an explicit Do / Defer / Delegate / File / Drop resolves it.
- Deferring to a day is INBOX-5's parking (2027-01-01), a triage marker and not an attribute.
- Open decisions: storage for the rest of Defer (hours, Someday/Maybe, Postponed); when
  virtual-agent delegation first ships.


### INBOX-4 — Tagging and relating organize an item but do not resolve Inbox triage
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- Adding and removing Tags will be one of the most common actions while processing an Inbox
  item. The selected-item view should keep the Tag control readily available.
- Relating the item to another LifeOS object will also be a common action and should be
  available from the selected-item view without opening an unrelated screen.
- Tags and relationships must remain visually and conceptually separate, consistent with
  GEN-1: Tags classify an item, while relationships connect it to another object.
- Adding or removing Tags, or adding a relationship, does not by itself remove the item from
  the Inbox. These actions organize the item but do not answer what I intend to do with it.
- Removing an item from the Inbox requires an explicit GTD-style resolution decision such
  as Do, Defer, Delegate, File, or Drop.
- **File** means retain the item as reference material and resolve it out of the Inbox.
- Filing does not require the item to have a Tag or relationship. I may file an item as a
  standalone reference when no additional classification or connection is useful.
- **Drop** must ask for confirmation before resolving and removing the item from the Inbox.
  The Pilot should not rely on an immediate Drop action followed only by Undo.
- I should be able to organize the item first and then make the resolution decision without
  losing the selected item or the context I just added.

**Update (2026-09-16 — 0021):** the standalone-reference resolution described here as **File**
ships as **Dismiss** — an attention-only clear that resolves the item out with no status
change (distinct from the GTD "File = relate" mapping in INBOX-1/INBOX-3). **Drop** now records
"it's nothing" in the subject's **Status** (a terminal state) rather than a bare marker, and
still confirms. See [inbox-attention-vs-status.md](inbox-attention-vs-status.md).

**Ontology fit (Claude):**
- Maps to: **Tag (GEN-1) and Relate (`bsk relate` / `link`) are organization, not
  resolution** — neither clears the triage marker. Only a GTD resolution (Do / Defer /
  Delegate / **File** / Drop) transitions the marker. File = retain as reference + resolve
  (a marker→resolved transition with a "reference" disposition, no promote required).
- Kernel delta: none beyond INBOX-1's marker + GEN-1 tags — this requirement is mostly a
  **constraint** on when the marker flips (organize actions must leave it set).
- Implications: cleanly separates classification (tags / relations) from triage resolution —
  the marker is the single source of "still needs a decision." Drop stays confirm-gated.
- Open decisions: whether "File" records a distinct reference disposition on the resolved
  marker, or is just Drop-without-discard.


### INBOX-5 — Park an item until a day
Horizon:    Pilot
Definition: drafting
Build:      building

**Workflow (Chris, 2027-01-01):**
- I want to put something aside until a date and have it come back to me then. It covers the
  date and relative-days parts of INBOX-3's **Defer**.

**Status (2027-01-01):** built in the kernel, the API, `bsk`, the agent tool, the web and the
desktop strip, as Chris found the drawings reasonable. On the web it's the Inbox's **Park** and its **Parked** view, where
an item is brought back now or its day changed; one that's back says so.
On the strip each of today's tasks has **Park**, and what came back waits on a card (Open, in the
web's Inbox; Park again; Dismiss), counted on the strip itself.

**Update (2027-01-01 — the strip's Inbox):** Chris captured something on the strip, wanted to park
it, and couldn't: it was in the Inbox, and the strip listed only today's tasks. Its panel now has
two views, **Focus list** and **Inbox**. In the Inbox an item is parked, or opened to read it, make
it a Task (Promote, with its title to change first), dismiss it, or go to it on the web for the
rest (other types, Relate, tags, Drop). Undo puts what was parked or dismissed back.

**Update (2027-01-02 — Do it today):** a Task made there had no date, so it wasn't in the Focus
list. Beside **Make task**, **Do it today** also plans it for today. It doesn't start the timer.

**Update (2027-01-02 — from a Task):** Chris asked for Park on the web for tasks outside the Inbox.
A Task's page has **Park**, and each row of the Tasks page has it too, with the same days to choose
from and an Undo. A parked Task's page says until when, and brings it back now or moves its day.

**Ontology fit (Claude):**
- Maps to: INBOX-1's triage marker with a new state, `parked`, and the home-zone day it comes back
  in `until` (migration 0080). `v_inbox` shows it again from that day and `v_parked` lists what's
  still away, so nothing has to run on the day. `TriageService.ParkAsync` writes it, as `bsk park
  <item> --until <day>`, `POST /api/park` and the agents' `park`; `GET /api/inbox/parked` lists them.
- A parked Task also leaves Focus, and what's built on it, until its day, even when it's due. Its
  due date, do-date and status don't change, and the Tasks page still lists it.
- The newest marker wins: parking again moves the day, flagging brings it back now, dismissing ends it.
- Refused: today or earlier; an archived or finished item, which wouldn't come back; a repeating
  Task's series (park a repetition); and an event that was never in the Inbox.
- Open decisions: the rest of Defer, which is minutes or hours, **Someday/Maybe** and **Postponed**
  with no date.


### REVIEW-0 — Review sessions are recurring commitments with a consistent sequence
Horizon:    Pilot phase 2
Definition: active
Build:      building

**Update (2026-11-16 — the daily and weekly reviews are built):** the API and the live page
came on 2026-11-08 (reviews plan R2, R3). The answers moved into the vault (R5) and were first
used for Sun Nov 15, so REVIEW-1 and REVIEW-2 are `built`. This one stays `building` for what's
left (reviews plan §7):
- monthly reviews (REVIEW-3);
- the guided reflection-then-planning flow;
- a missed review showing wherever other due or missed things do.

**Workflow (Chris):**
- Daily, weekly, and monthly review sessions are commitments I make to myself, not optional
  informational reminders in a separate notification system.
- Their schedules, reminders, due state, and missed state should use the normal Commitment
  tracking experience. A due or missed review should therefore surface wherever other due
  or missed Commitments surface.
- Review-Commitment adherence should remain backfillable and correctable according to
  GEN-5, with the original timing and correction retained in history.
- Daily, weekly, and monthly reviews should be distinct guided experiences suited to their
  different time horizons. They should not merely be the same form with a different title.
- The review types should still share useful reflection prompts where appropriate, including
  **What worked well?** and **What do I want to do differently?**
- If multiple review cadences fall on the same day, they should be completed in this order:
  daily first, then weekly, then monthly. The UI should show this order clearly and guide me
  to the next review without combining them into one session.
- Within every review session, reflection on the previous period comes before planning the
  next period. Once I reach planning, I may move backward to revise a reflection response,
  but the default forward flow should preserve reflection -> planning.
- Completing reflection should lead directly into the appropriate planning step rather than
  returning me to an unrelated screen between the two parts.
- Planning should combine two sources: lessons from the period just reviewed and direction
  from longer-horizon Goals and the current Primary focus.
- Goals are generally multi-week or annual outcomes rather than special daily or weekly
  objects. Focus determines which Goals should be prominent for the current period, while
  Projects, Tasks, Commitments, and Decisions are the primary ways I make progress toward
  those Goals.
- Goal target dates still matter at shorter horizons. A Goal whose target date lands within
  the upcoming week should be surfaced during weekly review and planning.
- The planning UI should keep the relevant prior-period learnings and higher-horizon Goals
  available while I make decisions, so I do not have to remember or repeatedly navigate
  between them.
- This is an iterative planning aid rather than an automatic cascade. I decide what to carry
  forward, change, add, or leave unchanged.
- Review sections and questions should guide me, not act as hard validation rules. I decide
  when the review has served its purpose and explicitly mark the session complete.

**Ontology fit (Claude):**
- Maps to (D3 + D8): a Review is a **subject with a mutable body + an append-only edit trail**
  (D3) — a **new subject type** — whose *scheduling, due, and missed* behavior **composes the
  shared recurrence + missed mechanism (D8)** rather than being a Commitment (the god-type
  resolution). The reflection→planning sequence, the daily→weekly→monthly ordering, and
  "guide, don't hard-validate" are app-side flow. Planning reads Goals + Primary focus (D6).
- Kernel delta (needs-kernel): the **Review subject type** + its **mutable-body-plus-edit-trail**
  storage (D3), and review scheduling / missed via D8.
- Implications: reviews surface as due / missed wherever other recurring obligations do (via
  D8), yet their content is an editable document (D3) — the two halves are deliberately
  different mechanisms. Adherence is backfillable / correctable (GEN-5).
- Open decisions: none beyond D3 / D8 details.

**Update (2026-11-08 — the Review type landed, [reviews plan](reviews-plan.md) R1):** migration
0052 adds `Review`, the 18th subject type, with `bsk.v_review`. A review is daily or weekly, one
per day or per Monday-to-Sunday week named by its Sunday, made the first time it's opened. It's
due at the end of its day; an Open review whose day is over reads as Missed, worked out on every
read rather than written on a schedule (D8), and completing it late keeps the miss. Its statuses
are Open, Completed and Missed. `bsk review open | complete | list` are the verbs. The answers
(D3's edit trail) go to SuperJournal (#29), and Chris chose not to keep them in LifeOS until it's
up (reviews plan §4). Build stays `building`: the API and the live page are next.


### REVIEW-1 — I want to perform daily reviews
Horizon:    Pilot phase 2
Definition: active
Build:      built

**Update (2026-11-16 — answered by dictation, reviews plan R5):** Chris dictated his daily
reflection for Sun Nov 15 on his phone with the keyboard's mic (CAP-2). The sweep filed it as a
vault note, now linked to the review, and Chris checked on staging that the page shows its
summary and *Open in Obsidian*. Build is `built`. Still to come (reviews plan §7): a reason for
a missed review.

**Update (2026-11-12 — answers move to the notes vault):** Chris chose to dictate his
reflections and have an agent format each into a note in his Obsidian vault, in the Notes
Spec's review format; the review links to the note ([notes system plan](../notes-system-plan.md),
[reviews plan](reviews-plan.md) §4). This replaces SuperJournal as the home of review answers
(#29); the earlier updates below that name SuperJournal are history. R5 built it the same day
(reviews plan §4.1, notes plan N8): the page's *Dictate reflection* records a voice capture tied
to the review, the nightly sweep files it as a reflection note and links it with
`link_reflection`, and the page then shows its summary and *Open in Obsidian*. The typed answer
boxes are gone. Build stays `building` until a daily and a weekly review have been answered this
way.

**Workflow (Chris):**
- A daily review should be created automatically at the start of every day and remain
  available throughout that day.
- Each daily review should contain one editable working document, not an append-only series
  of timestamped entries. I should be able to use that document for stream-of-consciousness
  journaling throughout the day.
- This editable daily-review document is intentionally different from the append-only
  subject journals described by JOURNAL-1.
- The UI should make the current day's document easy to reopen and continue editing without
  starting a separate review or journal entry.
- The review becomes due at the end of the day. It does not need a specific clock time;
  end-of-day is the meaningful deadline.
- The end-of-day experience should begin with a comprehensive recap of everything recorded
  about my activity during the day. This should be based on the available database records,
  not only on items I manually remembered to add to the review.
- The initial recap can present the recorded activity directly. In later phases, AI agents
  may summarize it, identify patterns, or add useful interpretation, but the underlying
  recorded activity should remain accessible.
- Activity and change history should follow the chronological behavior in GEN-4. Advanced
  history filters are deferred to Production.
- The initial daily review should then provide a guided journaling and reflection workflow
  rather than an automatically scored performance report.
- The initial predefined reflection questions are **What worked well?** and **What do I
  want to do differently?** Each question should have a clear response area.
- The questions should make it easy to think through the day without requiring me to
  design the review from scratch each time.
- The session should also include a planning area within the review itself where I can
  reassess my Primary focus and daily objectives and write down the next items that need
  attention. Projects and Tasks are the main work items, but Habit occurrences and
  Appointments are also relevant to planning.
- The planning area is not an embedded replacement for the normal Project, Task, Habit, or
  Appointment editors. For now, I will separately create or modify those items as needed.
- The planning workflow should be flexible rather than forcing every day through the same
  set of edits.
- The next day's plan should be informed both by what I learned during the current day and
  by the current Focus, prominent Goals, and the nearer-term Projects, Tasks, Commitments,
  and Decisions that advance them.
- Once the corresponding weekly review exists, the daily review should provide a link to
  that weekly-review document.
- Clearing the Inbox is not a required step inside the daily-review flow; Inbox Zero is a
  separate recurring Commitment described by INBOX-2.
- Primary focus does not need to change during a review; keeping the current focus should
  be an explicit, low-friction choice.
- The review should feel like one coherent session, with visible progress through the
  predefined questions and a clear completion action.
- I should be able to move backward and revise an answer before completing the review.
- I should be able to explicitly complete the review whenever I feel it is complete. The
  UI should not require every question to be answered or every planning field to contain a
  value before enabling completion.
- A completed daily-review document should remain editable afterward. Post-completion edits
  should be retained in history and shown chronologically according to GEN-4 rather than
  silently replacing the earlier completed version.
- Automatic scoring, automatic summaries, and formal daily-objective outcome categories
  are extra credit and are deferred for later definition.
- A daily review cannot meaningfully be deferred because the details will be forgotten. If
  it is not completed by its end-of-day deadline, it should become a missed Commitment.
- After a review is missed, I should be able to record an optional reason for missing it.
- Open decision: whether responses are plain text only or also support dictated input, and
  how the comprehensive activity recap is grouped in the initial WinForms UI.

**Ontology fit (Claude):**
- Maps to: a **daily Review subject** (D3), **lazily created** on first access each day (no
  scheduler in the Pilot). One editable body = the mutable-body-plus-edit-trail (D3); the
  end-of-day **recap** is a read over the day's events (GEN-4). Reflection questions + the
  planning area are fields within the body. Due at end-of-day; missed via D8; the link to the
  week's Review is a relation between Review subjects.
- Kernel delta: none of its own — rides D3 (Review type + edit trail), D8 (missed / backfill),
  GEN-4 (recap reads), D6 (focus / objectives in planning). Lazy creation is app-side.
- Implications: the daily Review's editable body is explicitly *unlike* append-only Journals
  (JOURNAL-1) — that contrast is the whole reason for D3. Post-completion edits are just more
  edit-events (still editable, history retained). "Can't defer a daily review" is an app rule;
  an uncompleted one becomes missed (D8).
- Open decisions: plain text vs dictated responses; recap grouping (both app-side).

**Update (2026-11-08 — reviews plan R1):** a daily review is a `Review` subject for its day
(migration 0052), made the first time it's opened and never ahead of its day. It's due at the
end of the day and reads as Missed after that unless completed; a late completion reads
"Completed late" and stays missed. `bsk review open daily` and `bsk review complete daily`.
Build stays `building`.

**Update (2026-11-08 — reviews plan R2, R3, on the web):** the Reviews page opens today's
review as soon as it's looked at (`POST /api/reviews/open`), says when it's due, and completes
it. A past day with no review shows as missed with *Write it late*. The recap is read from the
record (`GET /api/reviews/recap`): status changes, completed and overdue Tasks, repeating Tasks,
appointments, journal entries and the Inbox; the day's habits have their own check-offs
(REVIEW-5). The answers aren't saved on the live site until SuperJournal is up (Chris,
2026-11-08, reviews plan §4); the page says so. Build stays `building` until they are (reviews
plan R5).


### REVIEW-2 — I want to perform weekly reviews (every Sunday)
Horizon:    Pilot phase 2
Definition: active
Build:      built

**Update (2026-11-16 — answered by dictation, reviews plan R5):** the first weekly review, Sun
Nov 15, was dictated on Chris's laptop. The sweep filed it as a vault note, now linked to the
review, and the page shows its summary and *Open in Obsidian*. He came to it at 12:01 AM Monday,
a minute after its day ended, wrote it late, and kept the rule of no grace period. Build is
`built`. Still to come (reviews plan §7):
- the weekly-specific questions;
- Goals whose target date lands in the coming week.

**Update (2026-11-12 — answers move to the notes vault):** as REVIEW-1: the weekly
reflection is dictated and filed as a vault note the review links to (reviews plan §4, R5),
built the same day (§4.1).

**Workflow (Chris):**
- The weekly review should be created on Sunday and should normally be completed on Sunday.
  It does not need to exist as an editable document throughout the preceding week.
- Until the weekly review is created, I record real-time thoughts in the daily reviews. The
  weekly review should not create a second running document earlier in the week.
- The weekly review should use one editable document rather than a collection of separate
  documents. Guided reflection and planning can appear as sections within that document.
- It should combine reflection on the prior week with planning for the upcoming week.
- Weeks run Monday to Sunday. The review I do on Sunday looks back at the week ending that
  day and plans the week starting the next day: "a weekly review on 10/25/26 would review my
  accomplishments from 10/19/26 to 10/25/26, but then plan priorities for 10/26/26 through
  11/1/2026." (2026-10-23)
- Name each weekly review by the Sunday it's done, e.g. "Weekly review, Sun Oct 25", with
  both ranges shown: looking back Mon Oct 19 – Sun Oct 25, planning Mon Oct 26 – Sun Nov 1.
  (Decision 2026-10-23.)
- Begin with a comprehensive weekly summary. Initially include links to every daily review
  from the week, completed and overdue Tasks, Project progress, Habit adherence,
  Appointments, missed Commitments, Inbox history, and any other recorded weekly activity.
  It is preferable to begin comprehensively and trim the summary later through real use.
- Links to daily reviews should open the corresponding review without losing the weekly
  review session. The linked daily reviews should also link back to this weekly review once
  it has been created.
- Include the common reflection questions from REVIEW-0 plus questions specific to weekly
  progress, patterns, and upcoming priorities.
- Weekly planning should begin by asking whether I want to keep or change my Primary focus
  based on what I learned during the prior week.
- Focus determines which of my existing longer-term Goals are most prominent for the week;
  there is no separate weekly-cadence Goal concept.
- Any Goal whose target date falls within the upcoming week should be called out even if it
  was not otherwise selected as prominent through Focus.
- After the focus decision, I should identify the important Projects for the next week,
  then schedule or plan other Tasks and Appointments. Commitments and Decisions may also be
  relevant because they help advance Goals alongside Projects and Tasks.
- The next week's plan should be informed both by learnings from the prior week and by the
  applicable longer-horizon Goals.
- Primary focus may persist unchanged across weeks; keeping it should be an explicit,
  low-friction choice rather than forcing a change.
- If Sunday ends without completion, the weekly review becomes a missed Commitment with no
  grace period. I should still be able to backfill and complete it late; doing so must not
  erase the fact that the original Commitment was missed.
- A completed weekly-review document should remain editable afterward. Post-completion
  edits should be retained and presented through the chronological history behavior in
  GEN-4.
- A partially written Sunday review should be preserved if I close LifeOS before explicitly
  completing it, so I can reopen the same document and continue later.
- Open decision: the remaining weekly-specific reflection questions.

**Ontology fit (Claude):**
- Maps to: a **weekly Review subject** (D3), created on Sunday; same mutable-body model. The
  **weekly summary** is a read / rollup over the week (daily Reviews, completed / overdue Tasks,
  Project progress, Habit adherence, Appointments, missed Commitments, Inbox history) — all
  reads over already-mapped data. Daily↔weekly links are relations between Review subjects.
  Weekly planning reads Goals + Primary focus (D6), surfacing Goals whose target date lands in
  the week.
- Kernel delta: none of its own — rides D3, D8, D6, GEN-4, and the per-type data it summarizes.
- Implications: no second running document mid-week (only daily Reviews accumulate); the weekly
  Review is created and normally completed Sunday. Missed with no grace period, but backfillable
  (D8 / GEN-5).
- Week boundaries (2026-10-23): the weekly Review is identified by its Sunday. Its summary
  covers the Monday–Sunday week ending on that Sunday; its planning covers the Monday–Sunday
  week after. The week's daily Reviews are the seven that end on that Sunday, so a late
  (backfilled) review still belongs to the week it looks back on. The web Reviews page groups
  Monday–Sunday and keys a weekly review by its Sunday (reviews plan R3).
- Open decisions: the weekly-specific reflection questions (content, app-side).

**Update (2026-11-08 — reviews plan R1):** a weekly review is a `Review` subject named by its
Sunday (migration 0052): "Weekly review, Sun Nov 8" looks back on Mon Nov 2 – Sun Nov 8 and plans
Mon Nov 9 – Sun Nov 15. It opens on that Sunday and not before, so the week has only daily
reviews until then. Missed with no grace period once Sunday is over, backfillable, and a late
completion keeps the miss. Build stays `building`.

**Update (2026-11-08 — reviews plan R3, on the web):** the Weekly tab shows the week ending
this Sunday. On its Sunday the review opens as soon as it's looked at; earlier in the week it
says when it opens, with the recap so far. It lists the week's seven daily reviews with where
each stands, and its habit check-offs pick one day of the week at a time. Build stays
`building` until the answers are saved in SuperJournal (reviews plan §4, R5).


### REVIEW-3 — I want to perform monthly reviews with an end-of-month completion window
Horizon:    Production
Definition: active
Build:      mapped

**Workflow (Chris):**
- The monthly review should be created on the last calendar day of the month.
- It may be completed on the last day of the reviewed month or during the first three
  calendar days of the following month. If it is still incomplete after that window, it
  becomes a missed Commitment.
- It should combine reflection on the prior month with planning for the upcoming month.
- The monthly review should use one editable document, consistent with the daily and weekly
  review model. Guided reflection and planning can appear as sections within it.
- Begin with a summary that links to every completed weekly review covering the month.
- Because a month may end partway through a week, also identify and link to any daily reviews
  within the month that are not covered by one of those completed weekly reviews. The UI
  should avoid omitting those days or presenting their activity as though it was already
  summarized by a weekly review.
- The monthly summary may include the other recorded activity used by shorter reviews, but
  should use the completed weekly reviews as its primary roll-up where coverage exists.
- Include the common reflection questions from REVIEW-0 plus questions specific to monthly
  progress, patterns, and upcoming priorities.
- Monthly planning should begin by reassessing whether to keep or change my Primary focus.
- It should then review progress toward long-term Goals, identify the Goals and Projects
  that should be prominent during the upcoming month, review important target dates, and
  account for realistic capacity.
- Tasks, Commitments, Decisions, Appointments, and Habits may also inform the plan where they
  materially affect progress or capacity.
- This is an initial comprehensive scope that should be refined through actual use rather
  than treated as a permanently fixed checklist.
- Primary focus may persist unchanged across months; the review should not force a change.
- A partially written monthly review should be preserved if I close LifeOS before explicitly
  completing it, so I can reopen the same document and continue later.
- A completed monthly-review document should remain editable afterward. Post-completion
  edits should be retained and presented through the chronological history behavior in
  GEN-4.
- If the review becomes missed after its three-day completion window, I should still be able
  to backfill it later. Backfilling must not erase the fact that the original Commitment was
  missed or that the review was completed late.
- Open decision: the remaining monthly-specific reflection questions.

**Ontology fit (Claude):**
- Maps to: a **monthly Review subject** (D3), created on the last day of the month, completable
  through the first three days of the next (the grace window = an app / D8 rule); same
  mutable-body model. The summary primarily rolls up the month's **completed weekly Reviews**,
  plus any daily Reviews not covered by one — a coverage read over Review subjects and their
  date ranges. Monthly planning reads long-term Goals + Primary focus (D6).
- Kernel delta: none of its own — rides D3, D8, D6, GEN-4.
- Implications: the "which daily reviews aren't covered by a weekly review" gap-check is a
  date-range read, not new storage. Production horizon.
- Open decisions: the monthly-specific reflection questions (content, app-side).


### REVIEW-4 — I want to perform yearly reviews (EOM, give or take a day or 2)
Horizon:    Someday Maybe
Definition: drafting
Build:      unmapped

**Workflow (Chris):**
- App captures mic audio for dictated note.

**Ontology fit (Claude):**
- pending


### REVIEW-5 — Habits should be recordable and reviewable during daily, or weekly reviews
Horizon:    Pilot phase 2
Definition: active
Build:      building

**Workflow (Chris):**
- Habit streaks should be trackable.  I should be able to record whether I stuck with that habit or not.  The UI will show a small grid that renders a box for each time period I followed the habit.
- Support 3 states per habit record:  Habit followed, Habit not followed, and partial credit
- During daily and weekly reviews, each applicable Habit occurrence should offer the same
  one-click recording control used by Dashboard/Today and Habit detail.
- A daily occurrence remains visibly unrecorded until end-of-day, and a weekly occurrence
  remains unrecorded until end-of-week; the review must not present it as a failure
  prematurely.
- Each state in the history grid should be visually distinguishable, including unrecorded,
  followed, not followed, and partial credit.
- Selecting followed, not followed, or partial credit should update the review and Habit
  history immediately, with an optional note available for additional context.
- Partial credit breaks the normal binary streak but remains visible as its own historical
  result so a more granular adherence score can be added later.
- I should be able to correct or backfill an occurrence directly from a review. Doing so
  should recalculate the visible streak and adherence summary while preserving the change
  in chronological history.
- Reviews should distinguish manually self-assessed occurrences from automatically scored
  objective occurrences without making the manual path feel secondary or less trustworthy.

**Ontology fit (Claude):**
- Maps to: the **Habit occurrence recording** from GEN-3, surfaced inside daily / weekly
  Reviews — the same one-click followed / not-followed / partial control writing the same
  adherence events, and the history grid is the Habit streak projection (GEN-3). Correct /
  backfill from a review = a corrective adherence event (GEN-5).
- Kernel delta: none of its own — rides GEN-3 (habit occurrences + partial credit + streak
  projection) and GEN-5 (correction). Purely a second surface onto the same data.
- Implications: recording a habit in a review and on the Dashboard are the **same** occurrence —
  consistency comes from both reading / writing the one adherence stream (GEN-3).
- Open decisions: none blocking.

**Update (2026-11-08 — reviews plan R3, on the web):** daily and weekly reviews show each
habit day they look back on, up to today, with the Focus buttons (followed, partial, not
followed), writing the same adherence events (`GET /api/habits/occurrences?from=&to=`). A day
not yet recorded reads "Unrecorded", never a failure, and a past day can be backfilled or
corrected from the review. Still to build: the optional note, and telling self-assessed days
from automatically scored ones. Build is `building`.



### REWARD-1 — Completing work earns a pre-set bounty in six currencies
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "I would like to add Currencies to tasks, habits, projects, goals. When completing
  something, I get a pre-defined set of rewards that accrue just like an RPG game."
  (2026-10-20)
- Six currencies to start:
  - **Coins** — redeemed toward savings goals.
  - **Freedom** — redeemed for entertainment minutes: games, movies, etc.
  - **Gems** — earned for significant accomplishments like completing a project or goal;
    redeemed for significant events like vacations or road trips.
  - **Karma** — reserved for "good deed" rewards.
  - **XP** — overall experience points; not spent for now, though "levels" may come later.
  - **Resolve** — tracked, not spent: overcoming fear, procrastination, resistance.
- I set the bounty on each item myself, in every currency. A good deed, or a task I'm
  resisting, simply carries Karma or Resolve in its bounty.
- Forms start from a default bounty for the item's type, which I edit or clear. An item I
  never priced (quick entry) pays that default.
- The bounty is visible on the item before I do it.
- Completing a Task, Project or Goal pays its bounty. Cancelling or abandoning pays nothing.
- No penalties for now: missing or abandoning something costs nothing. A penalty could be
  added later as a negative currency event.
- Spendable: Coins, Freedom, Gems, Karma. XP and Resolve are tracked only.
- The wallet starts at zero on launch day; nothing completed before then pays.
  (Decisions 2026-10-20.)
- "Change the default rewards to zero coins. I will only award coins for specific things."
  (2026-10-20) No type default pays Coins; I add them to the items that earn them.
- "For tasks, let's add the capability to optionally reward currency for every 'X' minutes
  duration spent (measured by the new timer). This is in addition to the fixed rewards for
  the task. X will need to also be set, but it defaults to 1. If the timer isn't used when the
  task is completed, then no time based reward is given. But the default is no time based
  rewards unless I explicitly set it and use the timer." (2026-10-20)

**Ontology fit (Claude):**
- Maps to (D11): every earn is a `ledger` event with `derived` provenance whose
  `derived_from` cites the completion `state_change` that caused it, plus a `concerns` edge to
  the item, so "why did I get these coins?" is always answered by the record.
- The bounty is `attributes.bounty`, a map of trigger → amounts
  (`{"completed": {"xp": 10, "coins": 2}}`). Unset = the current type default; `{}` = pays
  nothing.
- Time on the timer is a second Task trigger, `timed` (award key `timed:<task>`), priced per
  payment with the minutes inside it: `{"timed": {"xp": 1, "every_minutes": 15}}`. It is due
  when the Task is Completed and its timer (TASKS-2) recorded time before that completion, and
  pays the price once per whole block of minutes. The time counted is the timer's segments up
  to the completion: a running timer stops counting there, and later time never counts. It has
  no default, so it pays nothing until priced, and nothing without the timer. Reopening gives
  it back; completing again pays on all the time recorded by then. It is not `attributes.reward`, which a Habit already uses for its cue / routine /
  reward loop.
- Honest undo: the engine reconciles. It works out from the record which awards the item
  *should* hold (is it Completed now?), compares that with what the ledger has paid under each
  award key, and appends only the difference. Reopen → a reversal; complete again → paid once.
  It is presence-based, so editing a bounty after it paid never re-prices a past earn.
- Kernel delta: `ledger` event kind; a `Currencies` vocabulary (key, label, spendable) in
  Domain, validated app-side as D7 does for statuses, so a new currency is one line rather
  than a migration; `BountyDefaults`; `RewardService.ReconcileAsync` hooked into
  `StatusService` (so the web, `bsk status` and the timer's Complete all pay the same way);
  `v_reward_due` (which awards the record says are due), `v_ledger`, `v_wallet`;
  `bsk bounty`, `bsk wallet`, `bsk rewards reconcile`. Time on the timer: migration 0029
  (the `timed` rows of `v_reward_trigger` / `v_reward_due`, with `timed_seconds`),
  `Bounty.PriceTimed`, `bsk bounty --on timed --every <minutes>`, `everyMinutes` on
  `POST /api/bounty` and the bounty lines.
- Implications: a penalty later is just a ledger entry with negative amounts, with no schema
  change. A one-time `open` ledger entry is the launch start line: triggers before it never pay.
- Open decisions: a UI for editing the type defaults (v1 keeps them in code).


### REWARD-2 — Habits pay per day, at streak milestones, and when established
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-20 — maintenance landed, xp-domains plan X2):** migration 0031 lets an
Established habit's logged days pay. Today has a collapsed Maintaining group, and the Habits
page's Established section has one-tap check-offs: Followed, and Partial where the habit
allows it. Tapping the lit button again undoes the day. An unlogged day reads "Not logged
today", never missed, and no streak pays after graduation. Build returns `building → built`.

**Update (2026-10-28 — Planned, migration 0049):** "I would like to add a new status for habits
of 'Planned', and make this the default for new habits. When in 'Planned' status, it is not
being actively tracked yet." (Chris, 2026-10-28.) The lifecycle is now Planned → Building →
Established | Abandoned. Every door makes a new habit Planned. While Planned, no day is
scheduled or missed, it has no establishment progress, and the kernel refuses to record its
days. The Habits page lists it under Planned with Start tracking, which moves it to Building;
it's tracked from that day, and the days it spent Planned don't count toward its age for the
establish window. Habits with no status, made before Planned existed, still read as Building.

**Workflow (Chris):**
- "When I successfully complete 1 instance of a habit, I get a small reward of some type.
  And when I 'complete' a habit successfully (meaning it is established as a new habit), I
  get another reward." (2026-10-20)
- Each followed day pays the habit's per-day bounty; partial credit pays half.
- Streak milestones of 7, 30 and 100 in a row each pay a bonus, with a celebration. The bonus
  amounts start from defaults and are editable per habit like any bounty.
- Each habit has an establishment target (default: followed 80% of the time over 60 days),
  editable per habit. When the target is met, LifeOS suggests "Mark established?". The habit
  is established, and pays its establishment bounty, only when I confirm. I can decline and
  keep building.
- An established habit **graduates**: it leaves the building workflow (no scheduled days, no
  missed marks, no streak milestones, no target).
- **Revised (2026-10-20, with REWARD-7):** an established habit **keeps earning through logged
  maintenance**. A collapsed **Maintaining** group on Today (and on the Habits page) gives
  one-tap check-offs; each logged day pays the habit's day price. An unlogged day earns
  nothing and is never shown as a failure. Habits don't become less valuable once
  established: keeping them up for years is the behavior worth rewarding, and Health XP
  shouldn't collapse when a habit becomes routine.
- Correcting a day (GEN-5) corrects its reward too. A day changed from followed to missed
  gives that day's reward back; a backfilled followed day pays.

**Ontology fit (Claude):**
- Maps to: Habit gains a status vocabulary (D7): **Building → Established | Abandoned**.
  Building was the default until migration 0049 made it **Planned → Building → Established |
  Abandoned**: a new habit now starts Planned and isn't tracked until it moves to Building (the
  2026-10-28 update above). Habits with no status read as Building. Established
  and Abandoned are terminal, so a graduated habit drops out of default views and
  `v_habit_occurrence` stops expanding occurrences after the date it graduated. Moving it back
  to Building resumes tracking and reverses the establishment award.
- Awards are keyed so corrections reconcile cleanly: `day:<habit>:<date>:followed|partial`,
  `streak_<n>:<habit>:<run start>`, `established:<habit>`. A correction that splits a run
  reverses the milestone it no longer earns; one that merges runs pays the milestone it now does.
- Kernel delta: Habit status vocab and `established` in `is_terminal_status` (plus the Pilot
  vocab mirror); `attributes.establish_target` `{min_adherence, window_days}`;
  `v_habit_establishment` (progress and target met; partial counts half); the habit rows of
  `v_reward_due`; reconcile hooked into `AdherenceService`. Habit bounty triggers:
  `followed`, `streak_7`, `streak_30`, `streak_100`, `established`.
- Implications: the suggestion is read-only (a "Ready to establish" badge), never an
  automatic status change. With a 60-day target, the 100-day milestone is reachable only by
  declining the suggestion and building on.
- Maintenance (the 2026-10-20 revision): recorded days after graduation already exist in
  `habit_occurrence_source`; only `v_reward_trigger`'s day-row filter stops them paying. The
  change lets day rows through for habits that are currently Established (not Abandoned),
  under the same `day:` key and price; streak rows keep the filter, and scheduled dates still
  stop at graduation, so nothing is auto-missed. Phase X2 of
  [xp-domains-plan.md](xp-domains-plan.md); Build returns to `built` with it.
- Open decisions: none blocking.


### REWARD-3 — A Redeem page spends currencies on rewards and logs why
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "I would like a redeem page where I can actually redeem currencies for rewards... and it
  will log these redemption events along with my comments on what it is for." (2026-10-20)
- A Rewards tab shows my wallet: the balance of every currency.
- A catalog of rewards I define with a price, e.g. "Movie night — 120 Freedom", "Road
  trip — 5 Gems". Freedom is minutes: 1 Freedom = 1 minute of entertainment. I can change the
  amount when redeeming (45 minutes of gaming = 45 Freedom), or redeem without a catalog item.
- Coins are real money at a rate I set (e.g. $0.50 per coin). Redeeming coins into a savings
  goal ("Vacation fund") means I actually move that many dollars there; the log records the
  coins, the dollars and the rate. A savings goal shows progress toward its target.
- Every redemption is logged with my comment on what it was for. The comment is required
  when there is no catalog item.
- No overdraft: Redeem is blocked until my balance covers it. XP and Resolve cannot be
  redeemed.
- Catalog rewards can be renamed or archived like anything else.

**Ontology fit (Claude):**
- Maps to: a new **`Reward`** subject type (status-less and archivable; the 15th type) for
  catalog entries. `attributes.kind` is `instant` (with `price`: currency → amount) or
  `savings` (with `target_usd`).
- A redemption is a `declared` `ledger` event with negative amounts, the note, and a
  `concerns` edge to the Reward when there is one. Savings deposits also carry `dollars` and
  the `coin_rate` in force, so a later rate change never rewrites one. Savings progress is the
  sum of deposits concerning that goal (`v_reward`).
- Kernel delta: the `Reward` type (migration + `Vocabulary`); `v_reward`; redeem in
  `RewardService`, with the balance check and the write under one wallet-wide advisory lock so
  two windows can't overspend; `bsk redeem`. Coin rate: app configuration
  (`Rewards:CoinValueUsd`, default 0.50), stamped onto each deposit.
- Implications: "Reward", the catalog type, is unrelated to a Habit's `reward` attribute (the
  habit-loop text).
- Open decisions: a UI-editable coin rate (v1 keeps it in configuration); linking a savings
  goal to a LifeOS Goal.


### REWARD-4 — Earning and redeeming give immediate, celebratory feedback
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Give a positive sound feedback and maybe throw in a quick celebrate animation for
  dopamine feedback." (2026-10-20)
- Every earn: a small chime and a toast showing what I just earned ("+10 XP +2 🪙").
- Redemptions, Gem awards, streak milestones and establishing a habit: a full celebration
  with confetti and a fanfare.
- One mute switch for sound. Motion respects the system's reduced-motion setting.

**Ontology fit (Claude):**
- Maps to: pure UI. The write endpoints that can earn (status, adhere, the timer's Complete)
  return the ledger entries the write produced, and the client celebrates from those. Nothing
  new is stored.
- Kernel delta: none beyond REWARD-1's reconcile result reaching the API response.
- Implications: sounds are synthesized in the browser (Web Audio), so there are no audio
  assets to license. The mute choice is a per-device preference (browser storage), not data.
- Open decisions: none blocking.


### REWARD-5 — A rewards history shows what I earned and spent by day, week and month
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Some way to track how much rewards I earn over time... sort of like a report or calendar
  view where I can see what rewards I earn each day/week/month, etc. I'm thinking this could
  also be tracked via events (ie both earning and spending currencies are events)."
  (2026-10-20)
- A month calendar with each day's earnings.
- Week and month views comparing earned vs. spent for each currency.
- The ledger behind any day: each entry, what it was for, and a link to the item that earned
  it or the reward it bought.

**Ontology fit (Claude):**
- Maps to: read-only folds over the `ledger` events (D11). `v_ledger` has one row per entry ×
  currency; week and month are roll-ups of the daily totals. Every row links to its item or
  Reward through the entry's `concerns` edge.
- Kernel delta: `v_ledger` (rewards plan R1), plus a daily-totals read on the API that buckets
  by the viewer's time zone (`occurred_at AT TIME ZONE <tz>`). The database runs in UTC, so an
  evening completion would otherwise land on tomorrow.
- Implications: reversals and corrections appear as their own entries on the day they
  happened, so a past day's history never silently changes.
- Open decisions: none blocking.


### REWARD-6 — Life domains earn their own XP and chart my life balance
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-25 — X11 landed):** Reports plot **each configured domain's rank over
time**: a step line per domain across 7 days to a year, the best rank dotted and exception
days hatched, with a table view. "Since the start" shows each level with a tick at its best,
and the By domain table counts days counted, exception days and active days, the level and
rank from start to end, the best rank and the bests the period reached. Build → `built`.


**Update (2026-10-25 — levels v2 planned):** the cross-domain report becomes **each
domain's rank over time**, since a rank now follows recent consistency and can fall
(REWARD-7, D17). Marked exception days show on it (REWARD-8). Build moves `built →
building` until X10 and X11 in [xp-domains-plan.md](xp-domains-plan.md) §7 land.

**Update (2026-10-20 — X7 landed):** life balance is charted. The Character page's Reports
tab plots each configured domain's consistency over 7 days, 30 days, 3 months, 6 months or a
year. It can compare a second period, and each value says how much history backs it ("77% ·
44 of 90 days"). A domain younger than the period is drawn hollow. A second chart shows each
domain's level since the start. With Health the only configured domain these are horizontal
bars; from three configured domains they become spider charts, which are built and waiting.
A table lists every domain's figures, the unconfigured domains' XP included.
`GET /api/domains/report` and `bsk domains --report N` read the same. Build moves `building →
built`: Social, Environment and Finance join the charts when they get rules of their own.

**Update (2026-10-20 — X1 landed):** the four domain currencies (Health, Social, Environment,
Finance XP; tracked, default 0) and the day each earn counts on shipped (migration 0030
`occurred_on`, payload `credited_on`, `Rewards:HomeTimeZone`). Any item can be priced in
domain XP from `bsk bounty`, the API and the bounty editor's new Life domains group, and it
earns on the right day. Build moves `needs-kernel → building`: levels, ranks, the multiplier,
the Character page and the reports (X2–X7 in [xp-domains-plan.md](xp-domains-plan.md)) are
still to come.

**Update (2026-10-20 — X3 landed):** each domain's daily credit is now readable. Migration
0032 `v_award_credit` files what the ledger pays now on the day each award happened: a
reversal takes it off that day, and earning again files it on the new day. `bsk domains`
shows every domain's XP, and `--days N` adds the day-by-day series. Social, Environment and
Finance report XP only until they get rules. Build stays `building`.

**Workflow (Chris):**
- "I'm thinking of having certain 'Currencies' actually be more like 'XP' which isn't
  spendable but can be tracked over time and showed in either a horizontal bar visual control
  or compared against each other in a Radar/Spider chart to view my life balance."
  (2026-10-20)
- "Let's add a few more XP-style currencies (currencies that are not actually 'spent' on
  rewards)": **Health XP, Social XP, Environment XP** (clean, tidy, home maintenance,
  decluttering) and **Finance XP** (income and expense, budgeting, net worth, savings and
  financial discipline). "I will add more later." (2026-10-20)
- Every default is 0 in each domain; Chris assigns domain XP item by item.
- Plain XP stays as general **Life XP**.
- Rolling reports per domain over the past 7 days, 30 days, 3 or 6 months, or a year, showing
  the consistency of progress. Each period plots every domain on a **spider chart**, to show
  which areas of life are going best. A second spider chart since the start shows each
  domain's level.
- Health is the pilot domain; the others follow over time.
- **Revised after review (2026-10-20):** until a domain has rules of its own, it **collects XP
  only**, with no level or consistency. A copy of Health's rules would show meaningless
  percentages; Finance probably shouldn't need activity every day. Only configured domains
  are plotted, as horizontal bars until there are three, then as spider charts. Each value
  shows how much history backs it, so two good days never look like a year at 90%.

**Ontology fit (Claude):**
- Maps to: four more tracked currencies on the D11 ledger (vocabulary data, no migration),
  priced per item through the existing bounty. Reports are read-only folds over the ledger
  (D12): a period spider plots each configured domain's consistency %, the since-the-start
  spider each one's level (REWARD-7).
- Kernel delta: each earn records the day it counts on (the day it happened: a habit day's own
  date, or the completion's date in one home time zone); a read of each domain's paid XP per
  day; a period report with the days each value covers. Design and phases X1, X3 and X7:
  [xp-domains-plan.md](xp-domains-plan.md).
- Implications: domain days follow the record as it stands, so a reversal takes XP off the day
  it was credited. That's unlike REWARD-5's History, which files entries by when they were
  written and never changes a past day. Life XP, Resolve and unconfigured domains aren't
  plotted. Because progression is computed from history, a domain configured later counts its
  whole history at once.
- Open decisions: none blocking (agreed 2026-10-20, plan §1).


### REWARD-7 — Each life domain levels up, ranks up on consistency, and rewards a steady streak
Horizon:    Pilot
Definition: active
Build:      built

**What holds now (2026-11-15):** Health has no flat "successful day" bar. The bar was 70 base
XP (X3), then 60 from 2026-10-22 (activity plan §3.8), and levels v2 (D17, 2026-10-25)
replaced it. A day is now **active** when its action XP (base XP less sleep) reaches the
shown level's minimum: 20 at the low levels, rising to 32 at level 100 (since 2026-10-27; it
was 10). The multiplier counts active days; the consistency level reads the last 90 days'
average base XP and share of active days (xp-domains plan §7.2, `LifeDomains.HealthConsistency`).
Older updates below and in FOOD-3 that say 60 or 70 describe the rule as it was then.

**Update (2026-10-27 — Environment planned):** Environment gets rules of its own (REWARD-9,
D18). It keeps this requirement's shown level, 1% fall, ranks, best level and rank, Gems,
multiplier and exception days. The difference is what holds it: the Home Score
(HOME-3), not daily XP.

**Update (2026-10-27 — low levels made harder):** Chris: "I can drink all day long, not
exercise at all, have few steps, and my level still increases." He took the gentler of two
options ("Let's try the gentler option first and see how it goes"): an active day takes at
least 20 action XP, not 10, and level 2 needs an average of 30 base XP a day, not 20, rising
to 80 at level 100 as before. Levels are re-read from history, so the change is retroactive;
Gems already paid stay ([xp-domains-plan.md](xp-domains-plan.md) §2.4).

**Update (2026-10-25 — X11 landed):** the web runs levels v2. The Character page shows each
configured domain's shown level with its best, one line saying what sets it now (falling
toward a target with what pauses it, paused, lifetime XP or the last 90 days), the lifetime
and consistency levels with what the next consistency level needs, today's action XP against
the active minimum, the multiplier and the rank ladder with what holding each rank takes. A
new best rank gets the grand celebration and a new best level the full one; getting back to
a level below the best is a quiet note and a lost level a quiet toast saying why. A best
reached as days settle is celebrated once, the next time the page opens. Build → `built`;
calibration continues in use (xp-domains plan §2.4).


**Update (2026-10-25 — X10 landed):** the kernel runs levels v2.
- Health's lifetime level is on the cheaper cubic curve. The consistency level is the
  highest the last 90 counted days support, and the shown level is the lower of the two:
  it rises at once and falls 1% of itself a day, pausing while the last 7 days are back on
  track.
- Rank is the shown level's 10-level band. The best level and best rank are kept, and a
  rank pays its Gems the first time the best rank reaches it, never again for one the old
  rules paid.
- The multiplier counts days active at the shown level, skipping marked days.
- `GET /api/domains`, `days`, `report` and earning writes' `progress` carry the new shape,
  and `bsk domains health` reads each level and what the next one needs.
- `bsk domains simulate` runs v2, with `--sleep` and `--exception`.

The web still reads the old shape until X11, so X10 and X11 deploy together. Build stays
`building`.

**Update (2026-10-25 — levels v2 planned):** Health's level and rank will follow recent
consistency (D17, [xp-domains-plan.md](xp-domains-plan.md) §7).
- The level is the lower of the lifetime level (on a new curve, cheaper for the early
  levels) and a **consistency level**: the highest level the last 90 counted days support,
  by average base XP and share of active days.
- The shown level rises at once, and falls 1% of itself a day while Chris isn't keeping up.
- Rank is its 10-level band, so it can fall. The best level and best rank are kept, and only
  new bests celebrate and pay Gems.
- The level cap, banked XP and rank gates go.
- The multiplier's successful day becomes "active at the shown level".
- Marked exception days are skipped (REWARD-8).

Planned as X9–X11. Build moves `built → building` until they land.

**Update (2026-10-20 — X3 landed):** Health's rules are in code (`LifeDomains`): a
successful day is 70+ base XP, plus the eleven ranks, the multiplier tiers and the rank-up
Gems, all held consistent by a drift test. The fold's daily part is built: which days
succeeded, consistency over the last 30 complete days, and the multiplier for any day.
`bsk domains` shows today against the rule, consistency and the multiplier now. Build moves
`needs-kernel → building`. Levels, ranks and rank-up Gems (X4), the multiplier on earns (X5)
and the Character page (X6) are still to come.

**Update (2026-10-20 — X4 landed):** Health now has levels and ranks. The level curve runs to
100; a rank waits for its level, a domain as old as its window and the consistency bar, and
the level stops at the top of the rank held with the XP beyond it banked. Inactivity never
lowers either. Each rank pays its Gems once (1 a rank, 5 for Grandmaster) under its own award
key, earn-only, from any write that adds Health XP, the `bsk rewards reconcile` sweep or
`POST /api/domains/settle`. The earning responses answer `progress` (level and rank before and
after), and `GET /api/domains` / `bsk domains` show the lifetime figures and the next rank's
gate. `bsk domains simulate` runs ten seeded years of a chosen pattern, or `--replay` of the
real days so far, and the simulator's scenarios are in the regression suite. Next is
calibration (Chris prices Health items and lives with them), then the multiplier on earns
(X5) and the Character page (X6). Build stays `building`.

**Update (2026-10-20 — X5 landed):** Health XP is now paid at the multiplier of the day it
counts on: the share of successful days in the 30 days before that day picks ×1.0, ×1.1, ×1.2
or ×1.3, rounding halves up (60 at ×1.3 pays 78). The earn keeps what it would have paid and
the multiplier beside the amount, so success still reads the 60 and nothing re-prices it
later; undoing gives back exactly what was paid. A day logged late is priced from the days
before its own day. Other domains, Life XP, Resolve and the spendables never multiply. The
earning responses, `bsk` and the toast show the working: "+78 Health XP (60 × 1.3)". The
Character page (X6) is next. Build stays `building`.

**Update (2026-10-20 — X6 landed):** the Character page is in the app at `/character`, in the
nav and the command palette. Health's card shows the lifetime half (level, rank badge,
progress to the next level and what the next rank still needs) beside how it's going now
(today's ring against the 70, 24 of the last 30 days, the multiplier chip). It opens a daily
chart of base XP with the 70 as a line, for 30 days, 90 days or a year, with a table view.
Below it is the ladder of all 11 ranks, the held one marked. Social, Environment and Finance
show their XP and "Levels start once this domain has its own rules." A level-up toasts "❤️
Health level 12!" with the celebration, a rank-up toasts "You're now a Health Apprentice."
with a bigger one, and a level lost to an undo says so quietly. Opening the page pays any
rank reached by time alone. Reports and spider charts (X7) are next. Build stays
`building`.

**Update (2026-10-20 — X7 landed):** the period reports show the levels and ranks each
domain gained in the period, beside its consistency and XP (REWARD-6 has the charts). Every
phase of [xp-domains-plan.md](xp-domains-plan.md) has shipped, so Build moves `building →
built`. What's left is calibration in use (§2.4): Chris prices Health items, and the 70-XP
successful day gets retuned after a few weeks of real XP.

**Workflow (Chris):**
- "For each XP category, I want to track 'levels' from 1-100 that represent RPG levels …
  I start at level 1 with 0 XP, and level 100 represents Grandmaster and typically takes many
  years to accomplish." Each domain has its own formula. (2026-10-20)
- Health first: `XPnext(L) = 300 + 25(L−1) + 70·max(0, L−45)`, the XP to go from level L to
  L+1. About 7 years to Grandmaster at 100 XP a day, before the multiplier.
- **Ranks** (titles) every 10 levels, Novice to Grandmaster. Entering a rank needs a
  consistency bar: the share of successful days over a window, up to 90% over 365 days for
  Grandmaster. "Grandmaster requires a year of effort no matter what."
- XP ahead of consistency: the level stops at the top of the current rank, the extra XP is
  banked, and the level jumps up once the bar is met.
- "You can't lose a rank." Clarified after review: never from inactivity. Ranks are
  recalculated from history, so a rule change or a correction to old entries can change one.
- **Lifetime vs current:** level and rank never drop because of a terrible month; rolling
  30-day consistency and the multiplier do. Coming back after a long break shouldn't feel
  like losing years of progress, but LifeOS shouldn't pretend current habits are still
  excellent either.
- **A successful Health day** is at least 60 base XP, flat at every rank, provisional until a
  few weeks of real XP calibrate it. It was 70 until 2026-10-22, when activity XP's
  calibration showed a healthy routine stalling at level 59 and Chris lowered it to 60
  (activity plan §3.8). (Chris first set 100 + 5 per rank; simulation showed
  realistic patterns stalling at level 19, so rank difficulty rises through the bars and
  windows instead.) The success test is a replaceable rule per domain, so it can later
  require core habits or allow an approved recovery-day routine. In the pilot, recovery days
  are handled by pricing: all Health XP counts toward the bar. *(Since levels v2 there is no
  flat bar; see "What holds now" at the top.)*
- **Rank milestones** (designed now, built later): a rank can also require objective
  achievements, such as an endurance or strength Goal.
- **Consistency multiplier** from the past 30 days, capped at +30%. Tiers start at 50% /
  70% / 85% → 1.1× / 1.2× / 1.3×, to tune in real life. It's the multiplier of the day the
  XP counts on, frozen when issued.
- XP counts on the day it happened, even when logged later.
- A rank-up pays Gems, once per rank, and they're never taken back.
- "As long as we can modify the formula later and the effective level can instantly change as
  a result, should be fine."
- A 10-year simulator over realistic patterns guards the tuning and is part of the core
  regression tests.
- **Revised (2026-10-25, levels v2):** "Rank is more meaningful than level to me, as it has a
  lookback mechanism … That being said, I don't want to lose too much progress too quickly
  after a period of inactivity, so slowing down the reversal of my rank makes total sense to
  me."
  - Rank is the figure Chris tracks over time and compares across domains. It now follows
    the shown level, which falls slowly after inactivity, so "you can't lose a rank" and the
    banked-XP cap above are superseded. The best rank is the permanent record.
  - "Penalties for sedentary at high consistency levels should be steeper IMO." The fall is
    1% of the level a day: 1 level a day at level 100, 0.1 at level 10. "Keep the 1% fall
    with no hold. The short Grandmaster dips are fine."
  - Chris chose the new lifetime curve and took the other proposed defaults (plan §7.6).

**Ontology fit (Claude):**
- Maps to: a pure fold over each configured domain's daily credit (D12). It walks the days
  from the domain's start, tests each against the domain's success rule, and promotes when a
  rank's level, age, consistency (and, later, milestones) are all met. Nothing about levels or
  ranks is stored, so a retuned rule shows on the next read, and a rank, once the walk
  qualifies it, holds through any later bad stretch. **Revised by D17 (2026-10-25):** the
  walk computes a consistency level from the last 90 counted days and a shown level that
  falls 1% a day; rank is its band and can fall; best level and best rank are the highest
  reached.
- Kernel delta: domain rules in Domain code (cadence, curve, success rule, ranks with
  optional milestones, multiplier tiers, rank-up Gems); the credited day's multiplier applied
  in reconcile and frozen on each earn (`base` / `multipliers`); earn-only
  `rank:<domain>:<level>` awards paying Gems; `progress` (level and rank changes) on the
  earning responses; `DomainSimulator` and `bsk domains simulate`. Phases X3–X6 of
  [xp-domains-plan.md](xp-domains-plan.md).
- Implications: this is **recomputed qualification**. A rank changes only if the past changes
  (a retune, or a correction to old entries), and its Gems stay either way. A permanent
  "highest rank achieved" record is a later option. Late logging can see a different
  multiplier than logging on time when backfills move the window; that's documented and
  tested. Tasks count on the day they're checked off, since a status change can't be
  backdated. Under D17 the best rank is the permanent record (the "highest rank achieved"
  option, computed rather than stored), and the shown rank can fall.
- Open decisions: none blocking.


### REWARD-8 — I can mark a day as an exception, so sickness or travel doesn't count against my domains
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-25 — X11 landed):** the Character page lists the last 90 days' exception
days with Unmark, and **Mark a day as an exception** marks today, yesterday or an earlier day
with a one-line comment (140 characters at most). Marked days are hatched on the daily chart
and the rank chart. Build → `built`.


**Update (2026-10-25 — X10 landed):** the fold skips marked days. They don't count toward
consistency or the multiplier, the last 90 days reach back past them, and a fall pauses on
them; their XP still counts toward lifetime. `bsk domains simulate --exception` tries a
marked span. X11 adds the Character page's control. Build stays `building`.

**Update (2026-10-25 — X9 landed):** a day can be marked, its comment changed, and unmarked:
`bsk domains exception [<date>] "<comment>"`, `--unmark <date>`, `bsk domains exceptions`,
and `GET` / `POST /api/domains/exceptions` (migration 0043 `v_exception_day`). The life-domain
credit now carries the marked days, each day's passive (sleep) XP and the last settled day,
but nothing reads them yet, so no level or rank moves. Build moves `needs-kernel → building`:
X10 makes the fold skip marked days, and X11 adds the Character page's control.

**Workflow (Chris):**
- "Rather than tracking 'vacation' or 'sick' days explicitly, I would instead generalize it
  to track 'exception' days with a comment. It could be sickness, injury, or other
  circumstances." (2026-10-25)
- A marked day neither helps nor hurts. Consistency, the multiplier's 30 days and a falling
  level all skip it. XP earned on it still counts toward lifetime XP.
- A comment is required, there's no limit on how many, and a day can be unmarked later.
  Level and rank are then worked out again from history.
- One mark covers every configured domain (only Health has rules for now).

**Ontology fit (Claude):**
- Maps to: a declared `note` event per marked day, with an `exception_day` payload (the day
  and the comment). The newest version per day wins; changing the comment writes a newer
  version, and unmarking writes a voided one, as deleting a meal does. `v_exception_day`
  (migration 0043) reads the marked days, and the fold takes them as an input beside each
  domain's daily credit (D17). No new event kind.
- Kernel delta: migration 0043 (`v_exception_day` and its index); `ExceptionDayService`
  (mark, change, unmark, list); `GET /api/domains/exceptions` and two POSTs to mark and
  unmark; `bsk domains exception` and `bsk domains exceptions`. Phase X9 of
  [xp-domains-plan.md](xp-domains-plan.md) §7 builds the record and its reads. X10 makes the
  fold skip marked days, and X11 adds the web control.
- Implications: progression is a reading of history (D12, D17), so marking or unmarking a
  past day can move today's level and rank either way. Gems already paid stay. Days are
  today or earlier; marking ahead is later.
- Open decisions: none blocking (2026-10-25, plan §7.6).


### REWARD-9 — Environment's level follows how well my home is kept
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "I'm not 100% convinced I should keep environment as XP-based. The main reason I have it
  this way is to reward myself with Environment XP (both task/project based as well as per
  minute)." (2026-10-27)
- "I envision my Environment 'rank' or 'level' should be largely influenced by how well my
  actual home environment is maintained."
- "as I get higher ranks, more weighting should be placed on good maintenance consistency,
  in a similar fashion to how Grandmaster health is difficult to maintain without constant
  work."
- "I plan to reward myself with 1 XP per minute in cleaning/tidying progress, Plus additional
  task/project rewards." That's about 25 a day once the home is clean, and more while
  catching up.
- Agreed in Q&A (2026-10-27):
  - **XP sets the pace, the home sets the hold.** The level is the lower of the lifetime
    level and the condition level.
  - The lifetime level comes from Environment XP on Health's curve at a quarter of the
    price: 63,922 XP to level 100.
  - The condition level is what the last 90 days' Home Scores (HOME-3) support. Level L needs
    the Home Score at or above a bar (30 at level 2, 85 at 100) on a share of the days (50%
    to 90%).
  - Everything else works as Health's does (REWARD-7): the 1% fall, best level and rank, Gems,
    the multiplier (on kept-up days) and exception days. Exception days also pause fades.
  - There's no daily XP cap.
  - When effort runs ahead of the home, the Character page says so: "Your effort has earned
    level 39. Your home holds you at 28."

**Ontology fit (Claude):**
- Maps to: a second configured domain in `LifeDomains`, read by the same fold (D17, D18). The
  consistency test becomes a rule of its own, `IConsistencyRule`:
  - Health's XP tests are unchanged.
  - Environment's `HomeConditionRule` reads the daily Home Score.
  - Nothing is stored.
- Kernel delta:
  - `IConsistencyRule`, `HomeConditionRule`, `KeptUpAtShownLevel`
  - `LifeDomains.Environment` with `CubicCurve(15, 6, 0.2125)`
  - the Home Score in Environment's daily credit, and rating writes answering `progress`
  - `consistency.kind` on the domain reads
  - the simulator's Environment patterns

  Phase E3 of [environment-plan.md](environment-plan.md); E4 adds the Character card and
  Reports. No migration.
- Implications:
  - Environment XP earned since 2026-10-20 counts toward the lifetime level as soon as E3
    deploys. The level stays 1 until the first walk-through.
  - A backdated or edited rating can move today's level either way. Gems already paid stay.
  - The curve's price is rechecked once the home is clean, from the clean-home rate.
- Open decisions: none blocking (plan §6).


### FOOD-1 — A Food Log records what I eat, how healthy it was and roughly how many calories
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-22 — half-point scores, F10):** "Is it possible to make the food log rating
on a precision of 0.5 steps instead of 1? So I can rate 3.5, not just 3 or 4" (Chris). A score
is now 1 to 5 in whole or half points: the picker adds 1.5, 2.5, 3.5 and 4.5 as smaller
buttons between the whole ones, a half reads "3.5 · average to good", and it pays halfway
between its neighbours. Migration 0040 reads the score as a decimal (food-log plan §8).

**Update (2026-10-20 — the page landed, F4):** `/food` logs, edits and deletes entries from
the Log food sheet: a bottom sheet on a phone, a side panel on a desktop. It has Log again
from recent names, the 1–5 picker with its examples, quick calorie sizes, quick times and a
guessed meal type; nutrients are folded away. Build moves `building → built`; the photo is
FOOD-5 (F6).

**Update (2026-10-20 — kernel landed, F1):** migration 0034 (`v_meal`, `v_fast`,
`v_food_day`), `FoodLogService` and `bsk food log / edit / delete` shipped. Build moves
`needs-kernel → building`: the Food Log page (F4) is not built yet, and entries don't pay XP
until F2.

**Workflow (Chris):**
- "I would like to implement a Food Log page. The purpose of this page is to track my food
  intake, healthiness of the food, photos of food (photos can be last priority), Fasting, and
  calories or nutrient info when available. All of this will be tracked with events."
  (2026-10-20)
- "Every time I log food consumed (a meal or snack), it creates a new entry and I rank it with
  a health score from 1-5 (1=junk food like ice cream, 5=Very healthy, like a salmon salad). I
  also add a rough calorie number which doesn't need to be precise but just an estimate."
- Agreed in Q&A (2026-10-20): I log mostly from my phone, so the page is phone-first. Each
  entry has a time (now by default, backfillable), a short name, the 1–5 score (with examples
  on the picker) and calories (with quick sizes). Protein, carbs and fat are optional. The
  meal type is guessed from the time. Recent entries can be logged again in one tap. Drinks
  with calories are logged like snacks. Entries can be edited or deleted later.

**Ontology fit (Claude):**
- Maps to: each entry is a `measurement` event (calories, a self-rated score, nutrients),
  dated when it was eaten (`occurred_at`) and when it was logged (`recorded_at`). It's the
  first write path for `measurement`. No subject and no edge: a meal is something that
  happened, not a thing to manage.
- Kernel delta: `FoodLogService` and `bsk food`; `v_meal` and `v_food_day` (migration 0034).
  Phase F1 of [food-log-plan.md](food-log-plan.md).
- Implications: corrections append a newer version of the entry (same id; a delete is a
  voided version). The newest by `recorded_at` wins, so an edit that moves the time earlier
  still wins. An entry counts on its home-zone day (America/Los_Angeles).
- Open decisions: none blocking (agreed 2026-10-20, plan §1).


### FOOD-2 — Fasts are tracked from begin to end, live or backfilled
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-20 — the page landed, F4):** the fasting card shows a running fast's live
counter and ring with End fast, or Begin fast set to the last entry's time. It lists the fasts
that ended on the day with what they pay, and records, changes or deletes a fast in a dialog.
Logging food while a fast runs offers "Ends your 16 h fast at 10:19 PM", on by default. Build
moves `building → built`.

**Update (2026-10-20 — kernel landed, F1):** `bsk food fast begin / end / record / edit /
delete` and `bsk food log --end-fast` shipped, with one running fast and no overlaps enforced
under a lock. Build moves `needs-kernel → building`: the fasting card (F4) is not built yet.

**Workflow (Chris):**
- "I want to track fasts..... Begin fast, and end fast. I should be able to backfill as needed
  as I won't always record start and end in real time." (2026-10-20)
- Agreed in Q&A (2026-10-20): Begin and End buttons, helped by the food log:
  - Begin fast offers the time of my last entry.
  - Logging food while a fast runs offers to end it at that time.
  - A running fast shows a live counter: "Fasting 14 h 20 m · earning since 12 h".
  - A past fast can be recorded with both times.
  - Fasts aren't inferred from the gaps between meals.

**Ontology fit (Claude):**
- Maps to: `activity` events carrying a `fast` payload with its own id. Begin, end, a
  backfill, an edit and a delete are each a new version; the newest wins. Like the task timer
  (TASKS-2), nothing is stored but the events.
- Kernel delta: `v_fast` (migration 0034); begin / end / record / edit / delete in
  `FoodLogService` and `bsk food fast`. Phase F1.
- Implications: one fast runs at a time, and recorded fasts can't overlap. Food logged inside
  a recorded fast isn't refused (GEN-5, scout's honor); the day view flags it. A 0-calorie
  entry (black coffee) never ends a fast.
- Open decisions: none blocking.


### FOOD-3 — My diet earns up to 40 Health XP a day
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-20 — the page landed, F4):** the summary card shows what the day is on track
for ("On track for 39 of 40"), its three parts as meters, Close day, and after the close what
it paid ("39 base → 46 Health XP (×1.2)"). Diet XP toasts with a plate, and a re-score is one
toast ("Food day Tue Oct 20 re-scored: 38 → 22 Health XP"). Opening the page settles the food
days that are due. Build moves `building → built`.

**Update (2026-10-20 — kernel landed, F2):** `FoodRewards` pays `fast:<date>` and
`diet:<date>` awards at the day's multiplier, re-prices a paid day when its entries change,
and settles on every food write, in `bsk rewards reconcile` and from the Character page's
settle. The ledger now checks a batch's writes on one key in order. No migration. Build moves
`needs-kernel → building`: diet XP pays from `bsk food` today; the page's toasts (F4) are not
built yet. A paid day is re-scored only when the entries it was scored from change, so a
retune never rewrites it (plan, As built F2).

**Workflow (Chris):**
- "At the end of the day, a weighted health adjusted score can be computed based on how many
  healthy calories vs unhealthy calories and health XP can be awarded based on that.
  Consumed calories is also a factor in Health XP. Anything less than 2000 (but above ~500)
  provides a bonus." (2026-10-20)
- "The maximum amount of diet related health XP to be earned per day is capped at 40 XP (for
  now) … Total calories can be 10% of that and healthiness of those calories is 70% of it,
  and fasting can be max 20% of it."
- Fasting: "Anything less than 12 hours provides no XP. Beyond 12 hours, I get a small amount
  of XP per hour of the fast recorded at the end of the fast … Max benefit of a fast caps at
  24 hours."
- Examples: "I eat 3000 calories worth of ice cream in a day (and that's it). I get zero
  Health XP that day from Diet." "I eat 1200 calories of salmon salad in a day (and that's
  it), with 23 hours of fasting. I will be pretty close to 100%."
- Agreed in Q&A (2026-10-20):
  - **Food quality** (28) is a straight line on the calorie-weighted average score.
  - **The calorie part** (4) fades from 2,000 to 0 at 2,500 instead of a cliff, and doesn't
    depend on quality.
  - **Fasting** (8) pays ⅔ XP an hour from 12 to 24 hours, the moment the fast ends, on the
    day it ends.
  - **The food part pays when I close the day**, or by itself once the day is over, and a
    later correction re-scores the day.
  - **Diet XP counts toward Health's 70-XP successful day**, and the consistency multiplier
    applies on top. *(Now: there's no flat bar. Diet XP is action XP, so it counts toward a
    day being active, 20 action XP or more at the low levels, and toward the 90-day average
    base XP; see REWARD-7's "What holds now".)*

**Ontology fit (Claude):**
- Maps to: two award keys a day on the D11 ledger, with no item: `fast:<date>` (due once a
  fast ending that day has ended) and `diet:<date>` (due once the day is closed). Both pay
  `health_xp`, are credited to that day and are priced at its multiplier (REWARD-7). Closing a
  day is an `activity` event. The formula lives in Domain code (`DietRules`), like
  `LifeDomains`.
- Kernel delta: `FoodRewards` reconciles food days after every food write, on settle and in
  the sweep. **Re-pricing**, new for these keys only: when a day's base differs from what its
  latest earn paid, give it back and earn again. The ledger guard learns to check writes on
  one key in order, plus the latest earn it read. Phase F2.
- Implications: the fast and the food are rounded separately, so a day can differ from one
  rounding of its total by 1 XP. A retune of `DietRules` doesn't rewrite past days; only a
  change to a day's entries re-scores it. A day that closed itself pays the next time LifeOS
  settles, still credited to its own day.
- Open decisions: none blocking. Calibrate after 2–4 weeks of use (plan §2.3).


### FOOD-4 — The Food Log shows each day, week and month with the diet XP earned
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-20 — the Week and Month views landed, F5):** Day / Week / Month under the
title. The week is a row per day with its diet XP stacked by part out of 40 and what it paid;
the month is a Monday-first calendar shaded by base. Both have a Table view and totals (paid,
average a closed day, average calories, days closed), and picking a day opens it. Build moves
`building → built`; photos in the gallery are FOOD-5 (F6).

**Update (2026-10-20 — API landed, F3):** `GET /api/food/day`, `/api/food/days` (up to 62
days; the week so far by default) and `/api/food/recent` read on the reader connection, each
day with its parts, projected awards and what's paid. The writes (`POST /api/food/meals`,
`/meals/{id}`, `/meals/{id}/delete`, `/fasts`, `/close`, `/settle`) answer `awards` and
`progress`. Build moves `needs-kernel → building`: the `/food` page (F4, F5) is not built
yet.

**Update (2026-10-20 — the Day view landed, F4):** `/food` shows one day at a time (today by
default, ‹ › and Today through `?date=`): the fasting card, the summary and the gallery of
entries, newest first, each tile coloured by score with the number and word beside it. The
Week and Month views are F5; Build stays `building`.

**Workflow (Chris):**
- "The food log can have a daily view by default, which has a gallery view of each 'meal'
  (recorded food log) I have, and then a summary of the day. Also have a weekly view, and a
  monthly view. Each view shows the Health XP contribution I achieved per day (and for total
  week/month)." (2026-10-20)
- Weeks run Monday to Sunday.

**Ontology fit (Claude):**
- Maps to: read-only folds. `v_food_day` gives each day's facts, `DietRules.Score` the parts
  and awards, and the ledger (`v_award_credit`) what was paid. Today shows as projected until
  it's closed.
- Kernel delta: `GET /api/food/day`, `/api/food/days`, `/api/food/recent` (F3); the `/food`
  page's Day view (F4), then Week and Month (F5).
- Implications: none beyond FOOD-3.
- Open decisions: none blocking.


### FOOD-5 — A food entry can carry a photo
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-23 — Log again carries the photo):** Chris logged an entry again from the
recent list and its photo didn't come with it. Log again and Have another now carry the photo
already stored, without sending it again, and the recent list offers each name's newest
photo. The sheet shows the photo, which Chris can remove or replace before logging. Each
entry's photo stays its own.

**Update (2026-10-21 — photos landed, F6, in Supabase Storage):** the Log food sheet has Take
photo (phones) and Choose photo; the browser shrinks the photo to 1,200 px and re-encodes it
as JPEG, which drops its location. The gallery shows a thumbnail that opens the photo full
size, and Remove photo takes it off. `POST /api/food/meals/{id}/photo` (multipart, JPEG / PNG
/ WebP up to 5 MB), `/photo/delete` and `GET /api/artifacts/{id}/content`, plus
`bsk food photo`. The free Supabase plan's 500 MB database is too small for photos, so at
Chris's request the bytes go to a private Supabase Storage bucket (migration 0035,
`bsk.artifact_object`) when the host has a Storage secret key; without one the API refuses
photos. Build moves `mapped → built`.

**Workflow (Chris):**
- "Photos of food (photos can be last priority)." (2026-10-20)
- Taken with the phone's camera from the Log food sheet, shown in the day's gallery.

**Ontology fit (Claude):**
- Maps to: an artifact whose bytes live in `bsk.artifact_blob` (CAP-4's storage). The entry's
  version that adds the photo carries the artifact id, and every later version carries it
  forward.
- Kernel delta: none. The API needs its first multipart upload and an artifact content read;
  the browser resizes photos first. Phase F6, last.
- Implications: photos live in Postgres, so check the Supabase plan's database limit before
  F6. At about 150 KB each and three a day, that's roughly 165 MB a year. The blob store is
  a port, so moving bytes to object storage later doesn't touch the events. *(Settled in F6:
  the bytes go to Supabase Storage; the photo's own `observation` event owns the artifact.)*
- Open decisions: none blocking.


### FOOD-6 — Alcoholic drinks are flagged, cut the day's diet XP from the first, and keep a sobriety streak
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-27 — the cut starts at the first drink):** Chris: "And the drink penalty
let's tighten it to first drink instead of 3rd." Each drink now cuts 10% of the day's diet XP,
food and fasting, so ten leave nothing (twelve before). It applies forward: a paid day
re-prices only when its entries change ([food-log-plan.md](food-log-plan.md) §7.6).

**Update (2026-10-24 — the streak counts completed days):** Chris: "The sobriety streak should
represent COMPLETED, consecutive alcohol free days. So if I don't drink anything today,
tomorrow's sobriety streak should be 1." It had counted today from its start, so the day
after a drink read "1 day sober". Now a day counts once it's over: today's streak runs to
yesterday, a past day's includes itself, and a drink still makes the day's streak 0 at once.
The day after a drink reads "0 days sober". `Sobriety.On` and `lib/sobriety.ts` take today;
the API's fields are unchanged ([food-log-plan.md](food-log-plan.md) §7.3).

**Update (2026-10-22 — on the page, F8):** the Log food sheet's Alcoholic drink switch greys
the score out at 1 and types the entry a drink; the gallery shows a drink as a glass; the Diet
XP card names the drinks and their cut; a Sobriety streak card sits under it; Week and Month
add the period's drinks, its drink-free days and the streak, mark each day's drinks, and add a
Drinks column to the Table. Build moves `building → built`.

**Update (2026-10-22 — the kernel landed, F7):** migration 0038 adds `alcoholic` to
`v_meal` and `drinks` / `drink_event_ids` to `v_food_day`. A drink is stored at score 1 with
the Drink meal type, and more than two cut both diet awards (the fast's once the day closes).
The day and range reads carry the sobriety streak; `GET /api/food/drinks` and
`bsk food drinks` count drinks over any days or times; `bsk food log/edit --alcohol`. The
day's entries read oldest first. Build moves `needs-kernel → building`: the page is F8.

**Workflow (Chris):**
- "I would like to optionally flag any logged "food" as "alcoholic". This can be a beer,
  glass of wine, or any other roughly equivalent alcoholic drink. An alcoholic entry
  contributes zero Health XP, and it will automatically lock in lowest rating health rank...
  in fact you can grey out the star rating." (2026-10-22)
- "All alcoholic drinks in excess of 2 for that day will decrease the diet's health XP
  contribution by 10% per drink above 2. So theoretically, 12 drinks in a single day will
  ensure zero Health XP from diet is contributed that day."
- "I would like some way to count up all the alcoholic drinks I've had between 2 dates ...
  Just have the capability to sum up the number of alcoholic drinks in a datetime range. Add
  this information to the week or month view."
- "Add sobriety streak on the Food page, and on weekly, monthly views when applicable."
- Agreed in Q&A (2026-10-22), every recommendation taken:
  - One entry is one drink, scored 1 and counted as a 1 in the day's average score, so even
    one drink costs a little. Its calories count.
  - Above two drinks the cut reaches the whole day's diet XP, food and fasting. The fast still
    pays in full when it ends and is re-scored when the day closes.
  - A day with nothing logged counts as drink-free.

**Ontology fit (Claude):**
- Maps to: a flag on the food entry's `measurement` payload (`meal.alcoholic`), carried on
  every version like the photo. The cut is a rule in `DietRules`, beside the diet's other
  numbers. The streak and the drinks count are read-only folds; nothing new is stored.
- Kernel delta: migration 0038 (`alcoholic` on `v_meal`; `drinks` and `drink_event_ids` on
  `v_food_day`); the cut in `DietRules` and `FoodRewards`; `Sobriety`; `GET /api/food/drinks`
  and `bsk food drinks`. Phases F7 (kernel) and F8 (page) of
  [food-log-plan.md](food-log-plan.md) §7.
- Implications: a retune by another name, so nothing already paid changes; an old entry
  flagged later re-scores its day. Drinks count on the home-zone day they were drunk, so a
  night out across midnight splits across two days.
- Open decisions: none blocking.


### FOOD-7 — Identical entries on a day show as one card, and the day reads oldest first
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-23 — Change or delete as a button):** Chris couldn't see how to edit a
single entry: its dialog's one row didn't read as something to tap. The dialog now shows the
entry's time, meal type and calories with two buttons, Change or delete and Have another, and
a combined card's rows each end in "Change".

**Update (2026-10-22 — Have another on every card):** tapping a single entry opens the same
dialog as a combined card, listing its one entry to change or delete, with Have another.

**Update (2026-10-22 — combined cards, F9):** identical entries on a day show as one card,
"IPA ×4", with the calories and nutrients summed and the time as a range. Tapping it lists the
copies, each opening to change or delete, and Have another fills in Log food from the last
one. Build moves `building → built`.

**Update (2026-10-22 — oldest first, F7–F8):** the day's entries read oldest first in the API,
`bsk food` and the page's gallery. Build moves `mapped → building`: combined cards are F9.

**Workflow (Chris):**
- "If I copy a food log and apply it to the same day, it will record the new log with the new
  timestamp, but since it is on the same day, it will combine the display into 1 entry with
  (x2) and combine the calories/nutrients. You can also convert the time of day display to a
  range (eg 12:14 PM-2:45 PM). This feature only affects the display to combine identical
  food logs for a single day." (2026-10-22)
- "Then sort the food entries from oldest to newest instead of newest to oldest."
- Agreed in Q&A (2026-10-22): tapping a combined card lists its copies with their times, each
  opening to change or delete, and Have another fills in the Log food sheet with it.

**Ontology fit (Claude):**
- Maps to: display only. Every copy stays its own entry with its own time and id.
- Kernel delta: none beyond listing a day's entries oldest first (F7). The combined card is
  phase F9 of [food-log-plan.md](food-log-plan.md) §7.4.
- Implications: identical means the same name (any case), score, calories, nutrients and
  alcohol flag; the meal type and photo don't count.
- Open decisions: none blocking.


### FOOD-8 — The Food Log charts my drinks by day, with 7-day and 30-day averages
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Alcoholic drink trend chart on Food log page, weekly and monthly view tabs. Have the chart
  down at the bottom, with each day represented as a vertical bar, and then two simple moving
  averages overlaid. the 7 day SMA, and the 30 day SMA." (2027-01-01)
- "The weekly tab should show weeks of history (1-4 selectable), and the monthly tab should show
  months of history (1-12 selectable). But both charts' X axis is measured in days. so for a 12
  month view, there are 365 days shown on the X axis."
- "Let's adjust the maximum width of the chart depending on how many days are actually currently
  shown on the X-Axis." A week is about as wide as the Day view's left column, and more days are
  wider. (2027-01-01)
- "What about having each week's date shown, but then sub-intervals are just MTWRFSS?" (2027-01-01)
- "more intervals on the Y axis with a horizontal line for each drink so I can easily see at a
  glance how tall each daily bar is" (2027-01-01)

**Ontology fit (Claude):**
- Maps to: a read-only fold over the drinks FOOD-6 flags; nothing new is stored.
- Kernel delta: `GET /api/food/drinks/days`, no migration. Phase F11 of
  [food-log-plan.md](food-log-plan.md) §9.
- Implications: the averages count whole days, so today joins them once it's over, and each
  starts once the Food Log holds its 7 or 30 days.
- Open decisions: none blocking.


### ACTIVITY-1 — LifeOS reads my Oura Ring data and keeps it in step
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-11-12 — live on staging, A6):** Chris confirmed the Activity page matches the
Oura app after three weeks of use. ACTIVITY-1 to ACTIVITY-6 move to `built`.

**Update (2026-10-22 — connection landed, A1):** migration 0036 adds `bsk_ops.integration`,
which `bsk_reader` can't read, with Oura's tokens sealed under `Integrations:TokenKey`.
`POST /api/oura/authorize` and `/connect` run the OAuth connect; `GET /api/oura/status` and
`POST /api/oura/disconnect` complete it. `bsk oura status` and `bsk oura refresh` use the
stored connection. A refresh runs under a row lock, so the single-use refresh token is spent
once. Build moves `needs-kernel → building`: syncing (A2) is not built yet.

**Update (2026-10-22 — sync landed, A2):** `OuraSyncService` reads the five collections into
`observed` events from source `oura`, writing a version only when a record changed, and
migration 0037 folds them into `v_activity_day`, `v_workout`, `v_sleep_period`, `v_sleep_day`
and `v_readiness_day`. Each sync reads the last 14 days, then the history 180 days at a time
until it's all in. Connecting runs the first sync. `bsk oura sync` works end to end. Build
stays `building`: the API's sync endpoint and the page (A3–A5) aren't built, and nothing has
synced from a real ring yet (A6). Oura's API agreement asks for deletion within 72 hours of a
request, which the append-only store can't do yet; a purge command is the follow-up.

**Update (2026-10-22 — the page's sync landed, A3):** `POST /api/activity/sync` is the sync
the Activity page runs when it opens, skipped when LifeOS synced under 5 minutes ago, and Sync
now forces it. Its answer says whether anything changed. Oura not connected or refusing access
is a 409 in words, and Oura down is a 502; the page's reads never call Oura, so they still
work. Build stays `building`: the page (A4, A5) and a real ring (A6) are next.

**Update (2026-10-22 — the page landed, A4):** the Activity page (`/activity`, in the nav
after Food Log) connects Oura from its Connect card and finishes on `/activity/connected`. It
syncs when it opens (skipped under 5 minutes), and Sync now forces one. The header says when
it last synced. Reconnecting, a missing scope and a failed sync each show as a banner in
words, with the data still under it. Checked live against a fake Oura on localhost with
synthetic data. Build stays `building`: a real ring (A6) is next.

**Workflow (Chris):**
- "I would like to pull Oura ring data into my app, and add a page for showing health related
  stuff from Oura ring, including workouts and steps." (2026-10-22)
- "Pull in the actual Oura data and summarize in an Activity page … This is read only."
- Agreed (2026-10-22):
  - I have an active Oura Membership.
  - I connect my Oura account once, from the Activity page.
  - LifeOS pulls my daily activity, workouts, sleep and readiness, with all history on the
    first connect.
  - It catches up whenever I open the page or tap Sync now.

**Ontology fit (Claude):**
- Maps to: each Oura record is an `observed` event from source `oura`, with no subject and no
  edge.
  - A day's activity, a day's sleep score and readiness, and each sleep period are
    `measurement` events.
  - A workout is an `activity` event.
  - Daily records are identified by their Oura day; workouts and sleep periods by Oura's id.
  - A sync appends a version only when a record changed, and the newest by `recorded_at`
    wins. A record that disappears from Oura gets a voided version (D14).
- Kernel delta, phases A1–A3 of [activity-plan.md](activity-plan.md):
  - an OAuth connection in a new `bsk_ops` schema, with encrypted tokens that `bsk_reader`
    can't read
  - `IOuraClient`, `OuraSyncService`, `KernelSources.Oura` and `bsk oura`
  - the views `v_activity_day`, `v_workout`, `v_sleep_period`, `v_sleep_day` and
    `v_readiness_day` (migrations 0036 and 0037)
- Implications:
  - Oura's own days are kept. An activity day starts at 4 a.m., and a night belongs to the
    morning it ends, so they don't line up exactly with LifeOS's midnight days.
  - Data is only as fresh as the Oura app's last sync, and nothing syncs in the background in
    phase 1.
  - Oura no longer issues personal tokens, so Chris registers LifeOS as an Oura app once.
- Open decisions: none blocking (plan §2, §5).


### ACTIVITY-2 — Steps show as a trend against my 5,000 minimum and 7,500 goal
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-22 — kernel landed, A2):** `v_activity_day` holds each day's steps,
calories, activity time and non-wear time, and `ActivityTargets` the two thresholds.
`bsk oura steps` prints the days with their band. Build moves `needs-kernel → building`: the
API and the Steps card (A3, A4) are next.

**Update (2026-10-22 — API landed, A3):** `GET /api/activity/days` answers every day of a
range of up to 731 days, each with its steps and band, with the two thresholds alongside, and
`GET /api/activity/summary` this week against last: the average steps, days at the goal and
days under the minimum. Today counts toward the goal once it gets there, but isn't averaged or
called under the minimum until it's over. Build stays `building`: the Steps card (A4) is next.

**Update (2026-10-22 — Steps card landed, A4):** the Activity page's Steps card charts 30
days, 90 days or a year (a bar per week). Each bar is toned by band, with today hatched as
"so far", the 7-day average as a line, and the dotted minimum and dashed goal. Hover or the
arrow keys read a day in words, and a Table lists them. The tiles are the 7-day average, this
week against last, days at the goal, days under the minimum and the best day. The Today card
shows steps so far on a meter, with the verdict as a sentence. Build stays `building`: the
numbers from a real ring (A6) are next.

**Workflow (Chris):**
- "Steps is a key indicator that I want to actually show a trend chart for." (2026-10-22)
- "Daily ideal step goal should be 7500. More is better. But minimum should be 5000. Less is
  worse."
- Agreed (2026-10-22): the chart shows 30 or 90 days (a bar per day) or a year (a bar per
  week). It has the 7-day average and both thresholds as lines, and today shows as "so far".

**Ontology fit (Claude):**
- Maps to: a read-only fold of `v_activity_day`. The two thresholds live in Domain
  (`ActivityTargets`) and are answered with the days, so the page never hard-codes them.
- Kernel delta: `GET /api/activity/days` and `/summary`, and the Activity page's Steps card
  (A3, A4).
- Implications: a day with a lot of non-wear time says so beside its step count.
- Open decisions: none blocking.


### ACTIVITY-3 — Exercise I record in Oura is tracked by week, with an optional note
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-22 — kernel landed, A2):** `v_workout` holds each live workout with its
note, `ExerciseRules` says whether it counts and why not, and `WorkoutNoteService` writes the
note. `bsk oura workouts [--all]` and `bsk oura note` use them. A workout deleted in the Oura
app is withdrawn, and its note comes back if the workout does. Build moves
`needs-kernel → building`: the API and the Exercise card (A3, A4) are next.

**Update (2026-10-22 — API landed, A3):** `GET /api/activity/workouts` answers every live
workout, newest first, with whether it counts and why not, and its note; with no range, the
last 12 weeks. `POST /api/activity/workouts/{id}/note` sets or clears the note, refusing a line
break or more than 140 characters in words. The summary counts this week's and last week's
sessions, time and calories. Build stays `building`: the Exercise card (A4) is next.

**Update (2026-10-22 — Exercise card landed, A4):** the Exercise card shows this week's
sessions, minutes and calories against last week, minutes per week over 12 weeks (chart or
Table), and the counted workouts grouped by week. "Show N not counted" lists the rest with
their reasons. A row opens a sheet with every field and the one-line note, which saves on
Enter, on leaving the box, or on closing the sheet. Build stays `building`: real workouts
(A6) are next.

**Workflow (Chris):**
- "Logged exercise is another key thing to record and track also. … Assumption: All of my
  'exercise' activity will be logged through the Oura app, so it should show up in the API."
  (2026-10-22)
- "Only workouts I record explicitly. … I think it makes sense to only log Oura exercises
  that are beyond just walking.... like jogging, running, or other cardio exercises."
- "I would like 1 more feature, a quick text note for each workout that is optional. Oura
  doesn't have this, but I'd like to be able to optionally add a 1 line note in the LifeOS
  activity page."

**Ontology fit (Claude):**
- Maps to: `v_workout`.
  - What counts is a Domain rule, `ExerciseRules`. A workout entered in the Oura app or
    recorded live counts. One Oura detected, whether confirmed or not, doesn't count, and
    neither does any walk.
  - The note is a `declared` `note` event keyed by the workout's Oura id. The newest version
    wins, and an empty one clears it.
- Kernel delta: `ExerciseRules`, `WorkoutNoteService`, `bsk oura workouts` and
  `bsk oura note`, `GET /api/activity/workouts`, `POST /api/activity/workouts/{id}/note`,
  and the Exercise card (A2–A4).
- Implications:
  - The note is LifeOS's only write, and it never goes to Oura. It's one line, up to 140
    characters, and syncs never touch it.
  - Walks logged as workouts in the past don't count either.
  - Workouts Oura imports from other apps aren't confirmed to reach the API; A6 checks.
- Open decisions: none blocking.


### ACTIVITY-4 — My sleep score and readiness are tracked every day
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-22 — kernel landed, A2):** `v_sleep_day` holds each day's sleep score, the
night (the longest `long_sleep`) and naps, leaving out periods Oura rejected or deleted;
`v_readiness_day` holds readiness. `bsk oura sleep` prints both. Build moves
`needs-kernel → building`: the API and the Sleep and readiness card (A3, A5) are next.

**Update (2026-10-22 — API landed, A3):** the days carry the sleep and readiness scores, time
asleep and bed and wake times; `GET /api/activity/day` answers one day in full, with both
scores' contributors, the night's stages and heart rate, and the naps. The summary has last
night and each week's average sleep and readiness. Build stays `building`: the Sleep and
readiness card (A5) is next.

**Update (2026-10-22 — last night on the Today card, A4):** the Today card shows last
night's sleep and readiness scores with Oura's band in words, and time asleep against time
in bed. Or, when the night hasn't arrived, "Open the Oura app to sync last night." Build
stays `building`: the Sleep and readiness card (A5) is next.

**Update (2026-10-22 — Sleep and readiness card landed, A5):** the Activity page's Sleep and
readiness card shows last night in full: both scores with Oura's band in words, time asleep
against time in bed, the stages as one bar with each one's time and share, bed to wake,
average HRV and the lowest heart rate. Two tiles give this week's average sleep score and
readiness against last week. Its chart switches between Sleep score, Readiness and Time
asleep over 30 days, 90 days or a year (a bar per week), with the 7-day average and, on the
scores, Oura's lines at 70 and 85. Hover or the arrow keys read a night in words, and a Table
lists them. A night opens in a sheet, from the chart, the Table, or "In full" on the Today
card: both scores, the night's stages, heart rate, efficiency and how long it took to fall
asleep, each score's contributors as small meters, the temperature, and the naps. Checked
live against a fake Oura on localhost with synthetic data. Build stays `building`: the
numbers from a real ring (A6) are next.

**Workflow (Chris):**
- "I forgot about sleep altogether!!! It's important. I want to track sleep score also, and
  readiness. Let's add it into phase 1." (2026-10-22)
- Agreed (2026-10-22): last night's sleep score, readiness score, time asleep, and bed and
  wake times, with a chart of each over 30 days, 90 days or a year.

**Ontology fit (Claude):**
- Maps to:
  - `v_sleep_day`: the sleep score and its contributors, the night (the longest
    `long_sleep` period), and naps.
  - `v_readiness_day`: the readiness score, its contributors and the temperature deviation.
- Kernel delta: part of A2's sync, plus the Sleep and readiness card (A5).
- Implications: sleep and readiness arrive only once the Oura app has synced the ring. The
  charts show Oura's own bands (70 and 85) until Chris sets his own.
- Open decisions: none blocking.


### ACTIVITY-5 — My Oura data earns Health XP automatically
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Assigning health XP (or other rewards) automatically based on the data. I don't know
  formulas yet, but this will come next." (2026-10-22)
- Thresholds so far: 5,000 steps minimum, 7,500 goal (ACTIVITY-2).
- **XP starts on 2026-10-22 (2026-10-22):** "I should clarify my earlier comment about starting Oura data today. I meant I don't want Life XP to be awarded before today. You can still collect data from before today and display it."
  - 2026-10-22 is the day he began the Food Log, so activity and food pay Health XP from the
    same day.
  - Oura's history before then is still read and shown on the Activity page (ACTIVITY-1);
    it just never pays (activity plan §3.8, question 7).

- **The formulas (2026-10-22),** from Chris's planning notes ("Use these decisions as input
  to the remaining phase 2 content"):
  - **Steps:** up to 25, on a straight line through 2,500 → 5, 5,000 → 12, 7,500 → 20 and
    10,000 → 25.
  - **Exercise:** up to 35, from the day's counted minutes: 10 → 8, 20 → 15, 30 → 25,
    45 → 35.
  - **Sleep:** up to 20, from the sleep score: 50 → 0, 60 → 5, 70 → 10, 80 → 15, 85 → 20.
  - **Readiness and Oura's Activity Score** pay nothing.
  - **Health XP only,** with no new balance. Missing data is unknown, not 0. There are no
    penalties.

**Ontology fit (Claude):**
- **The rules** are `ActivityRules` in Domain, beside `DietRules`, with a drift test and a
  TypeScript port tested on the same table.
- **On the ledger,** each day has three item-less award keys: `steps:<day>`,
  `exercise:<day>` and `sleep:<day>`.
  - They're credited to the Oura day at its multiplier, and re-priced when the Oura versions
    they cite change, as D13's food keys are.
  - Steps and exercise pay once Oura's day is over. Sleep pays once the day has a score.
- **Nothing new in the kernel:** no new currency, table or event kind.
- [activity-plan.md](activity-plan.md) §3.8 has the detail, the questions answered and the
  calibration.

**Update (2026-10-22 — rules landed, A7):** `ActivityRules` and
`web/src/lib/activity-score.ts` score a day as above, each tested on the same table.

- Build moves `unmapped → building`. Paying on the ledger (A8) and showing it on the page
  (A9) are next.
- **The successful day is now 60 base XP (2026-10-22).** The calibration found 70 held a
  healthy routine to about 70% successful days and level 59 after 10 years. Chris chose 60.
  (Levels v2 replaced the bar three days later: REWARD-7, "What holds now".)

**Update (2026-10-22 — XP on the ledger, A8):** `ActivityRewards` pays the three keys.

- Steps and exercise pay once Oura's day ends, at 4 a.m. the next morning. Sleep pays once
  the day has a score.
- Each award is credited to its day at that day's multiplier, and re-priced when Oura revises
  the day.
- It settles on every Activity page sync (even a skipped one), after `bsk oura sync`, from
  `POST /api/domains/settle` and in `bsk rewards reconcile`. Nothing pays twice.
- The award notes name the part and the day only ("Steps Thu Oct 22"), so no Oura number goes
  into the append-only ledger.
- No migration. Showing paid and projected XP on the page (A9) is next.

**Update (2026-10-22 — XP on the page, A9):** the Activity page shows each day's activity XP.

- **Paid** parts show what the ledger paid, multiplier included. **Projected** parts are
  worked out from the day so far, always say "projected", never "earned", and say when they
  pay.
- The Today card adds the three up ("46 Health XP: 12 earned, 34 projected"). The Steps,
  Sleep and Exercise cards, their Tables and the day sheet show the XP by day or by week.
- The sync's toasts name each part and day ("🌙 Earned +12 Health XP, Sleep Thu Oct 22").
- The Food Log and Character pages ask for the throttled sync when Oura is connected, so XP
  lands when either opens.
- Build stays `building` until A6's week of comparing the page with the Oura app, as
  ACTIVITY-1 to ACTIVITY-4 do.

**Update (2026-10-23 — a day at a time, A11):** "the 'today' card (or single day view) I think
should have arrows for going back and forth by 1 day at a time. I want to see my Health XP
from yesterday, as an example."

- The Today card's arrows step back a day at a time, as far as Oura's history goes, and
  **Today** comes back. An earlier day shows its steps, the night before it, its workouts and
  its Health XP, each part earned or projected as today's are.
- In the same change each Activity card got a large title with its own icon and colour, and
  the page a drawn banner (activity plan §3.7, A11).

**Update (2026-10-23 — from the day the wallet opened):** stepping back to Oct 22, Chris
found "Sleep 19 of 20 projected · Pays at the next sync" beside earned steps: "Shouldn't it
have locked in that XP 24 hours ago after my first sync after sleeping?"

- **Why it didn't pay:** the wallet opened at 11:00 that day with his first Food Log entry,
  and activity paid only what triggered after that instant. He'd woken earlier, so the night
  never could.
- **Chris decided** to count activity from the day the wallet opened. The whole opening day
  pays, with anything from before the opening dated at it; a day before it never pays. Oct
  22's sleep pays on the next sync (activity plan §3.8 and the fix after A11).

### ACTIVITY-6 — Tags I add in the Oura app are kept beside my health data
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Does the Oura Ring API also report tagged events? In the Oura App, I can apply a tag to a
  specific time which adds metadata that can correlate to the automatic health data. Is
  this in the API too?" (2026-10-22)
- "Yes I'd like to support recording tags too. Please implement" (2026-10-22)

**Ontology fit (Claude):**
- Maps to: each tag is an `observed` `observation` event from source `oura`, keyed by Oura's
  id and versioned by content as workouts are (D14). `bsk.v_oura_tag` (migration 0039) folds
  the newest version of each, leaving out tags deleted in the Oura app.
- Kernel delta: the `tag` scope, Oura's Enhanced Tags in the client and the sync, `OuraTags`
  (how a tag reads: "Late meal" from `tag_generic_late_meal`, a custom tag by its own name, a
  text-only tag as "Note"), `GET /api/activity/tags`, the day's tags on `GET
  /api/activity/day`, and `bsk oura tags`.
- Implications:
  - The connection made before this asked only for `daily workout`, so Chris reconnects Oura
    once and allows tags. Until then the other data syncs as before, and the page asks for
    the reconnect. The reconnect reads the history again, so past tags come in too.
  - These aren't GEN-1 tags, which label items. Oura's tags are moments in a day and don't
    become LifeOS tags.
  - A comment on a tag is Chris's own words. Like the rest of Oura's data it reaches AI
    agents only through the MCP server's health area, by Chris's decision
    ([agent-access-plan.md](agent-access-plan.md) §2, decision 3), and the purge covers it.
  - Tags pay no XP.
- Open decisions: none blocking. Reading a tag against the night after it ("sleep after
  Alcohol") is later work (activity plan §6).

**Update (2026-10-22 — tags landed, A10):** the sync reads tags once Oura allows them, and
the Activity page has a Tags card (how often each came up over 30 days, 90 days or a year,
and each day's tags with their times, lengths and comments). The day sheet lists the day's
tags beside its sleep, readiness, steps and workouts. Build is `building` until Chris
reconnects and compares the page with his tags in the Oura app.


### COVER-1 — I can pick a cover photo from Unsplash for an identity statement, goal or project
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-11-12 — live on staging, C5):** Chris has used covers on staging since
2026-10-27. On 2026-10-29 habits gained covers and the Vision page became a gallery (his
LifeOS tasks). Build moves to `built`.

**Update (2026-10-23 — kernel landed, C1):** `bsk cover search`, `set`, `move`, `clear`
and `show` work end to end with `Unsplash__AccessKey` in the environment. The cover is
`attributes.cover`, written only by `CoverService`, and `bsk set` refuses the key. The API,
the picker and the pages follow in C2–C4. Build moves `mapped → building`.

**Update (2026-10-23 — API landed, C2):** `/api/covers/search`, `/api/cover`,
`/api/cover/position` and `/api/cover/clear` work, and every subject read carries `cover`
with its credit links ready. The production security policy lets images load from
`images.unsplash.com` only, and `fly-setup.ps1` stages `Unsplash__AccessKey` from `.env`.
Nothing shows on a page yet: the picker and banner are C3.

**Update (2026-10-29 — habits too):** Chris asked for cover images on habits (his LifeOS
task "Add cover images for habits"). `Cover.Allowed` and the web's `COVER_TYPES` now take
`Habit`, so a habit's detail panel has Add cover and the banner, and the Habits page shows a
thumbnail on each row (COVER-3). No migration: a cover is still `attributes.cover`.

**Update (2026-10-23 — picker landed, C3):** Add cover, beside the type badge on an
identity statement, goal or project, opens "Choose a cover". It searches Unsplash through
the server, filled in with the title, and tapping a photo sets it. It works in the mock
(eight drawn scenes) and was checked live against the API with a fake Unsplash. Build stays
`building` until it's on staging (C5).

**Workflow (Chris):**
- "I would like to add images to long standing subjects such as identity statements, goals,
  and even projects, for the visual enhancement it provides. My first question is whether
  there are standard libraries of free images that I can choose from similar to how Notion
  provides image libraries. Or do I need to find the image myself?" (2026-10-23)
- "Let's do unsplash, and both banners and card images" (2026-10-23)
- Search Unsplash from inside LifeOS, filled in with the subject's title, and tap a photo to
  make it the cover. Change, reposition or remove it later.

**Ontology fit (Claude):**
- Maps to: `attributes.cover` on the subject, a reference to an Unsplash photo (D15). Not
  bytes, not an artifact, not an event.
- Kernel delta: `Cover` (Domain), the `IUnsplashClient` port and its HTTP adapter,
  `CoverService`, `bsk cover`; `GET /api/covers/search`, `POST /api/cover`,
  `/api/cover/position`, `/api/cover/clear`; `cover` on the subject reads. No migration.
- Implications:
  - Unsplash's rules: the picture is shown from `images.unsplash.com` (so the security
    policy allows it), the photographer and Unsplash are credited with links, and picking a
    photo counts a download for the photographer.
  - The Access Key stays on the server. Without it the picker says Unsplash isn't set up.
  - A photo later deleted from Unsplash shows as its colour until another is picked.
  - Covers keep no history, as renames don't.
- Open decisions: none blocking. Uploading his own photo and covers on Areas are later
  (cover-images plan §6).

### COVER-2 — A subject's cover shows as a banner at the top of its detail
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-23 — banner landed, C3):** The banner shows across the top of the detail
panel and the phone sheet, with "Photo by … on Unsplash" (both linked) in its corner. Its
Cover menu offers Change cover, Reposition and Remove cover. Reposition is a drag, or the
arrow keys, Page Up and Page Down, Home and End, then Save. Build moves `mapped →
building`. It becomes `built` once it's on staging (C5).

**Workflow (Chris):**
- "both banners and card images" (2026-10-23).
- The banner sits across the top of the detail panel (the side panel on desktop, the sheet
  on a phone), above the title, with "Photo by … on Unsplash" in its corner and a Cover menu
  for Change, Reposition and Remove. Reposition is a drag, or the arrow keys.

**Ontology fit (Claude):**
- Maps to: a read of `cover` on `SubjectDetail`; Reposition writes `position_y` only.
- Kernel delta: none beyond COVER-1.
- Implications: there are no Goal, Project or Identity Statement pages (BROWSE-2 / the
  production UI's peek panel), so the detail panel is the subject's own view. A full page
  per subject is later.
- Open decisions: none.

### COVER-3 — Covers show on the cards where identity statements, goals and projects appear
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-23 — cards landed, C4):**
- Vision: each identity statement's card has its photo across the top, with its credit,
  and each long-term goal has a thumbnail.
- Today: the primary focus card has a strip, and Active goals and Active projects have
  thumbnails.
- Map graph: a node shows its cover under a dark scrim, with white words.
- Anything without a cover looks as before, and "Not a mood board" is gone from Vision.

**Update (2026-10-23 — Vision cards revised):** the identity statement card's photo moved
from across the top to a square on the card's left edge (128 px on a phone, 144 px from
`md`), with the credit as a small line under the area name. Chris: "it takes up too much
screen space relative to the body. I'd rather have more square, smaller images along the
left edge of the card."

**Update (2026-10-29 — Vision is a gallery):** Chris's LifeOS task "Vision page convert to
gallery view". The page widens (max-w-6xl) and shows identity statements as a gallery: tiles
one, two or three across, each with its photo across the top at 3:2 (cropped at its
position), then the title, the area and the credit line. Long-term goals follow as smaller
tiles in the same style, two, three or four across, with the target date and a credit line
(they had 40 px thumbnails). A statement or goal without a cover gets a quiet panel with its
type's icon in the photo's place, so the grid stays even. Each tile opens its item on the Map.

**Update (2026-10-29 — Habits page):** each habit row on the Habits page (Building,
Established and Abandoned) shows a 36 px thumbnail before its name when the habit has a
cover, its credit in the tooltip, like Today's rows. The habits read carries no cover, so the
page takes each one from the Habit subject list by id.

Build moves `mapped → building`. It becomes `built` once it's on staging (C5).

**Workflow (Chris):**
- "both banners and card images" (2026-10-23).
- Vision: a square image on the left edge of each identity statement card ("Sort of like
  Gallery View in Notion and other tools"), a thumbnail before each long-term goal.
- Today: a strip on the primary focus card, thumbnails on the Active goals and Active
  projects rows. Map graph: the cover in the node's picture slot.
- A subject without a cover looks as it does today.

**Ontology fit (Claude):**
- Maps to: a read of `cover` on `SubjectListItem`, so a card needs no extra fetch.
- Kernel delta: none beyond COVER-1.
- Implications: thumbnails are too small for a credit line, so theirs is a tooltip; the
  banner and the Vision cards show it in full.
- Open decisions: none.

### HOME-1 — My home is split into spaces, each with a weight and a pace
Horizon:    Pilot
Definition: active
Build:      built

**Update (2026-10-29 — Manage spaces is a table):** Chris's LifeOS task "Environment Page
cleanup": "Manage spaces section should be more concise… Each space probably only needs to
be 1 line… Instructions are not needed. They are fine for the first view, but from
thereinafter they are no longer needed. Consider tooltips… What about a table or grid?"
Manage spaces is now a table, one line per space: Space | Weight | Pace | % of score, then
small icon buttons (Shots, Change, Archive) named in tooltips. It sits full width below the
score, the space cards and the chart, since the left column was too narrow for it. What
weight and pace mean is said in words only while there are no spaces; after that it's an ⓘ
tip on the Weight and Pace headers and fields (the weight help is still read with the field
by a screen reader). Change turns the row into the one-line form. On a phone, Weight and
Pace sit under the name.

**Workflow (Chris):**
- "I may look at 1 area of my home (kitchen), and rate it's environment based on 3
  factors… I can do this for each area of my house to come up with an aggregate environment
  rank. I could optionally weight each area as well. My office is where I spend a ton of
  time during the day, so it could ideally have a higher weighting to my overall environment
  to make it more important." (2026-10-27)
- His spaces, as weight / pace, where pace is how fast a space gets messy:
  - Office 5/5
  - Kitchen 4/5
  - Living Area 3/4
  - Stairway/Foyer/Halls 3/4
  - Garage 1/2
  - Master Bath 4/3
  - Other Baths 3/2
  - Bedroom 2/1
  - Exercise Room 2/1
- Agreed in Q&A:
  - Weight is 1–10 (how much a space counts). Pace is 1–5, with 3 normal.
  - A grouped space is rated as one, and split out later if one part keeps dragging it
    down.
  - Spaces can be added, renamed, reweighted, re-paced and archived. The page shows each
    space's share of the Home Score.

**Ontology fit (Claude):**
- Maps to: a new subject type, **`Space`** (the 16th).
  - Its name is the title. `weight` and `pace` are attributes written only by
    `SpaceService`.
  - It has no status. It archives through D9's `archive_change`.
  - It isn't an Area (D1): Areas are life areas, not rooms.
- Kernel delta:
  - migration 0044: `Space` in the type check, and `v_space`
  - `SpaceService` and `bsk space add / list / set / archive`
  - `POST /api/environment/spaces` and `/spaces/{id}`

  Phase E1 of [environment-plan.md](environment-plan.md).
- Implications:
  - Weights and paces apply to all of history, as any retune does, so changing one re-reads
    past Home Scores and levels.
  - An archived space leaves the Home Score from the day it was archived.
  - Chris's nine spaces are entered through the app (E5), not seeded.
- Open decisions: none blocking (plan §6).

### HOME-2 — I rate each space on Tidiness, Cleanliness and Aesthetics in a quick walk-through
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Tidiness (de-cluttered), Cleanliness (washed), and Aesthetics (decor, colors, lighting,
  etc) in a roughly 45/35/20 weighting." (2026-10-27)
- "The downside of this system is it leans to subjective criteria that I must update
  routinely."
- Agreed in Q&A (2026-10-27):
  - Each part is rated 1–5 in half points with the Food Log's picker, which shows what each
    score means.
  - A **walk-through** rates every space on one sheet with one Save. The Sunday review is
    its natural day.
  - A **quick check** rates one space, usually Tidiness and Cleanliness only.
  - **Same as last time** confirms a space's last rating in one tap, once Chris has looked.
  - A rating can carry a one-line note, be backdated, edited or deleted.

  The examples on the picker (a first draft, edited in use):

  | Score | Tidiness | Cleanliness | Aesthetics |
  |---|---|---|---|
  | 5 | Everything put away, surfaces clear | Freshly cleaned, spotless | Finished and inviting: decor, colour and light all intentional |
  | 4 | A few things out | Clean, light dust or smudges | Pleasant, a couple of things unfinished |
  | 3 | Clutter on some surfaces | Visible dust or crumbs, the sink needs doing | Functional and plain |
  | 2 | Cluttered, surfaces hard to use | Dirty, floors or surfaces need washing | Bare or mismatched, poor lighting |
  | 1 | Piles, the space can't be used | Grime or smells | Broken or ugly fixtures |

**Ontology fit (Claude):**
- Maps to: a declared `measurement` event per rating, with a `space_rating` payload and a
  `concerns` edge to the space.
  - The payload holds an id, the space, the day, any of the three parts, and a note.
  - Versioned by id, as food entries are: an edit writes a newer version, and a delete
    writes a voided one.
  - "Same as last time" writes the parts' last rated values (not their faded ones), so the
    history shows what was confirmed.
  - No new event kind.
- Kernel delta:
  - migration 0044: `v_space_rating` and its index
  - `SpaceRatingService` and `bsk rate`
  - `POST /api/environment/ratings` (many spaces at once), `/ratings/{id}` and
    `/ratings/{id}/delete`

  Phase E1 of [environment-plan.md](environment-plan.md); E4 brings the walk-through
  sheet.
- Implications: a rating can move Environment's level (REWARD-9), so every rating write
  answers `progress`, and a backdated one re-reads past days. Days are today or earlier.
- Open decisions: none blocking (plan §6). Photos are HOME-4. Per-space examples are later
  (plan §7).

### HOME-3 — Ratings fade, and a Home Score shows how well my home is kept and what to fix next
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Ratings fade sounds like a really good new mechanic." (2026-10-27)
- Agreed in Q&A (2026-10-27):
  - A rating is a snapshot, so each part slips from the second day after it's rated until
    it's rated again. Tidiness loses half a point every 3 days, Cleanliness every 7,
    Aesthetics every 90.
  - Pace multiplies the Tidiness and Cleanliness fades by pace / 3.
  - A fade never takes a part below a rating of 2.
  - Exception days pause fades.
  - A space's score is 45% Tidiness, 35% Cleanliness and 20% Aesthetics. The **Home Score**
    is the weighted average across spaces, 0–100.
  - The Environment page shows the Home Score against what keeps the current level on
    track, and each space with its parts as rated and as they stand now.
  - It also shows a 30 / 90 / 365-day chart, and **Fix next**: the three parts costing the
    most Home Score points.

**Ontology fit (Claude):**
- Maps to: a reading, never stored (D12, D18). `HomeScore` is a pure function in Domain over
  the spaces, their ratings and the exception days. It works in whole ten-thousandths of a
  point, so the kernel and the web agree to the digit.
- Kernel delta:
  - `HomeScore` and `HomeRules` (Domain)
  - `GET /api/environment` and `/api/environment/days`
  - `bsk home`

  Phase E2 of [environment-plan.md](environment-plan.md); E4 brings the `/environment` page.
  No migration.
- Implications: the Home Score is what holds Environment's level (REWARD-9). Retuning a fade
  or a weight re-reads all of history.
- Open decisions: none blocking (plan §6). Reminders for fading spaces are later (plan §7).

### HOME-4 — Photos of each space, from a baseline, show my progress at a glance
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "I think rating photos are something I'll want to add. I think having a 'baseline' photo
  from the start is especially important so I can see at a glance my progress from the
  photos rather than just the ratings." (2026-10-27)
- Agreed in Q&A (2026-10-27), taking all three recommendations:
  - **Shots:** a space is photographed from set spots, like "Office: Desk" or "Kitchen:
    Counters". Every space starts with one shot, named after it, and can add more. Each
    shot has its own baseline.
  - **The first walk-through doesn't wait.** Chris photographs each space with the phone on
    the day of his first walk-through and adds the photos once the app takes them. Each
    photo is dated from when it was taken.
  - **Then and Now on each space card:** the baseline beside the newest photo, each with
    the space's score that day. Tapping opens a side-by-side compare with every photo of
    that shot.
- Chosen in planning (plan §8.2):
  - A photo goes with a space on a day: added in the walk-through or a quick check, or on
    its own (a before and after of a clean). Deleting a rating keeps its photos.
  - A shot's first photo is its baseline until Chris picks another.
  - Photos don't change the Home Score or pay XP.
  - The Food Log's photo handling: resized on the phone, location stripped, a private
    bucket.

**Ontology fit (Claude):**
- Maps to: an `observation` event per photo, as the Food Log's photos are (FOOD-5).
  - Its artifact is the photo, and a `concerns` edge points to the space.
  - Its `space_photo` payload holds an id, the space, the shot, the day and the photo.
  - Versioned by id, as ratings are: a change of day or shot writes a newer version, and
    removing writes a voided one. No new event kind.
  - Shots and their baselines are a space attribute, `shots`, written only by
    `SpaceService`. No new subject type.
- Kernel delta:
  - migration 0045: `v_space_photo` and its index, and `v_space` with `shots`
  - `SpacePhotoService`, with the photo checks shared with the Food Log (`PhotoChecks`)
  - `bsk space photo`, `bsk space baseline` and `bsk space shot`
  - `POST /api/environment/spaces/{id}/photos`, `/photos/{id}`, `/photos/{id}/delete` and
    `/photos/{id}/baseline`, and `GET /api/environment/spaces/{id}/photos`
  - `POST /api/environment/spaces/{id}/shots`, `/shots/{shot}` and `/shots/{shot}/delete`
  - shots, baselines and newest photos on `GET /api/environment`

  **E6 built (2026-10-27):** the kernel takes, moves, removes and lists photos, keeps each
  shot's baseline, and adds, renames and removes shots, from `bsk` and the API.

  **E7 built (2026-10-27):** the web shows and takes them.
  - Each space card shows Then beside Now with the space's score each day, and when the
    newest photo was taken. Tapping one opens the compare dialog: side by side, a filmstrip,
    Make this the baseline, Change day and Remove photo.
  - The walk-through and quick check take a photo per shot, beside its baseline. A card's
    Photos adds several at once, each dated from when it was taken.
  - The spaces editor adds, renames and removes shots.
  - No migration. Details in [environment-plan.md](environment-plan.md) §8.3.

  **Shots made easy (2026-10-27):** Chris's first upload put several angles of each space
  into its one shot, so Then and Now compared different angles. A photo in the compare
  dialog can now be made its own shot, and Add photos picks each photo's shot, with New
  shot… for another spot. No migration.
- Implications:
  - The Home Score, the level and the ledger never read photos, so HOME-1 to HOME-3 and
    REWARD-9 are unchanged.
  - Nine spaces photographed weekly is about 70 MB a year of Supabase Storage, beside the
    Food Log's.
  - A removed photo's bytes stay in the record, as food photos' do.
  - Uploads take past days, so the photos Chris takes before E7 land on the day they were
    taken.
- Open decisions: none blocking (plan §8.1). A home gallery, a swipe slider, a camera
  overlay and ratings suggested from photos are later (plan §8.4).

### MEASURE-1 — I can record my weight and other measurements by hand, at any time up to now
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "I would like to add the ability to record custom health metrics in LifeOs. Oura ring does
  not track weight, and this will be the first use case for health metrics. However, I will
  track a wide variety of metrics over time within LifeOs, such as blood work (CMP, A1c,
  etc), body measurements, VO2Max and the like." (2026-11-07)
- "I have an Arboleaf smart scale. I won't worry about importing past weight data, as long
  as I can add new weight data by hand for previous dates (if I decide to)." (2026-11-07)
- "No health XP for measurements. They are info only." (2026-11-07)
- Agreed in Q&A (2026-11-07): pounds and inches; a reading keeps its exact time; the day's
  number is the first reading of the day; a reading can be changed or deleted.

**Ontology fit (Claude):**
- Maps to: a new subject type, **`Metric`** (the 17th), and each reading a versioned
  `declared` `measurement` event about one, with a `concerns` edge (D20).
  - A Metric's title is its name; `unit`, `decimals`, `target`, `better` and `catalog` are
    attributes only `MetricService` writes. It has no status and archives through D9.
  - A reading's payload is `metric_reading: {id, metric, value, unit, note?}`;
    `occurred_at` is when it was taken. Newest version per id wins; a delete is voided.
- Kernel delta:
  - migration 0050: `Metric` in the type check, `v_metric` and `v_metric_reading`
  - `MetricService`, `MetricReadingService`, `bsk metric`, `bsk measure`
  - the `/api/measurements` endpoints

  Phase M1 of [measurements-plan.md](measurements-plan.md).
- Implications:
  - Readings never touch the ledger, a level or XP.
  - A metric's unit is locked once it has readings, so none is mislabelled.
  - Past weigh-ins are typed in with their date and time; there's no import.
- Open decisions: none.

### MEASURE-2 — My weight shows as a trend toward my 185 lb goal, with the date it's heading for
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "Goal weight: 185, yes target line and add a trending date based on extrapolation of my
  weigh-ins trend….. once I have more than 1 reading" (2026-11-07)
- Agreed in Q&A (2026-11-07): each weigh-in as a dot with a smoothed trend line; ranges
  from 30 days to all time; a page called Measurements, beside Food Log and Activity; logging
  a weight quickly from the phone.

**Ontology fit (Claude):**
- Maps to: a read, worked out on every request and never stored: the day values, the trend
  (exponential smoothing, α = 0.2, gap-aware) and the goal date (a 28-day least-squares rate
  from the trend toward `target`, in the direction `better` says). Pure functions in
  `MetricTrend`, ported to TypeScript for the mock store.
- Kernel delta: `GET /api/measurements/metrics/{id}` with `days`, `trend` and `goal` (M1);
  the `/measurements` page, the Weight card and `TrendChart` (M2).
- Implications:
  - The goal date shows from the second day with a weigh-in, labelled with how many days it's
    based on while it's an early estimate.
  - A rate away from the goal, or more than two years out, says so instead of a date.
- Open decisions: none. α and the 28-day basis are calibrated in use (plan §2.2, M2).
- Built (M2, 2026-11-07): the Measurements page's Weight card: the trend, the goal date in
  words, the chart (a dot a day, the trend, the dashed goal; 30 days to All) and the table
  with Change and Delete. As built: plan §4.7.

### MEASURE-3 — I can add my own metrics, each with a unit, a goal and which way is better
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "I will track a wide variety of metrics over time within LifeOs, such as … body
  measurements, VO2Max and the like." (2026-11-07)
- Agreed in Q&A (2026-11-07): a starter list keeps names and units consistent; blood
  pressure is two metrics entered together; VO2 max from both Oura's estimate and a lab test,
  as two series.

**Ontology fit (Claude):**
- Maps to: Metric subjects made from the starter list (`catalog`) or from scratch, and from
  M3 a normal range on the metric.
- Kernel delta: M1's `MetricService` already makes any metric; M3 adds the range attributes,
  the starter list's body metrics, the add-a-metric form and a card per metric (plan M3).
- Implications: a renamed metric keeps its starter-list key, so the app still knows which is
  weight.
- Open decisions: none blocking.
- Built (M3, 2026-11-07): migration 0051 gives a metric a normal range (`low`, `high`) and
  every reading a High or Low flag; the starter list gains Body fat, Waist, Systolic and
  Diastolic BP (90–119 and 60–79) and VO2 max (lab); readings can be logged together. On the
  web, every metric but Weight is a row under Your metrics that opens its card in place, blood
  pressure's two as one row, one chart and one Log sheet; Add a metric, Edit (which replaced
  M2's goal dialog) and Archived with Restore. As built: plan §4.8.

### MEASURE-4 — I can log a lab visit's results at once, with the report PDF and normal ranges
Horizon:    Pilot
Definition: active
Build:      built

**Workflow (Chris):**
- "blood work (CMP, A1c, etc)" (2026-11-07)
- Agreed in Q&A (2026-11-07): a lab visit groups its readings under one date and lab, with
  the report PDF kept with it; each value shows its normal range and is flagged high or low.
- Chris's answers (2026-11-08), before his first labs on 2026-11-09: each result keeps the
  range printed beside it and is flagged by it for good; a Lab results section below Your
  metrics; the starter list has the CMP, the lipid panel and A1c, and other tests are added
  from the visit form.

**Ontology fit (Claude):**
- Maps to: a lab visit is its own versioned `measurement` event (`lab_visit`), not a subject;
  its results are readings of the tests' metrics carrying the visit's id and the printed
  range; the report is an artifact.
- Kernel delta: migration 0053 (`v_lab_visit`; `v_metric_reading` gains `visit_id`, `low`,
  `high`; `v_metric` gains `panel`), `LabVisitService`, `bsk lab`, the
  `/api/measurements/visits` endpoints, and visits under `/mcp`'s Health switch.
- Implications: a test's range follows its newest report, so the chart shades it and the next
  visit's form starts from it, while each old result keeps its own.
- Open decisions: none.
- Built (M4, 2026-11-08): migration 0053, `bsk lab add|list|show|set|report|delete`, and on the
  web the Lab results section (visits that open to their results laid out like the report,
  then the tests by panel, each opening its chart) and the visit sheet, which fills each range
  in from the last report and takes the report's PDF or a photo. As built: plan §4.9.

### MEASURE-5 — I can chart any of my metrics beside my Oura and Food Log data on one timeline
Horizon:    Pilot phase 2
Definition: drafting
Build:      unmapped

**Workflow (Chris):**
- "Eventual goal is to be able to chart all or some of this together with other Oura stats
  to see trends and relationships." (2026-11-07)
- Agreed in Q&A (2026-11-07): stacked charts sharing one timeline and one hover line, not
  two y-axes on one chart.

**Ontology fit (Claude):**
- Maps to: a series read over the metrics' day values and the Oura and Food Log day views
  (plan §4.10). No new storage.
- Kernel delta: `GET /api/series` and the Compare view (plan M5).
- Open decisions: none blocking.

### MEASURE-6 — Claude can read my measurements under the same Health switch as my Oura data
Horizon:    Pilot
Definition: active
Build:      building

**Workflow (Chris):**
- Agreed in Q&A (2026-11-07): measurements and lab results come under the Health switch
  that already covers Oura in `/mcp`, not a switch of their own.

**Ontology fit (Claude):**
- Maps to: Metric items shown to agents only while the Health area is on (M1), and the
  `health` tool reading the readings and the goal (M6).
- Kernel delta: `McpOptions.AllowsType` and the item-type list (M1); the `health` tool
  (plan M6).
- Open decisions: none.




---

### CHECKLIST-1 — Checklists are procedures I run, on their own or as part of my reviews
Horizon:    Pilot phase 2
Definition: drafting
Build:      unmapped

**Workflow (Chris):**
- "I'm reading checklist manifesto right now. I think it makes sense to incorporate many
  checklists into my life systems processes, and some of them may be sections in
  daily/weekly/monthly reviews." (2026-11-12)
- "How do we manage that, since technically these are state objects (done/not done).
  Checklists may become a first class entity eventually." (2026-11-12)
- **Decided (Chris, 2026-11-12): read and follow first.** A checklist is a numbered list in a
  vault `reference` note tagged `checklist`, with no checkboxes (Notes Spec §1). Runs aren't
  recorded; a reflection mentions anything skipped. A Checklist type in LifeOS that records each
  run, with check-offs inside reviews, waits until Chris wants to see patterns across runs.
- Open question (Claude, 2026-11-12): which checklists come first (for example the weekly
  review, pre-trade, travel)?

**Ontology fit (Claude):**
- pending (Definition is `drafting`).


---

### OPS-1 — The life record is backed up every night, encrypted, off site and restore-tested
Horizon:    Pilot
Definition: active
Build:      built

*(Added 2026-11-15 from [agent-access-plan.md](agent-access-plan.md) Phase 0, which proposed
this ID; Chris agreed the plan on 2026-10-27 and chose OneDrive on 2026-10-28. Horizon and
Definition are read from that; Chris to confirm.)*

**Workflow (Chris):**
- *To be written by Chris.* What he asked for (plan, opening): automated backups, deployed
  first, before any agent access.

**Ontology fit (Claude):**
- Maps to: nothing in the ontology. A nightly scheduled task on Chris's PC dumps staging's
  `bsk`, `bsk_derived` and `bsk_ops` schemas and `public.schema_migrations`, and the photo
  bytes new in Storage; restores the dump into a throwaway database to test it; encrypts it to
  his key; and saves it to his OneDrive (plan §3). `auth.*` and the secrets aren't in it.
- Kernel delta: migration 0046 (`bsk_backup`, a read-only role for the dump);
  `scripts/backup.ps1`, `backup-setup.ps1` and `restore.ps1`, which run the `bsk` built from
  `origin/main`. Runbook: [backup-restore.md](backup-restore.md).
- Implications: every night's copy is kept 35 days and the first of each month for good
  (plan §2, decision 2). OneDrive can't lock a file, so its recycle bin and Restore your
  OneDrive are the safety net. A restore to a new Supabase project means signing in with
  Google again.
- Open decisions: none. The optional dead-man's switch isn't set (plan §3.9).


### AGENT-1 — My AI agents can read my life in LifeOS, and I can see what each one read
Horizon:    Pilot
Definition: active
Build:      built

*(Added 2026-11-15 from [agent-access-plan.md](agent-access-plan.md) Phase 1, which proposed
this ID; agreed with Chris 2026-10-27, with his decisions in plan §2. Horizon and Definition
are read from that; Chris to confirm.)*

**Workflow (Chris):**
- *To be written by Chris.* What he asked for (plan, opening): his agents should understand
  his goals, identity, tasks, habits and events as they stand now, so their advice is up to
  date; MCP rather than the REST API; read-only first.

**Ontology fit (Claude):**
- Maps to: `/mcp` on the API, read tools over the same readers `/api` uses (`life_snapshot`,
  `list_items`, `get_item`, `find_items`, `alignment`, `inbox`, `recent_changes`, `habits`,
  `calendar`, `people`, `diagnostics`, and per area `health`, `food`, `rewards`, `home`). An
  agent is an AI-agent Person (GEN-15) that a client acts as.
- Kernel delta: sign-in through Supabase's OAuth 2.1 server and LifeOS's consent page;
  LifeOS's own allow list and access log, `bsk_ops.agent_client` and `agent_call` (migration
  0047, kept 90 days); reconnecting replaces the earlier client (0048); Connected agents on
  the People page. Settings: `Mcp:Enabled`, `Mcp:Domains`, `Mcp:BlockedClients`.
- Implications: agents read everything by default. The core is always on, and Health, Food,
  Rewards and Home can each be switched off (`Mcp:Domains`; a feature's new payload or
  attribute keys join an area in `McpAreas`). Oura data is included and Chris accepts the risk
  under Oura's API agreement (plan §2, decision 3). Read tools never open the owner
  connection, and an agent's token can't reach `/api/*`.
- Open decisions: none blocking.


### AGENT-2 — My agents can write to LifeOS, behind a switch, attributed and undoable
Horizon:    Pilot
Definition: active
Build:      building

*(Added 2026-11-15 from [agent-access-plan.md](agent-access-plan.md) Phase 2, which proposed
this ID; Chris's decisions are in plan §2, items 4 and 5. Horizon and Definition are read
from that; Chris to confirm.)*

**Workflow (Chris):**
- *To be written by Chris.* What he asked for (plan, opening): read/write, which he switches
  on once he's comfortable.

**Ontology fit (Claude):**
- Maps to: write tools on `/mcp` that call the Application services their `/api` endpoints
  call. Each event an agent writes has source `mcp:<client_id>` and provenance `declared`
  (Chris said it, through that agent), and names the agent's Person; `derived` is kept for an
  agent's own inferences, which aren't offered (this settles CAP-3's open decision).
- Kernel delta: `Mcp:Writes` (`off`, `capture`, `full`), the ceiling, and each writing client's
  own level, which Chris gives on Connected agents and which carries over when the agent connects
  again, with `Mcp:WriteClients` naming a level for a client with none given (plan §2 decision 7,
  amended 2026-11-19; migration 0076); a write needs both, and a client linked to an AI-agent
  Person. The `capture` level is built and on
  for staging since 2026-11-12: `capture`, `add_journal_entry`, `dismiss` (raw captures only)
  and `link_reflection` (plan §5.2). `full` (status, check-offs, timers, create, relate, tag,
  meals) is built for items since 2026-11-18 (plan §5.6 step 2.3): `set_status`, `update_item`,
  `create_item`, `tag` and `link`; check-offs, timers and meals are step 2.6. An agent makes a Goal
  only under another Goal, edits without confirming, and asks before it makes an item, once for a
  whole set (Chris, 2027-01-02, plan §5.2). A repeating Task's
  pattern and a Review stay Chris's. The web says "via <Person>" on an item's history, its journal
  and the Inbox, and the History tab shows field changes from and to (step 2.4, 2026-11-18).
- Implications: a `request_id` makes a retry write once. Nothing an agent can do deletes
  anything, and some writes have no tool at any level: archive, any delete, rewards, exception
  days, Oura, covers (plan §5.2). Undo is the kernel's usual: a status set back, a capture
  dismissed.
- Open decisions: none blocking; `full` waits for the week or two at `capture` the plan's
  rollout asks for (plan §5.1).


### AGENT-3 — Claude works the jobs I assign it, on its own, and asks in the Task when it needs me
Horizon:    Pilot
Definition: drafting
Build:      unmapped

*(Added 2026-11-15 from [agent-access-plan.md](agent-access-plan.md) Phase 3, which proposed
this ID. Chris settled how he hands over a job and what Claude may do alone on 2026-11-20 (plan
§6.5, decisions 1 and 3). How soon and which repos are still open, so this stays `drafting`.)*

**Workflow (Chris):**
- *To be written by Chris.* What he asked for (plan §6, 2026-10-28, 2026-10-29 and 2026-11-20):
  he assigns a LifeOS Task to Claude, or sends it a dictation or note with Request to Claude,
  and Claude does it on its own as long as it can be undone, fixes from his `#lifeos` queue
  included, with no separate prompt.

**Ontology fit (Claude):**
- pending (Definition is `drafting`). The plan's design is in §6: a queue tool, the job's
  writes, a fire from LifeOS, and a prototype on two repos first (step 3.1). Step 3.2 is built
  (2026-11-21): Assign to on a Task, Request to Claude in the Inbox, `my_jobs`, and an agent can
  make and move Appointments. Nothing starts a job on its own until steps 3.3 and 3.4.


## Cross-cutting ontology decisions

Foundational modeling calls that many requirements inherit. Decided directions are locked;
open sub-points are flagged. Owned by Claude; set with Chris. (Locked 2026-09-01.)

**D1 — Area of Focus = a durable subject.** "Areas" (Trading, Family, Dev Career) are
first-class subjects with a master list, that Goals/Tasks/Projects point to; they appear as
a node/filter in the BROWSE-1 graph. Open: the item→Area link — a dedicated attribute vs a
`serves`/membership relation (a relation slightly bends the "Areas are a property, Tags are
separate" framing).

**D2 — Habit = a UI abstraction over Commitment (storage).** Habit is the user-facing
concept; the underlying data model is a Commitment. Mechanics verified-compatible: followed
= an event `evidences` it, not-followed = `violates` it; streak / adherence-over-a-window =
the breach query + a date filter (the kernel already names this as the intended extension);
recurrence rides `expected_cadence` + the neglect clock; cue/routine/reward are attributes;
manual-vs-auto is provenance. **Two strain points:** (a) **partial credit** is a third
adherence state the binary `evidences`/`violates` vocabulary can't express — a real kernel
gap; (b) Commitment's framing is **confrontational** (breach = "a line you drew and
crossed"), while a Habit wants a gentle streak/scout's-honor tone — an app-layer
presentation concern. **Resolved (2026-09-01):** partial credit = **fixed half-credit** — a
three-state record (done / half / not-done), gated per-habit by an `allows_partial` flag
(binary habits like *Brush Teeth* stay two-state; malleable ones like *tidy the room* allow
half). Missed occurrences read as a **gentle streak break**, never surfaced in the
confrontational breach report. Evolve the ontology only if later strain exceeds these.

**Revised (2026-09-13) — Habit gets its own type.** Given the god-type concern (see D8),
Habit moves from *is a Commitment* to **its own subject type that composes the shared
adherence / recurrence mechanism (D8)** rather than being stored as a Commitment. The
partial-credit + gentle-framing resolution above is unchanged, but now holds *by
construction*: Habit's distinct workflow (streak, partial credit, cue / routine / reward)
and its exclusion from the breach report fall out of it being a separate type, not
special-casing inside Commitment. Supersedes the earlier lean toward Habit = Commitment.

**D3 — Review = a subject with a mutable body + an append-only edit trail.** Reviews are
editable working documents (unlike append-only JOURNAL-1). Store the body as a subject
attribute; append each save as an edit event so "history retained" holds; the app presents
one document. Reconciles editable-doc UX with the append-only spine.

**D4 — Capture bifurcates: reference-captures are events, thinking-captures are subjects.**
*(Revised 2026-09-13, superseding the earlier "one flavor model".)* Newer requirements split
capture by kind: **note / document / URL** land as **events + artifacts** (reference-ish
captures — CAP-4 / CAP-5), while **idea / problem** create their **durable subject
immediately** on capture (CAP-6 Idea with Status New; GEN-14 / CAP-1 Problem), flagged for
Inbox triage. Consequences: (a) **"promote" splits** — event→subject (a `note` → an Idea)
vs subject→subject (an Idea → a Goal, per CAP-6, which relates the source Idea and sets it
Promoted); (b) the **triage marker (INBOX-1) attaches to subjects too**, not only events
(INBOX-1's "item = subject or event" already allows this). CAP-1's older Ontology-fit
(leaning "idea = flavored note") is now **stale** and will be re-mapped. Open: whether
`note` keeps any flavor tag once idea / problem are their own subjects.

**D5 — The recurring-commitment engine is derived from the UIs, not decided top-down.**
Reviews (REVIEW-0..3), Inbox Zero (INBOX-2), and Habits (GEN-3) are all "recurring
self-commitments with per-period satisfaction + missed detection + backfillable
correction." Let each UI settle, then extract the shared storage primitive — don't design
it first. *(See D8: the extracted primitive is a shared **mechanism** composed per-type,
not a Commitment base type.)*

**D6 — Primary focus & daily objectives model. RESOLVED (2026-09-14) — hybrid.**
- **Primary focus = two levels, both Goal-linked (resolved 2026-09-14):** a **Monthly focus**
  (set in the monthly review) and a **Weekly focus** (set in the weekly review). Each is a
  durable pointer to a **Goal** — not daily, not free text. Store each as a thin persistent
  setting; record changes as events so history falls out of the append-only log for free.
- **Soft alignment:** the Weekly focus should *usually* advance the Monthly focus, but this
  is **not enforced**. Because both point to Goals, alignment is **read from the existing
  alignment graph** (`serves` / `results_in`) — the UI can show the two foci are aligned when
  the weekly Goal advances the monthly Goal, and gently flag it when they aren't. No new
  relation type; it rides the graph we already have. Open detail: what counts as "advances" —
  a direct edge vs any path.
- **Daily objectives** = an **optional**, lightweight, *ephemeral* per-day list; each entry
  is either free text or a pointer to an existing item (Task / Goal). Not first-class
  subjects; no rich daily history required. Unfinished objectives at day's end become
  **Inbox items** (the triage marker, INBOX-1) — the only durable record they leave.
- Rationale (Chris, 2026-09-14): no need to browse daily-objective history; objectives must
  stay optional and low-friction; Primary focus is a review-cadence, Goal-linked thing.
- **Possible alignment (check during mapping):** a weekly/monthly Goal-focus resembles the
  kernel's existing `focus` / Season axis (a time-boxed focus that parks out-of-focus work);
  Primary focus may *be* a lightweight Season rather than a new mechanism.
- Sub-point resolved (2026-09-14): **two foci** — separate Monthly and Weekly, with the soft
  alignment described above. D6 is fully settled.
- **Reconcile:** TODAY-1 still allows Primary focus as free text / set on the Today screen —
  Chris to align those bullets with "Goal-linked, review-set" when convenient.
- **Update (2027-01-02):** daily objectives are built for Tasks, and unfinished ones clear overnight
  without going to the Inbox, as Chris agreed (TODAY-1).
- **Update (2026-11-17, [focus plan](focus-plan.md)):** the weekly focus is built first (G1),
  set in the daily or weekly review; the monthly one waits for monthly reviews. Chris chose
  sub-goals (a Goal that `serves` a Goal) for a long-term Goal's milestones (G2), which is also
  the Goal-to-Goal link the soft alignment above reads.

With this resolved, DASHBOARD-1 / TODAY-1 / TODAY-2 / REVIEW-* can now be mapped.

**D7 — Per-type status vocabularies + terminal classification.** Each subject type now
carries its own status set, moved by `state_change` events: Goal (New → Active →
Completed / Abandoned), Project (same shape), Task (Not started / In progress / Waiting /
Completed / Missed / Cancelled; Missed since TASKS-3, 2026-10-24), Commitment (Open /
Fulfilled / Missed / Cancelled), Decision (Open / Implementing / Cancelled / Closed), Problem
(Open / Working / Resolved / Cancelled; Cancelled is what Drop sets, migration 0021),
Appointment (Scheduled / Completed / Cancelled / Missed), Idea (New / Promoted / Rejected),
Habit (Planned / Building / Established / Abandoned: the last three since REWARD-2, migration
0027, and Planned, a new habit's first status, since migration 0049), and Review (Open /
Completed / Missed, migration 0052; an Open review reads as Missed once its day is over).
**Identity Statement has no status** (it uses archive, D9). The diagnostics depend on which
statuses are **terminal** — neglect skips terminal subjects via `is_terminal_status`
(migration 0008); breach is Commitment-only. Deliverable: a documented per-type status map +
terminal set, and an extended `is_terminal_status`. The map is `StatusVocabulary`
(`src/LifeOs.Domain`). **Settled:** the vocabularies are validated app-side, not kernel enums:
`StatusService` refuses a word outside the type's list, and the database adds no constraint.

**D8 — Recurrence + adherence is a shared *mechanism*, not a base type (resolves the
Commitment god-type).** Chris confirmed Commitment is too abstract to be a first-order
concept — too many different-workflow things ride it (which is why productivity apps don't
surface "commitments"). So we do **not** make Commitment the universal recurring base. What
is shared is *mechanism*, not identity: (1) a **recurrence representation** richer than
today's `expected_cadence` — it must express calendar-anchored patterns (*every Sunday*,
*last calendar day of month*) as well as intervals; (2) **adherence / fulfillment recorded
as events** that `evidences` / `violates` the subject; (3) **missed-detection + backfillable
correction** (the old D5 "engine"). Habit, recurring Appointments, Reviews (for
scheduling / missed-tracking), and Commitment-the-promise each **compose** this mechanism as
their own type. **Commitment (GEN-12) shrinks to its natural meaning — a promise to self or
others** — and is never surfaced as a universal abstraction. Diagnostic *framing* stays
per-type: breach only for promises, a gentle streak for Habit, a missed-review nudge for
Reviews.

**D9 — Universal archive / active flag; nothing is ever deleted.** Chris: never delete —
only toggle inactive / archived. So archive is a **cross-cutting flag on every item**,
orthogonal to workflow status, that **hides it from all default views**, is **reversible**,
and **never removes data** (append-only: archive / restore is a recorded state change).
Because it is orthogonal to status, **status-less types (Identity Statement) can still
archive**. Applies uniformly to subjects, and to events where meaningful. Replaces the
per-type archive handling scattered across GEN-11 / GEN-15 / CAP-6. Exceptions: Areas are
declared permanent (GEN-2) — they just become less prominent, not archived. Open: one
boolean vs a small lifecycle state. (Resolved: a "Rejected" Idea is a terminal *status*, not
this flag — terminal-status hiding and archive hiding are separate mechanisms that both drop an
item from default views.)

**D10 — Appointment = a new durable subject type** (net-new, alongside Area — the pilot
pushed the ontology from 11 → 13 types; with Habit, Reward, Space, Metric and Review since,
there are 18). Time attributes (date / start / end / all-day /
location / meeting link), attendees = Person references in `attributes.people` (kernel
Phase 11, `bsk involve`; see CAL-1), recurrence via D8. **Divergence to
note:** CAL-1 wants **materialized per-occurrence status** (each occurrence individually
Scheduled / Completed / Cancelled / Missed), unlike Habit's **projected** occurrences (D2).
Two different recurrence-instance models under one roof — deliberate, recorded here so it
isn't an accident.

**D11 — Rewards are an append-only ledger; balances and reports are derived (REWARD-1..5,
2026-10-20).** Every earn, reversal and redemption is a `ledger` event carrying signed
amounts per currency. Earns and reversals are `derived` and cite the event that caused them in
`derived_from`, which is the job the provenance rule was built for. Redemptions are
`declared`, with Chris's note. Balances, daily history and "what the record says is due" are
read-only views; nothing else is stored. The engine **reconciles rather than reacts**: for
each item it compares the awards the record says are due with what the ledger has paid under
each award key, and appends only the difference. Undo, corrections and re-completion all
follow from that, and a missed write is healed by the next reconcile. Currencies are
vocabulary data (key, label, spendable), validated app-side as D7 does for statuses, so adding
one costs no migration. That covers a penalty later, or REWARD-6's tracked life-balance
currencies. The catalog of things to redeem is its own `Reward` subject type. Design and build
order: [rewards-plan.md](rewards-plan.md).

**D12 — Life-domain progression is a reading of the ledger, never stored (REWARD-6 / REWARD-7,
2026-10-20).** A life domain (Health, Social, Environment, Finance) is a tracked currency on
the D11 ledger. Its level, rank, consistency and multiplier are computed on every read by a
pure fold. The fold takes the domain's XP per day (filed on the day it happened, in one home
time zone) and walks it under rules kept in Domain code. Those rules are a level curve, a
replaceable success rule, and ranks gated by consistency, age and, later, milestones. A domain
without rules only collects XP. The XP is the record; level and rank are lifetime readings of
it, while consistency and the multiplier describe current performance. A retuned rule
therefore shows immediately, and a rank, once the walk qualifies it, holds through any later
bad stretch. A rank changes only if the past does (recomputed qualification, not a stored
achievement). The only writes are ordinary ledger entries: each earn freezes the multiplier
it was paid at, and a rank-up's Gems are an earn-only award, paid once and never reversed.
Design and build order: [xp-domains-plan.md](xp-domains-plan.md). **Revised by D17
(2026-10-25):** a rank now follows recent consistency and can fall; only the best rank is
permanent.

**D13 — The Food Log is events, and a day's diet XP is re-priced when its entries change
(FOOD-1..5, 2026-10-20).** A food entry is a `measurement` event; a fast and a day's close are
`activity` events. None is a subject: they record what happened, and nothing about them is
managed over time. Each entry and fast has its own id. An edit or a delete appends a newer
version, and the newest by `recorded_at` wins, so the record is never rewritten. A day's diet
XP comes from rules in Domain code (`DietRules`), the way Health's rules are in
`LifeDomains`. It's paid under two item-less award keys a day: `fast:<date>` when a fast
ends, and `diet:<date>` when the day is closed. Every other award stays presence-based. These
two keys are the ledger's first **re-priced** awards: when a day's entries change, its award
is given back and earned again at the new base. A retune of the rules never rewrites a past
day. Design and build order: [food-log-plan.md](food-log-plan.md).

**D14 — Oura data is observed events, versioned by content (ACTIVITY-1..4, 2026-10-22).**

- **What's stored:** each record LifeOS pulls from Oura is an append-only event from source
  `oura`, with provenance `observed`. That covers a day's activity, a day's sleep score and
  readiness, a sleep period, and a workout. It's the first use of `observed`.
- **Not subjects:** they record what the ring measured, and nothing about them is managed
  over time.
- **Versions:** a sync appends a new version only when a record's content changed.
  - The newest by `recorded_at` wins.
  - A record Oura no longer has gets a voided version.
  - So a past day Oura revises becomes a newer version, never an overwrite.
- **Deduping:** `external_id` carries the content's hash and the version it replaces. A
  retried sync never doubles, and the `(source_id, external_id)` index (invariant 7) does the
  deduping it was built for.
- **Days:** Oura's own day is kept as is.
- **LifeOS's only write** is Chris's optional note on a workout: a `declared` `note` event
  keyed by the workout's Oura id.
- **Tags (ACTIVITY-6, added 2026-10-22):** the tags Chris adds in the Oura app are
  `observation` events from source `oura`, keyed by Oura's id, versioned and voided as
  workouts are. They're read only once Oura grants the `tag` scope, and a connect that adds a
  scope reads the history again.
- **Tokens:** OAuth tokens are operational state, not part of the record. They're kept
  encrypted in a new `bsk_ops` schema that the reader role can't see.
- **Phase 2:** activity XP will cite the versions it was priced from, so a revised day is
  re-priced as a food day is (D13).

Design and build order: [activity-plan.md](activity-plan.md).

**D15 — A cover image is a reference to an Unsplash photo, kept in the subject's attributes
(COVER-1..3, 2026-10-23).**

- **What's stored:** `attributes.cover`, one object: `source` (`unsplash`), the photo's id,
  its image URL (`urls.raw`), its colour, size and description, the photographer's name and
  links, where the banner is centred (`position_y`), and when it was set.
- **Not bytes:** Unsplash requires its images be shown from its own servers, so LifeOS
  keeps a reference, not an artifact. It's the first media LifeOS shows from another site.
- **Not an event:** a cover is presentation. It's changed in place, like a title, and
  keeps no history.
- **One writer:** `CoverService`. The generic `set` refuses `cover`, as it refuses `title`.
- **Trusted from Unsplash, not the browser:** the browser sends only a photo id; the server
  looks the photo up and stores what Unsplash says. A stored URL must be on
  `images.unsplash.com`.
- **Room for more:** `source` leaves space for an uploaded photo (an `artifact_id`) later.

Design and build order: [cover-images-plan.md](cover-images-plan.md).

**D16 — A repeating Task is a series, and each repetition is its own Task (TASKS-3,
2026-10-24).**

- **The second materialized repeat** after Appointments (D10). The series holds the pattern
  and the price; each repetition is an ordinary Task with its own status, timer and notes,
  linked by `attributes.series`.
- **Why not one Task reused:** a Task pays under `completed:<task>`, and reconcile pays what
  is due now (D11), so one Task reopened each week could hold only one payment.
- **The price lives on the series:** a repetition with no bounty of its own pays the
  series' current bounty, so every repetition pays the same, and a past earn is never
  re-priced.
- **Nothing closes by itself:** a late repetition waits under Overdue until Chris completes
  it, cancels it or marks it Missed.
- **Made by `TaskSeriesService`:** when the pattern is set, when a repetition closes, and,
  for calendar repeats, when a date passes (a settle when the app opens, since nothing runs
  on a clock). A repeat after the last completion counts from the day the last one closed.

Design and build order: [recurring-tasks-plan.md](recurring-tasks-plan.md).

**D17 — A life domain's level follows recent consistency, and only its best rank is
permanent (REWARD-7 / REWARD-8, 2026-10-25).** This revises D12's "a rank, once the walk
qualifies it, holds through any later bad stretch". Everything is still a pure fold over the
ledger, and nothing about progression is stored.

- **Level:** the lower of the lifetime level (from all paid XP; never falls) and the
  consistency level, the highest level the last 90 counted days support.
- **Shown level:** rises to that at once, and falls 1% of itself a day toward it.
- **Rank:** the shown level's 10-level band, so it can fall.
- **Best level and best rank:** the highest ever reached. Inactivity can't lower them; a
  retune or a correction still can.
- **Rank-up Gems:** paid when the best rank first reaches a rank, under the same earn-only
  award keys, never reversed.
- **Exception days,** marked by Chris with a comment, are left out of every window.

Design and build order: [xp-domains-plan.md](xp-domains-plan.md) §7.

**D18 — A domain's level can be held by a measured condition, not only by daily XP
(REWARD-9 / HOME-1..3, 2026-10-27).** This extends D17. Environment's level is the lower of
its lifetime level (from Environment XP) and a condition level: what the last 90 days' Home
Scores support. Health keeps its XP tests.

- **The consistency test is a rule per domain** (`IConsistencyRule`). Health's reads daily
  XP. Environment's reads the daily Home Score.
- **The shown level, fall, ranks, best level and rank, Gems, multiplier and exception days**
  are D17's, shared by both.
- **The Home Score is a reading too:** a pure function of the spaces, their ratings (fading
  with time) and the exception days, recomputed on every read and never stored.
- **Space is the 16th subject type,** and a rating is a versioned `measurement` event about
  one, as a food entry is.

Design and build order: [environment-plan.md](environment-plan.md).

**D20 — A measurement is a versioned reading of a Metric, and its trend is a reading too
(MEASURE-1..6, 2026-11-07).**

- **Metric is the 17th subject type:** a durable thing Chris measures (Weight, Waist,
  HbA1c), with a unit, decimals, an optional target and which way is better, made from a
  starter list or from scratch. It has no status and archives through D9.
- **A reading is a `declared` `measurement` event** with a `concerns` edge to its metric,
  versioned by id and voided to delete, as food entries (D13) and space ratings (D18) are.
  `occurred_at` is when it was taken, so past readings are entered with their own time.
- **Nothing is derived and stored:** the day's value (the first of the day), the trend and
  the goal date are worked out on every read, in Domain.
- **Information only:** readings never reach the ledger, XP or a level.
- **Not observed data:** anything a device sends later (a scale through Fitbit, Oura's VO2
  max) is `observed` from its own source, as D14's records are, and charts beside the
  readings as its own series.

Design and build order: [measurements-plan.md](measurements-plan.md).

### Method for the Habit ↔ Commitment discrepancy

"Habit" (UI concept) and "Commitment" (storage type) are deliberately decoupled — Chris
never reasons in storage terms. Chris specifies the Habit UI fully; Claude owns whether/how
it lands on Commitment. Data mechanics are verified-compatible (D2); the open strain is
partial-credit + framing. If richer UI outgrows Commitment, evolve carefully (Habit as a
Commitment specialization, or its own type sharing the recurrence+adherence machinery) —
the pilot's purpose is to evolve the ontology to fit real workflows, not force-fit them.

**Resolved (2026-09-13):** took the *own-type* path — Habit becomes its own subject type
(revised D2) and Commitment stays narrow (D8). The decoupling principle still stands for
every future type: a UI concept is not a storage type, and shared behavior is composed as a
mechanism, never inherited from a god-type.

---

## Kernel build backlog

The roll-up of every `needs-kernel` delta above — the authoritative feeder for ontology
work. One line per item; details live in the requirement. **Sync (2026-11-15):** most items
shipped with the Pilot kernel (Phases 1–12, 2026-09-14), the binary-artifact work
(2026-09-20) and the feature plans since; each is tagged below and the few still open are
gathered at the end.

- **Triage marker primitive** (INBOX-1) — a flag that asserts inbox membership + a `Drop`
  outcome + a `v_inbox` projection (flagged AND not resolved). Source-agnostic; attaches to
  subjects and events (D4). — **Shipped** (Phases 4–5; refined by the 0021 attention-vs-status model).
- **Tag primitive** (GEN-1) — a tag store separate from relations + a `bsk tag` verb + a
  live "tag universe" reader; reconcile with the existing reserved `focus` attribute. — **Shipped** (Phase 3).
- **New subject types** — Area (GEN-2 / D1), Appointment (CAL-1 / D10), Habit (revised D2),
  Review (D3 / REVIEW-0): the pilot grows the model **11 → ~15 types**; plus master-list /
  readers and `attributes.area` on items. — **Shipped** (Area P4, Habit P9, Appointment P12 → 14
  types; Review, migration 0052). With Reward (0028), Space (0044) and Metric (0050) there are
  18 types.
- **Habit subject type** (GEN-3 / revised D2) — its own type composing the shared
  adherence / recurrence mechanism, **no longer stored as a Commitment**. — **Shipped** (Phase 9).
- **Per-type status vocabularies + terminal classification** (D7) — a documented status map
  + an extended `is_terminal_status`. — **Shipped** (Phase 1; Goal/Project "developing" → "New" rename 2026-09-20).
- **Recurrence representation** (D8) — richer than `expected_cadence`; calendar-anchored
  patterns (every Sunday, last day of month) + intervals; shared by Habit / Appointment /
  Commitment / Review. — **Shipped** (Phase 8, migration 0016 `recurrence_occurrences`).
- **Shared adherence + missed / backfill mechanism** (D8, was the "recurring engine") —
  `evidences` / `violates` events + missed-detection + correction, composed per-type with
  per-type diagnostic framing. — **Shipped**: habit adherence + correction (Phases 9–10);
  review scheduling and missed (REVIEW-0, migration 0052).
- **Universal archive / active flag** (D9) — cross-cutting hide-from-default-views flag;
  reversible; never deletes; orthogonal to workflow status. — **Shipped** (Phase 2).
- **Capture bifurcation** (D4) — note / document / url as events; idea / problem as
  subjects-on-capture; split the `promote` paths (event→subject vs subject→subject). — **Shipped** (Phase 7). The `url` flavor was dropped: a URL is a link on a
  subject (`attributes.references`, CAP-5 / GEN-17), not a capture.
- **Atomic create-and-link + parent→child relation map** (GEN-7) — a one-transaction create +
  parent edge so parent-first creation is all-or-nothing (no orphan on failure); canonical
  map: Goal→Value `serves`, Project→Goal `results_in`, Task→Project/Goal `serves`. — **Shipped** (Phase 6, `bsk new --parent`).
- **Managed binary artifact storage** (CAP-2 / CAP-4 / JOURNAL-2) — blob / file storage for
  audio, attachments, and inline media; today's artifact table holds text only. — **Shipped 2026-09-20** (migration 0022 `artifact_blob`, bytea + `IArtifactBlobStore` port, dedup by content hash). Since migration 0035 the bytes go to Supabase Storage wherever it's configured, as on staging, and stay in Postgres only on a database on this machine.
- **`voice` write path** (CAP-2) — a `bsk` verb that writes `voice` events (closes one of
  the 4 unreachable event kinds). — **Shipped 2026-09-20** (`bsk voice`; `bsk attach` closes the document path, `bsk artifact get` exports bytes).
- **Partial-credit adherence** (D2 / GEN-3) — a third state (**fixed half-credit**) beyond
  `evidences` / `violates`, gated per-habit by `allows_partial`. — **Shipped** (Phase 9).
- **Habit occurrence + streak projection** (GEN-3) — a projection over recurrence +
  adherence events; misses shown as a gentle streak break, excluded from the breach report. — **Shipped** (Phase 10, migration 0018 `v_habit_occurrence` / `v_habit_streak`).
- **Review subject type + mutable-body edit trail** (D3 / REVIEW-0) — a body attribute with
  each save appended as an edit event; scheduling / missed via the D8 mechanism. — **Shipped**
  (the Review type, scheduling and missed, migration 0052). Its answers aren't a body
  attribute: they're the vault reflection the review links to (reviews plan §4.1, R5,
  migration 0054).
- **D6 focus storage** (TODAY-1) — current Monthly + Weekly Primary-focus Goal pointers with
  change history (focus-set events or a lightweight Season); daily objectives stay app-local,
  materializing into Inbox items only when unfinished. — The weekly focus is **Shipped**
  (focus-set events, migration 0074, [focus plan](focus-plan.md) G1); the monthly one waits for
  monthly reviews, and daily objectives are later.
- **Materialized recurring occurrences** (CAL-1 / D10) — each Appointment occurrence is its own
  status-bearing record (unlike Habit's *projected* occurrences). — **Shipped** (Phase 12, migration 0020, `bsk materialize`).
- **People-association link** — a non-alignment way to attach a `Person` (involves / attendee /
  owner / assignee / waiting-for), recurring across CAL-1, GEN-12, INBOX-3, GEN-10; lean: a
  Person-ref attribute for the Pilot. — **Shipped** (Phase 11, `attributes.people`, `bsk involve`).
- **Currency ledger + wallet** (REWARD-1 / REWARD-5 / D11) — `ledger` event kind, a currency
  vocabulary with a spendable flag, `v_ledger` / `v_wallet` / daily totals, `bsk wallet`. —
  **Shipped** (rewards plan R1, migration 0025, `bsk wallet` / `bsk ledger` / `bsk redeem`;
  daily totals in the viewer's time zone, R7: `bsk ledger --daily`, `GET /api/ledger/daily`).
- **Bounties + reconcile engine** (REWARD-1 / REWARD-2) — `attributes.bounty`, type defaults,
  `v_reward_due`, `RewardService` reconcile hooked into status changes and habit adherence,
  `bsk bounty` / `bsk rewards reconcile`. — **Shipped** (R2, migration 0026, for Tasks,
  Projects and Goals; R3, migration 0027, for Habits; the bounty editor, chips and earn
  feedback, R6).
- **Habit lifecycle** (REWARD-2) — Habit status vocab (Planned →) Building → Established | Abandoned,
  `established` terminal, graduation ends occurrence expansion, establishment target +
  `v_habit_establishment`. — **Shipped** (R3, migration 0027; the "Ready to establish" badge,
  its confirm and the graduated sections, R6; the establish-target editor — `bsk habit
  target`, `POST /api/habits/target` and the detail pane's "Establish when followed __% over
  __ days" — after R6).
- **Reward catalog type + redemption** (REWARD-3) — `Reward` subject type (the 15th), `v_reward`
  with savings progress, no-overdraft redeem under a wallet lock, `bsk redeem`. — **Shipped**
  (R4, migration 0028; `bsk rewards list / add / price / target`; the Rewards tab and Redeem
  dialog, R5).
- **Life-domain XP + progression** (REWARD-6 / REWARD-7 / D12, and REWARD-2's maintenance
  revision) — four tracked domain currencies, the day each earn counts on, established habits
  paying for logged days, a per-domain daily credit read, the progression fold (levels, ranks,
  consistency, multiplier) with replaceable success rules, the multiplier in reconcile,
  earn-only rank-up Gem awards, the simulator, period reports. — **Shipped** (X1–X7 in
  [xp-domains-plan.md](xp-domains-plan.md), migrations 0030–0032: the currencies and the
  credited day, established habits keep earning, Health's rules and daily consistency,
  levels, ranks, rank-up Gems and the simulator, the multiplier on earns, the Character page
  with level-up / rank-up feedback, and the period reports). Calibration continues in use.
- **Levels v2** (REWARD-7 / REWARD-8 / D17): exception days (migration 0043, `bsk`, the API),
  the consistency level, the shown level's 1% fall, rank from the shown level, best level and
  rank, the new lifetime curve, the multiplier's active-day success, Gems on a new best, the
  simulator, then the Character page and reports. — **Shipped** (X9–X11 in
  [xp-domains-plan.md](xp-domains-plan.md) §7, migration 0043). Calibration continues in use.
- **Home spaces, ratings and Environment's level** (HOME-1..3 / REWARD-9 / D18):
  - the `Space` subject type (the 16th)
  - ratings as versioned `measurement` events, read by `v_space` and `v_space_rating`
    (migration 0044)
  - the Home Score with fading ratings
  - `IConsistencyRule` and Environment's rules
  - `bsk space`, `bsk rate` and `bsk home`
  - the `/environment` page and its walk-through

  — **Shipped** (E1–E4 in [environment-plan.md](environment-plan.md), migration 0044). E5,
  Chris's spaces, first walk-through and calibration, continues in use.
- **Space photos and baselines** (HOME-4): photos as `observation` events with a
  `space_photo` payload, read by `v_space_photo` (migration 0045); shots and baselines as
  the space attribute `shots`; `SpacePhotoService` with the photo checks shared with the Food
  Log; `bsk space photo`, `baseline` and `shot`; the photo endpoints; Then and Now on the
  space cards, the compare dialog, photos in the walk-through, Add photos and shots in the
  spaces editor. — **Shipped** (E6–E7 in [environment-plan.md](environment-plan.md) §8,
  migration 0045).
- **Measurements** (MEASURE-1..6 / D20): the `Metric` subject type (the 17th), readings as
  versioned `measurement` events, `v_metric` and `v_metric_reading` (migration 0050),
  `MetricTrend` (day values, trend, goal date), `bsk metric`, `bsk measure`, the
  `/api/measurements` endpoints, the `/measurements` page; then any metric, lab visits,
  Compare and the `health` tool. — **Mostly shipped** (M1–M4 in
  [measurements-plan.md](measurements-plan.md): the kernel, Weight on the web, any metric
  (0051) and lab visits (0053)). **Open:** M5, Compare (MEASURE-5), and M6, the `health`
  tool reading measurements (MEASURE-6).
- **Food log + diet XP** (FOOD-1..5 / D13): food entries as `measurement` events and fasts
  and day closes as `activity` events, versioned by id; `v_meal` / `v_fast` / `v_food_day`;
  `DietRules`; `fast:` / `diet:` award keys with re-pricing and an ordered ledger guard;
  `bsk food`; the `/food` Day, Week and Month views; health scores in half points. —
  **Shipped** (F1–F6 and F10 in [food-log-plan.md](food-log-plan.md), migrations 0034–0035
  and 0040, photos in Supabase Storage).
- **Drinks, the sobriety streak and combined entries** (FOOD-6 / FOOD-7): the alcohol flag on
  a food entry, the cut of the day's diet XP for each drink (above two at first, from the
  first drink since 2026-10-27), the streak, a drinks count over any range, identical entries
  combined on the day's page, entries oldest first. — **Shipped** (F7–F9 in
  [food-log-plan.md](food-log-plan.md) §7, migration 0038; the first-drink cut §7.6).
- **The drinks chart** (FOOD-8): drinks by day over 1 to 4 weeks or 1 to 12 months, with 7-day
  and 30-day averages. — **Shipped** (F11 in [food-log-plan.md](food-log-plan.md) §9).
- **Oura integration** (ACTIVITY-1..4, ACTIVITY-6 / D14):
  - an OAuth connection with encrypted tokens in `bsk_ops`
  - Oura records as `observed` events from source `oura`, versioned by content
  - `v_activity_day`, `v_workout`, `v_sleep_period`, `v_sleep_day`, `v_readiness_day`,
    and the Oura app's tags in `v_oura_tag` (A10, migration 0039)
  - `ExerciseRules`, workout notes and `bsk oura`
  - the `/activity` page

  — **Shipped** (A1–A11 in [activity-plan.md](activity-plan.md); live on staging, 2026-11-12).
- **Cover images** (COVER-1..3 / D15): `attributes.cover` (an Unsplash photo reference),
  the Unsplash client behind a port, `CoverService`, `bsk cover`, the cover endpoints and
  `cover` on the subject reads; no migration. — **Shipped** (C1–C5 in
  [cover-images-plan.md](cover-images-plan.md); live on staging, 2026-11-12).
- **Repeating Tasks** (TASKS-3 / D16): series and repetitions, Task's Missed, the
  once-each-week and after-completion shapes, `TaskSeriesService` with settle, the price
  from the series, migrations 0041 (the text repair) and 0042, `bsk tasks settle`, `POST /api/recur` and
  `POST /api/tasks/settle`. — **Shipped** (RT1–RT5 in
  [recurring-tasks-plan.md](recurring-tasks-plan.md), 2026-10-24).

**Still open:** D6's **monthly focus** (TODAY-1; the weekly one shipped in [focus-plan.md](focus-plan.md) G1), and Measurements' **M5** (Compare,
MEASURE-5) and **M6** (the `health` tool, MEASURE-6). The Review type, scheduling and missed
shipped in migration 0052 (REVIEW-0 / D8), and a review's answers are the vault reflection it
links to (reviews plan §4.1, R5, migration 0054). Everything else above has shipped. The
user-facing UIs for the shipped kernel bits still vary by surface — see each requirement's
Build field (e.g. CAP-5's links ride `attributes.references` with no screen for them yet,
GEN-17).

*(Prior mapping gaps already closed: the `concerns` write path — shipped as `bsk relate`.)*
