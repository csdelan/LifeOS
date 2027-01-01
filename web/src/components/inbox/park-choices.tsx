import { Button } from "@/components/ui/button";
import { PickDay } from "@/components/primitives/pick-day";
import { parkDays } from "@/lib/features/parking/dates";
import { addDays, formatDay } from "@/lib/dates";
import { useHomeToday } from "@/lib/home-day";

/** The days an item can be parked until (INBOX-5): four at a click, or any later one from a month. */
export function ParkChoices({
  label,
  disabled,
  onPark,
}: {
  label: string;
  disabled?: boolean;
  onPark: (until: string) => void;
}) {
  const today = useHomeToday();
  return (
    <div role="group" aria-label={label} className="grid grid-cols-2 gap-2">
      {parkDays(today).map(({ name, day }) => (
        <Button
          key={name}
          type="button"
          variant="outline"
          className="h-auto min-h-11 justify-between gap-2 px-3 py-1.5 font-normal"
          disabled={disabled}
          onClick={() => onPark(day)}
        >
          {name}
          <span className="text-xs text-muted-foreground">{formatDay(day)}</span>
        </Button>
      ))}
      <PickDay
        today={today}
        min={addDays(today, 1)}
        disabled={disabled}
        className="col-span-2 min-h-11 font-normal md:min-h-8"
        onPick={onPark}
      />
    </div>
  );
}
