// Starts Chrome in its own test profile (never the person's one) and loads our extension into it
import fs from 'node:fs'; import http from 'node:http'; import crypto from 'node:crypto'; import path from 'node:path'; import { spawn } from 'node:child_process';
export const root = path.resolve(import.meta.dirname, '../..'), sleep = ms => new Promise(r => setTimeout(r, ms));

// Several parts of the checks may run at the same time: see aside.sh
const PART = Number(process.env.FOCUS_ROCKET_PART || 0), own = PART ? '-' + PART : '';
export const PORT = 47821 + PART * 10, WEB = 48300 + PART;
export function testCopy(folder = path.join(root, '.tools', 'extension-test' + own)) {
  fs.cpSync(path.join(root, 'src', 'extension'), folder, { recursive: true }); const f = path.join(folder, 'background.js'), t = fs.readFileSync(f, 'utf8'), n = t.replace('[47811, 47812, 47813]', `[${PORT}, ${PORT + 1}, ${PORT + 2}]`);
  if (n === t) throw new Error('the ports have moved'); fs.writeFileSync(f, n); return folder;
}

// Another Chrome can be tried before the person gets it: FOCUS_ROCKET_CHROME is its chrome.exe, FOCUS_ROCKET_CHROME_ARGS are more switches for it
const EXE = process.env.FOCUS_ROCKET_CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe', MORE = (process.env.FOCUS_ROCKET_CHROME_ARGS || '').split(' ').filter(Boolean);

export class Chrome {
  constructor(args = [], name = 'main') {
    this.p = spawn(EXE, [...MORE, '--remote-debugging-pipe', '--enable-unsafe-extension-debugging', `--user-data-dir=${path.join(root, '.tools', 'chrome-test-' + name + own)}`, '--no-first-run', '--no-default-browser-check', ...(process.env.FOCUS_ROCKET_SOUND ? [] : ['--mute-audio']), '--hide-crash-restore-bubble', ...args, 'about:blank'], { stdio: ['ignore', 'ignore', 'ignore', 'pipe', 'pipe'] });
    this.n = 0; this.waiting = new Map(); let buf = Buffer.alloc(0); this.gone = new Promise(r => this.p.on('exit', r));
    this.p.stdio[4].on('data', d => { buf = Buffer.concat([buf, d]); let i; while ((i = buf.indexOf(0)) >= 0) { const m = JSON.parse(buf.subarray(0, i).toString('utf8')); buf = buf.subarray(i + 1); if (m.id) { const w = this.waiting.get(m.id); this.waiting.delete(m.id); m.error ? w.rej(new Error(m.error.message)) : w.res(m.result); } } });
    this.p.stdio[3].on('error', () => {});
  }
  call(method, params = {}, sessionId) { return new Promise((res, rej) => { const id = ++this.n; this.waiting.set(id, { res, rej }); this.p.stdio[3].write(JSON.stringify({ id, method, params, sessionId }) + '\0'); }); }
  // The tests have their own copy of the extension with other ports: it never talks to the person's program, and the person's Chrome never talks to a test.
  // Chrome keeps the old script in the profile until the extension is loaded once more
  // In a new profile YouTube first asks about cookies on a page of its own, and that page is allowed by the program: only the necessary ones are accepted beforehand
  async extension(folder = testCopy()) { if (!this.dev) { await this.call('Storage.setCookies', { cookies: [{ name: 'SOCS', value: 'CAI', domain: '.youtube.com', path: '/', secure: true, expires: Date.now() / 1000 + 86400 * 90 }] }); await this.developerMode(); this.dev = true; } const r = await this.call('Extensions.loadUnpacked', { path: folder }); await sleep(400); const old = await this.worker(r.id); await this.eval(await this.attach(old), 'setTimeout(() => chrome.runtime.reload(), 20)'); await this.worker(r.id, old); await sleep(400); return r; }
  async worker(id, not) { for (;;) { const t = (await this.call('Target.getTargets')).targetInfos.find(t => t.type === 'service_worker' && t.url.includes(id) && t.targetId !== not); if (t) return t.targetId; await sleep(50); } }
  // A person has this mode on, otherwise the extension could not be added; without it Chrome drops the extension on reload
  async developerMode() { const t = await this.open('chrome://extensions'), s = await this.attach(t); await sleep(600); await this.eval(s, 'new Promise(r => chrome.developerPrivate.updateProfileConfiguration({ inDeveloperMode: true }, r))'); await this.call('Target.closeTarget', { targetId: t }); }
  async open(url, more = {}) { return (await this.call('Target.createTarget', { url, ...more })).targetId; }
  async attach(targetId) { return (await this.call('Target.attachToTarget', { targetId, flatten: true })).sessionId; }
  async eval(s, expression) { const r = await this.call('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, userGesture: true }, s); return r.exceptionDetails ? 'EXCEPTION ' + (r.exceptionDetails.exception?.description || r.exceptionDetails.text) : r.result.value; }
  async close() { await Promise.race([this.call('Browser.close').catch(() => {}), sleep(1500)]); await Promise.race([this.gone, sleep(2000)]); }
}

// Stands in for the program: same address, same messages
export class Program {
  constructor() { this.all = []; this.listeners = new Set(); this.sock = null; }
  start(port = PORT) {
    this.http = http.createServer((q, s) => { const n = decodeURIComponent(q.url.slice(1)); s.setHeader('content-type', 'text/html; charset=utf-8'); s.end(`<title>${n}</title><h1>${n}</h1>`); });
    this.http.on('upgrade', (q, sock) => { this.path = q.url; this.origin = q.headers.origin; const a = crypto.createHash('sha1').update(q.headers['sec-websocket-key'] + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64'); sock.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${a}\r\n\r\n`); this.sock = sock; let buf = Buffer.alloc(0);
      sock.on('data', d => { buf = Buffer.concat([buf, d]); for (;;) { if (buf.length < 2) return; let len = buf[1] & 127, o = 2; if (len === 126) { if (buf.length < 4) return; len = buf.readUInt16BE(2); o = 4; } else if (len === 127) { if (buf.length < 10) return; len = Number(buf.readBigUInt64BE(2)); o = 10; } if (buf.length < o + 4 + len) return; const k = buf.subarray(o, o + 4), b = Buffer.from(buf.subarray(o + 4, o + 4 + len)); for (let i = 0; i < len; i++) b[i] ^= k[i & 3]; const op = buf[0] & 15; buf = buf.subarray(o + 4 + len); if (op === 1) { const m = JSON.parse(b.toString('utf8')); this.all.push(m); for (const l of [...this.listeners]) l(m); } } });
      const end = () => { if (this.sock === sock) this.sock = null; sock.end(); }; sock.on('end', end); sock.on('error', end); sock.on('close', end); });
    return new Promise(r => this.http.listen(port, '127.0.0.1', r));
  }
  send(o) { const b = Buffer.from(JSON.stringify(o)); this.sock.write(Buffer.concat([b.length < 126 ? Buffer.from([0x81, b.length]) : Buffer.from([0x81, 126, b.length >> 8, b.length & 255]), b])); }
  wait(test, ms = 12000) { return new Promise(res => { const l = m => { if (test(m)) { clearTimeout(t); this.listeners.delete(l); res(m); } }, t = setTimeout(() => { this.listeners.delete(l); res(null); }, ms); this.listeners.add(l); }); }
}
