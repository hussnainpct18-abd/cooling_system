import type { ConditionFamily } from '../../api/types';

/** Display names of the condition families (the API sends the enum names). */
export const FAMILY_LABELS: Record<ConditionFamily, string> = {
  Heat: 'Heat',
  Cold: 'Cold',
  Humidity: 'Humidity',
  StaleData: 'Stale data',
  RequirementConflict: 'Requirement conflict',
};
