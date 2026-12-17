import { memoryStore, mergeItems } from './store';

const item = (id: string, status: string, updatedAt: string) => ({ id, kind: 'loop' as const, ref: id, code: 'x', status, date: null, updatedAt });

test('items from the clinic are server-wins: the incoming copy replaces the local one', () => {
  const merged = mergeItems([item('a', 'open', '1'), item('b', 'open', '1')], [item('a', 'closed', '2')]);
  expect(merged.find((i) => i.id === 'a')?.status).toBe('closed');
  expect(merged).toHaveLength(2);
});

test('EC_APP_004 wipe clears the token, the items and the outbox', async () => {
  const s = memoryStore();
  await s.setSecret('dn.token', 't');
  await s.replaceItems([item('a', 'open', '1')]);
  await s.outbox.add({ clientId: 'c', kind: 'dose', payload: {}, at: '1' });
  await s.wipe();
  expect(await s.getSecret('dn.token')).toBeNull();
  expect(await s.items()).toEqual([]);
  expect(await s.outbox.pending()).toEqual([]);
});

test('EC_APP_008 a reschedule saved offline never marks the visit confirmed; only the clinic copy does', async () => {
  const s = memoryStore();
  const visit = { id: 'v1', kind: 'visit' as const, ref: 'v1', code: 'visit', status: 'scheduled', date: '2026-12-20', updatedAt: '1' };
  await s.replaceItems([visit]);
  await s.outbox.add({ clientId: 'r1', kind: 'reschedule', payload: { visitRef: 'v1', day: '2026-12-22' }, at: '2' });
  expect((await s.items())[0].status).toBe('scheduled');
  expect(await s.outbox.pending()).toHaveLength(1);
  const merged = mergeItems(await s.items(), [{ ...visit, status: 'confirmed', date: '2026-12-22', updatedAt: '3' }]);
  expect(merged[0].status).toBe('confirmed');
});
