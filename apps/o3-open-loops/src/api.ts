import type { Loop, Rule, WorklistRow } from './loops';

export const urls = {
  patientLoops: (base: string, patientUuid: string) => `${base}/loops/v1/patients/${encodeURIComponent(patientUuid)}/loops`,
  worklist: (base: string) => `${base}/loops/v1/worklist`,
  rules: (base: string) => `${base}/loops/v1/rules`,
  close: (base: string, loopId: string) => `${base}/loops/v1/loops/${encodeURIComponent(loopId)}/close`,
};

async function readJson<T>(res: Response): Promise<T> {
  if (!res.ok) throw new Error(`loops service answered ${res.status}`);
  return (await res.json()) as T;
}
// credentials: 'include' so the gateway's session cookie or token travels with the call once Gateway:Auth is on.
export const fetchPatientLoops = (base: string, patientUuid: string) => fetch(urls.patientLoops(base, patientUuid), { credentials: 'include' }).then(readJson<Loop[]>);
export const fetchRules = (base: string) => fetch(urls.rules(base), { credentials: 'include' }).then(readJson<Rule[]>);
export const fetchWorklist = (base: string) => fetch(urls.worklist(base), { credentials: 'include' }).then(readJson<WorklistRow[]>);
export const closeLoop = (base: string, loopId: string, body: { reason: string; evidenceRef: string | null; by: string }) =>
  fetch(urls.close(base, loopId), { method: 'POST', credentials: 'include', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) }).then(readJson<Loop>);
