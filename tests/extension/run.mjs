// node tests/extension/run.mjs : checks the real extension in the real Chrome, about 30 seconds
import { Chrome, Program, PORT, testCopy, sleep } from './chrome.mjs'; import fs from 'node:fs'; import os from 'node:os'; import path from 'node:path';
let bad = 0; const ok = (c, t) => { console.log((c ? 'ok   ' : 'FAIL ') + t); if (!c) bad++; };
const p = new Program(); await p.start(); const c = new Chrome(['--window-position=2200,300', '--window-size=1000,800']); setTimeout(async () => { console.log('FAIL timeout'); await c.close(); process.exit(1); }, 70000).unref();
const page = n => `http://127.0.0.1:${PORT}/${encodeURIComponent(n)}`, shows = (m, part) => m.type === 'windows' && m.windows.some(w => decodeURIComponent(w.url).includes(part));
try {
  let w = p.wait(m => m.type === 'hello'); const { id } = await c.extension(); const version = JSON.parse(fs.readFileSync(new URL('../../src/extension/manifest.json', import.meta.url), 'utf8')).version; ok((await w)?.version === version, 'connects and says its version ' + version); ok(id === fs.readFileSync(new URL('../../src/extension/ID.txt', import.meta.url), 'utf8').trim() && p.origin === 'chrome-extension://' + id && p.path === '/chrome', 'has the permanent id ' + id);
  const A = await c.open(page('Алгебра')); await sleep(700); ok(!p.all.some(m => m.type === 'windows'), 'sends no addresses until the program asks');
  w = p.wait(m => shows(m, 'Алгебра')); p.send({ type: 'watch', on: true }); const first = await w; ok(first && first.windows.length === 1 && first.windows[0].title === 'Алгебра' && first.windows[0].w > 900, 'after the request reports the window, its size and the tab');
  const tabA = first.windows[0].tab, win = first.windows[0].id; w = p.wait(m => shows(m, 'Чат')); const t = Date.now(); const B = await c.open(page('Чат')); ok(!!(await w), `a new tab is reported in ${Date.now() - t} ms`);
  w = p.wait(m => shows(m, 'Алгебра')); p.send({ type: 'show', window: win, tab: tabA }); ok(!!(await w), 'returns to the allowed tab on request');
  await c.call('Target.closeTarget', { targetId: A }); w = p.wait(m => m.type === 'gone'); p.send({ type: 'show', window: win, tab: tabA }); ok((await w)?.window === win, 'says when that tab is already closed');
  w = p.wait(m => m.type === 'channel' && m.done, 25000); const Y = await c.open('https://www.youtube.com/watch?v=aircAruvnKk'); const ch = await w; ok(ch && ch.video === 'aircAruvnKk' && p.all.some(m => m.type === 'channel' && !m.done && m.handle) && ch.id === 'UCYO_jab_esuFRV4b17AJtAw' && ch.handle.toLowerCase() === '@3blue1brown', 'finds the channel in both ways: ' + (ch && ch.id + ' ' + ch.handle));
  const s = await c.attach(Y); for (let i = 0; i < 40 && !(await c.eval(s, 'document.readyState === "complete" && !!document.querySelector("video")')); i++) await sleep(200); await sleep(1200);
  w = p.wait(m => m.type === 'windows' && m.pip); const r = await c.eval(s, `document.querySelector('video').requestPictureInPicture().then(() => 'open', e => String(e))`); ok(r === 'open' && (await w)?.pip.url.includes('aircAruvnKk'), 'names the tab of a picture-in-picture window (' + r + ')');
  w = p.wait(m => m.type === 'windows' && !m.pip); await c.eval(s, 'document.exitPictureInPicture()'); ok(!!(await w), 'notices when that window is closed');
  p.send({ type: 'watch', on: false }); await sleep(300); const n = p.all.filter(m => m.type === 'windows').length; await c.call('Target.activateTarget', { targetId: B }); await sleep(700); ok(p.all.filter(m => m.type === 'windows').length === n, 'falls silent after the flight'); w = p.wait(m => m.type === 'ping', 7000); ok(!!(await w), 'keeps saying it is on the line');
  // Two tabs side by side
  const [L, R] = [await c.open(page('Слева')), await c.open(page('Справа'))]; await sleep(700); const sw = await c.attach(await c.worker(id)); w = p.wait(m => m.type === 'windows' && m.windows.some(x => x.beside.length === 1)); p.send({ type: 'watch', on: true });
  await c.eval(sw, `chrome.tabs.query({}).then(t => chrome.tabs.createSplit(['Слева', 'Справа'].map(n => t.find(x => x.title === n).id)))`); const sp = (await w)?.windows.find(x => x.beside.length); ok(sp && [sp.title, sp.beside[0].title].sort().join() === 'Слева,Справа', 'reports both tabs of a split view');
  w = p.wait(m => m.type === 'windows' && m.windows.every(x => !x.beside.length) && shows(m, 'Слева')); p.send({ type: 'show', window: sp?.id, tab: [sp, ...(sp?.beside || [])].find(x => x?.title === 'Слева')?.tab }); ok(!!(await w), 'takes the split view apart on the way back to study');
  // An update: the program puts new files into the folder and asks the extension to load them
  const copy = fs.mkdtempSync(path.join(os.tmpdir(), 'focus-rocket-ext-')); testCopy(copy);
  w = p.wait(m => m.type === 'hello'); await c.extension(copy); await w; const mf = path.join(copy, 'manifest.json'); fs.writeFileSync(mf, fs.readFileSync(mf, 'utf8').replace(`"version": "${version}"`, '"version": "0.1.9"'));
  w = p.wait(m => m.type === 'hello' && m.version === '0.1.9'); p.send({ type: 'reload' }); ok(!!(await w), 'loads its new files after an update'); fs.rmSync(copy, { recursive: true });
} catch (e) { ok(false, e.message); }
await c.close(); console.log(bad ? bad + ' FAILED' : 'all passed'); process.exit(bad ? 1 : 0);
