// The phone's software. It talks to the game through the phone's own address (with its secret key) and redraws
// whenever the game says something changed.
const T = new URLSearchParams(location.search).get('t') || '';
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

async function api(op, body) {
  const r = await fetch('/bridge/' + op, { method: body ? 'POST' : 'GET', headers: { 'X-Phone': T, 'Content-Type': 'application/json' }, body: body ? JSON.stringify(body) : undefined });
  if (!r.ok) throw new Error(op + ' ' + r.status);
  return r.json();
}
const media = u => u ? u : '';
let S = null;                 // the latest state from the game
let screen = 'lock', stack = [], chatId = null;

// ------------------------------------------------------------------ helpers
const AV_COLOURS = ['#7aa2ff', '#ff7aa8', '#46d39a', '#ffb45c', '#b68cff', '#5fd0e6', '#ff8f6b', '#9fd36a'];
function avColour(name) { let h = 0; for (const c of name || '') h = (h * 31 + c.charCodeAt(0)) >>> 0; return AV_COLOURS[h % AV_COLOURS.length]; }
function avatar(name, cls = '', url = null) {
  if (url) return `<div class="avatar ${cls}" style="background-image:url('${url}')"></div>`;
  const initials = (name || '?').split(/\s+/).map(w => w[0]).join('').slice(0, 2).toUpperCase();
  return `<div class="avatar ${cls}" style="background:${avColour(name)}">${esc(initials)}</div>`;
}
function ago(t) {
  const d = Date.now() / 1000 - t;
  if (d < 60) return 'now';
  if (d < 3600) return Math.floor(d / 60) + 'm';
  const dt = new Date(t * 1000), today = new Date();
  if (dt.toDateString() === today.toDateString()) return dt.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
  return dt.toLocaleDateString([], { day: 'numeric', month: 'short' });
}
function clock(t) { return new Date(t * 1000).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' }); }
function secs(s) { s = Math.max(0, Math.round(s)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); }
function sheet(html) { $('#sheetBody').innerHTML = html; $('#sheet').classList.add('show'); }
function closeSheet() { $('#sheet').classList.remove('show'); }
function toast(title, body, onClick) {
  const n = document.createElement('div');
  n.className = 'note';
  n.innerHTML = `<div style="flex:1"><b>${esc(title)}</b><span>${esc(body)}</span></div>`;
  n.onclick = () => { n.remove(); onClick && onClick(); };
  $('#toast').appendChild(n);
  setTimeout(() => n.remove(), 4500);
}
function said(r) { if (r && r.said) toast('Phone', r.said); return r; }

// ------------------------------------------------------------------ screens
function go(name, push = true) {
  if (name === screen) return;
  if (push && screen !== 'lock' && screen !== 'call') stack.push(screen);
  $$('.screen').forEach(s => s.classList.toggle('show', s.id === name));
  const leaving = screen;
  screen = name;
  if (leaving === 'camera') api('camera', { mode: 'off' }).catch(() => {});
  if (name === 'camera') openCamera();
  if (leaving === 'drone') clearInterval(drTick);
  if (name === 'drone') openDrone();
  if (name === 'streak') openStreak();
  if (name === 'gallery') drawGallery();
  if (name === 'voice') drawVoice();
  if (name === 'store') drawStore();
  if (leaving === 'appview') appLeft();
  if (name === 'appstore') drawAppStore(true);
  if (name === 'appinfo') drawAppInfo();
  draw();
}
function back() { const p = stack.pop(); go(p || 'home', false); }
function home() { stack = []; closeSheet(); go('home', false); }
$('#homebar').onclick = home;
document.addEventListener('click', e => { if (e.target.closest('[data-back]')) back(); });
$$('[data-back]').forEach(b => { if (!b.innerHTML.trim()) b.innerHTML = I.back; b.setAttribute('aria-label', 'Back'); });      // (the arrow was never drawn in them)
$('#lock').onclick = () => go('home', false);
$('#sheet').addEventListener('click', e => { if (e.target.classList.contains('grabber')) closeSheet(); });

// ------------------------------------------------------------------ apps on the home screen
const APPS = [
  ['messages', 'Messages'], ['phoneapp', 'Phone', 'phone'], ['camera', 'Camera'], ['drone', 'Drone'], ['streak', 'Streak'], ['gallery', 'Photos'],
  ['voice', 'Voice notes'], ['appstore', 'App Store'], ['profile', 'Profile'], ['music', 'Music'],
  ['house', 'Smart home'], ['shop', 'Groceries'], ['store', 'Home store'], ['wallet', 'Bank', 'bank'], ['admin', 'Room'], ['settings', 'Settings'],
];
const DOCK = ['phoneapp', 'messages', 'appstore', 'camera'];
function iconHtml(id, label, icon) {
  const key = icon || id;
  let badge = id === 'messages' && S && S.unread ? `<div class="badge">${S.unread}</div>` : '';
  if (id === 'appstore' && appStoreBadge()) badge = `<div class="badge">${appStoreBadge()}</div>`;      // updates waiting
  if (id === 'wallet' && S && S.wallet) badge = `<div class="badge money">${money(S.wallet.balance)}</div>`;   // what she has, without opening it
  return `<div class="appicon" data-app="${id}"><div class="ic" style="background:${APP_COLOURS[key]}">${I[key]}</div><div class="nm">${label}</div>${badge}</div>`;
}
function drawHome() {
  const apps = APPS.filter(a => !DOCK.includes(a[0]) && (a[0] !== 'admin' || (S && S.host && S.inRoom)));
  $('#apps').innerHTML = apps.map(a => iconHtml(...a)).join('') + appIconsHtml();      // (then the house's apps you have)
  $('#dock').innerHTML = DOCK.map(id => iconHtml(...APPS.find(a => a[0] === id))).join('');
  $$('#home [data-app]').forEach(el => el.onclick = () => go(el.dataset.app));
  $$('#home [data-open]').forEach(el => el.onclick = () => openApp(el.dataset.open));
  drawWidgets();
}
const MOOD_INFO = { day: ['Sunny', I.sun], dusk: ['Golden hour', I.sun], night: ['Starry night', I.moon], eerie: ['Something\'s off', I.moon] };
function drawWidgets() {
  if (!S) return;
  const w = S.settings.widgets || [];
  const now = new Date();
  let html = '';
  if (w.includes('clock')) html += `<div class="widget"><div class="label">${now.toLocaleDateString([], { weekday: 'long' })}</div><div class="big">${now.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })}</div><div class="sub">${now.toLocaleDateString([], { day: 'numeric', month: 'long' })}</div></div>`;
  if (w.includes('money') && S.wallet) { const t = todayMoney(); html += `<div class="widget moneyw" data-app="wallet"><div class="label">In the bank</div><div class="big">${money(S.wallet.balance)}</div><div class="sub">${t.moved ? `Today ${signed(t.inn - t.out)}` : 'Nothing moved today'}</div></div>`; }
  if (w.includes('weather')) { const m = MOOD_INFO[S.mood] || ['Indoors', I.house]; html += `<div class="widget"><div class="label">Outside</div><div style="width:64px;height:64px">${m[1]}</div><div class="sub">${m[0]}</div></div>`; }
  if (w.includes('now')) {
    const playing = S.radios.filter(r => r.station >= 0).map(r => `${r.label}: ${S.stations[r.station] || 'radio'}`);
    const tv = S.tv.web ? 'TV: a web page' : S.tv.playing ? 'TV: ' + (S.tv.status || '').replace('Playing: ', '') : null;
    const lines = [tv, ...playing].filter(Boolean);
    html += `<div class="widget wide"><div style="width:70px;height:70px;flex:none">${I.music}</div><div><div class="label">Now playing</div><div class="sub">${esc(lines[0] || 'Nothing on')}</div>${lines[1] ? `<div style="color:var(--muted);font-size:22px">${esc(lines[1])}</div>` : ''}</div></div>`;
  }
  if (w.includes('people') && S.inRoom) html += `<div class="widget wide"><div style="display:flex;gap:-10px">${S.players.slice(0, 5).map(p => avatar(p.name, 'small')).join('')}</div><div><div class="label">In the house</div><div class="sub">${S.players.length} here</div></div></div>`;
  $('#widgets').innerHTML = html;
  $$('#widgets [data-app]').forEach(el => el.onclick = () => go(el.dataset.app));
}

// ------------------------------------------------------------------ status bar, island, lock screen
function drawChrome() {
  const now = new Date();
  $('#sbTime').textContent = now.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
  $('#sbRight').innerHTML = `${S && S.settings.doNotDisturb ? `<span style="width:28px;height:28px;display:inline-block">${I.moon}</span>` : ''}<span>${S && S.inRoom ? '●●●' : '○○○'}</span><span style="width:46px;height:22px;border:2px solid currentColor;border-radius:7px;display:inline-block;position:relative"><i style="position:absolute;inset:2px;right:8px;background:currentColor;border-radius:3px"></i></span>`;
  $('#lockTime').textContent = now.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' }).replace(/\s?[AP]M/i, '');
  $('#lockDate').textContent = now.toLocaleDateString([], { weekday: 'long', day: 'numeric', month: 'long' });
  $('#lockMoney').innerHTML = S && S.wallet ? `<span class="ic">${I.bank}</span><b>${money(S.wallet.balance)}</b><span>in the bank</span>` : '';
  const island = $('#island');
  const c = S && S.call;
  if (c && c.state === 'talking' && screen !== 'call') { island.classList.add('wide'); island.innerHTML = `<span class="dot"></span><span>${esc(c.with)} · ${secs(c.seconds)}</span>`; island.onclick = () => go('call'); }
  else if (S && S.recording.voice) { island.classList.add('wide'); island.innerHTML = `<span class="dot" style="background:var(--bad);box-shadow:0 0 12px var(--bad)"></span><span>Recording ${secs(S.recording.voiceSeconds)}</span>`; }
  else { island.classList.remove('wide'); island.innerHTML = ''; island.onclick = null; }
}
let lockNotes = [];
function noteArrived(n) {
  if (n.kind === 'apps' || n.kind === 'app') appsStale();      // (the house's apps changed, or one has news: look again)
  if (n.kind === 'apps') return;
  if (S && S.settings.doNotDisturb && n.kind !== 'call') return;
  lockNotes.unshift(n); lockNotes = lockNotes.slice(0, 4);
  $('#lockNotes').innerHTML = lockNotes.map(x => `<div class="note">${avatar(x.title, 'small')}<div style="flex:1"><b>${esc(x.title)}</b><span>${esc(x.body)}</span></div></div>`).join('');
  if (screen !== 'lock' && !(screen === 'chat' && n.thread === chatId) && !(screen === 'appview' && n.app === openAppId)) toast(n.title, n.body, () => n.thread ? openChat(n.thread) : n.app ? openApp(n.app) : null);
}

// ------------------------------------------------------------------ theme and wallpaper
function applyLook() {
  const st = S.settings;
  $('#phone').dataset.theme = st.theme || 'sleek';
  const wp = st.wallpaper || 'aurora';
  const wall = $('#wall');
  if (WALLPAPERS[wp]) { wall.style.background = WALLPAPERS[wp]; wall.style.backgroundImage = ''; }
  else { wall.style.background = ''; wall.style.backgroundImage = `url('/media/${encodeURIComponent(wp)}?t=${T}')`; wall.style.backgroundSize = 'cover'; wall.style.backgroundPosition = 'center'; }
  readBehind(wp, st.theme || 'sleek');
}

// The lock screen's clock is dark on a light wallpaper and light on a dark one: what is behind it (and only there) is
// drawn small, with the shade the theme lays over it, and its brightness measured.
let behindFor = '';
function readBehind(wp, theme) {
  const key = wp + '|' + theme;
  if (behindFor === key) return;
  behindFor = key;
  const W = 72, H = Math.max(72, Math.round(72 * innerHeight / Math.max(1, innerWidth)));
  const img = new Image();
  img.onload = () => {
    if (behindFor !== key) return;
    const c = document.createElement('canvas'); c.width = W; c.height = H;
    const g = c.getContext('2d', { willReadFrequently: true });
    const k = Math.max(W / img.width, H / img.height), w = img.width * k, h = img.height * k;      // (as 'cover' lays it out)
    g.fillStyle = getComputedStyle($('#phone')).backgroundColor; g.fillRect(0, 0, W, H);
    g.drawImage(img, (W - w) / 2, (H - h) / 2, w, h);
    const top = Math.round(H * 150 / innerHeight), tall = Math.max(4, Math.round(H * 250 / innerHeight));
    const d = g.getImageData(Math.round(W * .14), top, Math.round(W * .72), tall).data;
    let sum = 0;
    const lin = v => { v /= 255; return v <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4; };
    for (let i = 0; i < d.length; i += 4) sum += .2126 * lin(d[i]) + .7152 * lin(d[i + 1]) + .0722 * lin(d[i + 2]);
    let light = sum / (d.length / 4);
    if (theme !== 'light' && theme !== 'cute') light *= .82;      // (the other themes shade the top of the wallpaper)
    // whichever of near-black and white stands out more against it
    $('#phone').dataset.behind = (light + .05) / .06 > 1.05 / (light + .05) ? 'light' : 'dark';
  };
  img.onerror = () => { if (behindFor === key) behindFor = ''; };
  img.src = WALLPAPERS[wp]
    ? 'data:image/svg+xml,' + encodeURIComponent(`<svg xmlns="http://www.w3.org/2000/svg" width="${W * 4}" height="${H * 4}"><foreignObject width="100%" height="100%"><div xmlns="http://www.w3.org/1999/xhtml" style="width:${W * 4}px;height:${H * 4}px;background:${WALLPAPERS[wp].replace(/"/g, "'")}"></div></foreignObject></svg>`)
    : `/media/${encodeURIComponent(wp)}?t=${T}`;
}

// ------------------------------------------------------------------ messages
function drawThreads() {
  if (!S) return;
  $('#newMsg').innerHTML = I.compose; $('#newGroup').innerHTML = I.group;
  if (!S.threads.length) { $('#threads').innerHTML = `<div class="empty">No messages yet.<br>Tap ✎ to text someone in the house.</div>`; return; }
  $('#threads').innerHTML = S.threads.map(t => {
    const l = t.last;
    const preview = t.typing.length ? '<i>typing…</i>' : !l ? '' : esc((t.group && l.from !== S.me ? l.from + ': ' : l.from === S.me ? 'You: ' : '') + (l.kind === 'text' || l.kind === 'system' ? l.text : l.kind === 'photo' ? '📷 Photo' : l.kind === 'video' ? '🎬 Video' : '🎤 Voice note'));
    return `<div class="row" data-thread="${esc(t.id)}">${t.group ? `<div class="avatar" style="background:var(--accent-2)">${I.group}</div>` : avatar(t.title)}<div class="meta"><b>${esc(t.title)}</b><span>${preview}</span></div><div class="side">${l ? ago(l.time) : ''}${t.unread ? `<br><span class="unread">${t.unread}</span>` : ''}</div></div>`;
  }).join('');
  $$('#threads [data-thread]').forEach(el => el.onclick = () => openChat(el.dataset.thread));
}
$('#newMsg').onclick = () => {
  const others = (S.players || []).filter(p => !p.me);
  sheet(`<h3>New message</h3>${others.length ? others.map(p => `<div class="row" data-to="${esc(p.name)}">${avatar(p.name)}<div class="meta"><b>${esc(p.name)}</b><span>${p.host ? 'Host' : 'In the house'}</span></div></div>`).join('') : '<div class="empty">Nobody else is in the house right now.</div>'}`);
  $$('#sheet [data-to]').forEach(el => el.onclick = () => { closeSheet(); openChat(el.dataset.to); });
};
$('#newGroup').onclick = () => {
  const others = (S.players || []).filter(p => !p.me);
  sheet(`<h3>New group</h3><input class="field" id="gTitle" placeholder="Group name"><div class="section">Who's in it</div>${others.map(p => `<label class="row"><input type="checkbox" value="${esc(p.name)}" style="width:34px;height:34px">${avatar(p.name, 'small')}<div class="meta"><b>${esc(p.name)}</b></div></label>`).join('') || '<div class="empty">Nobody else is here.</div>'}<div style="padding-top:16px"><button class="pill accent" id="gMake">Make the group</button></div>`);
  $('#gMake').onclick = async () => {
    const members = $$('#sheet input[type=checkbox]:checked').map(x => x.value);
    if (!members.length) return toast('New group', 'Pick at least one person.');
    const r = await api('group', { title: $('#gTitle').value, members });
    closeSheet(); openChat(r.id);
  };
};

let chatData = null, recordingVoice = false;
async function openChat(id) {
  chatId = id;
  if (screen !== 'chat') go('chat');
  await drawChat(true);
  api('read', { thread: id }).catch(() => {});
}
async function drawChat(scroll) {
  if (!chatId) return;
  const sc = $('#chatScroll');
  const atBottom = sc.scrollHeight - sc.scrollTop - sc.clientHeight < 80;
  chatData = await api('thread?id=' + encodeURIComponent(chatId));
  const t = chatData;
  t.typing = t.typing || []; t.messages = t.messages || []; t.members = t.members || [];
  $('#chatWho').innerHTML = `${t.group ? `<div class="avatar small" style="background:var(--accent-2)">${I.group}</div>` : avatar(t.title, 'small')}<div><b>${esc(t.title)}</b><span>${t.typing.length ? 'typing…' : t.group ? t.members.length + ' people' : (S.players.some(p => p.name === t.id) ? 'in the house' : 'away')}</span></div>`;
  $('#chatCall').innerHTML = I.phone; $('#chatVideo').innerHTML = I.video; $('#chatPay').innerHTML = I.bank;
  $('#chatCall').style.visibility = $('#chatVideo').style.visibility = t.group ? 'hidden' : 'visible';
  // send them money (anyone the bank knows)
  const payee = !t.group && S.wallet && (S.wallet.people || []).find(p => p.name === t.id);
  $('#chatPay').style.display = payee ? '' : 'none';
  $('#chatPay').onclick = () => sendMoney(t.id);
  $('#chatCall').onclick = () => call(t.id, false);
  $('#chatVideo').onclick = () => call(t.id, true);
  let html = '', lastDay = '', lastFrom = '';
  for (const m of t.messages) {
    const day = new Date(m.time * 1000).toDateString();
    if (day !== lastDay) { html += `<div class="day">${new Date(m.time * 1000).toLocaleDateString([], { weekday: 'long', day: 'numeric', month: 'short' })} · ${clock(m.time)}</div>`; lastDay = day; lastFrom = ''; }
    if (m.kind === 'system') { html += `<div class="day">${esc(m.text)}</div>`; continue; }
    let body;
    if (m.kind === 'photo') body = `<div class="bubble media"><img src="${media(m.url)}" loading="lazy">${m.text ? `<div class="cap bubble">${esc(m.text)}</div>` : ''}</div>`;
    else if (m.kind === 'video') body = `<div class="bubble media"><video src="${media(m.url)}" controls preload="metadata"></video></div>`;
    else if (m.kind === 'voice') body = `<div class="bubble"><div class="voice" data-audio="${media(m.url)}"><button class="iconbtn" style="width:54px;height:54px">${I.play}</button><div class="wave">${Array.from({ length: 22 }, (_, i) => `<i style="height:${18 + Math.abs(Math.sin(i * 1.7 + m.time)) * 80}%"></i>`).join('')}</div><span>${secs(m.seconds)}</span></div></div>`;
    else body = `<div class="bubble">${esc(m.text).replace(/\n/g, '<br>')}</div>`;
    const reacts = Object.entries(m.reactions || {});
    html += `<div class="msg ${m.mine ? 'me' : ''}" data-id="${m.id}">${t.group && !m.mine && m.from !== lastFrom ? `<div class="from">${esc(m.from)}</div>` : ''}<div class="react-bar">${['❤️', '😂', '😮', '😢', '🔥', '👍'].map(e => `<button data-react="${e}">${e}</button>`).join('')}</div>${body}${reacts.length ? `<div class="reacts">${[...new Set(reacts.map(r => r[1]))].join('')}${reacts.length > 1 ? ' ' + reacts.length : ''}</div>` : ''}</div>`;
    lastFrom = m.from;
  }
  const last = t.messages[t.messages.length - 1];
  if (last && last.mine && t.seen && t.seen >= last.time) html += `<div class="seen">Seen</div>`;
  if (t.typing.length) html += `<div class="typing"><i></i><i></i><i></i></div>`;
  $('#msgs').innerHTML = html || `<div class="empty">Say hello 👋</div>`;
  $$('#msgs [data-react]').forEach(b => b.onclick = e => { const id = b.closest('.msg').dataset.id; api('react', { id, emoji: b.dataset.react }).then(() => drawChat()); });
  $$('#msgs [data-audio]').forEach(v => v.querySelector('button').onclick = () => playAudio(v));
  if (scroll || atBottom) stickToBottom = true;
  drawComposer();
  if (stickToBottom) sc.scrollTop = sc.scrollHeight;
}
// the chat stays at its newest message while things around it change size (the typing box appearing, photos
// loading, the screen sliding in), until you scroll up yourself; back at the bottom, it sticks again
let stickToBottom = true;
(() => {
  const sc = $('#chatScroll');
  const pin = () => { if (stickToBottom) sc.scrollTop = sc.scrollHeight; };
  const ro = new ResizeObserver(pin);
  ro.observe(sc); ro.observe($('#msgs'));
  sc.addEventListener('load', pin, true);               // a photo finishing loading
  sc.addEventListener('loadedmetadata', pin, true);     // a video learning its size
  sc.addEventListener('scroll', () => { stickToBottom = sc.scrollHeight - sc.scrollTop - sc.clientHeight < 40; });
})();
let playing = null;
function playAudio(el) {
  if (playing) { playing.a.pause(); playing.btn.innerHTML = I.play; if (playing.el === el) { playing = null; return; } }
  const a = new Audio(el.dataset.audio), btn = el.querySelector('button');
  a.play(); btn.innerHTML = I.pause;
  a.onended = () => { btn.innerHTML = I.play; playing = null; };
  playing = { a, btn, el };
}
function drawComposer() {
  const c = $('#composer');
  if (recordingVoice) {
    c.innerHTML = `<button class="iconbtn" id="vCancel" aria-label="Throw away the voice note">${I.trash}</button><div class="recording"><i></i><span id="vTime">${secs(S.recording.voiceSeconds)}</span> Recording</div><button class="iconbtn accent" id="vSend" aria-label="Send the voice note">${I.send}</button>`;
    $('#vCancel').onclick = async () => { recordingVoice = false; await api('voicecancel', {}); drawComposer(); };
    $('#vSend').onclick = async () => { recordingVoice = false; const r = await api('voicestop', {}); if (r.file) await api('sendmedia', { thread: chatId, file: r.file }); drawChat(true); };
    return;
  }
  if (c.querySelector('textarea')) return;      // keep what's being typed
  c.innerHTML = `<button class="iconbtn" id="cAttach" aria-label="Send a photo or video">${I.attach}</button><textarea class="field" id="cText" placeholder="Message" aria-label="Message" rows="1"></textarea><button class="iconbtn" id="cMic" aria-label="Record a voice note">${I.mic}</button><button class="iconbtn accent" id="cSend" aria-label="Send">${I.send}</button>`;
  const ta = $('#cText');
  let lastTyping = 0;
  ta.oninput = () => { ta.style.height = 'auto'; ta.style.height = Math.min(200, ta.scrollHeight) + 'px'; if (Date.now() - lastTyping > 2500) { lastTyping = Date.now(); api('typing', { thread: chatId }).catch(() => {}); } };
  ta.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send(); } };
  $('#cSend').onclick = send;
  $('#cMic').onclick = async () => { recordingVoice = true; await api('voicestart', {}); drawComposer(); };
  $('#cAttach').onclick = () => pickMedia(async files => { for (const f of files) await api('sendmedia', { thread: chatId, file: f }); drawChat(true); }, 'Send');
}
async function send() {
  const ta = $('#cText');
  const text = ta.value.trim();
  if (!text) return;
  ta.value = ''; ta.style.height = '';
  await api('send', { thread: chatId, text });
  drawChat(true);
}

