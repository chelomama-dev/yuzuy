import type { HourlyStatBucket } from '../../core/api/types';

export type BarSize = 'hour' | 'sixHours' | 'day';

/** How much time one bar covers, so every range draws about as many bars as 24h does. */
export function barSizeFor(hours: number): BarSize {
  if (hours <= 24) return 'hour';
  return hours <= 168 ? 'sixHours' : 'day';
}

/** Start of the bar an hour belongs to, on the viewer's local clock (00:00, 06:00, ... or midnight). */
function barStart(iso: string, size: BarSize): string {
  if (size === 'hour') return iso;
  const date = new Date(iso);
  date.setHours(size === 'day' ? 0 : Math.floor(date.getHours() / 6) * 6, 0, 0, 0);
  return date.toISOString();
}

/**
 * Merges hourly buckets (oldest first) into bars. Averages and uptime are weighted by the number of
 * checks. An exact p95 can't be rebuilt from hourly ones, so the bar shows their weighted average:
 * taking the highest would let a single slow hour flatten the rest of the chart.
 */
export function groupBuckets(buckets: HourlyStatBucket[], size: BarSize): HourlyStatBucket[] {
  if (size === 'hour') return buckets;

  const groups = new Map<string, HourlyStatBucket[]>();
  for (const bucket of buckets) {
    const start = barStart(bucket.bucketStart, size);
    const group = groups.get(start);
    if (group) group.push(bucket);
    else groups.set(start, [bucket]);
  }

  return [...groups].map(([bucketStart, group]) => {
    const sum = (value: (b: HourlyStatBucket) => number) =>
      group.reduce((total, b) => total + value(b), 0);
    const totalChecks = sum((b) => b.totalChecks);
    const weighted = (value: (b: HourlyStatBucket) => number) =>
      totalChecks > 0 ? sum((b) => value(b) * b.totalChecks) / totalChecks : 0;

    return {
      bucketStart,
      totalChecks,
      upChecks: sum((b) => b.upChecks),
      degradedChecks: sum((b) => b.degradedChecks),
      downChecks: sum((b) => b.downChecks),
      uptimePercent: weighted((b) => b.uptimePercent),
      avgTotalMs: Math.round(weighted((b) => b.avgTotalMs)),
      p95TotalMs: Math.round(weighted((b) => b.p95TotalMs)),
      maxTotalMs: Math.max(...group.map((b) => b.maxTotalMs)),
    };
  });
}
