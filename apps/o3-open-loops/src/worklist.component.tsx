import React, { useEffect, useState } from 'react';
import { useConfig } from '@openmrs/esm-framework';
import type { Config } from './config-schema';
import { fetchRules, fetchWorklist } from './api';
import { clockFraction, countBy, describe, dueWords, openedPerDay, severityWord, sortRows, typeWord, worklistCounts, type Loop, type Rule, type WorklistRow } from './loops';
import { styles, colors as c } from './styles';

const shortDay = (iso: string) => new Date(iso).toLocaleDateString([], { day: 'numeric', month: 'short' });
const statusOrder = ['Open', 'Contacted', 'Scheduled', 'Escalated'];

/**
 * The facility worklist inside OpenMRS. Top: the figures that decide the morning. Middle: where the loops come from
 * (type, owner, stage, day opened). Bottom: one row per loop, most urgent first, with its clock, beside the clinician
 * rules behind every flag. Patient references only; the chart shows the name.
 */
export default function Worklist() {
  const { careloopBaseUrl } = useConfig<Config>();
  const [rows, setRows] = useState<WorklistRow[] | null>(null);
  const [rules, setRules] = useState<Rule[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [now] = useState(() => new Date());
  useEffect(() => {
    fetchWorklist(careloopBaseUrl).then((r) => setRows(sortRows(r))).catch((e: Error) => setError(e.message));
    fetchRules(careloopBaseUrl).then(setRules).catch(() => setRules([]));
  }, [careloopBaseUrl]);
  const loops = rows?.flatMap((r) => r.loops) ?? [];
  const counts = worklistCounts(rows ?? [], now);
  const figures: [string, number, string, boolean][] = [
    ['Open loops', counts.loops, `for ${counts.patients} patients`, false],
    ['Emergencies', counts.emergencies, 'same-day review', counts.emergencies > 0],
    ['Urgent', counts.urgent, 'first contact within 24 hours', false],
    ['Past first contact', counts.pastDeadline, 'nobody has reached them yet', counts.pastDeadline > 0],
    ['Escalated', counts.escalated, 'the timer ran out once', false],
    ['Reached', counts.contacted, 'contacted or booked, not closed', false],
  ];
  const byStatus = statusOrder.map((s) => ({ label: s, count: loops.filter((l) => l.status === s).length }));
  return (
    <main style={styles.page}>
      <header style={styles.header}>
        <div>
          <div style={styles.eyebrow}>CareLoop Africa · synthetic data</div>
          <h1 style={styles.h1}>Open loops</h1>
          <p style={styles.lede}>
            {rows ? 'Every result, referral and missed visit that still needs a person, with its owner and its clock.' : 'Loading the worklist from CareLoop.'}
          </p>
        </div>
        <div style={styles.stamp}>Refreshed {now.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</div>
      </header>
      {error && <p style={styles.problem}>CareLoop is not reachable: {error}</p>}
      <section style={styles.figures} aria-label="Right now">
        {figures.map(([label, n, hint, alarm]) => (
          <div key={label} style={styles.figure}>
            <div style={styles.figureLabel}>{label}</div>
            <div style={{ ...styles.figureValue, color: alarm ? c.urgent : c.ink }}>{n}</div>
            <div style={styles.figureHint}>{hint}</div>
          </div>
        ))}
      </section>
      <section style={styles.breakdowns} aria-label="Where the loops come from">
        <Bars title="By type" hint="What opened each loop" items={countBy(loops, (l) => typeWord(l.type))} />
        <Bars title="By owner" hint="Who holds it now" items={countBy(loops, (l) => l.ownerLabel)} />
        <Bars title="By stage" hint="Open, then reached, then escalated when the timer runs out" items={byStatus} accentLabel="Escalated" />
        <Columns title="Opened per day" hint="Last 14 days" items={openedPerDay(loops, now, 14)} />
      </section>
      <section style={styles.columns}>
        <div style={styles.tableCard}>
          <div style={styles.tableHead}>
            <h2 style={styles.title}>Every open loop</h2>
            <span style={styles.muted}>Emergencies first, then the nearest deadline. Open the patient to close a loop with evidence.</span>
          </div>
          <table style={styles.table}>
            <thead>
              <tr>
                <th style={styles.th}>Urgency</th><th style={styles.th}>Patient</th><th style={styles.th}>Why it opened</th><th style={styles.th}>Owner · stage</th><th style={styles.th}>Clock</th><th style={styles.th}>Last step</th>
              </tr>
            </thead>
            <tbody>
              {rows?.flatMap((r) => r.loops.map((l) => <LoopRow key={l.id} patientRef={r.patientRef} loop={l} now={now} />))}
              {rows && rows.length === 0 && <tr><td colSpan={6} style={styles.td}>Every loop is closed.</td></tr>}
            </tbody>
          </table>
        </div>
        <aside style={styles.aside}>
          <div style={styles.card}>
            <h2 style={styles.title}>The rules behind every flag</h2>
            <p style={styles.muted}>Clinicians set these. Nothing opens a loop without one, and each carries its source.</p>
            <ul style={styles.list}>
              {rules.map((rule) => (
                <li key={rule.key} style={styles.ruleRow}>
                  <span style={styles.ruleKey}>{rule.key}</span>
                  <span style={styles.ruleValue}>{rule.value}</span>
                  <span style={styles.ruleSource}>{rule.source}</span>
                </li>
              ))}
              {rules.length === 0 && <li style={styles.muted}>Rules load from the loops service.</li>}
            </ul>
          </div>
          <div style={styles.card}>
            <h2 style={styles.title}>How a loop closes</h2>
            <ul style={styles.plainList}>
              <li>A person closes it from the patient's chart, never a rule or a model.</li>
              <li>Seen and Transferred need an encounter or note reference as evidence.</li>
              <li>Closed loops leave this list but are never deleted.</li>
            </ul>
          </div>
        </aside>
      </section>
    </main>
  );
}

/** A ranked list with thin bars: one accent on the item that matters, the rest in neutral steps. */
function Bars({ title, hint, items, accentLabel }: { title: string; hint: string; items: { label: string; count: number }[]; accentLabel?: string }) {
  const max = Math.max(1, ...items.map((i) => i.count));
  const total = items.reduce((n, i) => n + i.count, 0);
  return (
    <div style={styles.card}>
      <h2 style={styles.title}>{title}</h2>
      <p style={styles.muted}>{hint}</p>
      <ul style={styles.list}>
        {items.map((i, idx) => {
          const lead = accentLabel ? i.label === accentLabel : idx === 0;
          return (
            <li key={i.label} style={styles.barRow}>
              <span style={styles.barLabel}>{i.label}</span>
              <span style={styles.barCount}>{i.count}<span style={styles.barShare}> {total ? Math.round((i.count / total) * 100) : 0}%</span></span>
              <span style={styles.barTrack}><span style={{ ...styles.barFill, width: `${(i.count / max) * 100}%`, background: lead ? c.clay : c.lineStrong }} /></span>
            </li>
          );
        })}
        {items.length === 0 && <li style={styles.muted}>Nothing open.</li>}
      </ul>
    </div>
  );
}

/** One column per day; today carries the accent. */
function Columns({ title, hint, items }: { title: string; hint: string; items: { day: string; count: number }[] }) {
  const max = Math.max(1, ...items.map((i) => i.count));
  return (
    <div style={styles.card}>
      <h2 style={styles.title}>{title}</h2>
      <p style={styles.muted}>{hint}</p>
      <div style={styles.chart} role="img" aria-label={items.map((i) => `${i.day}: ${i.count}`).join(', ')}>
        {items.map((i, idx) => (
          <div key={i.day} style={styles.col}>
            <span style={styles.colCount}>{i.count || ''}</span>
            <span style={{ ...styles.colBar, height: `${Math.max(2, (i.count / max) * 100)}%`, background: idx === items.length - 1 ? c.clay : c.lineStrong }} />
            <span style={styles.colDay}>{idx % 2 === items.length % 2 ? '' : new Date(i.day).getUTCDate()}</span>
          </div>
        ))}
      </div>
    </div>
  );
}

function LoopRow({ patientRef, loop, now }: { patientRef: string; loop: Loop; now: Date }) {
  const deadline = loop.status === 'Open' ? loop.firstContactDueAt : loop.closeByAt;
  const fraction = clockFraction(loop.openedAt, deadline, now);
  const late = fraction >= 1;
  const last = loop.steps?.at(-1);
  return (
    <tr style={loop.severity === 1 ? styles.trEmergency : undefined}>
      <td style={styles.td}><span style={{ ...styles.badge, ...(loop.severity <= 2 ? styles.badgeUrgent : {}) }}>{severityWord(loop.severity)}</span></td>
      <td style={styles.td}>
        <a href={`${'${openmrsSpaBase}'}/patient/${patientRef}/chart`} style={styles.link}>{patientRef.length > 14 ? `${patientRef.slice(0, 8)}…` : patientRef}</a>
        <div style={styles.muted}>opened {shortDay(loop.openedAt)}</div>
      </td>
      <td style={styles.td}>{describe(loop)}</td>
      <td style={styles.td}>{loop.ownerLabel}<div style={styles.muted}>{loop.status}</div></td>
      <td style={styles.td}>
        <div style={styles.bar}><div style={{ ...styles.barFill, width: `${Math.round(fraction * 100)}%`, background: late ? c.urgent : fraction > 0.66 ? c.ochre : c.ok }} /></div>
        <div style={{ ...styles.clockWords, color: late ? c.urgent : c.ink }}>{dueWords(deadline, now)}{loop.status === 'Open' ? ' for first contact' : ' to close'}</div>
      </td>
      <td style={styles.td}>{last ? <>{last.what}<div style={styles.muted}>{last.by} · {shortDay(last.at)}</div></> : <span style={styles.muted}>No step yet</span>}</td>
    </tr>
  );
}