// a sheet to pick photos/videos/voice notes from the phone
async function pickMedia(done, verb = 'Choose', kinds = null) {
  const g = (await api('gallery')).filter(x => !kinds || kinds.includes(x.kind));
  const chosen = new Set();
  sheet(`<h3>${verb}</h3><div class="grid" style="padding:0">${g.map(x => tile(x)).join('') || '<div class="empty">Nothing on your phone yet.</div>'}</div><div style="padding-top:16px"><button class="pill accent" id="pmDone">${verb}</button></div>`);
  $$('#sheet .tile').forEach(el => el.onclick = () => { el.classList.toggle('sel'); el.classList.contains('sel') ? chosen.add(el.dataset.file) : chosen.delete(el.dataset.file); });
  $('#pmDone').onclick = () => { closeSheet(); if (chosen.size) done([...chosen]); };
}
function tile(x) {
  const url = `/media/${encodeURIComponent(x.file)}?t=${T}`;
  const bg = x.kind === 'photo' ? `background-image:url('${url}')` : x.kind === 'voice' ? 'background:linear-gradient(145deg,#ff6b81,#e2344f)' : 'background:#222';
  const inner = x.kind === 'video' ? `<video src="${url}#t=0.5" muted preload="metadata" style="width:100%;height:100%;object-fit:cover"></video>` : x.kind === 'voice' ? `<div style="display:grid;place-items:center;height:100%;color:#fff"><div style="width:60px;height:60px">${I.mic}</div></div>` : '';
  return `<div class="tile" data-file="${esc(x.file)}" style="${bg}">${inner}${x.favourite ? '<span class="fav">💛</span>' : ''}${x.kind !== 'photo' ? `<span class="kind">${x.kind === 'video' ? '▶ ' : ''}${secs(x.seconds)}</span>` : ''}</div>`;
}

