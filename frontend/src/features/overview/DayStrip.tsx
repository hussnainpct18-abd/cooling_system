import { PillTabs } from '../../components/ui/PillTabs';
import { formatDayKey } from '../../lib/time';

/** One pill per local day the forecast covers (usually today + 2). Today is labelled TODAY. */
export function DayStrip({
  days,
  value,
  today,
  onChange,
}: {
  days: string[];
  value: string;
  today: string;
  onChange: (day: string) => void;
}) {
  if (days.length === 0) return null;
  return (
    <PillTabs
      label="Forecast day"
      value={value}
      onChange={onChange}
      tabs={days.map((d) => ({
        value: d,
        label: d === today ? `TODAY · ${formatDayKey(d).split(' ')[1]}` : formatDayKey(d),
      }))}
    />
  );
}
