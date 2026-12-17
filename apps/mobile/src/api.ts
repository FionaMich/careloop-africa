import type { Queued } from './sync/queue';

/** patient-api through the gateway. The token is the only identity; the phone number is sent once, at sign-in, and never stored. */
const BASE = (process.env.EXPO_PUBLIC_API_URL ?? 'http://localhost:8080') + '/patient-api/v1';

export interface Item { id: string; kind: 'loop' | 'visit' | 'medicine'; ref: string; code: string; status: string | null; date: string | null; updatedAt: string }
export interface SyncResponse { accepted: string[]; items: Item[]; events: { clientId: string; kind: string; at: string }[]; serverTime: string; emergency: string[]; thresholds: unknown }
export class Revoked extends Error { constructor() { super('access-revoked'); } }
export class Pending extends Error { constructor() { super('device-pending-confirmation'); } }

async function call<T>(path: string, init: RequestInit & { token?: string }): Promise<T> {
  const res = await fetch(BASE + path, { ...init, headers: { 'content-type': 'application/json', ...(init.token ? { authorization: `Bearer ${init.token}` } : {}) } });
  if (res.status === 401) {
    const body = await res.json().catch(() => ({}));
    if (body?.wipe) throw new Revoked();
    throw new Error('unauthorised');
  }
  if (res.status === 403) throw new Pending();
  if (!res.ok) throw new Error(`http-${res.status}`);
  const text = await res.text(); // 202 Accepted and 204 No Content carry no body
  return (text ? JSON.parse(text) : undefined) as T;
}

export const api = {
  start: (phone: string) => call<void>('/auth/start', { method: 'POST', body: JSON.stringify({ phone }) }),
  verify: (phone: string, code: string, deviceLabel: string) =>
    call<{ token: string; deviceId: string; status: 'Active' | 'PendingConfirmation'; market: string; emergency: string[] }>('/auth/verify', { method: 'POST', body: JSON.stringify({ phone, code, deviceLabel }) }),
  sync: (token: string, events: Queued[], since: string | null) =>
    call<SyncResponse>('/sync', { method: 'POST', token, body: JSON.stringify({ events: events.map((e) => ({ clientId: e.clientId, kind: e.kind, payload: e.payload, at: e.at })), since }) }),
  push: (token: string) => call<{ pending: number; title: string; body: string }>('/me/push', { method: 'GET', token }),
  devices: (token: string) => call<{ id: string; label: string; status: string; lastSeenAt: string | null; role: string; accessEndsAt: string | null }[]>('/me/devices', { method: 'GET', token }),
  confirmDevice: (token: string, id: string) => call<void>(`/me/devices/${id}/confirm`, { method: 'POST', token }),
  signOut: (token: string) => call<void>('/me/sign-out', { method: 'POST', token }),
};
