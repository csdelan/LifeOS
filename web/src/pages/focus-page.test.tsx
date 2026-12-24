import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { DashboardRead } from "@/lib/reads";
import type { HabitDay } from "@/lib/habit-days";
import type { AppointmentRow, CoverRead, SubjectListItem } from "@/lib/production-ui-types";
import { FocusPage } from "@/pages/focus-page";

const adhere = vi.fn();
const settleTasks = vi.fn(() => Promise.resolve({ series: 0, made: [] }));

function row(name: string, occurrenceDate: string, listed = true): HabitDay {
  return {
    listed,
    habitId: name.toLowerCase(),
    habitUrn: `urn:bsk:habit:${name.toLowerCase()}`,
    habitName: name,
    occurrenceDate,
    state: "unrecorded",
    allowsPartial: false,
  };
}

// The rows' day in the browser: 9 pm on 20 October in Pacific time is already the 21st in UTC.
const noChoice = { chosen: false, chosenAt: null, chosenIn: null, lapsedTitle: null, lapsedAs: null };
const base: DashboardRead = {
  primaryFocus: { title: "No active goal yet", subjectId: "", kind: "goal", ...noChoice },
  objectives: [],
  milestones: [],
  dueAndOverdue: [],
  nextActions: [],
  inboxCount: 0,
  todayHabits: [row("Walk", "2026-10-20")],
  maintainingHabits: [row("Floss", "2026-10-20")],
  activeGoals: [],
  activeProjects: [],
};
let dashboard: DashboardRead = base;
let appointments: AppointmentRow[] = [];
const navigate = vi.fn();

vi.mock("@/lib/queries", () => ({
  useDashboard: () => ({ data: dashboard, isLoading: false, isError: false }),
  useWrites: () => ({ adhere, settleTasks }),
  useAppointments: () => ({ data: appointments, isLoading: false, isError: false }),
}));

vi.mock("@tanstack/react-router", () => ({
  Link: ({ children }: { children: ReactNode }) => <a href="#">{children}</a>,
  useNavigate: () => navigate,
}));

describe("FocusPage habit check-offs", () => {
  beforeEach(() => {
    dashboard = base;
  });

  it("records each check-off on its row's date, never leaving the day to the server", async () => {
    render(<FocusPage />);

    const walk = screen.getByText("Walk").closest("li")!;
    await userEvent.click(within(walk).getByRole("button", { name: "Followed" }));
    await userEvent.click(screen.getByRole("button", { name: /Maintaining/ }));
    await userEvent.click(screen.getByRole("button", { name: "Floss: followed today" }));

    expect(adhere.mock.calls).toEqual([
      ["walk", "followed", { on: "2026-10-20" }],
      ["floss", "followed", { on: "2026-10-20" }],
    ]);
  });

  it("offers Not followed only on a day the kernel lists for the habit (code review, web data #1)", () => {
    // Walk is due today; Swim isn't, so it can log a swim done anyway but never miss one.
    dashboard = { ...base, todayHabits: [row("Walk", "2026-10-20"), row("Swim", "2026-10-20", false)] };
    render(<FocusPage />);

    const walk = screen.getByText("Walk").closest("li")!;
    expect(within(walk).getByRole("button", { name: "Not followed" })).toBeInTheDocument();
    const swim = screen.getByText("Swim").closest("li")!;
    expect(within(swim).getByText("Not due today")).toBeInTheDocument();
    expect(within(swim).getByRole("button", { name: "Followed" })).toBeInTheDocument();
    expect(within(swim).queryByRole("button", { name: "Not followed" })).toBeNull();
  });

  it("catches up repeating tasks once when it opens (TASKS-3)", () => {
    settleTasks.mockClear();
    const { rerender } = render(<FocusPage />);
    rerender(<FocusPage />);
    expect(settleTasks).toHaveBeenCalledTimes(1);
  });
});

