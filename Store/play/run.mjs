// Usage: node run.mjs <steps.json>  steps: [["goto",url],["eval",js],["wait",ms],["shot",file],["clickText",text]]
import { readFileSync, writeFileSync } from 'node:fs';
const steps = JSON.parse(readFileSync(process.argv[2], 'utf8'));
const list = await (await fetch('http://127.0.0.1:9333/json')).json();
const page = list.find((t) => t.type === 'page');
const ws = new WebSocket(page.webSocketDebuggerUrl);
let id = 0; const pending = new Map();
ws.onmessage = (e) => { const m = JSON.parse(e.data); if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); } };
await new Promise((r) => (ws.onopen = r));
const send = (method, params = {}) => new Promise((r) => { const i = ++id; pending.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const wait = (ms) => new Promise((r) => setTimeout(r, ms));
await send('Emulation.setDeviceMetricsOverride', { width: 360, height: 640, deviceScaleFactor: 3, mobile: true });
await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'no-preference' }] });
const ev = async (js) => { const r = await send('Runtime.evaluate', { expression: js, awaitPromise: true, returnByValue: true }); return r.result?.result?.value ?? r.result?.exceptionDetails?.exception?.description; };
for (const [cmd, arg] of steps) {
  if (cmd === 'size') { await send('Emulation.setDeviceMetricsOverride', { width: arg[0], height: arg[1], deviceScaleFactor: arg[2], mobile: false }); await wait(300); }
  else if (cmd === 'goto') { await send('Page.navigate', { url: arg }); await wait(3000); }
  else if (cmd === 'wait') await wait(arg);
  else if (cmd === 'eval') console.log(JSON.stringify(await ev(arg)));
  else if (cmd === 'clickText') console.log('click', arg, await ev(`(() => { const t = ${JSON.stringify(arg)}; const el = [...document.querySelectorAll('button,[role=radio],[role=button],a')].find(e => e.textContent.trim().includes(t) && e.offsetParent); if (!el) return 'NOTFOUND'; el.click(); return 'ok'; })()`));
  else if (cmd === 'shot') { const r = await send('Page.captureScreenshot', { format: 'png' }); writeFileSync(arg, Buffer.from(r.result.data, 'base64')); console.log('saved', arg); }
}
ws.close(); process.exit(0);
