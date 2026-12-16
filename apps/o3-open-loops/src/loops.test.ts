import test from 'node:test';
import assert from 'node:assert/strict';
import { canClose, describe, dueWords, sortRows } from './loops.ts';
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
