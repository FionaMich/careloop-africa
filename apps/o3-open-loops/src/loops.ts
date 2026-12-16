// Pure helpers: the shape of a loop as the loops service returns it, how rows sort, and the words a clinician sees.
// No React here so `node --test` covers it without the OpenMRS tooling.
export interface Loop {
  id: string; patientRef: string | null; type: string; severity: number; reasonCode: string; triggerValue: string;
  status: string; ownerRole: string; ownerLabel: string; openedAt: string; firstContactDueAt: string; escalateAt: string;
  closeByAt: string; closedAt: string | null; closeReason: string | null; evidenceRef: string | null; chosenDay: string | null; version: number;
}
export interface WorklistRow { patientRef: string; severity: number; nextDeadline: string; loops: Loop[] }

export const closeReasons = ['Seen', 'Transferred', 'Died', 'DataErrorResolved', 'Declined', 'Duplicate'] as const;
export type CloseReason = (typeof closeReasons)[number];
/** Closing with these needs an evidence reference (an encounter or a note), the same rule the service enforces. */
export const reasonsNeedingEvidence: ReadonlySet<string> = new Set(['Seen', 'Transferred']);

const typeWords: Record<string, string> = {
  RedFlagBp: 'Blood pressure: red flag', AbnormalBp: 'Blood pressure above threshold', AbnormalGlucose: 'Glucose above threshold',
  HighViralLoad: 'Viral load above threshold', MissedVisit: 'Missed visit', MissedRefill: 'Missed refill', Referral: 'Community referral', DataError: 'Possible data error',
};
export const describe = (loop: Pick<Loop, 'type' | 'triggerValue' | 'reasonCode'>) =>
  `${typeWords[loop.type] ?? loop.type} (${loop.triggerValue}, rule ${loop.reasonCode})`;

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