function cover(photographer: string): CoverRead {
  return {
    source: "unsplash",
    photoId: photographer.toLowerCase(),
    url: "https://images.unsplash.com/photo-1?ixid=x",
    color: "#334455",
    width: 3000,
    height: 2000,
    alt: null,
    photographer,
    photographerLink: `https://unsplash.com/@${photographer.toLowerCase()}?utm_source=lifeos&utm_medium=referral`,
    photoLink: "https://unsplash.com/photos/x?utm_source=lifeos&utm_medium=referral",
    unsplashLink: "https://unsplash.com/?utm_source=lifeos&utm_medium=referral",
    positionY: 40,
    setAt: "2026-10-23T18:00:00Z",
  };
}

function active(id: string, type: "Goal" | "Project", title: string, withCover?: CoverRead): SubjectListItem {
  return {
    id,
    urn: `urn:bsk:${type.toLowerCase()}:${id}`,
    type,
    title,
    status: "Active",
    archived: false,
    createdAt: "2026-01-01T00:00:00.000Z",
    cover: withCover ?? null,
  };
}

describe("FocusPage's Primary focus (TODAY-1, D6, focus plan G1)", () => {
  beforeEach(() => {
    dashboard = base;
  });

  const card = () => screen.getByText("Primary focus").closest("[data-slot=card]") as HTMLElement;

  it("says the focus was chosen, and in which review, with a way to change it", () => {
    dashboard = {
      ...base,
      primaryFocus: {
        title: "Ship LifeOS",
        subjectId: "g1",
        kind: "goal",
        ...noChoice,
        chosen: true,
        chosenAt: "2026-11-15T20:00:00Z",
        chosenIn: "Weekly review, Sun Nov 15",
      },
    };
    render(<FocusPage />);
    expect(card()).toHaveTextContent("Chosen in your weekly review, Sun Nov 15.");
    expect(within(card()).getByRole("link", { name: "Change it in a review" })).toBeInTheDocument();
    expect(card()).not.toHaveTextContent("Suggested");
  });

  it("calls the date rule's Goal a suggestion, and names a chosen one that has ended", () => {
    dashboard = {
      ...base,
      primaryFocus: {
        title: "Sleep through the night",
        subjectId: "g2",
        kind: "goal",
        ...noChoice,
        lapsedTitle: "Run a half-marathon",
        lapsedAs: "Completed",
      },
    };
    render(<FocusPage />);
    expect(card()).toHaveTextContent("Your focus, Run a half-marathon, is completed.");
    expect(card()).toHaveTextContent("Suggested: the Active Goal with the nearest target date.");
    expect(within(card()).getByRole("link", { name: "Choose one in a review" })).toBeInTheDocument();
  });
});

