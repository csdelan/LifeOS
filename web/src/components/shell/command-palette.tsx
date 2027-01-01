import { useState } from "react";
import { useNavigate } from "@tanstack/react-router";
import { defaultFilter } from "cmdk";
import {
  CommandDialog,
  CommandEmpty,
  CommandGroup,
  CommandInput,
  CommandItem,
  CommandList,
  CommandSeparator,
  CommandShortcut,
} from "@/components/ui/command";
import { useSubjectSearch } from "@/lib/queries";
import { useDebouncedValue } from "@/lib/use-debounced-value";
import { typeLabel } from "@/lib/production-ui-types";
import { BROWSE_TYPE_ORDER, openTarget, type SubjectSearch } from "@/lib/browse";
import { PAGES } from "@/components/shell/pages";
import { ReadFailed } from "@/components/primitives/read-state";
import {
  MicIcon,
  MoonIcon,
  PlusIcon,
  SunIcon,
} from "lucide-react";
import { useTheme } from "next-themes";

const SUBJECT_VALUE = "subject:";
const NOTHING_FOUND: SubjectSearch = { matches: [], total: 0 };

/**
 * Subjects arrive already matched and ranked by the server's search, so they score alike and keep
 * that order; everything else (Navigate, Actions) keeps cmdk's fuzzy match. Their middling
 * score puts a page or action that closely matches ("task" → Tasks) above them, and a loose
 * match below.
 */
function paletteFilter(value: string, search: string, keywords?: string[]): number {
  return value.startsWith(SUBJECT_VALUE) ? 0.5 : defaultFilter(value, search, keywords);
}

export function CommandPalette({
  open,
  onOpenChange,
  onNew,
  onCapture,
  onVoice,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onNew: () => void;
  onCapture: () => void;
  onVoice: () => void;
}) {
  const navigate = useNavigate();
  const { setTheme, theme } = useTheme();
  // The server searches every subject, archived ones too, and sends the best few: the search box
  // finds any item without the browser downloading them all (code review CR76). It asks once
  // typing pauses, and only while the palette is open.
  const [query, setQuery] = useState("");
  const searched = useDebouncedValue(query, 150);
  const search = useSubjectSearch(searched, BROWSE_TYPE_ORDER, open);
  const searching = Boolean(query.trim() && searched.trim());
  const found = searching ? (search.data ?? NOTHING_FOUND) : NOTHING_FOUND;
  // A search that failed says so: "Nothing matches." would read as no such item (code review CR221).
  const searchFailed = searching && search.isError;
  // Each opening starts with an empty search.
  const [wasOpen, setWasOpen] = useState(open);
  if (open !== wasOpen) {
    setWasOpen(open);
    if (!open) setQuery("");
  }

  function go(to: string) {
    onOpenChange(false);
    void navigate({ to });
  }

  return (
    <CommandDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Command palette"
      filter={paletteFilter}
    >
      <CommandInput
        placeholder="Go somewhere, find a subject, or create…"
        value={query}
        onValueChange={setQuery}
      />
      <CommandList>
        {searchFailed ? (
          <ReadFailed read={search} what="The search" className="px-3 py-2" />
        ) : (
          <CommandEmpty>Nothing matches.</CommandEmpty>
        )}
        <CommandGroup heading="Navigate">
          {PAGES.map((page) => {
            const Icon = page.icon;
            return (
              <CommandItem key={page.to} onSelect={() => go(page.to)}>
                <Icon /> {page.label}
                {"shortcut" in page ? <CommandShortcut>{page.shortcut}</CommandShortcut> : null}
              </CommandItem>
            );
          })}
        </CommandGroup>
        <CommandSeparator />
        <CommandGroup heading="Actions">
          <CommandItem
            onSelect={() => {
              onOpenChange(false);
              onNew();
            }}
          >
            <PlusIcon /> New subject <CommandShortcut>⌘N</CommandShortcut>
          </CommandItem>
          <CommandItem
            onSelect={() => {
              onOpenChange(false);
              onCapture();
            }}
          >
            Capture Spark / idea / problem
            <CommandShortcut>Alt+N</CommandShortcut>
          </CommandItem>
          <CommandItem
            onSelect={() => {
              onOpenChange(false);
              onVoice();
            }}
          >
            <MicIcon /> Voice capture
            <CommandShortcut>Alt+V</CommandShortcut>
          </CommandItem>
          <CommandItem
            onSelect={() => {
              setTheme(theme === "dark" ? "light" : "dark");
              onOpenChange(false);
            }}
          >
            {theme === "dark" ? <SunIcon /> : <MoonIcon />}
            Toggle theme
          </CommandItem>
        </CommandGroup>
        <CommandSeparator />
        {found.matches.length ? (
          <CommandGroup heading="Subjects">
            {found.matches.map((s) => (
              <CommandItem
                key={s.id}
                value={`${SUBJECT_VALUE}${s.id}`}
                onSelect={() => {
                  onOpenChange(false);
                  const target = openTarget(s);
                  if (target.to === "/map") void navigate({ to: "/map", search: target.search });
                  else void navigate({ to: "/browse", search: target.search });
                }}
              >
                {/* One flexing span, so the type sits at the right edge (the item ends in a hidden check). */}
                <span className="flex min-w-0 flex-1 items-center gap-2">
                  <span className="truncate">{s.title}</span>
                  {s.archived ? (
                    <span className="shrink-0 text-xs text-muted-foreground">Archived</span>
                  ) : null}
                  <span className="ml-auto shrink-0 text-xs text-muted-foreground">
                    {typeLabel(s.type)}
                  </span>
                </span>
              </CommandItem>
            ))}
            {found.total > found.matches.length ? (
              <p className="px-2 py-1.5 text-xs text-muted-foreground">
                The best {found.matches.length} of {found.total}. Keep typing to narrow them.
              </p>
            ) : null}
          </CommandGroup>
        ) : null}
      </CommandList>
    </CommandDialog>
  );
}
