// Lets the C# screen tests drive a real Chrome with our extension: one JSON command per line in, one answer per line out.
// Pages for the tests are served as http://<any name>.localhost:<port>/<any path>, so every name is a separate site.
import http from 'node:http'; import readline from 'node:readline'; import { Chrome, WEB, sleep } from './chrome.mjs';
const say = o => process.stdout.write(JSON.stringify(o) + '\n');
http.createServer((q, s) => { const t = (q.headers.host || '').split('.')[0] + decodeURIComponent(q.url); s.setHeader('content-type', 'text/html; charset=utf-8'); s.end(`<title>${t}</title><h1>${t}</h1><input type=file id=f>`); }).listen(WEB, '127.0.0.1');
const c = new Chrome(['--window-position=1500,200', '--window-size=1100,800', '--autoplay-policy=no-user-gesture-required']); const pages = new Map(); let ext = null;
say({ ok: c.p.pid });
const quit = async () => { await c.close(); process.exit(0); }; setTimeout(quit, 170000).unref(); c.gone.then(() => process.exit(0));
const run = {
  extension: async () => { ext = (await c.extension(process.env.FOCUS_ROCKET_EXTENSION || undefined)).id; return ext; },
  uninstall: async () => { await c.call('Extensions.uninstall', { id: ext }); },
  open: async m => { const t = await c.open(m.url); pages.set(t, await c.attach(t)); return t; },
  incognito: async m => { const { browserContextId } = await c.call('Target.createBrowserContext'); const t = await c.open(m.url, { browserContextId, newWindow: true }); pages.set(t, await c.attach(t)); return t; },
  activate: async m => { await c.call('Target.activateTarget', { targetId: m.tab }); },
  close: async m => { await c.call('Target.closeTarget', { targetId: m.tab }); },
  eval: async m => c.eval(pages.get(m.tab), m.js),
  // A worker that is being replaced at this very moment never answers, so the question has a time limit and may be asked again
  worker: m => { const asked = (async () => c.eval(await c.attach(await c.worker(ext)), m.js))(); asked.catch(() => {}); return Promise.race([asked, sleep(4000).then(() => { throw new Error('the worker does not answer'); })]); },
};
for await (const line of readline.createInterface({ input: process.stdin })) { const m = JSON.parse(line); if (m.do === 'quit') break; try { say({ ok: (await run[m.do](m)) ?? null }); } catch (e) { say({ error: e.message }); } }
await quit();
