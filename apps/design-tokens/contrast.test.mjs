// Every text-on-background pair must reach WCAG AA (4.5:1). Run: node --test apps/design-tokens/
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
const { color } = JSON.parse(readFileSync(new URL('./tokens.json', import.meta.url)));
const lum = (hex) => { const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255).map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4)); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
const ratio = (a, b) => { const [h, l] = [lum(a), lum(b)].sort((x, y) => y - x); return (h + 0.05) / (l + 0.05); };
const pairs = [
  ['ink', 'paper'], ['inkMuted', 'paper'], ['ink', 'surface'], ['inkMuted', 'surface'], ['onClay', 'clay'], ['onUrgent', 'urgent'], ['clay', 'paper'], ['urgent', 'paper'],
  ['onInk', 'ink'], ['onInkMuted', 'ink'], ['onInk', 'inkDeep'], ['clay', 'clayTint'], ['onOchreTint', 'ochreTint'], ['urgent', 'urgentTint'], ['ok', 'okTint'], ['ok', 'paper'],
];
for (const [fg, bg] of pairs) {
  test(`${fg} on ${bg} is readable`, () => assert.ok(ratio(color[fg], color[bg]) >= 4.5, `${fg} on ${bg} = ${ratio(color[fg], color[bg]).toFixed(2)}`));
}