describe("FocusPage's milestones (focus plan G2)", () => {
  beforeEach(() => {
    // Before the milestones' dates: a date chip words one that has passed as days overdue.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date(2026, 10, 17, 12, 0, 0));
    dashboard = base;
  });
  afterEach(() => {
    vi.useRealTimers();
  });

  it("lists the focus Goal's sub-goals with their target dates, above its projects", () => {
    dashboard = {
      ...base,
      primaryFocus: { ...base.primaryFocus, title: "Run a half marathon", subjectId: "half" },
      milestones: [
        { id: "5k", title: "Run a 5K", targetDate: "2026-12-06" },
        { id: "10k", title: "Run a 10K", targetDate: null },
      ],
      objectives: [{ id: "couch", title: "Couch to 5K", subjectId: "couch" }],
    };
    render(<FocusPage />);

    const milestones = screen.getByRole("heading", { name: "Milestones" }).parentElement!;
    const rows = within(milestones).getAllByRole("listitem");
    expect(rows.map((r) => r.textContent)).toEqual([expect.stringContaining("Run a 5K"), "Run a 10K"]);
    expect(within(rows[0]).getByText(/Dec 6/)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Projects" })).toBeInTheDocument();
    expect(screen.getByText("Couch to 5K")).toBeInTheDocument();
  });

  it("shows no milestones, and no Projects heading, for a focus without sub-goals", () => {
    dashboard = { ...base, objectives: [{ id: "couch", title: "Couch to 5K", subjectId: "couch" }] };
    render(<FocusPage />);

    expect(screen.queryByRole("heading", { name: "Milestones" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Projects" })).not.toBeInTheDocument();
    expect(screen.getByText("Couch to 5K")).toBeInTheDocument();
  });
});

describe("FocusPage covers (COVER-3)", () => {
  beforeEach(() => {
    dashboard = base;
  });

  it("runs the focus's cover across the top of its card, credited", () => {
    dashboard = {
      ...base,
      primaryFocus: { title: "Ship LifeOS", subjectId: "g1", kind: "goal", cover: cover("Mina"), ...noChoice },
    };
    render(<FocusPage />);
    const card = screen.getByText("Primary focus").closest("[data-slot=card]")!;
    const strip = within(card as HTMLElement).getByTestId("cover-image");
    expect(strip).toHaveTextContent("Photo by Mina on Unsplash");
    expect(within(strip).getAllByRole("link").map((a) => a.textContent)).toEqual(["Mina", "Unsplash"]);
    expect(strip.querySelector("img")).toHaveAttribute("alt", "");
    expect(strip.querySelector("img")!.style.objectPosition).toBe("50% 40%");
  });

  it("has no strip when the focus has no cover", () => {
    render(<FocusPage />);
    const card = screen.getByText("Primary focus").closest("[data-slot=card]")!;
    expect(within(card as HTMLElement).queryByTestId("cover-image")).not.toBeInTheDocument();
  });

  it("leads covered goal and project rows with a thumbnail, and leaves the rest as they were", () => {
    dashboard = {
      ...base,
      activeGoals: [active("g1", "Goal", "Ship LifeOS", cover("Mina")), active("g2", "Goal", "Run a half")],
      activeProjects: [active("p1", "Project", "Production web UI", cover("Sam"))],
    };
    render(<FocusPage />);
    const ship = screen.getByRole("button", { name: /Ship LifeOS/ });
    expect(within(ship).getByTestId("cover-image")).toHaveAttribute("title", "Photo by Mina on Unsplash");
    expect(within(screen.getByRole("button", { name: /Run a half/ })).queryByTestId("cover-image")).toBeNull();
    const web = screen.getByRole("button", { name: /Production web UI/ });
    expect(within(web).getByTestId("cover-image")).toHaveAttribute("title", "Photo by Sam on Unsplash");
  });
});

function appointment(title: string, extra: Partial<AppointmentRow> = {}): AppointmentRow {
  return {
    id: title.toLowerCase().replace(/ /g, "-"),
    urn: `urn:bsk:appointment:${title.toLowerCase()}`,
    title,
    date: "2026-10-20",
    status: "Scheduled",
    archived: false,
    createdAt: "2026-10-01T00:00:00.000Z",
    ...extra,
  };
}

describe("FocusPage appointments (CAL-1)", () => {
  beforeEach(() => {
    dashboard = base;
    appointments = [];
    navigate.mockClear();
  });

  it("lists today's appointments with their time and status, and opens one in Browse", async () => {
    appointments = [
      appointment("Farmers market", { allDay: "true" }),
      appointment("Dentist", { startTime: "09:15", endTime: "10:00", location: "Main St", status: "Completed" }),
    ];
    render(<FocusPage />);
    const section = screen.getByRole("heading", { name: "Today's appointments" }).closest("section")!;
    const rows = within(section).getAllByRole("button");
    expect(rows.map((r) => r.textContent)).toEqual([
      "All dayFarmers marketScheduled",
      "9:15 AM – 10:00 AMDentistMain StCompleted",
    ]);

    await userEvent.click(rows[1]);
    expect(navigate).toHaveBeenCalledWith({ to: "/browse", search: { type: "Appointment", selected: "dentist" } });
  });

  it("says so quietly when there are none", () => {
    render(<FocusPage />);
    expect(screen.getByText("No appointments today.")).toBeInTheDocument();
  });
});