// ------------------------------------------------------------------ phone and calls
function drawPeople() {
  if (!S) return;
  const others = S.players.filter(p => !p.me);
  let html = `<div class="section">In the house</div>`;
  html += others.length ? others.map(p => `<div class="row">${avatar(p.name)}<div class="meta"><b>${esc(p.name)}</b><span>${p.host ? 'Host' : ''}${p.phone ? ' · has their phone out' : ''}</span></div><button class="iconbtn" data-call="${esc(p.name)}">${I.phone}</button><button class="iconbtn" data-vcall="${esc(p.name)}">${I.video}</button></div>`).join('') : `<div class="empty">Nobody else is here to call.</div>`;
  if (S.callLog.length) {
    html += `<div class="section">Recent</div>` + S.callLog.map(l => { const [t, who, how, s] = l.split('|'); return `<div class="row"><div style="width:44px;height:44px;color:${how === 'missed' ? 'var(--bad)' : 'var(--muted)'}">${I.phone}</div><div class="meta"><b style="color:${how === 'missed' ? 'var(--bad)' : ''}">${esc(who)}</b><span>${how === 'missed' ? 'Missed' : how === 'in' ? 'Incoming' : how === 'out' ? 'Outgoing' : 'Call'}${+s ? ' · ' + secs(+s) : ''}</span></div><div class="side">${ago(+t)}</div></div>`; }).join('');
  }
  $('#people').innerHTML = html;
  $$('#people [data-call]').forEach(b => b.onclick = () => call(b.dataset.call, false));
  $$('#people [data-vcall]').forEach(b => b.onclick = () => call(b.dataset.vcall, true));
}
async function call(name, video) {
  callShown = 'starting';
  said(await api('call', { person: name, video }));
  go('call');
  await refresh();
  if (S.call.state === 'idle') { callShown = 'idle'; if (screen === 'call') back(); }
}
let callShown = 'idle';
// a video call's pictures: the newest one each, about eight a second, while the call screen has somewhere to put them
let callVideoRunning = false;
async function callVideo() {
  if (callVideoRunning) return;
  callVideoRunning = true;
  try {
    while (S && S.call.state === 'talking' && (S.call.theirVideo || S.call.video)) {
      for (const [sel, url] of [['#call img.video', '/remote.jpg'], ['#call img.self', '/preview.jpg']]) {
        const img = $(sel);
        if (!img) continue;
        try {
          const r = await fetch(`${url}?t=${T}&n=${Date.now()}`, { cache: 'no-store' });
          if (r.status !== 200) continue;
          const u = URL.createObjectURL(await r.blob());
          const old = img.dataset.u;
          img.src = u; img.dataset.u = u;
          if (old) setTimeout(() => URL.revokeObjectURL(old), 1000);
        } catch (e) { /* the game is busy: the next one */ }
      }
      await new Promise(r => setTimeout(r, 110));
    }
  } finally { callVideoRunning = false; }
}
function drawCall() {
  const c = S.call, el = $('#call');
  // close the call screen only when a call that was showing has ended (not while the phone is still starting one)
  if (c.state === 'idle') { if (screen === 'call' && callShown !== 'idle' && callShown !== 'starting') back(); if (callShown !== 'starting') callShown = 'idle'; return; }
  if (callShown === 'idle' && screen !== 'call') go('call');      // a call has just begun, either way: show it
  el.classList.toggle('ringing', c.state !== 'talking');
  const what = c.state === 'ringing-in' ? (c.theirVideo ? 'Video call…' : 'Calling you…') : c.state === 'ringing-out' ? 'Ringing…' : secs(c.seconds);
  const sig = c.state + c.video + c.theirVideo + c.muted + c.rear;
  if (callShown === sig) { const w = $('#call .what'); if (w) w.textContent = what; return; }
  callShown = sig;
  // the pictures come one at a time (callVideo), never as a stream that holds a connection open
  const remote = c.state === 'talking' && c.theirVideo ? `<img class="video" alt="">` : '';
  const self = c.state === 'talking' && c.video ? `<img class="self" alt="">` : '';
  if (remote || self) callVideo();
  let controls;
  if (c.state === 'ringing-in') controls = `<div></div><div></div><div></div><div><button class="round red" id="cDecline">${I.hangup}</button><div class="round-label">Decline</div></div><div></div><div><button class="round green" id="cAnswer">${I.phone}</button><div class="round-label">Answer</div></div>`;
  else controls = `<div><button class="round ${c.muted ? 'on' : ''}" id="cMute">${I.mute}</button><div class="round-label">Mute</div></div><div><button class="round ${c.video ? 'on' : ''}" id="cVid">${I.video}</button><div class="round-label">Video</div></div><div><button class="round" id="cMsg">${I.messages}</button><div class="round-label">Message</div></div>${c.video ? `<div><button class="round ${c.rear ? 'on' : ''}" id="cFlip">${I.flip}</button><div class="round-label">Flip</div></div>` : '<div></div>'}<div><button class="round red" id="cEnd">${I.hangup}</button><div class="round-label">End</div></div><div></div>`;
  el.innerHTML = `${remote}${self}<div style="display:flex;flex-direction:column;align-items:center">${avatar(c.with)}<div class="name">${esc(c.with)}</div><div class="what">${what}</div></div><div class="controls">${controls}</div>`;
  const on = (id, f) => { const b = $('#' + id); if (b) b.onclick = f; };
  on('cAnswer', () => api('answer', {})); on('cDecline', () => api('decline', {})); on('cEnd', () => api('hangup', {}));
  on('cMute', () => api('mute', { on: !c.muted })); on('cFlip', () => api('callflip', { rear: !c.rear })); on('cVid', () => api('callvideo', { on: !c.video }));
  on('cMsg', () => openChat(c.with));
}

// ------------------------------------------------------------------ the streak behind me in flying shoes
let sk = null, skAt = 0, skList = [], skSave = 0, skFind = '';
function skRead(code) { const p = code.split('|'); return { cols: p[0].split(',').map(c => '#' + c), along: p[1] === 'along', emo: [...new Intl.Segmenter('en', { granularity: 'grapheme' }).segment(p[2] || '')].map(x => x.segment), width: +p[3], secs: +p[4], many: +p[5] }; }
const skCode = () => [sk.cols.map(c => c.slice(1)).join(','), sk.along ? 'along' : 'side', sk.emo.join(''), sk.width, sk.secs, sk.many].join('|');
function skPut() { clearTimeout(skSave); skSave = setTimeout(() => api('streak', { look: skCode() }).catch(() => {}), 220); }
async function openStreak() {
  const r = await api('streak', {}); sk = skRead(r.look); skAt = 0; skFind = '';
  $('#skSay').textContent = r.flying ? 'You are flying: look behind you while you change it.' : r.wearing ? 'This is what follows you when you fly.' : 'This follows you when you fly in flying shoes. The Home store has them.';
  skList = (await api('emojis', { find: '' })).list; drawStreak(); requestAnimationFrame(skPaint);
}
function skHsl(x, y) { const l = y < .5 ? 97 - y * 2 * 42 : 55 - (y - .5) * 2 * 47; const a = document.createElement('canvas').getContext('2d'); a.fillStyle = `hsl(${x * 360} 92% ${l}%)`; return a.fillStyle; }
function drawStreak() {
  if (!sk) return;
  $('#skBody').innerHTML = `<div class="section">Colours</div><div class="skcols">${sk.cols.map((c, i) => `<button data-col="${i}" class="${i === skAt ? 'on' : ''}" style="background:${c}" aria-label="Colour ${i + 1}"></button>`).join('')}${sk.cols.length < 7 ? `<button id="skAdd" aria-label="Another colour">${I.plus}</button>` : ''}</div>
    <canvas id="skField" width="640" height="250" role="img" aria-label="Every colour: press or drag to choose"></canvas>
    ${sk.cols.length > 1 ? `<div class="pills"><button class="pill ${sk.along ? '' : 'accent'}" data-way="side">Stripes</button><button class="pill ${sk.along ? 'accent' : ''}" data-way="along">Running into each other</button><button class="pill" id="skLess">Take this colour out</button></div>` : ''}
    <div class="section">On it</div><input class="field" id="skFind" placeholder="Search for any emoji: heart, star, fish…" value="${esc(skFind)}"><div class="skemo" id="skEmo"></div>
    <div class="section">Shape</div>
    <div class="skrow"><span>Width</span><input type="range" class="slider" data-k="width" min="0.2" max="1.6" step="0.05" value="${sk.width}" aria-label="Width"></div>
    <div class="skrow"><span>Stays for</span><input type="range" class="slider" data-k="secs" min="0.8" max="5" step="0.1" value="${sk.secs}" aria-label="How long it stays"></div>
    <div class="skrow"><span>How many emoji</span><input type="range" class="slider" data-k="many" min="0.3" max="3" step="0.1" value="${sk.many}" aria-label="How many emoji"></div><div style="height:90px"></div>`;
  $$('[data-col]').forEach(b => b.onclick = () => { skAt = +b.dataset.col; drawStreak(); });
  if ($('#skAdd')) $('#skAdd').onclick = () => { sk.cols.push(skHsl((skAt * .17 + sk.cols.length * .23) % 1, .45)); skAt = sk.cols.length - 1; skPut(); drawStreak(); };
  $$('[data-way]').forEach(b => b.onclick = () => { sk.along = b.dataset.way === 'along'; skPut(); drawStreak(); });
  if ($('#skLess')) $('#skLess').onclick = () => { sk.cols.splice(skAt, 1); skAt = Math.max(0, skAt - 1); skPut(); drawStreak(); };
  $$('#skBody [data-k]').forEach(b => b.oninput = () => { sk[b.dataset.k] = +b.value; skPut(); });
  const f = $('#skField'), g = f.getContext('2d');
  for (let x = 0; x < 640; x += 4) for (let y = 0; y < 250; y += 5) { const v = y / 250, l = v < .5 ? 97 - v * 84 : 55 - (v - .5) * 94; g.fillStyle = `hsl(${x / 640 * 360} 92% ${l}%)`; g.fillRect(x, y, 4, 5); }
  const pick = e => { const r = f.getBoundingClientRect(); sk.cols[skAt] = skHsl(Math.min(.999, Math.max(0, (e.clientX - r.left) / r.width)), Math.min(1, Math.max(0, (e.clientY - r.top) / r.height))); const b = $(`[data-col="${skAt}"]`); if (b) b.style.background = sk.cols[skAt]; skPut(); };
  f.onpointerdown = e => { f.setPointerCapture(e.pointerId); pick(e); f.onpointermove = pick; }; f.onpointerup = f.onpointercancel = () => f.onpointermove = null;
  let wait = 0; $('#skFind').oninput = e => { skFind = e.target.value; clearTimeout(wait); wait = setTimeout(async () => { skList = (await api('emojis', { find: skFind })).list; skEmojis(); }, 180); };
  skEmojis();
}
function skEmojis() {
  const on = new Set(sk.emo), shown = [...sk.emo.map(e => ({ e, n: 'on your streak' })), ...skList.filter(x => !on.has(x.e))];
  $('#skEmo').innerHTML = shown.map(x => `<button data-e="${esc(x.e)}" class="${on.has(x.e) ? 'on' : ''}" aria-label="${esc(x.n)}" aria-pressed="${on.has(x.e)}">${x.e}</button>`).join('') || '<p style="grid-column:1/-1;font-size:24px">Nothing by that name.</p>';
  $$('#skEmo [data-e]').forEach(b => b.onclick = () => { const e = b.dataset.e; if (on.has(e)) sk.emo = sk.emo.filter(x => x !== e); else { sk.emo.push(e); if (sk.emo.length > 6) sk.emo.shift(); } skPut(); skEmojis(); });
}
function skPaint(now) {
  if (screen !== 'streak' || !sk) return;
  const c = $('#skSky'), g = c.getContext('2d'), W = c.width, H = c.height, t = now / 1000, sky = g.createLinearGradient(0, 0, 0, H);
  sky.addColorStop(0, '#7fb0ea'); sky.addColorStop(.75, '#ffd9cf'); sky.addColorStop(1, '#ffeed6'); g.fillStyle = sky; g.fillRect(0, 0, W, H);
  const at = u => [W * (.9 - u * 1.02), H * .42 + Math.sin(u * 5.2 - t * 1.3) * H * .2 * (.15 + u)], n = 60, wide = 26 + sk.width * 52, len = Math.min(1, .3 + sk.secs / 4.2), k = sk.along ? 1 : sk.cols.length;
  g.lineCap = 'butt';
  for (let s = 0; s < k; s++) for (let i = 0; i < n; i++) {
    const u = i / n * len, v = (i + 1.6) / n * len, a = at(u), b = at(v), dx = b[0] - a[0], dy = b[1] - a[1], l = Math.hypot(dx, dy), w = wide * (.35 + .65 * Math.min(1, i / 8)) * (1 - .6 * (i / n) ** 2), o = (-.5 + (s + .5) / k) * w;
    g.strokeStyle = sk.along ? sk.cols[Math.floor(i / n * 6 + t * 2) % sk.cols.length] : sk.cols[s]; g.globalAlpha = Math.min(1, 2.2 * (1 - i / n)) * .95; g.lineWidth = w / k + .6;
    g.beginPath(); g.moveTo(a[0] - dy / l * o, a[1] + dx / l * o); g.lineTo(b[0] - dy / l * o, b[1] + dx / l * o); g.stroke();
  }
  g.textAlign = 'center'; g.textBaseline = 'middle'; const m = Math.round(9 * sk.many);
  if (sk.emo.length) for (let i = 0; i < m; i++) {
    const u = ((i / m + t * .16) % 1) * len, p = at(u), big = wide * (.5 + .25 * ((i * 7) % 5) / 5);
    g.globalAlpha = Math.min(1, 2.5 * (1 - u / len)); g.save(); g.translate(p[0], p[1] + (((i * 13) % 7) / 7 - .5) * wide * .7); g.rotate(Math.sin(t + i) * .4); g.font = `${big}px "Segoe UI Emoji", sans-serif`; g.fillStyle = '#000'; g.fillText(sk.emo[i % sk.emo.length], 0, 0); g.restore();
  }
  g.globalAlpha = 1; requestAnimationFrame(skPaint);
}

