// Focus Rocket: reports the open tabs to the program on this computer (127.0.0.1) and only while a flight is on.
const PORTS = [47811, 47812, 47813];
const KINDS = { windowTypes: ['normal', 'popup', 'panel', 'app', 'devtools'] }; // by default Chrome leaves out separate DevTools windows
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
  if (m.type === 'reload') chrome.runtime.reload(); // the program was updated and has put new files here
  if (m.type === 'show') {
    // Back to study: show the last allowed tab, or tell the program that it is closed
    try {
      const { splitViewId } = await chrome.tabs.get(m.tab);
      if (splitViewId > -1) await chrome.tabs.unsplit(splitViewId); // otherwise the tab beside it would stay on the screen
      await chrome.tabs.update(m.tab, { active: true });
    } catch { send({ type: 'gone', window: m.window }); }
  }
}

function soon() { if (watching && !timer) timer = setTimeout(() => { timer = 0; report(); }, 25); }

async function report() {
  if (!watching) return;
  const all = await chrome.windows.getAll({ populate: true, ...KINDS });
  const brief = t => ({ tab: t.id, url: t.url || t.pendingUrl || '', title: t.title || '' });
  // Chrome can show two tabs side by side, and only one of them is called active
  const active = w => w.tabs.find(t => t.active) || {}, beside = w => w.tabs.filter(t => !t.active && t.splitViewId > -1 && t.splitViewId === active(w).splitViewId);
  send({
    type: 'windows',
    windows: all.map(w => ({ id: w.id, x: w.left, y: w.top, w: w.width, h: w.height, state: w.state, ...brief(active(w)), beside: beside(w).map(brief) })),
    sound: all.flatMap(w => w.tabs.filter(t => t.audible)).map(brief),
    pip,
  });
  for (const w of all) for (const t of w.tabs) if (t.active || t.id === pip?.tab || beside(w).includes(t)) askChannel(t);
}

// Whose video is it? Two independent ways: the player on the page and YouTube's official oEmbed service
async function askChannel(tab) {
  const { video, page } = videoOf(tab.url);
  if (!video || channels.has(video)) return;
  channels.set(video, null);
  // The service answers in 0.05 s and usually knows only the @name, the player needs a second but knows both names
  const known = { id: '', handle: '' };
  const tell = done => send({ type: 'channel', video, done, ...known });
  const learn = names => { if (names) { Object.assign(known, names); tell(false); } };
  await Promise.all([fromService(video).then(learn), page && fromPlayer(tab.id, video).then(learn)]);
  if (!known.id && !known.handle) channels.delete(video); // let the next report try again
  tell(true);
}

// The same addresses that the program takes for a video. The player can be asked only on www.youtube.com, the service knows them all
function videoOf(address) {
  try {
    const u = new URL(address), [, first, second] = u.pathname.split('/');
    if (!['www.youtube.com', 'youtube.com', 'm.youtube.com', 'music.youtube.com'].includes(u.hostname)) return {};
    return { video: first === 'watch' ? u.searchParams.get('v') : first === 'live' || first === 'embed' ? second : null, page: u.hostname === 'www.youtube.com' };
  } catch { return {}; }
}

const named = name => !name ? {} : name.startsWith('UC') ? { id: name } : { handle: name };

const pause = ms => new Promise(done => setTimeout(done, ms));

async function fromPlayer(tabId, video) {
  for (const end = Date.now() + 8000; Date.now() < end; await pause(100)) {
    try {
      // By default Chrome waits for the whole page before running this, and on a busy page that may take very long
      const [r] = await Promise.race([pause(1500).then(() => []), chrome.scripting.executeScript({ target: { tabId }, world: 'MAIN', injectImmediately: true, args: [video], func: wanted => {
        const p = document.getElementById('movie_player');
        if (!p?.getVideoData || p.getVideoData().video_id !== wanted) return null;
        try { const r = p.getPlayerResponse(); return r.videoDetails.videoId === wanted ? [r.videoDetails.channelId, r.microformat?.playerMicroformatRenderer?.ownerProfileUrl] : null; } catch { return null; }
      } })]);
      if (r?.result) return { ...lastPart(r.result[1]), id: r.result[0] };
    } catch { /* the page is still loading or already closed */ }
  }
  return null;
}

const lastPart = url => { try { return named(decodeURIComponent(new URL(url).pathname.split('/').pop())); } catch { return {}; } };

async function fromService(video) {
  try {
    const r = await fetch('https://www.youtube.com/oembed?format=json&url=' + encodeURIComponent('https://www.youtube.com/watch?v=' + video), { signal: AbortSignal.timeout(6000) });
    return lastPart((await r.json()).author_url);
  } catch { return null; }
}

chrome.tabs.onActivated.addListener(soon);
chrome.tabs.onUpdated.addListener((id, change) => { if (change.url || change.title || change.status || change.audible !== undefined || change.splitViewId !== undefined) soon(); });
chrome.tabs.onRemoved.addListener(id => { if (pip?.tab === id) pip = null; soon(); });
for (const e of ['onCreated', 'onRemoved', 'onFocusChanged']) chrome.windows[e].addListener(soon, KINDS);
chrome.windows.onBoundsChanged.addListener(soon);
chrome.runtime.onMessage.addListener((m, sender) => { if (m.type === 'pip') { pip = m.on ? { tab: sender.tab.id, url: sender.tab.url, title: sender.tab.title || '' } : null; soon(); } });

// Any call to the extension API resets Chrome's 30-second idle limit, so the link is restored quickly
setInterval(() => { chrome.runtime.getPlatformInfo(() => {}); connect(); }, 2000);
setInterval(() => send({ type: 'ping' }), 5000);
connect();
