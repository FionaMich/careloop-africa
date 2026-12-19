// Renders every Markdown file under docs/ to an A4 PDF beside it, with headless Chromium.
// Usage: node scripts/docs-pdf.mjs [file-or-folder ...]   (default: docs). make docs-pdf also moves the drafts to the Trash.
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve, dirname, basename } from 'node:path';
import { pathToFileURL } from 'node:url';

const root = resolve(dirname(new URL(import.meta.url).pathname), '..');
const require = createRequire(join(root, 'tests/web/package.json'));
const { marked } = require('marked');
const { chromium } = require('@playwright/test');

const walk = (p) => statSync(p).isDirectory() ? readdirSync(p).flatMap((f) => walk(join(p, f))) : p.endsWith('.md') ? [p] : [];
const files = (process.argv.slice(2).length ? process.argv.slice(2) : ['docs']).flatMap((p) => walk(resolve(root, p)));

const css = `
  @page { size: A4; margin: 18mm 16mm 20mm; }
  body { font: 10.5pt/1.55 "Inter", "Noto Sans", system-ui, sans-serif; color: #1e2340; }
  h1 { font-size: 20pt; font-weight: 600; margin: 0 0 12pt; } h2 { font-size: 14pt; font-weight: 600; margin: 18pt 0 6pt; }
  h3 { font-size: 11.5pt; font-weight: 600; margin: 14pt 0 4pt; } a { color: #8a4b2a; }
  code { font: 9pt "JetBrains Mono", "Noto Sans Mono", monospace; background: #f3f1ec; padding: 0 3px; border-radius: 3px; }
  pre { background: #f3f1ec; padding: 8pt 10pt; border-radius: 6px; white-space: pre-wrap; } pre code { background: none; padding: 0; }
  table { border-collapse: collapse; width: 100%; margin: 8pt 0; font-size: 9.5pt; } th, td { border: 1px solid #ddd8ce; padding: 4pt 6pt; text-align: left; vertical-align: top; }
  th { background: #f3f1ec; font-weight: 600; } blockquote { margin: 8pt 0; padding-left: 10pt; border-left: 3px solid #ddd8ce; color: #4a4f6a; }
  tr, pre, blockquote { break-inside: avoid; } h1, h2, h3 { break-after: avoid; }`;

const browser = await chromium.launch();
const page = await browser.newPage();
for (const file of files) {
  const html = `<!doctype html><html lang="en-GB"><head><meta charset="utf-8"><base href="${pathToFileURL(dirname(file))}/"><style>${css}</style></head><body>${marked.parse(readFileSync(file, 'utf8'))}</body></html>`;
  await page.setContent(html, { waitUntil: 'load' });
  const out = file.replace(/\.md$/, '.pdf');
  await page.pdf({ path: out, format: 'A4', printBackground: true, displayHeaderFooter: true, headerTemplate: '<span></span>',
    footerTemplate: `<div style="font:8px sans-serif;color:#888;width:100%;padding:0 16mm;display:flex;justify-content:space-between"><span>CareLoop Africa · ${basename(file, '.md')} · synthetic data only</span><span><span class="pageNumber"></span> / <span class="totalPages"></span></span></div>` });
  console.log(out.slice(root.length + 1));
}
await browser.close();