// ------------------------------------------------------------------ the camera drone
let drTick = 0, drFollow = false, drPic = false, drWas = '';
function openDrone() {
  drPic = false; drWas = ''; drawDrone();
  clearInterval(drTick);
  drTick = setInterval(async () => { if (screen !== 'drone' || !S) return; S.drone = await api('dronenow').catch(() => S.drone); drawDrone(); }, 500);
}
async function droneDo(act, what) {
  const r = await api('drone', { act, what: what === undefined ? '' : String(what) });
  if (r && r.drone) S.drone = r.drone;
  drWas = ''; drawDrone();
  if (r && r.said) toast('Drone', r.said[0].toUpperCase() + r.said.slice(1));
}
function drawDrone() {
  const d = (S && S.drone) || { up: false }, rec = S && S.recording.video, live = S && S.tv.playing;
  const img = $('#drImg');
  if (d.up !== drPic || !img.getAttribute('src')) { drPic = d.up; img.hidden = !d.up; if (d.up) img.src = `/preview.mjpg?t=${T}&n=${Date.now()}`; else img.removeAttribute('src'); }
  const doing = { flying: d.sport ? 'Sport' : 'Steady', returning: 'Coming back', following: 'Following ' + (d.follows || 'you'), landing: 'Landing', crashed: 'Crashed!' }[d.doing] || '';
  $('#drSay').textContent = d.up ? `${doing} · ${d.height} m up · ${d.away} m away` : '';
  const now = JSON.stringify([d.up, d.doing, d.sport, d.steer, d.follows, rec, live, drFollow, S && S.players.length]);      // (the buttons are only made again when one of them changes: a press must not land on nothing)
  if (now === drWas) return;
  drWas = now;
  $('#drView .rest')?.remove();
  if (!d.up) $('#drView').insertAdjacentHTML('beforeend', `<div class="rest">${I.drone}<div>Your camera drone flies from here. It stops before walls, comes back when you call it, and its photos and films go to your Photos.</div></div>`);
  $('#drKeys').innerHTML = !d.up ? '' : !d.steer ? 'It hovers. Take the sticks to fly it.' : d.sport ? 'Sport: best with the full picture. Mouse tips and rolls it, W and S are power, A and D turn.' : 'W A S D fly it · Space up, Ctrl down · Shift faster · hold the right mouse button to turn and tilt';
  const b = (act, label, on, what) => `<button data-act="${act}" data-what="${esc(what === undefined ? '' : String(what))}" class="${on ? 'on' : ''}">${label}</button>`;
  let html = '';
  if (!d.up) html = '<button class="go" data-act="launch" data-what="">Send it up</button>';
  else if (drFollow) {
    const people = (S.players || []).filter(p => !p.me).map(p => p.name);
    html = b('follow', 'Follow me', d.doing === 'following' && !d.follows, '') + people.map(n => b('follow', esc(n), d.follows === n, n)).join('') + '<button data-act="nofollow">Back</button>';
  } else html = b('steer', d.steer ? 'Let go of the sticks' : 'Take the sticks', d.steer, d.steer ? 0 : 1) + b('full', 'Fill the screen', false, 1) + b('sport', 'Sport mode', d.sport, d.sport ? 0 : 1)
    + `<button data-act="who" class="${d.doing === 'following' ? 'on' : ''}">Follow…</button>` + b('return', 'Come back', d.doing === 'returning') + b('land', 'Land here', d.doing === 'landing');
  $('#drActs').innerHTML = html;
  $$('#drActs button').forEach(x => x.onclick = () => {
    const act = x.dataset.act;
    if (act === 'who') { drFollow = true; drWas = ''; return drawDrone(); }
    if (act === 'nofollow') { drFollow = false; drWas = ''; return drawDrone(); }
    if (act === 'follow') drFollow = false;
    if (act === 'follow' && d.doing === 'following' && (d.follows || '') === x.dataset.what) return droneDo('stop');
    droneDo(act, x.dataset.what);
  });
  $('#drShoot').innerHTML = !d.up ? '' : `<button class="pillbtn ${rec ? 'on' : ''}" id="drFilm">${rec ? 'Stop' : 'Film'}</button><button class="shutter" id="drShot" aria-label="Take a photo"></button><button class="pillbtn ${live ? 'on' : ''}" id="drLive">${live ? 'Off the TV' : 'On the TV'}</button>`;
  if (!d.up) return;
  $('#drShot').onclick = async () => { const f = $('#drFlash'); f.style.opacity = .8; setTimeout(() => f.style.opacity = 0, 120); await api('photo', { selfie: false }); toast('Drone', 'In your Photos'); };
  $('#drFilm').onclick = async () => { if (S.recording.video) { await api('videostop', {}); toast('Drone', 'The film is in your Photos'); } else await api('videostart', { selfie: false }); };
  $('#drLive').onclick = async () => said(await api('live', { on: !S.tv.playing }));
}

// ------------------------------------------------------------------ camera
let camMode = 'photo', camSelfie = false;
function openCamera() {
  api('camera', { mode: camSelfie ? 'selfie' : 'rear' });
  $('#camImg').src = `/preview.mjpg?t=${T}&n=${Date.now()}`;
  drawCameraControls();
}
async function drawCameraControls() {
  $('#camModes').innerHTML = ['video', 'photo', 'live'].map(m => `<span data-mode="${m}" class="${m === camMode ? 'on' : ''}">${m.toUpperCase()}</span>`).join('');
  $$('#camModes span').forEach(s => s.onclick = () => { camMode = s.dataset.mode; drawCameraControls(); });
  const g = await api('gallery').catch(() => []);
  const last = g.find(x => x.kind === 'photo');
  const rec = S && S.recording.video;
  const live = camMode === 'live';
  $('#camShoot').innerHTML = `<div class="thumb" id="camThumb" style="${last ? `background-image:url('/media/${encodeURIComponent(last.file)}?t=${T}')` : ''}"></div><button class="shutter ${camMode !== 'photo' ? 'rec' : ''} ${rec || (live && S.tv.playing) ? 'on' : ''}" id="camShutter"></button><button class="iconbtn" id="camFlip" style="background:rgba(255,255,255,.15);color:#fff">${I.flip}</button>`;
  $('#camThumb').onclick = () => go('gallery');
  $('#camFlip').onclick = () => { camSelfie = !camSelfie; openCamera(); };
  $('#camShutter').onclick = async () => {
    if (camMode === 'photo') {
      const f = $('#camFlash'); f.style.opacity = .8; setTimeout(() => f.style.opacity = 0, 120);
      await api('photo', { selfie: camSelfie });
      drawCameraControls();
    } else if (camMode === 'video') {
      if (S.recording.video) { await api('videostop', {}); toast('Camera', 'Video saved to Photos'); }
      else await api('videostart', { selfie: camSelfie });
      setTimeout(drawCameraControls, 200);
    } else {
      said(await api('live', { on: !S.tv.playing }));
      setTimeout(drawCameraControls, 400);
    }
  };
  $('#camView .timer')?.remove();
  if (rec) $('#camView').insertAdjacentHTML('beforeend', `<div class="timer">● REC</div>`);
}

// ------------------------------------------------------------------ gallery
let selecting = false;
const picked = new Set();
async function drawGallery() {
  const g = await api('gallery');
  $('#tiles').innerHTML = g.length ? g.map(tile).join('') : `<div class="empty" style="grid-column:span 3">No photos yet. Take some with the Camera.</div>`;
  $$('#tiles .tile').forEach(el => {
    if (picked.has(el.dataset.file)) el.classList.add('sel');
    el.onclick = () => {
      if (selecting) { el.classList.toggle('sel'); el.classList.contains('sel') ? picked.add(el.dataset.file) : picked.delete(el.dataset.file); drawGalleryTools(); }
      else viewMedia(g.find(x => x.file === el.dataset.file), g);
    };
  });
  $('#selBtn').textContent = selecting ? 'Done' : 'Select';
  drawGalleryTools();
}
$('#selBtn').onclick = () => { selecting = !selecting; picked.clear(); drawGallery(); };
function drawGalleryTools() {
  const n = picked.size;
  $('#galleryTools').innerHTML = selecting && n ? `<button class="pill accent" id="gShow">${I.tv} Slideshow on TV</button><button class="pill" id="gSend">${I.send2} Send</button><button class="pill bad" id="gDel">${I.trash} Delete ${n}</button>` : '';
  if (!selecting || !n) return;
  $('#gShow').onclick = () => {
    sheet(`<h3>Slideshow on the TV</h3><div class="section">Each photo for</div><div class="pills">${[3, 5, 8, 15].map(s => `<button class="pill" data-s="${s}">${s} seconds</button>`).join('')}</div>`);
    $$('#sheet [data-s]').forEach(b => b.onclick = async () => { closeSheet(); said(await api('slideshow', { files: [...picked], seconds: +b.dataset.s })); selecting = false; picked.clear(); drawGallery(); });
  };
  $('#gSend').onclick = () => chooseThread(async id => { for (const f of picked) await api('sendmedia', { thread: id, file: f }); selecting = false; picked.clear(); toast('Sent', `${n} sent`); drawGallery(); });
  $('#gDel').onclick = () => {
    sheet(`<h3>Delete ${n} item${n > 1 ? 's' : ''}?</h3><p style="font-size:24px;color:var(--muted)">They'll be gone from this phone for good. This can't be undone.</p><div class="pills"><button class="pill bad" id="dYes">Delete ${n}</button><button class="pill" id="dNo">Cancel</button></div>`);
    $('#dNo').onclick = closeSheet;
    $('#dYes').onclick = async () => { closeSheet(); for (const f of picked) await api('deletemedia', { file: f }); selecting = false; picked.clear(); drawGallery(); };
  };
}
function chooseThread(done) {
  const people = S.players.filter(p => !p.me).map(p => ({ id: p.name, title: p.name, group: false }));
  const groups = S.threads.filter(t => t.group);
  const all = [...people, ...groups];
  sheet(`<h3>Send to</h3>${all.map(t => `<div class="row" data-t="${esc(t.id)}">${t.group ? `<div class="avatar small" style="background:var(--accent-2)">${I.group}</div>` : avatar(t.title, 'small')}<div class="meta"><b>${esc(t.title)}</b></div></div>`).join('') || '<div class="empty">Nobody to send to.</div>'}`);
  $$('#sheet [data-t]').forEach(el => el.onclick = () => { closeSheet(); done(el.dataset.t); });
}
function viewMedia(x, all) {
  const url = `/media/${encodeURIComponent(x.file)}?t=${T}`;
  const v = document.createElement('div');
  v.className = 'viewer';
  const content = x.kind === 'photo' ? `<img src="${url}">` : x.kind === 'video' ? `<video src="${url}" controls autoplay></video>` : `<audio src="${url}" controls autoplay></audio>`;
  v.innerHTML = `<div class="bar" style="color:#fff"><button class="iconbtn" id="vBack">${I.back}</button><h2 style="font-size:24px">${new Date(x.time * 1000).toLocaleString([], { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' })}${x.from && x.from !== S.me ? ' · from ' + esc(x.from) : ''}</h2><button class="iconbtn" id="vFav">${I.heart}</button></div><div class="pic">${content}</div><div class="toolbar" style="position:static;padding:20px 20px 50px">
    <button class="pill" id="vSend">${I.send2} Send</button>
    <button class="pill" id="vCast">${I.tv} TV</button>
    ${x.kind === 'photo' ? `<button class="pill" id="vPrint">${I.print} Print</button><button class="pill" id="vWall">${I.wallpaper} Wallpaper</button><button class="pill" id="vMe">${I.profile} My picture</button>` : ''}
    <button class="pill bad" id="vDel">${I.trash}</button></div>`;
  $('#gallery').appendChild(v);
  const close = () => v.remove();
  $('#vBack').onclick = close;
  $('#vFav').onclick = async () => { await api('favourite', { file: x.file }); toast('Photos', x.favourite ? 'Removed from favourites' : 'Added to favourites'); };
  $('#vSend').onclick = () => chooseThread(async id => { await api('sendmedia', { thread: id, file: x.file }); toast('Sent', 'On its way'); });
  $('#vCast').onclick = async () => said(await api('cast', { file: x.file }));
  if (x.kind === 'photo') {
    $('#vPrint').onclick = () => {
      sheet(`<h3>Print this photo</h3><p style="font-size:24px;color:var(--muted)">Look at a wall (or a free spot) and pick a frame. It goes where you're looking.</p><div class="pills">${[['frame_wall_portrait', 'Portrait frame'], ['frame_wall_landscape', 'Landscape frame'], ['frame_wall_ornate', 'Ornate frame'], ['frame_desk_small', 'Little desk frame'], ['frame_polaroid_string', 'Polaroid on a string']].map(f => `<button class="pill" data-f="${f[0]}">${f[1]}</button>`).join('')}</div>`);
      $$('#sheet [data-f]').forEach(b => b.onclick = async () => { closeSheet(); said(await api('print', { file: x.file, frame: b.dataset.f })); });
    };
    $('#vWall').onclick = async () => { await api('settings', { wallpaper: x.file }); toast('Wallpaper', 'Set'); };
    $('#vMe').onclick = async () => { await api('profile', { picture: x.file }); toast('Profile', 'Your picture is set'); };
  }
  $('#vDel').onclick = () => {
    sheet(`<h3>Delete this ${x.kind}?</h3><p style="font-size:24px;color:var(--muted)">It'll be gone from this phone for good. This can't be undone.</p><div class="pills"><button class="pill bad" id="dYes">Delete</button><button class="pill" id="dNo">Cancel</button></div>`);
    $('#dNo').onclick = closeSheet;
    $('#dYes').onclick = async () => { closeSheet(); await api('deletemedia', { file: x.file }); close(); drawGallery(); };
  };
}

// ------------------------------------------------------------------ voice notes
async function drawVoice() {
  const g = (await api('gallery')).filter(x => x.kind === 'voice');
  $('#voiceList').innerHTML = g.length ? g.map(x => `<div class="row"><div class="voice" data-audio="/media/${encodeURIComponent(x.file)}?t=${T}" style="flex:1"><button class="iconbtn">${I.play}</button><div class="meta"><b>${x.from && x.from !== S.me ? 'From ' + esc(x.from) : 'Recording'}</b><span>${ago(x.time)} · ${secs(x.seconds)}</span></div></div><button class="iconbtn" data-send="${esc(x.file)}">${I.send2}</button></div>`).join('') : `<div class="empty">Tap the red button to record a voice note.</div>`;
  $$('#voiceList [data-audio]').forEach(v => v.querySelector('button').onclick = () => playAudio(v));
  $$('#voiceList [data-send]').forEach(b => b.onclick = () => chooseThread(async id => { await api('sendmedia', { thread: id, file: b.dataset.send }); toast('Sent', 'Voice note sent'); }));
  const r = $('#voiceRec');
  r.innerHTML = S.recording.voice ? I.stop : I.mic;
  r.onclick = async () => { if (S.recording.voice) { await api('voicestop', {}); } else await api('voicestart', {}); setTimeout(drawVoice, 200); };
}

