import { toDuration, toSeconds } from './duration';

describe('duration', () => {
  it.each([
    [86400, { amount: 1, unit: 'days' }],
    [5400, { amount: 90, unit: 'minutes' }],
    [7200, { amount: 2, unit: 'hours' }],
    // Set through the API: no unit divides it.
    [330, { amount: 5.5, unit: 'minutes' }],
    [301, { amount: 301 / 60, unit: 'minutes' }],
  ] as const)('keeps %i seconds when editing', (seconds, duration) => {
    expect(toDuration(seconds)).toEqual(duration);
    expect(toSeconds(toDuration(seconds))).toBe(seconds);
  });
});
