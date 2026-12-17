import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api, Pending, Revoked, type Item } from './api';
import { DEFAULT_THRESHOLDS, type Thresholds } from './domain/redFlags';
import { strings, type Lang, type Strings } from './i18n';
import { setPin as setPinPure, tryPin as tryPinPure, type LockState } from './lock';
import { getStore, KEYS, type Store } from './store';
import { flush, type Kind } from './sync/queue';

async function sha256(text: string) {
  const Crypto = await import('expo-crypto');
  return Crypto.digestStringAsync(Crypto.CryptoDigestAlgorithm.SHA256, text);
}

/** A number the patient typed, kept on the phone so the Numbers screen can show it; `sent` flips once the clinic has it. */
export interface Reading { clientId: string; systolic: number; diastolic: number; at: string; sent: boolean }

interface App {
  ready: boolean; token: string | null; locked: boolean; hasPin: boolean; pendingDevice: boolean; lang: Lang; t: Strings; items: Item[]; emergency: string[]; thresholds: Thresholds; lastSync: string | null; online: boolean;
  readings: Reading[]; doneToday: Record<string, string>; pendingCount: number;
  signIn(token: string, status: 'Active' | 'PendingConfirmation', emergency: string[]): Promise<void>;
  setPin(pin: string): Promise<void>; unlock(pin: string): Promise<'ok' | 'wrong' | 'wiped'>; lock(): void;
  enqueue(kind: Kind, payload: Record<string, unknown>): Promise<void>; sync(): Promise<void>; signOut(): Promise<void>; setLang(l: Lang): Promise<void>;
}

const Ctx = createContext<App | null>(null);
export const useApp = () => { const v = useContext(Ctx); if (!v) throw new Error('AppProvider missing'); return v; };

export function AppProvider({ children }: { children: ReactNode }) {
  const [store, setStore] = useState<Store | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [lockState, setLockState] = useState<LockState>({ pinHash: null, salt: '', wrong: 0 });
  const [locked, setLocked] = useState(true);
  const [pendingDevice, setPendingDevice] = useState(false);
  const [lang, setLangState] = useState<Lang>('en');
  const [items, setItems] = useState<Item[]>([]);
  const [emergency, setEmergency] = useState<string[]>([]);
  const [thresholds, setThresholds] = useState<Thresholds>(DEFAULT_THRESHOLDS);
  const [lastSync, setLastSync] = useState<string | null>(null);
  const [online, setOnline] = useState(true);
  const [readings, setReadings] = useState<Reading[]>([]);
  const [doneToday, setDoneToday] = useState<Record<string, string>>({});
  const [pendingCount, setPendingCount] = useState(0);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    (async () => {
      const s = await getStore();
      setStore(s);
      setToken(await s.getSecret(KEYS.token));
      const lock = await s.getSecret(KEYS.lock);
      setLockState(lock ? JSON.parse(lock) : { pinHash: null, salt: Math.random().toString(36).slice(2), wrong: 0 });
      setLangState(((await s.getSecret(KEYS.lang)) as Lang) ?? 'en');
      setLastSync(await s.getSecret(KEYS.since));
      setEmergency(JSON.parse((await s.getSecret(KEYS.emergency)) ?? '[]'));
      setReadings(JSON.parse((await s.getSecret(KEYS.readings)) ?? '[]'));
      setDoneToday(JSON.parse((await s.getSecret(KEYS.done)) ?? '{}'));
      setItems(await s.items());
      setPendingCount((await s.outbox.pending()).length);
      setReady(true);
    })();
  }, []);

  const persistLock = useCallback(async (l: LockState) => { setLockState(l); await store?.setSecret(KEYS.lock, JSON.stringify(l)); }, [store]);
  const persistReadings = useCallback(async (rs: Reading[]) => { const kept = rs.slice(-14); setReadings(kept); await store?.setSecret(KEYS.readings, JSON.stringify(kept)); }, [store]);

  const wipeAll = useCallback(async () => {
    await store?.wipe();
    setToken(null); setItems([]); setLastSync(null); setPendingDevice(false); setLocked(true); setReadings([]); setDoneToday({}); setPendingCount(0);
    setLockState({ pinHash: null, salt: Math.random().toString(36).slice(2), wrong: 0 });
  }, [store]);

  const sync = useCallback(async () => {
    if (!store || !token) return;
    const apply = async (r: Awaited<ReturnType<typeof api.sync>>) => {
      await store.replaceItems(r.items); setItems(await store.items());
      setEmergency(r.emergency); await store.setSecret(KEYS.emergency, JSON.stringify(r.emergency));
      if (r.thresholds) setThresholds(r.thresholds as Thresholds);
      setLastSync(r.serverTime); await store.setSecret(KEYS.since, r.serverTime);
      return r;
    };
    try {
      const n = await flush(store.outbox, async (events) => apply(await api.sync(token, events, lastSync)));
      if (n === 0) await apply(await api.sync(token, [], lastSync));
      setOnline(true); setPendingDevice(false); setPendingCount(0);
      setReadings((rs) => { const sent = rs.map((x) => ({ ...x, sent: true })); void store.setSecret(KEYS.readings, JSON.stringify(sent)); return sent; });
    } catch (e) {
      if (e instanceof Revoked) { await wipeAll(); return; }
      if (e instanceof Pending) { setPendingDevice(true); return; }
      console.warn('sync failed, keeping everything queued:', e instanceof Error ? e.message : String(e)); // the message is an http status, never patient data
      setOnline(false); setPendingCount((await store.outbox.pending()).length);
    }
  }, [store, token, lastSync, wipeAll]);

  const value = useMemo<App>(() => ({
    ready, token, locked: locked && !!lockState.pinHash, hasPin: !!lockState.pinHash, pendingDevice, lang, t: strings[lang], items, emergency, thresholds, lastSync, online, readings, doneToday, pendingCount,
    async signIn(tk, status, em) { await store?.setSecret(KEYS.token, tk); await store?.setSecret(KEYS.emergency, JSON.stringify(em)); setToken(tk); setEmergency(em); setPendingDevice(status === 'PendingConfirmation'); setLocked(false); },
    async setPin(pin) { await persistLock(await setPinPure(lockState, pin, sha256)); setLocked(false); },
    async unlock(pin) {
      const a = await tryPinPure(lockState, pin, sha256);
      await persistLock(a.state);
      if (a.ok) { setLocked(false); return 'ok'; }
      if (a.wipe) { await wipeAll(); return 'wiped'; }
      return 'wrong';
    },
    lock() { setLocked(true); },
    async enqueue(kind, payload) {
      const Crypto = await import('expo-crypto');
      const clientId = Crypto.randomUUID(); const at = new Date().toISOString();
      await store?.outbox.add({ clientId, kind, payload, at });
      setPendingCount((n) => n + 1);
      if (kind === 'reading') await persistReadings([...readings, { clientId, systolic: Number(payload.systolic), diastolic: Number(payload.diastolic), at, sent: false }]);
      if (kind === 'dose') { const next = { ...doneToday, [String(payload.medicineRef)]: at.slice(0, 10) }; setDoneToday(next); await store?.setSecret(KEYS.done, JSON.stringify(next)); }
      void sync();
    },
    sync,
    async signOut() { if (token) await api.signOut(token).catch(() => undefined); await wipeAll(); },
    async setLang(l) { setLangState(l); await store?.setSecret(KEYS.lang, l); },
  }), [ready, token, locked, lockState, pendingDevice, lang, items, emergency, thresholds, lastSync, online, readings, doneToday, pendingCount, store, persistLock, persistReadings, sync, wipeAll]);

  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}
