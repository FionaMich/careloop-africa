/**
 * App lock: a 4-digit PIN hashed with a per-device salt. Ten wrong PINs wipe the phone's data (EC-APP-03); the patient signs in
 * again with an SMS code. Pure logic here; the screen and the stores call it.
 */
export const MAX_WRONG_PINS = 10;

export interface LockState { pinHash: string | null; salt: string; wrong: number }

export type Hash = (text: string) => Promise<string>;

export async function setPin(state: LockState, pin: string, hash: Hash): Promise<LockState> {
  if (!/^\d{4,6}$/.test(pin)) throw new Error('pin-format');
  return { ...state, pinHash: await hash(state.salt + pin), wrong: 0 };
}

export type Attempt = { ok: true; state: LockState } | { ok: false; state: LockState; wipe: boolean };

export async function tryPin(state: LockState, pin: string, hash: Hash): Promise<Attempt> {
  if (state.pinHash && (await hash(state.salt + pin)) === state.pinHash) return { ok: true, state: { ...state, wrong: 0 } };
  const wrong = state.wrong + 1;
  return { ok: false, state: { ...state, wrong }, wipe: wrong >= MAX_WRONG_PINS };
}
