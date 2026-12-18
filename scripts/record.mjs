// Records a browser journey as a frame sequence through the Chrome DevTools Protocol screencast, for the README GIFs.
// Same plan shape as shots.mjs, plus helpers the steps can call: __click(label) taps with a visible ripple, __typeSlow(label, text)
// types one character at a time. A step {"mark": "text"} stamps a chapter at that moment; the GIF scenes read the marks as their captions. Output: <dir>/NNNN.jpg and <dir>/frames.json with each frame's time in milliseconds.
// Usage: CHROME=/path/to/chrome node scripts/record.mjs <plan.json>   (the README's plans are in scripts/gif-plans/)
import { spawn } from 'node:child_process';
import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const plan = JSON.parse(readFileSync(process.argv[2], 'utf8'));
const REC = process.env.REC ?? 'video/rec'; // a plan's dir may start with REC/, the recordings folder (git-ignored)
const chrome = process.env.CHROME;
const port = 9334;
const proc = spawn(chrome, ['--headless=new', '--no-sandbox', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=2', `--remote-debugging-port=${port}`, `--user-data-dir=${REC}/.chrome`, 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let targets;
for (let i = 0; i < 120 && !targets; i++) { await sleep(500); targets = await fetch(`http://127.0.0.1:${port}/json`).then((r) => r.json()).catch(() => null); }
const ws = new WebSocket(targets.find((t) => t.type === 'page').webSocketDebuggerUrl);
await new Promise((r) => (ws.onopen = r));
let id = 0; const waiting = new Map(); const frames = []; let dir = null; let t0 = 0; let recording = false;
ws.onmessage = (ev) => {
  const m = JSON.parse(ev.data);
  if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id); }
  if (m.method === 'Page.screencastFrame') {
    if (recording) {
      const n = frames.length; const file = `${String(n).padStart(4, '0')}.jpg`;
      writeFileSync(join(dir, file), Buffer.from(m.params.data, 'base64'));
      frames.push({ file, t: Math.round(m.params.metadata.timestamp * 1000 - t0) });
    }
    ws.send(JSON.stringify({ id: ++id, method: 'Page.screencastFrameAck', params: { sessionId: m.params.sessionId } }));
  }
};
const send = (method, params = {}) => new Promise((r) => { waiting.set(++id, r); ws.send(JSON.stringify({ id, method, params })); });
const evaluate = async (expression) => (await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result?.result?.value;

// Installed on every page before its steps run. The ripple is a clay ring that grows and fades where the tap landed.
const HELPERS = `(()=>{
  const set=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,"value").set;
  const setTA=Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,"value").set;
  const findNow=l=>document.querySelector('[aria-label="'+l+'"]')||document.querySelector('#'+CSS.escape(l))||[...document.querySelectorAll("a,button,[role=tab],[role=button],[role=link],label,summary")].find(e=>e.textContent.trim()===l);
  // A screen may still be rendering when its step runs (the app's bundle, a route change), so look for up to five seconds.
  const find=async l=>{for(let i=0;i<25;i++){const e=findNow(l);if(e)return e;await new Promise(r=>setTimeout(r,200))}return null};
  const findInput=async l=>{for(let i=0;i<25;i++){const e=document.querySelector('input[aria-label="'+l+'"]')||document.querySelector('#'+CSS.escape(l));if(e)return e;await new Promise(r=>setTimeout(r,200))}return null};
  const ripple=(x,y)=>{const d=document.createElement("div");d.style.cssText="position:fixed;left:"+(x-22)+"px;top:"+(y-22)+"px;width:44px;height:44px;border-radius:50%;border:3px solid #A4472A;background:rgba(164,71,42,.25);pointer-events:none;z-index:99999;transform:scale(.4);opacity:1;transition:transform .45s ease-out,opacity .45s ease-out";document.body.appendChild(d);requestAnimationFrame(()=>{d.style.transform="scale(1.4)";d.style.opacity="0"});setTimeout(()=>d.remove(),600)};
  window.__ripple=ripple;
  window.__click=async l=>{const b=await find(l);if(!b)return false;b.scrollIntoView({block:"center",behavior:"instant"});const r=b.getBoundingClientRect();ripple(r.left+r.width/2,r.top+r.height/2);await new Promise(r=>setTimeout(r,220));b.click();return true};
  window.__type=(l,v)=>{const i=document.querySelector('input[aria-label="'+l+'"]')||document.querySelector('#'+CSS.escape(l));if(!i)return false;(i.tagName==="TEXTAREA"?setTA:set).call(i,v);i.dispatchEvent(new Event("input",{bubbles:true}));return true};
  window.__typeSlow=async(l,v,ms=90)=>{const i=await findInput(l);if(!i)return false;const r=i.getBoundingClientRect();ripple(r.left+r.width/2,r.top+r.height/2);i.focus();for(let k=1;k<=v.length;k++){(i.tagName==="TEXTAREA"?setTA:set).call(i,v.slice(0,k));i.dispatchEvent(new Event("input",{bubbles:true}));await new Promise(r=>setTimeout(r,ms))}return true};
  return "helpers"})()`;

for (const scene of plan) {
  dir = scene.dir.replace(/^REC\//, REC + '/'); rmSync(dir, { recursive: true, force: true }); mkdirSync(dir, { recursive: true }); frames.length = 0;
  await send('Emulation.setDeviceMetricsOverride', { width: scene.width, height: scene.height, deviceScaleFactor: 2, mobile: !!scene.mobile });
  if (scene.storage) { await send('Page.navigate', { url: scene.url }); await sleep(800); for (const [k, v] of Object.entries(scene.storage)) await evaluate(`localStorage.setItem(${JSON.stringify(k)}, ${JSON.stringify(v)})`); }
  await send('Page.navigate', { url: scene.url });
  await sleep(scene.wait ?? 1500);
  await evaluate(HELPERS);
  await send('Page.startScreencast', { format: 'jpeg', quality: 85, maxWidth: scene.width * 2, maxHeight: scene.height * 2, everyNthFrame: 1 });
  t0 = 0; recording = true;
  const start = Date.now(); const marks = [];
  for (const step of scene.steps ?? []) {
    if (typeof step === 'number') { await sleep(step); continue; }
    if (typeof step === 'object') { marks.push({ t: Date.now() - start, text: step.mark }); continue; }
    if (step === 'reload') { await send('Page.reload'); await sleep(1500); await evaluate(HELPERS); continue; }
    const r = await evaluate(step);
    if (r === false) console.error('step did nothing:', step.slice(0, 120));
    else if (typeof r === 'string' && r !== 'helpers' && r !== 'true') console.log(r.slice(0, 160));
  }
  recording = false;
  await send('Page.stopScreencast');
  const first = frames[0]?.t ?? 0;
  writeFileSync(join(dir, 'frames.json'), JSON.stringify({ width: scene.width, height: scene.height, duration: Date.now() - start, frames: frames.map((f) => ({ ...f, t: f.t - first })), marks }));
  console.log(dir, frames.length, 'frames', Date.now() - start, 'ms');
}
ws.close(); proc.kill();
