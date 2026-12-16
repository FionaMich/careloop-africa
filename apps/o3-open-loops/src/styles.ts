import tokens from '../../design-tokens/tokens.json' with { type: 'json' };
import type { CSSProperties } from 'react';

// The same "clay and ink" tokens as the patient app, so the panel and the app look like one product.
const c = tokens.color as Record<string, string>;
const s = { card: {}, title: {}, count: {}, muted: {}, list: {}, row: {}, badge: {}, badgeUrgent: {}, button: {}, buttonQuiet: {}, form: {}, label: {}, input: {}, problem: {}, actions: {}, page: {}, pageTitle: {}, table: {}, th: {}, td: {}, link: {} } satisfies Record<string, CSSProperties>;
export const styles: Record<keyof typeof s, CSSProperties> = {
  card: { background: c.surface, border: `1px solid ${c.line}`, borderRadius: 8, padding: 16, color: c.ink, fontSize: 14, lineHeight: 1.5 },
  title: { margin: '0 0 8px', fontSize: 16, display: 'flex', alignItems: 'center', gap: 8 },
  count: { background: c.paper, borderRadius: 12, padding: '0 8px', fontSize: 13 },
  muted: { color: c.inkMuted, fontSize: 13, fontWeight: 400 },
  list: { listStyle: 'none', margin: 0, padding: 0 },
  row: { display: 'flex', gap: 12, alignItems: 'flex-start', padding: '10px 0', borderTop: `1px solid ${c.line}`, flexWrap: 'wrap' },
  badge: { background: c.paper, color: c.ink, borderRadius: 4, padding: '2px 8px', fontSize: 12, whiteSpace: 'nowrap' },
  badgeUrgent: { background: c.urgent, color: c.surface },
  button: { background: c.clay, color: c.surface, border: 0, borderRadius: 6, padding: '8px 12px', minHeight: 44, cursor: 'pointer' },
  buttonQuiet: { background: 'transparent', color: c.ink, border: `1px solid ${c.line}`, borderRadius: 6, padding: '8px 12px', minHeight: 44, cursor: 'pointer' },
  form: { flexBasis: '100%', display: 'grid', gap: 8, background: c.paper, padding: 12, borderRadius: 6 },
  label: { display: 'grid', gap: 4, fontSize: 13 },
  input: { padding: 8, border: `1px solid ${c.line}`, borderRadius: 4, fontSize: 14, minHeight: 44 },
  problem: { color: c.urgent, margin: 0, fontSize: 13 },
  actions: { display: 'flex', gap: 8, justifyContent: 'flex-end' },
  page: { padding: 24, color: c.ink, background: c.paper, minHeight: '100%' },
  pageTitle: { fontSize: 22, margin: '0 0 16px', display: 'flex', gap: 12, alignItems: 'baseline' },
  table: { width: '100%', borderCollapse: 'collapse', background: c.surface, borderRadius: 8 },
  th: { textAlign: 'left', padding: 10, borderBottom: `2px solid ${c.line}`, fontSize: 13, color: c.inkMuted },
  td: { padding: 10, borderBottom: `1px solid ${c.line}`, verticalAlign: 'top' },
  link: { color: c.clay },
};