// ------------------------------------------------------------------ the house's apps (apps.js: the App Store, an app full screen)
// typing: when a text box has the cursor (here, or in an app), the game sends the keyboard to the phone
let frameTyping = false, keyboardSaid = null;
function isTextBox(el) { return !!el && (el.tagName === 'TEXTAREA' || el.isContentEditable || (el.tagName === 'INPUT' && !/^(checkbox|radio|button|submit|reset|range|file|color|image)$/i.test(el.type))); }
function tellKeyboard() {
  const el = document.activeElement;
  const on = isTextBox(el) || (!!el && el.tagName === 'IFRAME' && frameTyping);
  if (on !== keyboardSaid) { keyboardSaid = on; api('keyboard', { screen: 'phone', on }).catch(() => { keyboardSaid = null; }); }
}
document.addEventListener('focusin', tellKeyboard);
document.addEventListener('focusout', () => setTimeout(tellKeyboard, 0));
// apps ask the phone for things (only these few)
window.addEventListener('message', async e => {
  if (!S || e.origin !== S.sites) return;
  const d = e.data || {};
  if (d.kit === 'typing') { frameTyping = !!d.on; tellKeyboard(); }
  if (d.kit === 'open') appOpenPath(d.path);
  if (d.kit === 'tv') said(await api('tvweb', { url: S.sites + d.path }));
  if (d.kit === 'castvideo') said(await api('castsite', { path: d.path }));
  if (d.kit === 'pick') {
    pickMedia(async files => {
      for (const f of files) {
        const r = await fetch(`/media/${encodeURIComponent(f)}?t=${T}`);
        const blob = await r.blob();
        e.source.postMessage({ kit: 'picked', id: d.id, name: f, type: blob.type, data: await blob.arrayBuffer() }, e.origin);
      }
    }, d.verb || 'Choose', d.kinds || null);
  }
});

