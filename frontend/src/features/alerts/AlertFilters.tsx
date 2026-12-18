import { useLocations } from '../../api/queries/locations';
import { useRooms } from '../../api/queries/rooms';
import { FamilyIcon } from '../../components/ui/AlertBadges';
import { FAMILY_LABELS } from '../../components/ui/alertLabels';
import { DateRangePicker } from '../../components/ui/DateRangePicker';
import { FilterBar } from '../../components/ui/FilterBar';
import { MultiSelect } from '../../components/ui/MultiSelect';
import { SearchInput } from '../../components/ui/SearchInput';
import { Select } from '../../components/ui/Select';
import { zoneAbbreviation } from '../../lib/time';
import {
  activeFilterCount,
  CLEARED_FILTERS,
  FAMILIES,
  SEVERITIES,
  STATES,
  type AlertUrlState,
} from './filters';

/**
 * Every filter of GET /api/alerts. All values live in the URL (see AlertsPage); changing a filter goes
 * back to page 1. The room list depends on the chosen city (GET /api/rooms?locationId=).
 */
export function AlertFilters({
  url,
  set,
  timeZone,
}: {
  url: AlertUrlState;
  set: (patch: Partial<AlertUrlState>, options?: { replace?: boolean }) => void;
  timeZone: string;
}) {
  const locations = useLocations();
  const locationId = url.locationId ? Number(url.locationId) : undefined;
  const rooms = useRooms(locationId);
  const change = (patch: Partial<AlertUrlState>, replace = false) =>
    set({ ...patch, page: '1' }, { replace });

  return (
    <FilterBar activeCount={activeFilterCount(url)} onClear={() => set(CLEARED_FILTERS)}>
      <MultiSelect
        legend="State"
        options={STATES.map((s) => ({ value: s, label: s }))}
        value={url.state}
        onChange={(state) => change({ state })}
      />
      <MultiSelect
        legend="Severity"
        options={SEVERITIES.map((s) => ({ value: s, label: s }))}
        value={url.severity}
        onChange={(severity) => change({ severity })}
      />
      <MultiSelect
        legend="Condition"
        options={FAMILIES.map((f) => ({
          value: f,
          label: FAMILY_LABELS[f],
          icon: <FamilyIcon family={f} size={14} />,
        }))}
        value={url.family}
        onChange={(family) => change({ family })}
      />
      <Select
        label="City"
        placeholder="All cities"
        value={url.locationId}
        onChange={(v) => change({ locationId: v, roomId: '' })}
        options={(locations.data ?? []).map((l) => ({ value: String(l.id), label: l.name }))}
        className="w-44"
      />
      <Select
        label="Room"
        placeholder={locationId ? 'All rooms in city' : 'All rooms'}
        value={url.roomId}
        onChange={(v) => change({ roomId: v })}
        options={(rooms.data ?? []).map((r) => ({ value: String(r.id), label: `${r.code} ${r.name}` }))}
        className="w-52"
      />
      <DateRangePicker
        legend="Raised"
        zoneLabel={zoneAbbreviation(timeZone)}
        from={url.from}
        to={url.to}
        onChange={({ from, to }) => change({ from, to })}
      />
      <SearchInput
        label="Search"
        placeholder="Room or text"
        value={url.search}
        onChange={(search) => change({ search }, true)}
        className="w-52"
      />
    </FilterBar>
  );
}
