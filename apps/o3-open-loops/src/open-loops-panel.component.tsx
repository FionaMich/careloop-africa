import React, { useCallback, useEffect, useState } from 'react';
import { showSnackbar, useConfig } from '@openmrs/esm-framework';
import type { Config } from './config-schema';
import { closeLoop, fetchPatientLoops } from './api';
import { canClose, closeReasons, describe, dueWords, isOpen, severityWord, type Loop } from './loops';
import { styles } from './styles';

/** The patient chart gives every extension in the summary dashboard the patient's uuid. */
export default function OpenLoopsPanel({ patientUuid }: { patientUuid: string }) {
  const { careloopBaseUrl, closedBy } = useConfig<Config>();
  const [loops, setLoops] = useState<Loop[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [closing, setClosing] = useState<string | null>(null);

  const load = useCallback(() => {
    fetchPatientLoops(careloopBaseUrl, patientUuid).then(setLoops).catch((e: Error) => setError(e.message));
  }, [careloopBaseUrl, patientUuid]);
  useEffect(load, [load]);

  if (error) return <section style={styles.card}><h4 style={styles.title}>Open loops</h4><p style={styles.muted}>CareLoop is not reachable: {error}</p></section>;
  if (!loops) return <section style={styles.card}><h4 style={styles.title}>Open loops</h4><p style={styles.muted}>Loading…</p></section>;
  const open = loops.filter(isOpen);
  return (
    <section style={styles.card} aria-label="Open loops">
      <h4 style={styles.title}>Open loops <span style={styles.count}>{open.length}</span></h4>
      {open.length === 0 && <p style={styles.muted}>No open loop. Synthetic data.</p>}
      <ul style={styles.list}>
        {open.map((l) => (
          <li key={l.id} style={styles.row}>
            <span style={{ ...styles.badge, ...(l.severity <= 2 ? styles.badgeUrgent : {}) }}>{severityWord(l.severity)}</span>
            <div style={{ flex: 1 }}>
              <div>{describe(l)}</div>
              <div style={styles.muted}>Owner {l.ownerLabel} · {l.status} · first contact {dueWords(l.firstContactDueAt, new Date())} · close by {new Date(l.closeByAt).toLocaleDateString()}</div>
            </div>
            <button type="button" style={styles.button} onClick={() => setClosing(l.id)}>Close with evidence</button>
            {closing === l.id && (
              <CloseForm onCancel={() => setClosing(null)} onSubmit={async (reason, evidenceRef) => {
                try {
                  await closeLoop(careloopBaseUrl, l.id, { reason, evidenceRef: evidenceRef || null, by: closedBy });
                  showSnackbar({ title: 'Loop closed', kind: 'success' });
                  setClosing(null); load();
                } catch (e) { showSnackbar({ title: 'Not closed', subtitle: (e as Error).message, kind: 'error' }); }
              }} />
            )}
          </li>
        ))}
      </ul>
    </section>
  );
}

/** Two fields and a confirmation: a write to a loop always needs a person to confirm. */
export function CloseForm({ onSubmit, onCancel }: { onSubmit: (reason: string, evidenceRef: string) => void; onCancel: () => void }) {
  const [reason, setReason] = useState('');
  const [evidenceRef, setEvidenceRef] = useState('');
  const problem = canClose(reason, evidenceRef);
  return (
    <form style={styles.form} onSubmit={(e) => { e.preventDefault(); if (!problem) onSubmit(reason, evidenceRef); }}>
      <label style={styles.label}>Reason
        <select value={reason} onChange={(e) => setReason(e.target.value)} style={styles.input}>
          <option value="">Choose</option>
          {closeReasons.map((r) => <option key={r} value={r}>{r}</option>)}
        </select>
      </label>
      <label style={styles.label}>Evidence (encounter or note reference)
        <input value={evidenceRef} onChange={(e) => setEvidenceRef(e.target.value)} style={styles.input} placeholder="encounter/…" />
      </label>
      {problem && <p style={styles.problem}>{problem}</p>}
      <div style={styles.actions}>
        <button type="button" style={styles.buttonQuiet} onClick={onCancel}>Cancel</button>
        <button type="submit" style={styles.button} disabled={!!problem}>Confirm close</button>
      </div>
    </form>
  );
}