// ------------------------------------------------------------------ profile, music, home, room, settings
function drawProfile() {
  const p = S.profile;
  $('#profileBody').innerHTML = `<div style="display:flex;flex-direction:column;align-items:center;padding:20px 0 30px">${avatar(S.me, '', S.profileUrl).replace('class="avatar ', 'style="width:220px;height:220px;font-size:90px" class="avatar ')}<div style="font-size:46px;font-weight:700;margin-top:20px">${esc(S.me)}</div><div style="color:var(--muted);font-size:26px;margin-top:6px">${esc(p.status || 'No status')}</div></div>
  <div class="card"><div class="section" style="padding-top:0">Status</div><input class="field" id="pStatus" placeholder="What are you up to?" value="${esc(p.status)}"><div style="padding-top:14px" class="pills">${['Chilling', 'Working out 💪', 'Watching TV', 'Cooking', 'Sleepy 😴', 'Up for anything'].map(s => `<button class="pill" data-st="${esc(s)}">${s}</button>`).join('')}</div></div>
  <div class="card"><div class="pills"><button class="pill" id="pPic">${I.gallery} Choose my picture</button></div></div>`;
  $('#pStatus').onchange = () => api('profile', { status: $('#pStatus').value });
  $$('#profileBody [data-st]').forEach(b => b.onclick = () => { $('#pStatus').value = b.dataset.st; api('profile', { status: b.dataset.st }); });
  $('#pPic').onclick = () => pickMedia(f => api('profile', { picture: f[0] }), 'Use this picture', ['photo']);
}
function drawMusic() {
  if (houseBusy) return;      // a slider is being dragged
  let html = `<div class="section">Radios in the house</div>`;
  html += S.radios.length ? S.radios.map(r => `<div class="card"><div style="display:flex;align-items:center;gap:18px;margin-bottom:14px"><div style="width:56px;height:56px">${I.radio}</div><div class="meta"><b style="font-size:28px">${esc(r.label)}</b><span style="color:var(--muted);font-size:22px">${r.station >= 0 ? esc(S.stations[r.station]) : 'Off'}</span></div></div><div class="pills">${S.stations.map((s, i) => `<button class="pill ${r.station === i ? 'accent' : ''}" data-radio="${r.index}" data-st="${i}">${esc(s.replace(/ \(.*\)/, ''))}</button>`).join('')}<button class="pill" data-radio="${r.index}" data-st="-1">Off</button></div><div class="dlabel">Volume <span>${Math.round((r.volume ?? 0.6) * 100)}%</span></div><input type="range" class="slider" min="0" max="100" step="5" value="${Math.round((r.volume ?? 0.6) * 100)}" data-rvol="${r.index}" ${r.near ? '' : 'disabled'}>${r.near ? '' : '<div style="font-size:20px;color:var(--muted);margin-top:6px">Go over to this radio to turn it up or down.</div>'}</div>`).join('') : `<div class="empty">There are no radios in the house.</div>`;
  html += `<div class="section">TV</div><div class="card"><div style="font-size:24px;margin-bottom:14px">${esc(S.tv.web ? 'Showing a web page' : S.tv.playing ? S.tv.status : 'Off')}</div><div class="dlabel" style="margin-top:0">Volume <span>${Math.round((S.tv.volume ?? 0.6) * 100)}%</span></div><input type="range" class="slider" id="tvVol" min="0" max="1" step="0.05" value="${S.tv.volume ?? 0.6}" ${S.tv.near ? "" : "disabled"}>${S.tv.near ? "" : '<div style="font-size:20px;color:var(--muted);margin-top:6px">Go over to a TV to turn it up or down.</div>'}<div class="pills" style="margin-top:12px"><button class="pill bad" id="tvOff">Turn the TV off</button></div></div>`;
  $('#musicBody').innerHTML = html;
  $$('#musicBody [data-radio]').forEach(b => b.onclick = () => api('radio', { index: +b.dataset.radio, station: +b.dataset.st }));
  $$('#musicBody [data-rvol]').forEach(r => {
    let last = 0;
    const send = () => api('radiovolume', { index: +r.dataset.rvol, volume: r.value / 100 }).then(said);
    r.onpointerdown = () => { houseBusy = true; };
    r.oninput = () => { const lbl = r.previousElementSibling.querySelector('span'); if (lbl) lbl.textContent = r.value + '%'; if (Date.now() - last > 150) { last = Date.now(); send(); } };
    r.onchange = () => { houseBusy = false; send(); };
    r.onpointerup = r.onpointercancel = () => { if (houseBusy) { houseBusy = false; setTimeout(() => { if (!houseBusy && screen === 'music') drawMusic(); }, 300); } };
  });
  { const tv = $('#tvVol'); tv.onpointerdown = () => { houseBusy = true; }; tv.oninput = () => { tv.previousElementSibling.querySelector('span').textContent = Math.round(tv.value * 100) + '%'; }; tv.onchange = () => { houseBusy = false; api('tvvolume', { volume: +tv.value }).then(said); }; tv.onpointerup = tv.onpointercancel = () => { houseBusy = false; }; }
  $('#tvOff').onclick = () => api('tvstop', {});
}
// the Smart home app: the whole house first (lighting, TV, mess), then room by room (mirror balls, doors)
const DISCO_ICON = `<svg viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="2.4"><path d="M24 2v8"/><circle cx="24" cy="27" r="15"/><path d="M9 27h30M24 12v30M12 18c7 4 17 4 24 0M12 36c7-4 17-4 24 0M17 14c-3 8-3 18 0 26M31 14c3 8 3 18 0 26"/></svg>`;
const DISCO_COLOURS = ['#FF6FD8', '#FF5D73', '#FFB347', '#FFE66D', '#7CFFB2', '#6FD3FF', '#7A8CFF', '#B68CFF'];
let houseBusy = false;      // a slider is being dragged: don't redraw under the finger
function discoCard(b) {
  const off = S.host ? '' : 'disabled';
  const modes = [['white', 'White'], ['pastel', 'Pastel'], ['rainbow', 'Rainbow'], ['colour', 'One colour']];
  let h = `<div class="card disco" data-kind="disco" data-key="${esc(b.key)}">
    <div class="row" style="padding:0 0 12px;cursor:default"><div style="width:52px;height:52px">${DISCO_ICON}</div><div class="meta"><b>Disco ball</b><span>${b.on ? 'On, turning' : 'Off'}</span></div><div class="toggle ${b.on ? 'on' : ''}" data-dset="on" data-val="${b.on ? 0 : 1}" ${S.host ? '' : 'style="opacity:.5;pointer-events:none"'}></div></div>
    <div class="dlabel">Colours</div><div class="pills">${modes.map(m => `<button class="pill ${b.mode === m[0] ? 'accent' : ''}" data-dmode="${m[0]}" ${off}>${m[1]}</button>`).join('')}</div>`;
  if (b.mode === 'colour')
    h += `<div class="swatches" style="margin-top:14px">${DISCO_COLOURS.map(c => `<div class="swatch ${b.colour.toUpperCase() === c ? 'on' : ''}" style="background:${c}" data-dcolour="${c}"></div>`).join('')}<label class="swatch" style="background:conic-gradient(red,yellow,lime,cyan,blue,magenta,red);display:grid;place-items:center" title="Any colour"><input type="color" value="${esc(b.colour)}" data-dpick style="opacity:0;width:1px;height:1px" ${off}></label></div>`;
  const shapes = [['rect', '▮', 'Rectangles'], ['circle', '●', 'Circles'], ['hearts', '♥', 'Hearts'], ['starsmoons', '★☾', 'Stars & moons'], ['diamonds', '◆', 'Diamonds'], ['snowflakes', '❄', 'Snowflakes'], ['butterflies', '🦋', 'Butterflies'], ['notes', '♪♫', 'Music notes'], ['flowers', '✿', 'Flowers']];
  h += `<div class="dlabel">Shape of the lights</div><div class="pills">${shapes.map(m => `<button class="pill ${(b.shape || 'rect') === m[0] ? 'accent' : ''}" data-dshape="${m[0]}" ${off}><span style="font-size:26px">${m[1]}</span> ${m[2]}</button>`).join('')}</div>`;
  h += `<div class="dlabel">Spin <span>${b.spin <= 0.001 ? 'stopped' : Math.round(b.spin * 100) + '%'}</span></div><input type="range" class="slider" min="0" max="100" value="${Math.round(b.spin * 100)}" data-drange="spin" ${off}>
    <div class="row" style="padding:10px 0;cursor:default"><div class="meta"><b>Beams in the air</b><span>Faint shafts of light to every dot</span></div><div class="toggle ${b.beams ? 'on' : ''}" data-dset="beams" data-val="${b.beams ? 0 : 1}" ${S.host ? '' : 'style="opacity:.5;pointer-events:none"'}></div></div>
    <div class="dlabel">Dim the room <span>${b.dim <= 0.001 ? 'not at all' : Math.round(b.dim * 100) + '%'}</span></div><input type="range" class="slider" min="0" max="100" value="${Math.round(b.dim * 100)}" data-drange="dim" ${off}>
  </div>`;
  return h;
}
const SMOKE_ICON = `<svg viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="2.4"><rect x="4" y="22" width="26" height="18" rx="4"/><path d="M30 31h5"/><path d="M12 22v-5h10v5"/><path d="M37 27c3-3 7-1 7 2s-3 5-6 4M38 22c2-4 7-3 8 0"/></svg>`;
const LASER_ICON = `<svg viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="2.4"><rect x="6" y="26" width="18" height="12" rx="3"/><path d="M15 38v4M9 44h12"/><path d="M24 30L44 8M24 31l20-12M24 32l20 0"/></svg>`;
const pct = v => Math.round(v * 100) + "%";
function smokeCard(m) {
  const off = S.host ? "" : "disabled";
  const tog = (set, on) => `<div class="toggle ${on ? "on" : ""}" data-dset="${set}" data-val="${on ? 0 : 1}" ${S.host ? "" : 'style="opacity:.5;pointer-events:none"'}></div>`;
  const state = !m.on ? "Off" : m.timer ? `On, a ${Math.round(m.burst)} s burst every ${Math.round(m.every)} s` : "On, fogging";
  return `<div class="card disco" data-kind="smoke" data-key="${esc(m.key)}">
    <div class="row" style="padding:0 0 12px;cursor:default"><div style="width:52px;height:52px">${SMOKE_ICON}</div><div class="meta"><b>Smoke machine</b><span>${state}${m.hazeNow > 0.02 ? " · haze " + pct(m.hazeNow) : ""}</span></div>${tog("on", m.on)}</div>
    <div class="pills"><button class="pill" data-dpuff ${off}>Puff now</button></div>
    <div class="dlabel">Fog <span>${pct(m.output)}</span></div><input type="range" class="slider" min="10" max="100" value="${Math.round(m.output * 100)}" data-drange="output" ${off}>
    <div class="dlabel">Haze in the room <span>${m.haze <= 0.001 ? "none" : pct(m.haze)}</span></div><input type="range" class="slider" min="0" max="100" value="${Math.round(m.haze * 100)}" data-drange="haze" ${off}>
    <div style="font-size:20px;color:var(--muted);margin-top:6px">Haze makes the disco and laser beams show in the air. It clears slowly after the fog stops.</div>
    <div class="row" style="padding:10px 0;cursor:default"><div class="meta"><b>Timer</b><span>Fog in bursts instead of all the time</span></div>${tog("timer", m.timer)}</div>
    ${m.timer ? `<div class="dlabel">Every <span>${Math.round(m.every)} s</span></div><input type="range" class="slider" min="10" max="120" value="${Math.round(m.every)}" data-drange="every" data-raw ${off}>
    <div class="dlabel">Each burst <span>${Math.round(m.burst)} s</span></div><input type="range" class="slider" min="2" max="15" value="${Math.round(m.burst)}" data-drange="burst" data-raw ${off}>` : ""}
  </div>`;
}
function laserCard(l) {
  const off = S.host ? "" : "disabled";
  const patterns = [["show", "✨", "Show (all of them)"], ["fan", "◢◣", "Fans"], ["tunnel", "◎", "Tunnel"], ["wave", "〰", "Wave"], ["scan", "⟋⟍", "Scanning"], ["dots", "⁘", "Dots and lines"], ["stars", "✦", "Star field"], ["shape", "♡", "Shapes and words"]];
  const shapes = [["heart", "♥", "Heart"], ["star", "★", "Star"], ["circle", "◯", "Circle"], ["smiley", "☺", "Smiley"], ["butterfly", "🦋", "Butterfly"], ["flower", "✿", "Flower"], ["note", "♪", "Music note"], ["text", "Aa", "A word"]];
  const modes = [["rgb", "Laser RGB"], ["white", "White"], ["pastel", "Pastel"], ["rainbow", "Rainbow"], ["colour", "One colour"]];
  let h = `<div class="card disco" data-kind="laser" data-key="${esc(l.key)}">
    <div class="row" style="padding:0 0 12px;cursor:default"><div style="width:52px;height:52px">${LASER_ICON}</div><div class="meta"><b>Laser machine</b><span>${l.on ? "On" : "Off"}</span></div><div class="toggle ${l.on ? "on" : ""}" data-dset="on" data-val="${l.on ? 0 : 1}" ${S.host ? "" : 'style="opacity:.5;pointer-events:none"'}></div></div>
    <div class="dlabel">Pattern</div><div class="pills">${patterns.map(m => `<button class="pill ${l.pattern === m[0] ? "accent" : ""}" data-dpattern="${m[0]}" ${off}><span style="font-size:24px">${m[1]}</span> ${m[2]}</button>`).join("")}</div>`;
  if (l.pattern === "shape") {
    h += `<div class="dlabel">Draw</div><div class="pills">${shapes.map(m => `<button class="pill ${l.shape === m[0] ? "accent" : ""}" data-dshape="${m[0]}" ${off}><span style="font-size:24px">${m[1]}</span> ${m[2]}</button>`).join("")}</div>`;
    if (l.shape === "text") h += `<input class="field" style="margin-top:12px" maxlength="14" placeholder="A word to write" value="${esc(l.text)}" data-dtext ${off}>`;
  }
  h += `<div class="dlabel">Colours</div><div class="pills">${modes.map(m => `<button class="pill ${l.mode === m[0] ? "accent" : ""}" data-dmode="${m[0]}" ${off}>${m[1]}</button>`).join("")}</div>`;
  if (l.mode === "colour")
    h += `<div class="swatches" style="margin-top:14px">${DISCO_COLOURS.map(c => `<div class="swatch ${l.colour.toUpperCase() === c ? "on" : ""}" style="background:${c}" data-dcolour="${c}"></div>`).join("")}<label class="swatch" style="background:conic-gradient(red,yellow,lime,cyan,blue,magenta,red);display:grid;place-items:center" title="Any colour"><input type="color" value="${esc(l.colour)}" data-dpick style="opacity:0;width:1px;height:1px" ${off}></label></div>`;
  h += `<div class="dlabel">Speed <span>${pct(l.speed)}</span></div><input type="range" class="slider" min="0" max="100" value="${Math.round(l.speed * 100)}" data-drange="speed" ${off}>
    <div style="font-size:20px;color:var(--muted);margin-top:6px">The beams are faint in clear air. A smoke machine's haze makes them blaze.</div></div>`;
  return h;
}
// which rooms are unfolded in the Smart home app (kept between visits), and the station each radio last played
const houseOpen = new Set((() => { try { return JSON.parse(localStorage.getItem('houseOpen') || '[]'); } catch (x) { return []; } })());
const lastStation = {};
function drawHouse() {
  if (houseBusy) return;
  let html = `<div class="section">Whole house${S.host ? '' : ' (the host sets it)'}</div><div class="card"><div class="dlabel" style="margin-top:0">Lighting</div><div class="pills">${[['day', 'Day', I.sun], ['dusk', 'Dusk', I.sun], ['night', 'Night', I.moon], ['eerie', 'Eerie', I.moon]].map(m => `<button class="pill ${S.mood === m[0] ? 'accent' : ''}" data-mood="${m[0]}" ${S.host ? '' : 'disabled'}>${m[2]} ${m[1]}</button>`).join('')}</div>`;
  html += `<div class="dlabel">TV</div><div class="pills"><button class="pill" id="hTvOff">${I.tv} TV off</button><button class="pill" id="hAllOff">Everything off</button><button class="pill" id="hGo">${I.music} Radios and TV</button></div>`;
  const mess = S.mess || { paint: 0, confetti: 0 };
  const messText = mess.paint || mess.confetti ? `${mess.paint} paint splash${mess.paint === 1 ? '' : 'es'} and ${mess.confetti} bit${mess.confetti === 1 ? '' : 's'} of confetti round the house` : 'The house is clean.';
  html += `<div class="dlabel">Paint and confetti</div><div style="font-size:24px;margin-bottom:14px">${messText}</div><div class="pills"><button class="pill bad" id="hWipe" ${S.host && (mess.paint || mess.confetti) ? '' : 'disabled'}>Wipe the whole house clean</button></div><div style="font-size:20px;color:var(--muted);margin-top:12px">Paint on people stays until they have a bath or a shower.</div></div>`;
  // room by room, each folded shut until it is tapped: its name, what is on in it, and one switch for the lot
  const rooms = new Map();
  const room = n => { if (!rooms.has(n)) rooms.set(n, { cards: [], rows: [], doors: [], on: 0, things: 0 }); return rooms.get(n); };
  const thing = (r, isOn) => { r.things++; if (isOn) r.on++; };
  for (const b of S.discos || []) { const r = room(b.room || 'Outside'); r.cards.push(discoCard(b)); thing(r, b.on); }
  for (const m of S.smokes || []) { const r = room(m.room || 'Outside'); r.cards.push(smokeCard(m)); thing(r, m.on); }
  for (const l of S.lasers || []) { const r = room(l.room || 'Outside'); r.cards.push(laserCard(l)); thing(r, l.on); }
  for (const x of S.radios || []) {
    const r = room(x.room || 'Outside'); const playing = x.station >= 0; thing(r, playing);
    if (playing) lastStation[x.index] = x.station;
    r.rows.push(`<div class="row" style="cursor:default"><div style="width:52px;height:52px">${I.radio}</div><div class="meta"><b>${esc(x.label)}</b><span>${playing ? esc(S.stations[x.station] || 'Playing') : 'Off'}</span></div><div class="toggle ${playing ? 'on' : ''}" data-hradio="${x.index}" data-st="${playing ? -1 : (lastStation[x.index] ?? 0)}"></div></div>`);
  }
  for (const d of S.doors) room(d.room || 'Outside').doors.push(d);
  const order = [...rooms.keys()].sort((a, b) => (a === 'Outside') - (b === 'Outside') || a.localeCompare(b, undefined, { numeric: true }));
  const plural = (n, w) => n + ' ' + w + (n === 1 ? '' : 's');
  html += `<div class="section">Rooms</div>`;
  for (const name of order) {
    const r = rooms.get(name);
    const bits = [];
    if (r.things) bits.push(r.on ? (r.on === r.things && r.things > 1 ? 'All ' + r.things + ' on' : r.on + ' of ' + r.things + ' on') : plural(r.things, 'thing') + ', all off');
    const locked = r.doors.filter(d => d.locked).length, open = r.doors.filter(d => d.open).length;
    if (r.doors.length) bits.push(plural(r.doors.length, 'door') + (locked ? ', ' + locked + ' locked' : '') + (open ? ', ' + open + ' open' : ''));
    const isOpen = houseOpen.has(name);
    html += `<div class="acc ${isOpen ? 'open' : ''}" data-room="${esc(name)}"><div class="acchead"><div class="chev"></div><div class="meta"><b>${esc(name)}</b><span>${esc(bits.join(' · '))}</span></div>${r.things ? `<div class="toggle ${r.on ? 'on' : ''}" data-roomsw="${r.on ? 0 : 1}" title="Everything in this room"></div>` : ''}</div>`;
    if (isOpen) {
      html += `<div class="accbody">` + r.cards.join('') + r.rows.join('');
      html += r.doors.map(d => `<div class="row"><div style="width:52px;height:52px">${I.door}</div><div class="meta"><b>${esc(d.name)}</b><span>${d.locked ? '🔒 Locked' : d.open ? (d.propped ? 'Propped open' : 'Open, someone is going through') : 'Shut'}</span></div><button class="pill" data-door="${d.id}" data-open="${d.open ? 0 : 1}">${d.open ? 'Close' : 'Open'}</button><button class="pill" data-lock="${d.id}">${d.locked ? 'Unlock' : 'Lock'}</button></div>`).join('');
      html += `</div>`;
    }
    html += `</div>`;
  }
  $('#houseBody').innerHTML = html;
  const keyOf = el => el.closest('.disco').dataset.key;
  const kindOf = el => el.closest('.disco').dataset.kind || 'disco';
  const set = (el, what) => S.host && api(kindOf(el), Object.assign({ key: keyOf(el) }, what)).then(said);
  $$('#houseBody [data-dpattern]').forEach(b => b.onclick = () => set(b, { pattern: b.dataset.dpattern }));
  $$('#houseBody [data-dpuff]').forEach(b => b.onclick = () => set(b, { puff: true }));
  $$('#houseBody [data-dtext]').forEach(t => { t.onfocus = () => { houseBusy = true; }; t.onblur = () => { houseBusy = false; }; t.onchange = () => { houseBusy = false; set(t, { text: t.value }); }; });
  $$('#houseBody [data-dset]').forEach(t => t.onclick = () => set(t, { [t.dataset.dset]: t.dataset.val === '1' }));
  $$('#houseBody [data-dmode]').forEach(b => b.onclick = () => set(b, { mode: b.dataset.dmode }));
  $$('#houseBody [data-dshape]').forEach(b => b.onclick = () => set(b, { shape: b.dataset.dshape }));
  $$('#houseBody [data-dcolour]').forEach(s => s.onclick = () => set(s, { colour: s.dataset.dcolour }));
  $$('#houseBody [data-dpick]').forEach(p => p.onchange = () => set(p, { colour: p.value }));
  $$('#houseBody [data-drange]').forEach(r => {
    let last = 0;
    const raw = 'raw' in r.dataset;
    const send = () => set(r, { [r.dataset.drange]: raw ? +r.value : r.value / 100 });
    r.onpointerdown = () => { houseBusy = true; };
    r.oninput = () => { const lbl = r.previousElementSibling.querySelector('span'); if (lbl) lbl.textContent = raw ? r.value + ' s' : +r.value === 0 ? (r.dataset.drange === 'spin' ? 'stopped' : r.dataset.drange === 'haze' ? 'none' : 'not at all') : r.value + '%'; if (Date.now() - last > 120) { last = Date.now(); send(); } };
    r.onchange = () => { houseBusy = false; send(); };
    r.onpointerup = r.onpointercancel = () => { if (houseBusy) { houseBusy = false; setTimeout(() => { if (!houseBusy && screen === 'house') drawHouse(); }, 300); } };
  });
  $('#hWipe').onclick = () => confirmSheet('Wipe the whole house clean?', 'Every paint splash and bit of confetti on the walls, floors and furniture goes, for everyone. This can\'t be undone.', 'Wipe it clean', async () => said(await api('wipe', {})));
  $$('#houseBody [data-mood]').forEach(b => b.onclick = () => api('mood', { mood: b.dataset.mood }));
  $$('#houseBody [data-door]').forEach(b => b.onclick = async () => said(await api('door', { id: +b.dataset.door, open: b.dataset.open === '1' })));
  $$('#houseBody [data-lock]').forEach(b => b.onclick = () => api('door', { id: +b.dataset.lock, lock: true }));
  $$('#houseBody .acchead').forEach(h => h.onclick = e => {
    const name = h.parentElement.dataset.room;
    if (e.target.closest('[data-roomsw]')) { api('room', { room: name, on: e.target.closest('[data-roomsw]').dataset.roomsw === '1' }).then(said); return; }
    houseOpen.has(name) ? houseOpen.delete(name) : houseOpen.add(name);
    try { localStorage.setItem('houseOpen', JSON.stringify([...houseOpen])); } catch (x) { }
    drawHouse();
  });
  $$('#houseBody [data-hradio]').forEach(t => t.onclick = () => api('radio', { index: +t.dataset.hradio, station: +t.dataset.st }));
  $('#hAllOff').onclick = () => api('room', { room: '*', on: false }).then(said);
  $('#hTvOff').onclick = () => api('tvstop', {});
  $('#hGo').onclick = () => go('music');
}
function drawAdmin() {
  if (!S.host) { $('#adminBody').innerHTML = `<div class="empty">Only the host can manage the room.</div>`; return; }
  let html = '';
  if (S.inRoom) {
    const others = S.players.filter(p => !p.me);
    html += `<div class="section">People in the room</div>` + (others.map(p => `<div class="row">${avatar(p.name)}<div class="meta"><b>${esc(p.name)}</b></div><button class="pill" data-kick="${esc(p.name)}">${I.kick} Send out</button><button class="pill bad" data-ban="${esc(p.name)}">${I.ban} Ban</button></div>`).join('') || `<div class="empty">Nobody else is here.</div>`);
    if (S.banned.length) html += `<div class="section">Banned</div>` + S.banned.map(n => `<div class="row">${avatar(n)}<div class="meta"><b>${esc(n)}</b><span>Their computer can't come back, under any name, while this room is open</span></div><button class="pill" data-unban="${esc(n)}">Let back in</button></div>`).join('');
  }
  // the book of who is who: each name belongs to the computer that first came in with it
  const known = S.known || [];
  html += `<div class="section">People known in this house</div><div class="row"><div class="meta"><span>Each name belongs to the computer that first came in with it. Anyone else using that name is turned away. If a friend has a new computer, forget the old one and their name is free for it.</span></div></div>`;
  html += known.map(p => {
    const where = p.me ? 'You, on this computer' : p.here ? 'Here now' : p.last ? `Last here ${esc(p.last)}` : '';
    const also = p.also && p.also.length ? ` · also ${p.also.map(esc).join(', ')}` : '';
    return `<div class="row">${avatar(p.name)}<div class="meta"><b>${esc(p.name)}${p.ai ? ' (companion)' : ''}</b><span>${where}${also}</span></div>` +
      (p.me || p.ai ? '' : `<button class="pill" data-rooms="${esc(p.print)}" data-rname="${esc(p.name)}" aria-label="${esc(p.name)}'s own rooms">Rooms</button>`) +
      (p.me ? '' : `<button class="pill" data-forget="${esc(p.print)}" data-fname="${esc(p.name)}" aria-label="Forget ${esc(p.name)}'s computer">Forget computer</button>`) + `</div>`;
  }).join('') || `<div class="empty">Nobody has been in yet.</div>`;
  $('#adminBody').innerHTML = html;
  $$('#adminBody [data-kick]').forEach(b => b.onclick = () => confirmSheet(`Send ${b.dataset.kick} out of the room?`, 'They can come back in with the invite code.', 'Send out', async () => said(await api('kick', { name: b.dataset.kick, ban: false }))));
  $$('#adminBody [data-ban]').forEach(b => b.onclick = () => confirmSheet(`Ban ${b.dataset.ban}?`, 'They\'re sent out, and their computer can\'t come back in under any name while this room is open.', 'Ban', async () => said(await api('kick', { name: b.dataset.ban, ban: true }))));
  $$('#adminBody [data-unban]').forEach(b => b.onclick = () => api('unban', { name: b.dataset.unban }));
  $$('#adminBody [data-rooms]').forEach(b => b.onclick = () => propertySheet(b.dataset.rooms, b.dataset.rname));
  $$('#adminBody [data-forget]').forEach(b => b.onclick = () => confirmSheet(`Forget ${b.dataset.fname}'s computer?`, `The name ${b.dataset.fname} is free again: the next computer to come in as ${b.dataset.fname} becomes ${b.dataset.fname} here, and gets their money. This can't be undone.`, 'Forget', async () => said(await api('forgetperson', { print: b.dataset.forget }))));
}
// ------------------------------------------------------------------ wallet and groceries
const money = p => '£' + Number(p || 0).toLocaleString('en-GB', { minimumFractionDigits: 2, maximumFractionDigits: 2 });      // (£1,000,033.50: thousands grouped)
// what came in and went out today (the game says how "today" is written in the log)
function todayMoney() {
  const w = S.wallet, day = w.today || '';
  let inn = 0, out = 0, moved = 0;
  for (const e of w.log) if (day && e.when.startsWith(day + ' ')) { moved++; if (e.amount < 0) out -= e.amount; else inn += e.amount; }
  return { inn, out, moved };
}
const signed = p => (p < -0.004 ? '−' : '+') + money(Math.abs(p));
function drawWallet() {
  const w = S.wallet, t = todayMoney();
  const bal = money(w.balance);
  let html = `<div class="bankcard"><div class="top"><span class="mark">${I.bank}</span><span>Current account</span></div><div class="label">Balance</div><div class="balance${bal.length > 12 ? ' longer' : bal.length > 9 ? ' long' : ''}">${bal}</div><div class="holder">${esc(S.me || '')}</div></div>`;
  html += `<div class="inout"><div class="card"><div class="label">In today</div><div class="fig in">+${money(t.inn)}</div></div><div class="card"><div class="label">Out today</div><div class="fig">−${money(t.out)}</div></div></div>`;
  html += `<div class="card paynote"><b>${money(w.pocket)} pocket money</b><span>paid in every day you're in the house</span></div>`;
  html += `<div class="pills" style="padding:4px 8px 6px"><button class="pill accent" id="wSend">${I.send} Send money</button><button class="pill" id="wShop">${I.shop} Order groceries</button></div>`;
  // who to pay, a tap away (people here first)
  const people = w.people || [];
  if (people.length) html += `<div class="section">Pay someone</div><div class="payees">${people.map(p => `<button class="payee" data-pay="${esc(p.name)}" aria-label="Send money to ${esc(p.name)}">${avatar(p.name)}<b>${esc(p.name)}</b><span>${p.ai ? 'companion' : p.here ? 'here now' : 'away'}</span></button>`).join('')}</div>`;
  // the statement, a day at a time, newest first
  html += `<div class="section">Statement</div>`;
  if (!w.log.length) html += `<div class="empty">Nothing in or out yet.</div>`;
  let day = null;
  for (const e of w.log) {
    const cut = e.when.lastIndexOf(' '), d = cut > 0 ? e.when.slice(0, cut) : e.when, at = cut > 0 ? e.when.slice(cut + 1) : '';
    if (d !== day) { day = d; html += `<div class="daymark">${d === w.today ? 'Today' : esc(d)}</div>`; }
    html += `<div class="row"><div class="dotio ${e.amount < 0 ? 'out' : 'in'}">${e.amount < 0 ? '↑' : '↓'}</div><div class="meta"><b>${esc(e.why[0].toUpperCase() + e.why.slice(1))}</b><span>${esc(at)}</span></div><div class="amount ${e.amount < 0 ? 'out' : 'in'}">${e.amount < 0 ? '−' : '+'}${money(Math.abs(e.amount))}</div></div>`;
  }
  html += `<div class="section">Ways to earn</div><div class="card earn"><div><b>Washing up</b><span>each plate or pan scrubbed clean</span></div><div><b>Cooking for someone</b><span>when they eat what you made</span></div><div><b>Winning at pool</b><span>pot the black with all your own balls down</span></div><div><b>Tidying up</b><span>wiping paint and confetti off the house (Smart home)</span></div></div>`;
  $('#walletBody').innerHTML = html;
  $('#wShop').onclick = () => go('shop');
  $('#wSend').onclick = () => sendMoney();
  $$('#walletBody [data-pay]').forEach(b => b.onclick = () => sendMoney(b.dataset.pay));
}
// sending money: who to (anyone the bank knows), how much, a note, then a last look before it goes
function sendMoney(to = null, was = {}) {
  const w = S.wallet, people = w.people || [];
  if (!to) {
    sheet(`<h3>Send money</h3><p class="paysub">From your current account · you have ${money(w.balance)}</p><div class="paylist">`
      + (people.length ? people.map(p => `<div class="row" data-pay="${esc(p.name)}">${avatar(p.name)}<div class="meta"><b>${esc(p.name)}</b><span>${[p.ai ? 'AI companion' : 'friend', p.here ? 'here now' : 'not here now'].join(' · ')}</span></div></div>`).join('')
        : `<div class="empty">Nobody else has an account yet: friends and companions get one the first time they come in.</div>`) + `</div>`);
    $$('#sheetBody [data-pay]').forEach(r => r.onclick = () => sendMoney(r.dataset.pay));
    return;
  }
  const who = people.find(p => p.name === to);
  sheet(`<div class="payto">${avatar(to)}<div><h3>Send money to ${esc(to)}</h3><span>${who && who.ai ? 'AI companion · ' : ''}you have ${money(w.balance)}</span></div></div>
    <div class="payamount"><span>£</span><input id="payAmt" inputmode="decimal" autocomplete="off" placeholder="0.00" aria-label="How much to send, in pounds" value="${was.amount ? was.amount.toFixed(2) : ''}"></div>
    <div class="pills payquick">${[5, 10, 20, 50, 100, 1000].map(v => `<button class="pill" data-amt="${v}">£${v.toLocaleString('en-GB')}</button>`).join('')}</div>
    <input id="payNote" class="field" maxlength="80" placeholder="What it's for (optional)" aria-label="A note with it (optional)" value="${esc(was.note || '')}">
    <div class="paysay" id="paySay" role="status"></div>
    <div class="pills"><button class="pill accent" id="paySend" disabled>Send</button><button class="pill" id="payBack">${people.length > 1 ? 'Someone else' : 'Cancel'}</button></div>`);
  const amt = $('#payAmt'), note = $('#payNote'), btn = $('#paySend'), say = $('#paySay');
  const amountNow = () => { const v = parseFloat(String(amt.value).replace(/[£,\s]/g, '')); return isFinite(v) ? Math.round(v * 100) / 100 : 0; };
  const update = () => {
    const v = amountNow(), short = v > S.wallet.balance + 0.001;
    btn.disabled = !(v >= 0.01) || short;
    btn.textContent = v >= 0.01 ? `Send ${money(v)}` : 'Send';
    say.textContent = short ? `You have ${money(S.wallet.balance)}: not enough.` : '';
  };
  amt.oninput = update;
  $$('#sheetBody [data-amt]').forEach(b => b.onclick = () => { amt.value = Number(b.dataset.amt).toFixed(2); update(); });
  amt.onkeydown = note.onkeydown = e => { if (e.key === 'Enter' && !btn.disabled) btn.click(); };
  $('#payBack').onclick = () => people.length > 1 ? sendMoney() : closeSheet();
  btn.onclick = () => {
    const v = amountNow(), n = note.value.trim();
    // a last look: money that's gone can only come back if they send it
    sheet(`<div class="payto">${avatar(to)}<div><h3>Send ${money(v)} to ${esc(to)}?</h3><span>${n ? '“' + esc(n) + '”' : 'No note'}</span></div></div>
      <p class="paysub">It goes straight into ${esc(to)}'s account${who && !who.here ? ', for when they are next here' : ''}. Only ${esc(to)} can send it back. You'll have ${money(S.wallet.balance - v)} left.</p>
      <div class="pills"><button class="pill accent" id="payYes">Send ${money(v)}</button><button class="pill" id="payNo">Change it</button></div>`);
    $('#payNo').onclick = () => sendMoney(to, { amount: v, note: n });
    $('#payYes').onclick = async () => {
      $('#payYes').disabled = true; $('#payYes').textContent = 'Sending…';
      let r;
      try { r = await api('sendmoney', { to, amount: v, note: n }); } catch (e) { r = { ok: false, said: "The bank isn't answering." }; }
      if (r.ok) { closeSheet(); toast('Bank', r.said || 'Sent.'); return; }
      sheet(`<h3>Not sent</h3><p class="paysub">${esc(r.said || 'Something went wrong: nothing was sent.')}</p><div class="pills"><button class="pill accent" id="payAgain">Try again</button><button class="pill" id="payClose">Close</button></div>`);
      $('#payAgain').onclick = () => sendMoney(to, { amount: v, note: n });
      $('#payClose').onclick = closeSheet;
    };
  };
  update();
  setTimeout(() => (was.amount ? note : amt).focus(), 350);
}
const basket = {};      // ingredient id -> how many
const KIND_NAMES = { veg: 'Vegetables', fruit: 'Fruit', meat: 'Meat and fish', egg: 'Eggs', dairy: 'Dairy', carb: 'Bread, pasta and baking', sweet: 'Sweet things' };
let shopSig = '';
function basketCost() { return S.shop.reduce((t, i) => t + (basket[i.id] || 0) * i.price, 0); }
function drawBasket() {
  const n = Object.values(basket).reduce((a, b) => a + b, 0);
  const total = basketCost() + (n ? S.wallet.delivery : 0);
  const short = total > S.wallet.balance + 0.001;
  $('#basketBar').className = n ? 'show' : '';
  $('#basketBar').innerHTML = n ? `<div class="meta"><b>${n} thing${n === 1 ? '' : 's'} · ${money(total)}</b><span>${short ? 'You have ' + money(S.wallet.balance) + ': not enough' : 'with ' + money(S.wallet.delivery) + ' delivery · you have ' + money(S.wallet.balance)}</span></div><button class="pill" id="bClear">Empty</button><button class="pill accent" id="bOrder" ${short ? 'disabled' : ''}>Order</button>` : '';
  if (!n) return;
  $('#bClear').onclick = () => { for (const k in basket) delete basket[k]; shopSig = ''; drawShop(); };
  $('#bOrder').onclick = async () => {
    const ids = [];
    for (const k in basket) for (let i = 0; i < basket[k]; i++) ids.push(k);
    const r = await api('order', { ids });
    toast('Groceries', r.said || 'Ordered.');
    if (r.ok) { for (const k in basket) delete basket[k]; shopSig = ''; drawShop(); }
  };
}
function drawShop() {
  // (the list is only rebuilt when what is sold changes, so a tap isn't lost to a redraw)
  const sig = S.shop.map(i => i.id + i.price).join();
  if (sig !== shopSig) {
    shopSig = sig;
    // (grouped as the supermarket's aisles are, in its order; by kind if the game sent no aisles)
    const groups = (S.aisles && S.aisles.length)
      ? S.aisles.filter(a => S.shop.some(i => i.aisle === a.id)).map(a => ({ title: a.name + (a.where ? ' · ' + a.where : ''), items: S.shop.filter(i => i.aisle === a.id) }))
      : [...new Set(S.shop.map(i => i.kind))].map(k => ({ title: KIND_NAMES[k] || k, items: S.shop.filter(i => i.kind === k) }));
    const row = i => `<div class="row grocery" data-g="${i.id}" data-n="${esc(i.name.toLowerCase())}"><div class="dot" style="background:${i.colour}"></div><div class="meta"><b>${esc(i.name[0].toUpperCase() + i.name.slice(1))}</b><span>${money(i.price)}${i.uses > 1 ? ' · enough for ' + i.uses + ' meals' : ''}${i.xmas ? ' · Christmas' : ''}</span></div><div class="stepper"><button data-d="-1" aria-label="One fewer ${esc(i.name)}">−</button><b>0</b><button data-d="1" aria-label="One more ${esc(i.name)}">+</button></div></div>`;
    $('#shopBody').innerHTML = `<div class="card" style="font-size:24px;color:var(--muted)">Brought to the front door in a crate a few moments after you order. Everything here is on the supermarket's shelves too.</div>`
      + `<input id="shopFind" class="field" type="search" placeholder="Find something (${S.shop.length} things)" aria-label="Find something in the shop" style="width:100%;box-sizing:border-box;font-size:26px;padding:14px 18px;margin:6px 0 4px;border-radius:18px;border:none">`
      + groups.map(g => `<div class="aisle"><div class="section">${esc(g.title)}</div>${g.items.map(row).join('')}</div>`).join('') + '<div style="height:150px"></div>';
    const find = $('#shopFind');
    find.oninput = () => {
      const q = find.value.trim().toLowerCase();
      $$('#shopBody .grocery').forEach(r => r.style.display = !q || r.dataset.n.includes(q) ? '' : 'none');
      $$('#shopBody .aisle').forEach(a => a.style.display = [...a.querySelectorAll('.grocery')].some(r => r.style.display !== 'none') ? '' : 'none');
    };
    $$('#shopBody .grocery button').forEach(b => b.onclick = e => {
      e.stopPropagation();
      const id = b.closest('.grocery').dataset.g;
      basket[id] = Math.max(0, Math.min(9, (basket[id] || 0) + +b.dataset.d));
      if (!basket[id]) delete basket[id];
      drawShop();
    });
  }
  $$('#shopBody .grocery').forEach(r => { const n = basket[r.dataset.g] || 0; r.querySelector('.stepper b').textContent = n; r.classList.toggle('in', n > 0); });
  drawBasket();
}
// ------------------------------------------------------------------ the Home store: the builder's catalogue, delivered in boxes
const CAT_NAMES = { seating: 'Seating', tables: 'Tables', storage: 'Storage', beds: 'Beds', lights: 'Lights', decor: 'Decor', frames: 'Frames and mirrors', plants: 'Plants', kitchen: 'Kitchen', bathroom: 'Bathroom', electronics: 'Electronics', games: 'Games', toys: 'Toys', fitness: 'Fitness', outdoor: 'Garden', seasonal: 'Seasonal', street: 'Street' };
const CAT_ORDER = ['seating', 'tables', 'storage', 'beds', 'lights', 'decor', 'frames', 'plants', 'kitchen', 'bathroom', 'electronics', 'games', 'toys', 'fitness', 'outdoor', 'seasonal', 'street'];
const cart = {};
let STORE = null;
async function drawStore() {
  if (!STORE) {
    $('#storeBody').innerHTML = '<div class="empty">Opening the store…</div>';
    STORE = await api('store');
    const cats = [...new Set(STORE.items.map(i => i.cat))].sort((a, b) => ((CAT_ORDER.indexOf(a) + 99) % 99) - ((CAT_ORDER.indexOf(b) + 99) % 99));
    const row = i => `<div class="row ware" data-w="${esc(i.id)}" data-n="${esc(i.name.toLowerCase())}"><img class="pic" loading="lazy" alt="" src="/thumb/${encodeURIComponent(i.m)}.png?t=${T}" onerror="this.style.visibility='hidden'"><div class="meta"><b>${esc(i.name[0].toUpperCase() + i.name.slice(1))}</b><span>${money(i.price)} · ${i.box === 'build' ? 'flat-packed: you build it' : 'boxed'}</span></div><div class="stepper"><button data-d="-1" aria-label="One fewer ${esc(i.name)}">−</button><b>0</b><button data-d="1" aria-label="One more ${esc(i.name)}">+</button></div></div>`;
    $('#storeBody').innerHTML = `<div class="card" style="font-size:24px;color:var(--muted)">Everything in the house's catalogue. It comes in a box to the front door (your own, if you have a house on the street). Carry or drag the box into the room, point at it and press E to build or unpack it there.</div>`
      + `<input id="storeFind" class="field" type="search" placeholder="Find something (${STORE.items.length} things)" aria-label="Find something in the Home store" style="width:100%;box-sizing:border-box;font-size:26px;padding:14px 18px;margin:6px 0 4px;border-radius:18px;border:none">`
      + cats.map(c => `<div class="aisle"><div class="section">${esc(CAT_NAMES[c] || c)}</div>${STORE.items.filter(i => i.cat === c).map(row).join('')}</div>`).join('') + '<div style="height:150px"></div>';
    const find = $('#storeFind');
    find.oninput = () => {
      const q = find.value.trim().toLowerCase();
      $$('#storeBody .ware').forEach(r => r.style.display = !q || r.dataset.n.includes(q) ? '' : 'none');
      $$('#storeBody .aisle').forEach(a => a.style.display = [...a.querySelectorAll('.ware')].some(r => r.style.display !== 'none') ? '' : 'none');
    };
    $$('#storeBody .ware button').forEach(b => b.onclick = e => {
      e.stopPropagation();
      const id = b.closest('.ware').dataset.w;
      const total = Object.values(cart).reduce((x, y) => x + y, 0);
      if (+b.dataset.d > 0 && total >= STORE.max) { toast('Home store', `Up to ${STORE.max} things an order.`); return; }
      cart[id] = Math.max(0, Math.min(9, (cart[id] || 0) + +b.dataset.d));
      if (!cart[id]) delete cart[id];
      drawStoreBar();
    });
  }
  drawStoreBar();
}
function drawStoreBar() {
  if (!STORE || !S) return;
  $$('#storeBody .ware').forEach(r => { const n = cart[r.dataset.w] || 0; r.querySelector('.stepper b').textContent = n; r.classList.toggle('in', n > 0); });
  const n = Object.values(cart).reduce((a, b) => a + b, 0);
  const total = STORE.items.reduce((t, i) => t + (cart[i.id] || 0) * i.price, 0) + (n ? STORE.delivery : 0);
  const short = total > S.wallet.balance + 0.001;
  $('#storeBar').className = n ? 'show' : '';
  $('#storeBar').innerHTML = n ? `<div class="meta"><b>${n} thing${n === 1 ? '' : 's'} · ${money(total)}</b><span>${short ? 'You have ' + money(S.wallet.balance) + ': not enough' : 'with ' + money(STORE.delivery) + ' delivery · you have ' + money(S.wallet.balance)}</span></div><button class="pill" id="sClear">Empty</button><button class="pill accent" id="sOrder" ${short ? 'disabled' : ''}>Order</button>` : '';
  if (!n) return;
  $('#sClear').onclick = () => { for (const k in cart) delete cart[k]; drawStoreBar(); };
  $('#sOrder').onclick = async () => {
    const ids = [];
    for (const k in cart) for (let i = 0; i < cart[k]; i++) ids.push(k);
    const r = await api('storeorder', { ids });
    toast('Home store', r.said || 'Ordered.');
    if (r.ok) { for (const k in cart) delete cart[k]; drawStoreBar(); }
  };
}
// the host gives a friend rooms or a house of their own
async function propertySheet(print, name) {
  const r = await api('places');
  const mine = (r.owners || []).find(o => o.print === print) || { rooms: [], plots: [] };
  const owner = id => { const [k, v] = [id.slice(0, id.indexOf(':')), id.slice(id.indexOf(':') + 1)]; return (r.owners || []).find(o => (k === 'plot' ? o.plots : o.rooms).includes(v)); };
  const has = id => { const v = id.slice(id.indexOf(':') + 1); return (id.startsWith('plot:') ? mine.plots : mine.rooms).includes(v); };
  sheet(`<h3>${esc(name)}'s own places</h3><p style="font-size:22px;color:var(--muted)">In these, ${esc(name)} has build mode: moving, adding and painting what is there (new things are paid from their bank). They can't change a room's size or shape.</p>`
    + r.places.map(p => { const o = owner(p.id); return `<div class="row"><div class="meta"><b>${esc(p.name)}</b>${o && o.print !== print ? `<span>${esc(o.name)}'s now</span>` : ''}</div><div class="toggle ${has(p.id) ? 'on' : ''}" data-place="${esc(p.id)}" role="switch" aria-label="${esc(p.name)}"></div></div>`; }).join(''));
  $$('#sheet [data-place]').forEach(t => t.onclick = async () => {
    const on = !t.classList.contains('on');
    const res = await api('setplace', { print, name, place: t.dataset.place, on });
    if (res && res.said) { toast('Room', res.said); return; }
    propertySheet(print, name);
  });
}
function confirmSheet(title, body, verb, yes) {
  sheet(`<h3>${esc(title)}</h3><p style="font-size:24px;color:var(--muted)">${esc(body)}</p><div class="pills"><button class="pill bad" id="cfYes">${esc(verb)}</button><button class="pill" id="cfNo">Cancel</button></div>`);
  $('#cfNo').onclick = closeSheet;
  $('#cfYes').onclick = () => { closeSheet(); yes(); };
}
const CASES = ['#1d2333', '#f4f1ea', '#c9d6ff', '#ffc8dd', '#b8f2e6', '#ffd6a5', '#cdb4db', '#2e2e2e', '#8b0000', '#0b6e4f', '#d4af37', '#ff6b6b'];
const THEMES = [['sleek', 'Sleek', 'linear-gradient(135deg,#1b2036,#3b2e66)', '#fff'], ['cute', 'Cute', 'linear-gradient(135deg,#ffd6e8,#e2d4ff)', '#4a2b3e'], ['dark', 'Dark', '#111', '#eee'], ['light', 'Light', '#f2f3f7', '#15171c']];
async function drawSettings() {
  const st = S.settings;
  const photos = (await api('gallery')).filter(x => x.kind === 'photo').slice(0, 6);
  let html = `<div class="section">Theme</div><div class="themes">${THEMES.map(t => `<div class="themepick ${st.theme === t[0] ? 'on' : ''}" data-theme-pick="${t[0]}" style="background:${t[2]};color:${t[3]}">${t[1]}</div>`).join('')}</div>`;
  html += `<div class="section">Wallpaper</div><div class="walls">${Object.keys(WALLPAPERS).map(w => `<div class="wallpick ${st.wallpaper === w ? 'on' : ''}" data-wall="${w}" style="background:${WALLPAPERS[w]}"></div>`).join('')}${photos.map(p => `<div class="wallpick ${st.wallpaper === p.file ? 'on' : ''}" data-wall="${esc(p.file)}" style="background-image:url('/media/${encodeURIComponent(p.file)}?t=${T}')"></div>`).join('')}</div>`;
  html += `<div class="section">Case colour</div><div class="swatches">${CASES.map(c => `<div class="swatch ${st.caseColour === c ? 'on' : ''}" data-case="${c}" style="background:${c}"></div>`).join('')}</div>`;
  html += `<div class="section">Ringtone</div><div class="pills">${S.ringtones.map(r => `<button class="pill ${st.ringtone === r ? 'accent' : ''}" data-ring="${r}">${r[0].toUpperCase() + r.slice(1)}</button>`).join('')}</div>`;
  html += `<div class="section">Home screen</div>${[['clock', 'Clock'], ['money', 'Bank balance'], ['weather', 'Outside'], ['now', 'Now playing'], ['people', 'Who\'s here']].map(w => `<div class="row"><div class="meta"><b>${w[1]}</b></div><div class="toggle ${st.widgets.includes(w[0]) ? 'on' : ''}" data-widget="${w[0]}"></div></div>`).join('')}`;
  html += `<div class="section">Notifications</div><div class="row"><div class="meta"><b>Do not disturb</b><span>No sounds or banners; calls go to missed</span></div><div class="toggle ${st.doNotDisturb ? 'on' : ''}" id="dnd"></div></div>`;
  $('#settingsBody').innerHTML = html;
  $$('[data-theme-pick]').forEach(e => e.onclick = () => api('settings', { theme: e.dataset.themePick }));
  $$('[data-wall]').forEach(e => e.onclick = () => api('settings', { wallpaper: e.dataset.wall }));
  $$('[data-case]').forEach(e => e.onclick = () => api('settings', { caseColour: e.dataset.case }));
  $$('[data-ring]').forEach(e => e.onclick = async () => { await api('settings', { ringtone: e.dataset.ring }); await api('previewring', {}); setTimeout(() => api('stopring', {}), 2500); });
  $$('[data-widget]').forEach(e => e.onclick = () => { const w = new Set(st.widgets); w.has(e.dataset.widget) ? w.delete(e.dataset.widget) : w.add(e.dataset.widget); api('settings', { widgets: [...w] }); });
  $('#dnd').onclick = () => api('settings', { doNotDisturb: !st.doNotDisturb });
}

// ------------------------------------------------------------------ drawing and keeping up with the game
function draw() {
  if (!S) return;
  applyLook();
  drawChrome();
  if (screen === 'home') drawHome();
  if (screen === 'messages') drawThreads();
  if (screen === 'phoneapp') drawPeople();
  if (screen === 'profile') drawProfile();
  if (screen === 'music') drawMusic();
  if (screen === 'house') drawHouse();
  if (screen === 'wallet') drawWallet();
  if (screen === 'shop') drawShop();
  if (screen === 'store') drawStoreBar();
  if (screen === 'admin') drawAdmin();
  if (screen === 'settings') drawSettings();
  if (screen === 'camera') drawCameraControls();
  if (screen === 'drone') drawDrone();
  if (screen === 'appview' || (S && !S.webSafe)) drawWebLock();
  if (screen === 'appstore') { loadApps(); drawAppStore(); }
  drawCall();
}
async function refresh() {
  try {
    S = await api('state');
    for (const n of S.notes) noteArrived(n);
    // a toast on the game's screen was clicked (or the phone key pressed on one): open where it points
    if (S.openAt) {
      const at = S.openAt;
      if (S.call.state === 'idle' || !at.thread) {
        if (at.thread) { stack = ['home', 'messages']; openChat(at.thread); }
        else if (at.screen) { stack = ['home']; go(at.screen, false); }
        else if (at.app) { stack = ['home']; loadApps().then(() => openApp(at.app)); }
      }
    }
    draw();
    if (screen === 'chat') drawChat();
    if (recordingVoice) { const v = $('#vTime'); if (v) v.textContent = secs(S.recording.voiceSeconds); }
  } catch (e) { /* the game is busy; try again shortly */ }
}
async function loop() {
  let v = -1;
  while (true) {
    try { const r = await api('wait?since=' + v); v = r.version; await refresh(); }
    catch (e) { await new Promise(r => setTimeout(r, 1500)); }
  }
}
setInterval(() => { drawChrome(); if (S && S.call.state === 'talking') drawCall(); }, 1000);
window.phoneRaised = () => { if (screen === 'lock') { } refresh(); };
window.phoneLowered = () => { if (document.activeElement && document.activeElement.blur) document.activeElement.blur(); keyboardSaid = false; api('camera', { mode: 'off' }).catch(() => {}); if (screen === 'camera') home(); if (S && S.call.state === 'idle') { stack = []; $$('.screen').forEach(s => s.classList.toggle('show', s.id === 'lock')); screen = 'lock'; } };
refresh().then(loop);
