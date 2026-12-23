import type { HourlyStatBucket } from '../../core/api/types';
import { barSizeFor, groupBuckets } from './latencyBars';

function bucket(start: Date, overrides: Partial<HourlyStatBucket> = {}): HourlyStatBucket {
  return {
    bucketStart: start.toISOString(),
    totalChecks: 12,
    upChecks: 12,
    degradedChecks: 0,
    downChecks: 0,
    uptimePercent: 100,
    avgTotalMs: 100,
    p95TotalMs: 200,
    maxTotalMs: 300,
    ...overrides,
  };
}

/** Hourly buckets for the last `hours` hours, ending mid-afternoon local time. */
function hourly(hours: number): HourlyStatBucket[] {
  const end = new Date(2026, 11, 23, 15).getTime();
  return Array.from({ length: hours }, (_, i) => bucket(new Date(end - (hours - 1 - i) * 3_600_000)));
}

describe('latency chart bars', () => {
  it.each([
    [24, 24],
    [168, 29],
    [720, 31],
  ])('draws a similar number of bars for %i hours', (hours, expected) => {
    const buckets = hourly(hours);
    const bars = groupBuckets(buckets, barSizeFor(hours));
    expect(bars).toHaveLength(expected);
    expect(bars.reduce((n, b) => n + b.totalChecks, 0)).toBe(hours * 12);
  });

  it('starts six-hour bars on the local clock', () => {
    const bars = groupBuckets(
      [bucket(new Date(2026, 11, 23, 5)), bucket(new Date(2026, 11, 23, 6)), bucket(new Date(2026, 11, 23, 11))],
      'sixHours',
    );
    expect(bars.map((b) => new Date(b.bucketStart).getHours())).toEqual([0, 6]);
  });

  it('weights averages by checks and keeps failures visible', () => {
    const [bar] = groupBuckets(
      [
        bucket(new Date(2026, 11, 23, 1), { totalChecks: 30, upChecks: 30 }),
        bucket(new Date(2026, 11, 23, 2), {
          totalChecks: 10,
          upChecks: 5,
          downChecks: 5,
          uptimePercent: 50,
          avgTotalMs: 500,
          p95TotalMs: 1000,
          maxTotalMs: 1200,
        }),
      ],
      'day',
    );
    expect(bar).toMatchObject({
      totalChecks: 40,
      downChecks: 5,
      uptimePercent: 87.5,
      avgTotalMs: 200,
      p95TotalMs: 400,
      maxTotalMs: 1200,
    });
  });
});
