// Screenshots through Chrome DevTools Protocol with nothing but Node and the Playwright Chromium already on this laptop:
// set a page's localStorage, click through a flow, then capture. Usage: node scripts/shots.mjs <plan.json>
import { spawn } from 'node:child_process';
import { writeFileSync, mkdirSync } from 'node:fs';
import { dirname } from 'node:path';
import { readFileSync } from 'node:fs';

const plan = JSON.parse(readFileSync(process.argv[2], 'utf8'));
const chrome = process.env.CHROME;
const port = 9333;
const proc = spawn(chrome, ['--headless=new', '--no-sandbox', '--disable-gpu', '--hide-scrollbars', `--remote-debugging-port=${port}`, '--user-data-dir=/tmp/claude-1000/s/083838940380/scratchpad/chrome-profile', 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let targets;
for (let i = 0; i < 120 && !targets; i++) { await sleep(500); targets = await fetch(`http://127.0.0.1:${port}/json`).then((r) => r.json()).catch(() => null); }
const ws = new WebSocket(targets.find((t) => t.type === 'page').webSocketDebuggerUrl);
await new Promise((r) => (ws.onopen = r));
let id = 0; const waiting = new Map();
ws.onmessage = (ev) => { const m = JSON.parse(ev.data); if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id); } };
const send = (method, params = {}) => new Promise((r) => { waiting.set(++id, r); ws.send(JSON.stringify({ id, method, params })); });
const evaluate = async (expression) => (await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result?.result?.value;

for (const shot of plan) {
  await send('Emulation.setDeviceMetricsOverride', { width: shot.width, height: shot.height, deviceScaleFactor: shot.scale ?? 2, mobile: !!shot.mobile });
  if (shot.storage) { await send('Page.navigate', { url: shot.url }); await sleep(800); for (const [k, v] of Object.entries(shot.storage)) await evaluate(`localStorage.setItem(${JSON.stringify(k)}, ${JSON.stringify(v)})`); }
  if (shot.url) { await send('Page.navigate', { url: shot.url }); await sleep(shot.wait ?? 1500); } // no url: carry on in the page the last shot left
  for (const step of shot.steps ?? []) { if (typeof step === 'number') await sleep(step); else { const r = await evaluate(step); console.log(String(r).slice(0,400)); if (r === false) console.error('step did nothing:', step); } }
  const { result } = await send('Page.captureScreenshot', { format: 'png' });
  mkdirSync(dirname(shot.out), { recursive: true });
  writeFileSync(shot.out, Buffer.from(result.data, 'base64'));
  console.log(shot.out);
}
ws.close(); proc.kill();
