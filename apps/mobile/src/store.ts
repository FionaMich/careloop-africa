import { Platform } from 'react-native';
import type { Item } from './api';
import { MemoryOutbox, type OutboxStore, type Queued } from './sync/queue';
import type { LockState } from './lock';

/**
 * The device is a cache: the token, the lock state and the patient's own items. On a phone the items and the outbox live in
 * SQLCipher (key in the keystore) and the token and lock in SecureStore; on the web preview and in tests, in memory.
 * `wipe` clears everything (sign-out, revocation, ten wrong PINs).
 */
export interface Store {
  getSecret(key: string): Promise<string | null>;
  setSecret(key: string, value: string | null): Promise<void>;
  items(): Promise<Item[]>;
  replaceItems(items: Item[]): Promise<void>;
  outbox: OutboxStore;
  wipe(): Promise<void>;
}

export const KEYS = { token: 'dn.token', lock: 'dn.lock', lang: 'dn.lang', since: 'dn.since', emergency: 'dn.emergency', market: 'dn.market', readings: 'dn.readings', done: 'dn.done' } as const;

export function memoryStore(): Store {
  const secrets = new Map<string, string>();
  let items: Item[] = [];
  const outbox = new MemoryOutbox();
  return {
    getSecret: async (k) => secrets.get(k) ?? null,
    setSecret: async (k, v) => { v === null ? secrets.delete(k) : secrets.set(k, v); },
    items: async () => items,
    replaceItems: async (next) => { items = mergeItems(items, next); },
    outbox,
    wipe: async () => { secrets.clear(); items = []; await outbox.clear(); },
  };
}

/** Server-wins per item: a newer copy from the clinic replaces the local one; nothing local is ever newer. */
export function mergeItems(current: Item[], incoming: Item[]): Item[] {
  const byId = new Map(current.map((i) => [i.id, i]));
  for (const i of incoming) byId.set(i.id, i);
  return [...byId.values()];
}

let opened: Promise<Store> | null = null;
export function getStore(): Promise<Store> {
  opened ??= Platform.OS === 'web' ? Promise.resolve(memoryStore()) : openNative().catch((e) => { console.warn('encrypted store unavailable, in memory for this session', e?.message ?? e); return memoryStore(); });
  return opened;
}

async function openNative(): Promise<Store> {
  const SQLite = await import('expo-sqlite');
  const SecureStore = await import('expo-secure-store');
  const Crypto = await import('expo-crypto');
  const db = await SQLite.openDatabaseAsync('dailynotes.db', { useNewConnection: true });
  let key = await SecureStore.getItemAsync('dn.dbkey');
  if (!key) {
    key = Array.from(await Crypto.getRandomBytesAsync(32), (b) => b.toString(16).padStart(2, '0')).join('');
    await SecureStore.setItemAsync('dn.dbkey', key);
  }
  await db.execAsync(`PRAGMA key = "x'${key}'"`);
  await db.execAsync('CREATE TABLE IF NOT EXISTS items (id TEXT PRIMARY KEY, json TEXT NOT NULL); CREATE TABLE IF NOT EXISTS outbox (client_id TEXT PRIMARY KEY, at TEXT NOT NULL, json TEXT NOT NULL, sent_at TEXT)');
  const outbox: OutboxStore = {
    pending: async () => (await db.getAllAsync<{ json: string }>('SELECT json FROM outbox WHERE sent_at IS NULL ORDER BY at')).map((r) => JSON.parse(r.json) as Queued),
    add: async (q) => { await db.runAsync('INSERT OR IGNORE INTO outbox (client_id, at, json) VALUES (?,?,?)', [q.clientId, q.at, JSON.stringify(q)]); },
    markSent: async (ids, sentAt) => { for (const id of ids) await db.runAsync('UPDATE outbox SET sent_at = ? WHERE client_id = ?', [sentAt, id]); },
    clear: async () => { await db.runAsync('DELETE FROM outbox'); },
  };
  return {
    getSecret: (k) => SecureStore.getItemAsync(k),
    setSecret: (k, v) => (v === null ? SecureStore.deleteItemAsync(k) : SecureStore.setItemAsync(k, v)),
    items: async () => (await db.getAllAsync<{ json: string }>('SELECT json FROM items')).map((r) => JSON.parse(r.json) as Item),
    replaceItems: async (next) => { for (const i of next) await db.runAsync('INSERT OR REPLACE INTO items (id, json) VALUES (?,?)', [i.id, JSON.stringify(i)]); },
    outbox,
    wipe: async () => {
      await db.execAsync('DELETE FROM items; DELETE FROM outbox');
      for (const k of Object.values(KEYS)) await SecureStore.deleteItemAsync(k);
    },
  };
}
