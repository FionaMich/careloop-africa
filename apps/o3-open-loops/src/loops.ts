// Pure helpers: the shape of a loop as the loops service returns it, how rows sort, and the words a clinician sees.
// No React here so `node --test` covers it without the OpenMRS tooling.
export interface Loop {
  id: string; patientRef: string | null; type: string; severity: number; reasonCode: string; triggerValue: string;
  status: string; ownerRole: string; ownerLabel: string; openedAt: string; firstContactDueAt: string; escalateAt: string;
  closeByAt: string; closedAt: string | null; closeReason: string | null; evidenceRef: string | null; chosenDay: string | null; version: number;
  steps?: LoopStep[];
}
export interface LoopStep { at: string; what: string; by: string }
export interface Rule { key: string; value: number; source: string; updatedAt: string | null }
export interface WorklistRow { patientRef: string; severity: number; nextDeadline: string; loops: Loop[] }

export const closeReasons = ['Seen', 'Transferred', 'Died', 'DataErrorResolved', 'Declined', 'Duplicate'] as const;
export type CloseReason = (typeof closeReasons)[number];
/** Closing with these needs an evidence reference (an encounter or a note), the same rule the service enforces. */
export const reasonsNeedingEvidence: ReadonlySet<string> = new Set(['Seen', 'Transferred']);

// The service writes types in kebab case (red-flag-bp); older rows carry the enum name (RedFlagBp). Both read the same.
const typeWords: Record<string, string> = {
  'red-flag-bp': 'Blood pressure: red flag', 'red-flag-glucose': 'Glucose: red flag', 'abnormal-bp': 'Blood pressure above threshold', 'abnormal-glucose': 'Glucose above threshold',
  'high-viral-load': 'Viral load above threshold', 'missed-visit': 'Missed visit', 'missed-refill': 'Missed refill', referral: 'Community referral', 'data-error': 'Possible data error',
};
const kebab = (s: string) => s.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase();
export const typeWord = (type: string) => typeWords[kebab(type)] ?? type;
/** What a clinician reads in the row. A referral's reason code is a concept id, which says nothing to a person, so it is left out. */
export const describe = (loop: Pick<Loop, 'type' | 'triggerValue' | 'reasonCode'>) => {
  const word = typeWord(loop.type);
  if (loop.triggerValue === kebab(loop.type)) return word;
  return loop.reasonCode.length > 24 ? `${word} (${loop.triggerValue})` : `${word} (${loop.triggerValue}, rule ${loop.reasonCode})`;
};

/** Counts of loops per label, largest first. */
export function countBy(loops: readonly Loop[], label: (l: Loop) => string): { label: string; count: number }[] {
  const m = new Map<string, number>();
  for (const l of loops) m.set(label(l), (m.get(label(l)) ?? 0) + 1);
  return [...m].map(([label, count]) => ({ label, count })).sort((a, b) => b.count - a.count);
}

/** How many loops opened on each of the last `days` calendar days (UTC), oldest first, including today. */
export function openedPerDay(loops: readonly Loop[], now: Date, days: number): { day: string; count: number }[] {
  const out: { day: string; count: number }[] = [];
  for (let i = days - 1; i >= 0; i--) {
    const d = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() - i)).toISOString().slice(0, 10);
    out.push({ day: d, count: loops.filter((l) => l.openedAt.slice(0, 10) === d).length });
  }
  return out;
}

export const severityWord = (s: number) => (['', 'Emergency', 'Urgent', 'Soon', 'Routine'][s] ?? 'Routine');

/** Worklist order: severity first (1 before 4), then the earliest deadline. Ties keep the service's order. */
export const sortRows = <T extends { severity: number; nextDeadline: string }>(rows: readonly T[]) =>
  [...rows].sort((a, b) => a.severity - b.severity || a.nextDeadline.localeCompare(b.nextDeadline));

/** "due in 3 h", "overdue by 2 d": whole units, the clinician does not need minutes. */
export function dueWords(deadlineIso: string, now: Date): string {
  const ms = new Date(deadlineIso).getTime() - now.getTime();
  const abs = Math.abs(ms);
  const unit = abs >= 86_400_000 ? [Math.round(abs / 86_400_000), 'd'] : [Math.max(1, Math.round(abs / 3_600_000)), 'h'];
  return ms < 0 ? `overdue by ${unit[0]} ${unit[1]}` : `due in ${unit[0]} ${unit[1]}`;
}

export const isOpen = (loop: Pick<Loop, 'status'>) => loop.status !== 'Closed';

export function canClose(reason: string, evidenceRef: string): string | null {
  if (!closeReasons.includes(reason as CloseReason)) return 'Choose a reason.';
  if (reasonsNeedingEvidence.has(reason) && evidenceRef.trim() === '') return 'Seen and Transferred need an encounter or note reference as evidence.';
  return null;
}

/** How much of the time between opening and a deadline has passed, 0 to 1; 1 once the deadline is behind us. */
export function clockFraction(openedIso: string, deadlineIso: string, now: Date): number {
  const opened = new Date(openedIso).getTime();
  const span = new Date(deadlineIso).getTime() - opened;
  if (span <= 0) return 1;
  return Math.min(1, Math.max(0, (now.getTime() - opened) / span));
}

/** The figures above the worklist: every loop counted once, from the rows the service returned. */
export function worklistCounts(rows: readonly WorklistRow[], now: Date) {
  const loops = rows.flatMap((r) => r.loops);
  return {
    loops: loops.length,
    patients: rows.length,
    emergencies: loops.filter((l) => l.severity === 1).length,
    urgent: loops.filter((l) => l.severity === 2).length,
    pastDeadline: loops.filter((l) => new Date(l.firstContactDueAt).getTime() < now.getTime() && (l.status === 'Open' || l.status === 'Escalated')).length,
    escalated: loops.filter((l) => l.status === 'Escalated').length,
    contacted: loops.filter((l) => l.status === 'Contacted' || l.status === 'Scheduled').length,
  };
}
