import { useState } from "react";
import { CalendarIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { DateCalendar } from "@/components/primitives/date-calendar";
import { PICKED_DAY } from "@/lib/features/done/picked-day";
import { cn } from "@/lib/utils";

/** A button that opens a month to pick a day from, beside the days offered at a click. */
export function PickDay({
  name = "Pick a day",
  value,
  today,
  min,
  max,
  pressed,
  disabled,
  className,
  onPick,
}: {
  /** What it says: "Pick a day", or the day picked. */
  name?: string;
  value?: string;
  today: string;
  min?: string;
  max?: string;
  /** Whether the chosen day is this one's, when it's one of several choices. */
  pressed?: boolean;
  disabled?: boolean;
  className?: string;
  onPick: (day: string) => void;
}) {
  const [open, setOpen] = useState(false);
  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <Button
          type="button"
          size="sm"
          variant="outline"
          aria-pressed={pressed}
          disabled={disabled}
          className={cn(pressed && PICKED_DAY, className)}
        >
          <CalendarIcon aria-hidden />
          {name}
        </Button>
      </PopoverTrigger>
      <PopoverContent align="start" aria-label="Pick a day" className="w-auto">
        <DateCalendar
          value={value}
          today={today}
          min={min}
          max={max}
          autoFocus
          onPick={(day) => {
            setOpen(false);
            onPick(day);
          }}
        />
      </PopoverContent>
    </Popover>
  );
}
