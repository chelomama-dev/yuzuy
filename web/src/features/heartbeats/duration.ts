export type DurationUnit = 'minutes' | 'hours' | 'days';

export const UNIT_SECONDS: Record<DurationUnit, number> = { minutes: 60, hours: 3600, days: 86400 };

export interface Duration {
  amount: number;
  unit: DurationUnit;
}

/** The largest unit that divides it exactly, so editing never changes a stored value. */
export function toDuration(seconds: number): Duration {
  const unit = (['days', 'hours', 'minutes'] as const).find((u) => seconds % UNIT_SECONDS[u] === 0);
  return unit
    ? { amount: seconds / UNIT_SECONDS[unit], unit }
    : { amount: seconds / 60, unit: 'minutes' };
}

export function toSeconds({ amount, unit }: Duration): number {
  return Math.round(amount * UNIT_SECONDS[unit]);
}
