import { bandFor } from './redFlags';

test('EC_APP_007 a reading of 182/112 is a red flag and 134/86 is in range', () => {
  expect(bandFor(182, 112)).toBe('red-flag');
  expect(bandFor(134, 86)).toBe('in-range');
  expect(bandFor(150, 95)).toBe('high');
});

test('EC_LOOP_005 an impossible reading is never an emergency', () => {
  expect(bandFor(400, 20)).toBe('impossible');
  expect(bandFor(120, 150)).toBe('impossible');
  expect(bandFor(Number.NaN, 80)).toBe('impossible');
});
