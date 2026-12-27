// Focus Rocket: reports the open tabs to the program on this computer (127.0.0.1) and only while a flight is on.
const PORTS = [47811, 47812, 47813];
let ws = null, trying = false, watching = false, pip = null, timer = 0;
const channels = new Map(); // video id -> answer that was already sent

const send = message => { if (ws?.readyState === WebSocket.OPEN) ws.send(JSON.stringify(message)); };

function connect() {
  if (ws || trying) return;
  trying = true;
  let left = PORTS.length;
  for (const port of PORTS) {
    const s = new WebSocket(`ws://127.0.0.1:${port}/chrome`);
    let mine = false;
    s.onopen = () => {
      if (ws) { s.close(); return; }
      ws = s; mine = true; trying = false;
      send({ type: 'hello', version: chrome.runtime.getManifest().version });
    };
    s.onmessage = e => { if (mine) obey(JSON.parse(e.data)); };
    s.onclose = () => {
      if (mine) { ws = null; watching = false; channels.clear(); }
      else if (--left === 0) trying = false;
    };
  }
}

async function obey(m) {
  if (m.type === 'watch') { watching = m.on; if (watching) report(); }
  if (m.type === 'show') {
    // Back to study: show the last allowed tab, or tell the program that it is closed
    try { await chrome.tabs.update(m.tab, { active: true }); } catch { send({ type: 'gone', window: m.window }); }
  }
}

function soon() { if (watching && !timer) timer = setTimeout(() => { timer = 0; report(); }, 25); }

async function report() {
  if (!watching) return;
  const all = await chrome.windows.getAll({ populate: true });
  const brief = t => ({ tab: t.id, url: t.url || t.pendingUrl || '', title: t.title || '' });
  send({
    type: 'windows',
    windows: all.map(w => ({ id: w.id, x: w.left, y: w.top, w: w.width, h: w.height, state: w.state, ...brief(w.tabs.find(t => t.active) || {}) })),
    sound: all.flatMap(w => w.tabs.filter(t => t.audible)).map(brief),
    pip,
  });
  for (const w of all) for (const t of w.tabs) if (t.active || t.id === pip?.tab) askChannel(t);
}

// Whose video is it? Two independent ways: the player on the page and YouTube's official oEmbed service
async function askChannel(tab) {
  let video;
  try { const u = new URL(tab.url); if (u.hostname !== 'www.youtube.com' || u.pathname !== '/watch') return; video = u.searchParams.get('v'); } catch { return; }
  if (!video || channels.has(video)) return;
  channels.set(video, null);
  const page = fromPlayer(tab.id, video), service = fromService(video);
  const [id, handle] = await Promise.all([page, service]);
  const ok = !!(id || handle);
  if (!ok) channels.delete(video); // let the next report try again
  send({ type: 'channel', video, ok, id: id || '', handle: handle || '' });
}

async function fromPlayer(tabId, video) {
  for (let i = 0; i < 60; i++) {
    try {
      const [r] = await chrome.scripting.executeScript({ target: { tabId }, world: 'MAIN', args: [video], func: wanted => {
        const p = document.getElementById('movie_player');
        if (!p?.getVideoData || p.getVideoData().video_id !== wanted) return null;
        try { return p.getPlayerResponse().videoDetails.channelId; } catch { return null; }
      } });
      if (r?.result) return r.result;
    } catch { /* the page is still loading or already closed */ }
    await new Promise(done => setTimeout(done, 100));
  }
  return null;
}

async function fromService(video) {
  try {
    const r = await fetch('https://www.youtube.com/oembed?format=json&url=' + encodeURIComponent('https://www.youtube.com/watch?v=' + video), { signal: AbortSignal.timeout(6000) });
    return decodeURIComponent(new URL((await r.json()).author_url).pathname.split('/').pop());
  } catch { return null; }
}

chrome.tabs.onActivated.addListener(soon);
chrome.tabs.onUpdated.addListener((id, change) => { if (change.url || change.title || change.status || change.audible !== undefined) soon(); });
chrome.tabs.onRemoved.addListener(id => { if (pip?.tab === id) pip = null; soon(); });
for (const e of ['onCreated', 'onRemoved', 'onFocusChanged', 'onBoundsChanged']) chrome.windows[e].addListener(soon);
chrome.runtime.onMessage.addListener((m, sender) => { if (m.type === 'pip') { pip = m.on ? { tab: sender.tab.id, url: sender.tab.url, title: sender.tab.title || '' } : null; soon(); } });

// Any call to the extension API resets Chrome's 30-second idle limit, so the link is restored quickly
setInterval(() => { chrome.runtime.getPlatformInfo(() => {}); connect(); }, 2000);
setInterval(() => send({ type: 'ping' }), 5000);
connect();
