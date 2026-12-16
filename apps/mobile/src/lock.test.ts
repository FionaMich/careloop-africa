import { setPin, tryPin, MAX_WRONG_PINS } from './lock';

const fakeHash = async (t: string) => `h:${t}`;

test('EC_APP_003 the tenth wrong PIN asks for a wipe and a right PIN resets the count', async () => {
  let state = await setPin({ pinHash: null, salt: 's', wrong: 0 }, '1234', fakeHash);
  for (let i = 1; i < MAX_WRONG_PINS; i++) {
    const a = await tryPin(state, '0000', fakeHash);
    expect(a.ok).toBe(false);
    if (!a.ok) { expect(a.wipe).toBe(false); state = a.state; }
  }
  const tenth = await tryPin(state, '0000', fakeHash);
  expect(tenth.ok).toBe(false);
  if (!tenth.ok) expect(tenth.wipe).toBe(true);
  const good = await tryPin({ ...state, wrong: 3 }, '1234', fakeHash);
  expect(good.ok).toBe(true);
  if (good.ok) expect(good.state.wrong).toBe(0);
});

test('a PIN must be four to six digits', async () => {
  await expect(setPin({ pinHash: null, salt: 's', wrong: 0 }, '12', fakeHash)).rejects.toThrow('pin-format');
});
