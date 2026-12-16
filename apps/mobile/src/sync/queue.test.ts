import { MemoryOutbox, flush } from './queue';

const at = (n: number) => new Date(2026, 11, 16, 8, n).toISOString();

test('EC_APP_001 a week of offline items goes up in order and is marked sent once accepted', async () => {
  const box = new MemoryOutbox();
  await box.add({ clientId: 'b', kind: 'reading', payload: { code: '85354-9', systolic: 150, diastolic: 95 }, at: at(2) });
  await box.add({ clientId: 'a', kind: 'dose', payload: { medicineRef: 'm1' }, at: at(1) });
  const sent: string[][] = [];
  const n = await flush(box, async (events) => { sent.push(events.map((e) => e.clientId)); return { accepted: events.map((e) => e.clientId) }; });
  expect(n).toBe(2);
  expect(sent).toEqual([['a', 'b']]);
  expect(await box.pending()).toEqual([]);
});

test('EC_APP_002 the same client id added twice is one item, and a failed send keeps everything pending', async () => {
  const box = new MemoryOutbox();
  await box.add({ clientId: 'x', kind: 'dose', payload: {}, at: at(1) });
  await box.add({ clientId: 'x', kind: 'dose', payload: {}, at: at(5) });
  await expect(flush(box, async () => { throw new Error('offline'); })).rejects.toThrow('offline');
  expect((await box.pending()).map((q) => q.at)).toEqual([at(1)]);
});
