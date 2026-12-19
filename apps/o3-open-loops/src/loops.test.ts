import test from 'node:test';
import assert from 'node:assert/strict';
import { canClose, clockFraction, countBy, describe, dueWords, openedPerDay, sortRows, worklistCounts } from './loops.ts';
import { urls } from './api.ts';

test('worklist sorts an emergency above a routine loop, then by the earliest deadline', () => {
  const rows = sortRows([
    { patientRef: 'c', severity: 4, nextDeadline: '2026-12-17T09:00:00Z' },
    { patientRef: 'b', severity: 1, nextDeadline: '2026-12-18T09:00:00Z' },
    { patientRef: 'a', severity: 1, nextDeadline: '2026-12-17T09:00:00Z' },
  ]);
  assert.deepEqual(rows.map((r) => r.patientRef), ['a', 'b', 'c']);
});

test('a deadline reads in whole hours or days, overdue included', () => {
  const now = new Date('2026-12-17T09:00:00Z');
  assert.equal(dueWords('2026-12-17T12:00:00Z', now), 'due in 3 h');
  assert.equal(dueWords('2026-12-20T09:00:00Z', now), 'due in 3 d');
  assert.equal(dueWords('2026-12-15T09:00:00Z', now), 'overdue by 2 d');
});

test('the panel describes a loop by rule and value, never by a name', () => {
  assert.equal(describe({ type: 'RedFlagBp', triggerValue: '182/112', reasonCode: 'bp-severe' }), 'Blood pressure: red flag (182/112, rule bp-severe)');
});

test('EC_LOOP_03: closing as Seen or Transferred without evidence is refused in the panel before any request', () => {
  assert.equal(canClose('Seen', '  '), 'Seen and Transferred need an encounter or note reference as evidence.');
  assert.equal(canClose('Seen', 'encounter/7f2a'), null);
  assert.equal(canClose('Declined', ''), null);
  assert.equal(canClose('Guess', ''), 'Choose a reason.');
});

test('urls carry the patient uuid encoded and nothing else', () => {
  assert.equal(urls.patientLoops('http://gw', 'ab/cd'), 'http://gw/loops/v1/patients/ab%2Fcd/loops');
  assert.equal(urls.close('http://gw', '1'), 'http://gw/loops/v1/loops/1/close');
});

test('the clock bar fills from opening to the deadline and stays full once it has passed', () => {
  assert.equal(clockFraction('2026-12-17T08:00:00Z', '2026-12-17T12:00:00Z', new Date('2026-12-17T10:00:00Z')), 0.5);
  assert.equal(clockFraction('2026-12-17T08:00:00Z', '2026-12-17T12:00:00Z', new Date('2026-12-18T10:00:00Z')), 1);
  assert.equal(clockFraction('2026-12-17T08:00:00Z', '2026-12-17T12:00:00Z', new Date('2026-12-17T07:00:00Z')), 0);
});

test('the figures above the worklist count every loop once', () => {
  const loop = (severity: number, status: string, due: string) => ({ severity, status, firstContactDueAt: due }) as never;
  const rows = [
    { patientRef: 'a', severity: 1, nextDeadline: '', loops: [loop(1, 'Open', '2026-12-16T00:00:00Z'), loop(2, 'Contacted', '2026-12-20T00:00:00Z')] },
    { patientRef: 'b', severity: 2, nextDeadline: '', loops: [loop(2, 'Scheduled', '2026-12-20T00:00:00Z')] },
  ];
  assert.deepEqual(worklistCounts(rows, new Date('2026-12-17T00:00:00Z')), { loops: 3, patients: 2, emergencies: 1, urgent: 2, pastDeadline: 1, escalated: 0, contacted: 2 });
});

test('a referral reads as words, not as its concept id', () => {
  assert.equal(describe({ type: 'referral', triggerValue: 'referral', reasonCode: '1041AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA' }), 'Community referral');
  assert.equal(describe({ type: 'red-flag-bp', triggerValue: '182/112', reasonCode: 'bp-severe' }), 'Blood pressure: red flag (182/112, rule bp-severe)');
  assert.equal(describe({ type: 'RedFlagBp', triggerValue: '182/112', reasonCode: 'bp-severe' }), 'Blood pressure: red flag (182/112, rule bp-severe)');
});

test('breakdowns count per label largest first and per day oldest first', () => {
  const loop = (type: string, openedAt: string) => ({ type, openedAt }) as never;
  const loops = [loop('referral', '2026-12-17T10:00:00Z'), loop('referral', '2026-12-17T11:00:00Z'), loop('red-flag-bp', '2026-12-15T10:00:00Z')];
  assert.deepEqual(countBy(loops, (l) => l.type), [{ label: 'referral', count: 2 }, { label: 'red-flag-bp', count: 1 }]);
  assert.deepEqual(openedPerDay(loops, new Date('2026-12-17T20:00:00Z'), 3), [{ day: '2026-12-15', count: 1 }, { day: '2026-12-16', count: 0 }, { day: '2026-12-17', count: 2 }]);
});

test('a red-flag glucose reads as glucose, never as blood pressure (issue #21)', () => {
  assert.equal(describe({ type: 'red-flag-glucose', triggerValue: '3.2 mmol/L', reasonCode: 'glucose-low' }), 'Glucose: red flag (3.2 mmol/L, rule glucose-low)');
  assert.equal(describe({ type: 'RedFlagGlucose', triggerValue: '22 mmol/L', reasonCode: 'glucose-very-high' }), 'Glucose: red flag (22 mmol/L, rule glucose-very-high)');
});
