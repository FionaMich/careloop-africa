/**
 * The outbox: everything the patient does offline, in order, each with a client id the server uses to ignore a replay
 * (EC-APP-01, EC-APP-02). Conflict rules per table: doses are last-writer-wins by device time per dose id; readings and
 * reschedule requests are append-only; items from the clinic are server-wins and replace the local copy.
 */
export type Kind = 'dose' | 'reading' | 'reschedule';
export interface Queued { clientId: string; kind: Kind; payload: Record<string, unknown>; at: string; sentAt?: string }

export interface OutboxStore {
  pending(): Promise<Queued[]>;
  add(q: Queued): Promise<void>;
  markSent(clientIds: string[], sentAt: string): Promise<void>;
  clear(): Promise<void>;
}

export class MemoryOutbox implements OutboxStore {
  private items = new Map<string, Queued>();
  async pending() { return [...this.items.values()].filter((q) => !q.sentAt).sort((a, b) => a.at.localeCompare(b.at)); }
  async add(q: Queued) { if (!this.items.has(q.clientId)) this.items.set(q.clientId, q); }
  async markSent(ids: string[], sentAt: string) { for (const id of ids) { const q = this.items.get(id); if (q) q.sentAt = sentAt; } }
  async clear() { this.items.clear(); }
}

export interface SyncResult { accepted: string[] }

/** Sends the pending items; whatever the server accepted is marked sent. A network failure leaves everything pending for next time. */
export async function flush(outbox: OutboxStore, send: (events: Queued[]) => Promise<SyncResult>, now: () => string = () => new Date().toISOString()): Promise<number> {
  const pending = await outbox.pending();
  if (pending.length === 0) return 0;
  const result = await send(pending);
  await outbox.markSent(result.accepted, now());
  return result.accepted.length;
}
