import React, { useEffect, useState } from 'react';
import { useConfig } from '@openmrs/esm-framework';
import type { Config } from './config-schema';
import { fetchWorklist } from './api';
import { describe, dueWords, severityWord, sortRows, type WorklistRow } from './loops';
import { styles } from './styles';

/** The facility worklist: one row per patient, most urgent first. Patient references only; the chart shows the name. */
export default function Worklist() {
  const { careloopBaseUrl } = useConfig<Config>();
  const [rows, setRows] = useState<WorklistRow[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  useEffect(() => { fetchWorklist(careloopBaseUrl).then((r) => setRows(sortRows(r))).catch((e: Error) => setError(e.message)); }, [careloopBaseUrl]);
  return (
    <main style={styles.page}>
      <h2 style={styles.pageTitle}>Open loops worklist <span style={styles.muted}>synthetic data</span></h2>
      {error && <p style={styles.problem}>CareLoop is not reachable: {error}</p>}
      {rows && rows.length === 0 && <p style={styles.muted}>Every loop is closed.</p>}
      <table style={styles.table}>
        <thead><tr><th style={styles.th}>Urgency</th><th style={styles.th}>Patient</th><th style={styles.th}>Loops</th><th style={styles.th}>Next deadline</th></tr></thead>
        <tbody>
          {rows?.map((r) => (
            <tr key={r.patientRef}>
              <td style={styles.td}><span style={{ ...styles.badge, ...(r.severity <= 2 ? styles.badgeUrgent : {}) }}>{severityWord(r.severity)}</span></td>
              <td style={styles.td}><a href={`${'${openmrsSpaBase}'}/patient/${r.patientRef}/chart`} style={styles.link}>{r.patientRef.slice(0, 8)}…</a></td>
              <td style={styles.td}>{r.loops.map((l) => <div key={l.id}>{describe(l)} <span style={styles.muted}>· {l.ownerLabel}</span></div>)}</td>
              <td style={styles.td}>{dueWords(r.nextDeadline, new Date())}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </main>
  );
}
