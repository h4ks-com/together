// The phone's apps: the App Store, the apps on the home screen, and an app open full screen in its own frame.
// The house's apps come from the host's game (the bridge's apps* calls); an app's pages come from the in-game app
// address (S.sites), in a boxed-in frame, never with the phone's key. Everything an app's maker wrote (names, words,
// colours) is escaped or checked before it goes into the phone's own page.
let HOUSE_APPS = null, appsAt = 0, appsLoading = null, appSig = '';
let appStoreQuery = '', appStoreCat = 'All', appInfoId = null, openAppId = null;
const appFrames = new Map();      // app id -> its frame (the last few apps keep their place when you switch)

async function loadApps(force) {
  if (appsLoading) return appsLoading;
  if (!force && HOUSE_APPS && Date.now() - appsAt < 20000) return HOUSE_APPS;
  appsLoading = (async () => {
    try { const r = await api('apps'); if (r && r.apps) { HOUSE_APPS = r; appsAt = Date.now(); } } catch (e) { /* the host's game is busy */ }
    appsLoading = null;
    const sig = JSON.stringify(HOUSE_APPS);
    if (sig !== appSig) {
      appSig = sig;
      if (screen === 'home') drawHome();
      if (screen === 'appstore') drawAppStore();
      if (screen === 'appinfo') drawAppInfo();
    }
    return HOUSE_APPS;
  })();
  return appsLoading;
}
function appsStale() { appsAt = 0; loadApps(true); }
const appById = id => HOUSE_APPS && HOUSE_APPS.apps.find(a => a.id === id);

// a colour from an app's manifest, only if it is plainly a colour or a gradient
function safeBg(s) {
  return typeof s === 'string' && s.length < 160 && /^[#a-z0-9(),.%\s-]+$/i.test(s) && !/url|expression|var|image|element/i.test(s) ? s : 'linear-gradient(145deg,#7aa2ff,#8c6bff)';
}
function appIc(a, cls = '') {
  const inner = a.iconFile ? `<img alt="" src="/appicon/${encodeURIComponent(a.id)}?t=${T}&b=${esc(a.build)}">` : `<span class="emo">${esc(a.icon || (a.name || '?')[0])}</span>`;
  return `<div class="ic ${cls}" style="background:${safeBg(a.colour)}">${inner}</div>`;
}
function bytes(n) { return n < 1024 ? n + ' bytes' : n < 1024 * 1024 ? Math.round(n / 1024) + ' KB' : (n / 1048576).toFixed(n < 10485760 ? 1 : 0) + ' MB'; }

// ------------------------------------------------------------------ on the home screen
function appIconsHtml() {
  loadApps();
  if (!HOUSE_APPS) return '';
  return HOUSE_APPS.apps.filter(a => a.installed).map(a => {
    const badge = a.badge > 0 ? `<div class="badge">${a.badge > 99 ? '99+' : a.badge}</div>` : a.update ? `<div class="badge dotb" title="Update"></div>` : '';
    return `<div class="appicon" data-open="${esc(a.id)}">${appIc(a)}<div class="nm">${esc(a.name)}</div>${badge}</div>`;
  }).join('');
}
function appStoreBadge() { return HOUSE_APPS ? HOUSE_APPS.apps.filter(a => a.installed && a.update).length : 0; }

// ------------------------------------------------------------------ an app, full screen
function openApp(id, path) {
  const a = appById(id);
  if (!S) return;
  if (a && !a.installed) { showAppInfo(id); return; }
  openAppId = id;
  if (S.webSafe) {
    let f = appFrames.get(id);
    const want = S.sites + (path && path.startsWith('/' + id + '/') ? path : '/' + id + '/');
    if (!f) {
      f = document.createElement('iframe');
      f.setAttribute('sandbox', 'allow-scripts allow-forms allow-same-origin allow-modals');
      f.setAttribute('referrerpolicy', 'same-origin');
      f.setAttribute('title', a ? a.name : id);
      f.dataset.build = a ? a.build : '';
      f.src = want;
      $('#appFrames').appendChild(f);
      appFrames.set(id, f);
      // only the last four apps stay open
      while (appFrames.size > 4) { const [old, of] = appFrames.entries().next().value; if (old === id) break; of.remove(); appFrames.delete(old); }
    } else {
      appFrames.delete(id); appFrames.set(id, f);      // (most recently used last)
      if (path || (a && f.dataset.build !== a.build)) { f.src = want; f.dataset.build = a ? a.build : ''; }
    }
    for (const [k, fr] of appFrames) fr.classList.toggle('on', k === id);
  }
  if (a) a.badge = 0;
  api('appsopened', { id }).catch(() => {});
  if (screen !== 'appview') go('appview'); else drawWebLock();
}
// leaving an app: what came in while it was open has been seen
function appLeft() { if (openAppId) api('appsopened', { id: openAppId }).then(() => appsStale()).catch(() => {}); }
// another app's page asked to open (a link, or Kit.open)
function appOpenPath(path) {
  if (typeof path !== 'string' || !/^\/[A-Za-z0-9_-]+(\/|$)/.test(path)) return;
  const id = path.split('/')[1];
  const a = appById(id);
  if (a && a.installed) openApp(id, path);
  else if (a) { showAppInfo(id); toast('App Store', `Get ${a.name} to open that.`); }
  else toast('Apps', 'That app isn\'t in this house.');
}

// without the web safety lock, an app shows the lock and a way to add it, and never runs
let lockAsked = false;
function drawWebLock() {
  const locked = !S || !S.webSafe;
  $('#webLock').hidden = !locked;
  $('#appFrames').style.display = locked ? 'none' : '';
  $('#webWhy').textContent = S ? S.webWhy : '';
  const btn = $('#webLockAdd');
  const canAdd = S && (S.webState === 'Missing' || S.webState === 'Failed');
  btn.style.display = canAdd ? '' : 'none';
  btn.disabled = lockAsked;
  btn.textContent = lockAsked ? 'Waiting for Windows…' : 'Add the lock';
  if (locked) { for (const f of appFrames.values()) f.remove(); appFrames.clear(); }
  else { lockAsked = false; if (screen === 'appview' && openAppId && !appFrames.has(openAppId)) openApp(openAppId); }
}
function addWebLock() { lockAsked = true; drawWebLock(); drawAppStore(true); api('weblock', { add: true }); setTimeout(() => { lockAsked = false; refresh(); }, 15000); }
$('#webLockAdd').onclick = addWebLock;

// ------------------------------------------------------------------ the App Store
function actionBtn(a) {
  if (a.busy) return `<button class="pill get" disabled>${a.busy}</button>`;
  if (!a.installed) return `<button class="pill get accent" data-get="${esc(a.id)}">Get</button>`;
  if (a.update) return `<button class="pill get accent" data-get="${esc(a.id)}">Update</button>`;
  return `<button class="pill get" data-openapp="${esc(a.id)}">Open</button>`;
}
function appRow(a) {
  return `<div class="row approw" data-info="${esc(a.id)}">${appIc(a, 'small')}<div class="meta"><b>${esc(a.name)}</b><span>${esc(a.description || a.category)}</span><span class="by">${esc(a.author)} · ${bytes(a.size)}</span></div>${actionBtn(a)}</div>`;
}
let storeDrawn = '';
async function drawAppStore(force) {
  if (!HOUSE_APPS) { $('#appStoreBody').innerHTML = '<div class="empty">Opening the App Store…</div>'; await loadApps(true); if (!HOUSE_APPS) { $('#appStoreBody').innerHTML = '<div class="empty">The house\'s App Store isn\'t answering. Try again in a moment.</div>'; return; } }
  // (the search box keeps its words and the cursor: only the list under it is redrawn)
  if (!$('#appFind') || force === true) {
    $('#appStoreBody').innerHTML = `<div id="appLockNote"></div><input id="appFind" class="field" type="search" placeholder="Search apps" aria-label="Search the App Store"><div class="pills appcats" id="appCats"></div><div id="appList"></div><div id="appHost"></div><div style="height:120px"></div>`;
    $('#appFind').value = appStoreQuery;
    $('#appFind').oninput = () => { appStoreQuery = $('#appFind').value; drawAppList(); };
  }
  $('#appLockNote').innerHTML = S && !S.webSafe ? `<div class="card locknote"><b>🔒 Apps need the web safety lock</b><span>${esc(S.webWhy)}</span>${S.webState === 'Missing' || S.webState === 'Failed' ? `<button class="pill accent" id="appLockAdd" ${lockAsked ? 'disabled' : ''}>${lockAsked ? 'Waiting for Windows…' : 'Add the lock'}</button>` : ''}</div>` : '';
  if ($('#appLockAdd')) $('#appLockAdd').onclick = addWebLock;
  const cats = ['All', ...new Set(HOUSE_APPS.apps.map(a => a.category).sort())];
  $('#appCats').innerHTML = cats.map(c => `<button class="pill ${c === appStoreCat ? 'accent' : ''}" data-cat="${esc(c)}">${esc(c)}</button>`).join('');
  $$('#appCats [data-cat]').forEach(b => b.onclick = () => { appStoreCat = b.dataset.cat; drawAppStore(); });
  drawAppList();
  drawHostTools();
}
function drawAppList() {
  const q = appStoreQuery.trim().toLowerCase();
  const shown = HOUSE_APPS.apps.filter(a => (appStoreCat === 'All' || a.category === appStoreCat) && (!q || [a.name, a.description, a.author, a.category].join(' ').toLowerCase().includes(q)));
  const updates = HOUSE_APPS.apps.filter(a => a.installed && a.update);
  let html = '';
  if (updates.length && !q && appStoreCat === 'All') html += `<div class="section secbtn">Updates<button class="pill accent" id="updAll">Update all</button></div>` + updates.map(appRow).join('');
  if (!q && appStoreCat === 'All') {
    const mine = shown.filter(a => !a.installed);
    if (mine.length) html += `<div class="section">New to you</div>` + mine.map(appRow).join('');
    html += `<div class="section">On your phone</div>` + (shown.filter(a => a.installed).map(appRow).join('') || '<div class="empty small">Nothing yet: tap Get on an app.</div>');
  } else html += shown.map(appRow).join('') || `<div class="empty">No apps found${q ? ' for “' + esc(appStoreQuery) + '”' : ''}.</div>`;
  if (!HOUSE_APPS.apps.length) html = `<div class="empty">The house has no apps yet.${HOUSE_APPS.manage ? ' Add one below.' : ''}</div>`;
  $('#appList').innerHTML = html;
  wireAppButtons($('#appList'));
  if ($('#updAll')) $('#updAll').onclick = async () => { for (const a of updates) await getApp(a.id, true); appsStale(); };
}
function wireAppButtons(root) {
  $$('[data-get]', root).forEach(b => b.onclick = e => { e.stopPropagation(); getApp(b.dataset.get); });
  $$('[data-openapp]', root).forEach(b => b.onclick = e => { e.stopPropagation(); openApp(b.dataset.openapp); });
  $$('[data-info]', root).forEach(r => r.onclick = () => showAppInfo(r.dataset.info));
}
async function getApp(id, quiet) {
  const a = appById(id);
  if (!a || a.busy) return;
  const wasUpdate = a.installed;
  a.busy = wasUpdate ? 'Updating…' : 'Getting…';
  redrawStore();
  let r;
  try { r = await api('appsget', { id }); } catch (e) { r = { ok: false, said: 'The host\'s game didn\'t answer.' }; }
  a.busy = null;
  if (r.ok) { a.installed = true; a.update = false; if (!quiet) toast('App Store', wasUpdate ? `${a.name} is up to date` : `${a.name} is on your home screen`); }
  else toast('App Store', `${a.name}: ${r.said || 'it didn\'t work'}`);
  appsStale();
  redrawStore();
}
function redrawStore() { if (screen === 'appstore') drawAppList(); if (screen === 'appinfo') drawAppInfo(); }

function showAppInfo(id) { appInfoId = id; if (screen !== 'appinfo') go('appinfo'); else drawAppInfo(); }
function drawAppInfo() {
  const a = appById(appInfoId);
  if (!a) { $('#appInfoBody').innerHTML = '<div class="empty">That app isn\'t in the house any more.</div>'; return; }
  const when = a.added ? new Date(a.added * 1000).toLocaleDateString([], { day: 'numeric', month: 'long', year: 'numeric' }) : '';
  const where = a.origin === 'house' ? 'Added by the host' : a.origin === 'site' ? 'An older in-game site' : 'Comes with the game';
  let html = `<div class="apphead">${appIc(a, 'big')}<div class="meta"><b>${esc(a.name)}</b><span>${esc(a.author)}</span><div class="pills">${actionBtn(a)}${a.installed ? `<button class="pill" id="aiRemove">Remove</button>` : ''}</div></div></div>`;
  if (a.badge > 0) html += `<div class="card newnote">${a.badge} new since you last looked</div>`;
  html += `<div class="card"><p class="desc">${esc(a.description)}</p>${a.about ? `<p class="about">${esc(a.about).replace(/\n/g, '<br>')}</p>` : ''}</div>`;
  html += `<div class="section">Information</div><div class="card info">`
    + [['Made by', a.author], ['Category', a.category], ['Size', bytes(a.size) + ` · ${a.files} file${a.files === 1 ? '' : 's'}`], ['Version', a.version + (a.update ? ' (an update is ready)' : '')], ['Where it\'s from', where], when ? ['In the house since', when] : null]
      .filter(Boolean).map(([k, v]) => `<div><span>${esc(k)}</span><b>${esc(v)}</b></div>`).join('') + `</div>`;
  if (HOUSE_APPS.manage) html += `<div class="section">For the host</div><div class="card"><p class="about">Taking it out of the house takes it off everyone's phone. ${a.origin === 'house' ? 'Its folder is kept aside' : 'It\'s only hidden'}, and what people did in it is kept, so you can put it back.</p><div class="pills"><button class="pill bad" id="aiDrop">Take it out of the house</button></div></div>`;
  $('#appInfoBody').innerHTML = html;
  wireAppButtons($('#appInfoBody'));
  const rm = $('#aiRemove');
  if (rm) rm.onclick = () => confirmSheet(`Take ${a.name} off your phone?`, 'It goes from your home screen. What you posted in it stays in the house, and you can get it again any time.', 'Remove', async () => {
    const r = await api('appsremove', { id: a.id });
    if (r.ok) { a.installed = false; const f = appFrames.get(a.id); if (f) { f.remove(); appFrames.delete(a.id); } toast('App Store', `${a.name} is off your phone`); }
    else toast('App Store', r.said || 'It didn\'t work.');
    appsStale(); drawAppInfo();
  });
  const dr = $('#aiDrop');
  if (dr) dr.onclick = () => confirmSheet(`Take ${a.name} out of the house?`, `Nobody will see it in the App Store or have it on their phone. ${a.origin === 'house' ? 'Its folder is moved aside (to apps-removed), not deleted' : 'It comes with the game, so it is only hidden'}; what people did in it is kept. You can put it back from the App Store.`, 'Take it out', async () => {
    const r = await api('appsdrop', { id: a.id });
    toast('App Store', r.said || (r.ok ? 'Done.' : 'It didn\'t work.'));
    if (r.ok) { const f = appFrames.get(a.id); if (f) { f.remove(); appFrames.delete(a.id); } appsStale(); back(); }
  });
}

// ------------------------------------------------------------------ the host's tools
function drawHostTools() {
  if (!HOUSE_APPS.manage) { $('#appHost').innerHTML = ''; return; }
  $('#appHost').innerHTML = `<div class="section">The house's apps</div><div class="card hosttools"><p class="about">You decide what's in this house's App Store. Drop an app's folder in the house's apps folder, or add one from this computer here. Friends get the apps from your game.</p>
    <div class="pills"><button class="pill accent" id="hAdd">${I.plus} Add an app</button><button class="pill" id="hNew">${I.compose} Make a new app</button><button class="pill" id="hFolder">Open the apps folder</button><button class="pill" id="hOut">Taken out</button></div></div>`;
  $('#hFolder').onclick = async () => said(await api('appsfolder', {}));
  $('#hAdd').onclick = addAppSheet;
  $('#hNew').onclick = () => {
    sheet(`<h3>Make a new app</h3><p class="sheetp">A new app is made from the example in the house's apps folder, which opens on your computer. Change its files (the guide is in the folder too) and it updates for everyone.</p><input class="field" id="newName" maxlength="40" placeholder="Its name, e.g. Chore chart"><div class="pills" style="padding-top:16px"><button class="pill accent" id="newGo">Make it</button></div>`);
    $('#newGo').onclick = async () => {
      const r = await api('appsnew', { name: $('#newName').value });
      if (!r.ok) { toast('App Store', r.said || 'It didn\'t work.'); return; }
      closeSheet(); toast('App Store', r.said); await loadApps(true); if (r.id) showAppInfo(r.id);
    };
    setTimeout(() => $('#newName').focus(), 300);
  };
  $('#hOut').onclick = async () => {
    sheet(`<h3>Taken out of the house</h3><div class="empty small">Looking…</div>`);
    const r = await api('appstakenout');
    sheet(`<h3>Taken out of the house</h3>` + ((r.apps || []).map(a => `<div class="row"><div class="meta"><b>${esc(a.name)}</b><span>${esc(a.author)} · version ${esc(a.version)}</span></div><button class="pill" data-back-in="${esc(a.id)}">Put back</button></div>`).join('') || '<div class="empty small">Nothing has been taken out.</div>'));
    $$('#sheet [data-back-in]').forEach(b => b.onclick = async () => { const x = await api('appsrestore', { id: b.dataset.backIn }); toast('App Store', x.said || 'Done.'); closeSheet(); appsStale(); });
  };
}
async function addAppSheet() {
  sheet(`<h3>Add an app</h3><div class="empty small">Looking for app folders in your Downloads, on your Desktop and in Documents…</div>`);
  let r;
  try { r = await api('appsfind'); } catch (e) { r = { found: [] }; }
  const found = r.found || [];
  sheet(`<h3>Add an app</h3><p class="sheetp">An app is a folder with an app.json in it. ${found.length ? 'These are on this computer:' : 'None were found in your Downloads, on your Desktop or in Documents.'}</p>`
    + found.map((f, i) => `<div class="row"><div class="meta"><b>${esc(f.name)}</b><span>${esc(f.description || '')}</span><span class="by">${esc(f.author)} · version ${esc(f.version)} · ${bytes(f.size)}</span><span class="by">${esc(f.path)}</span></div><button class="pill accent" data-add="${i}">${f.replaces ? 'Replace' : 'Add'}</button></div>`).join('')
    + `<p class="sheetp">Or put the folder in the house's apps folder yourself:</p><div class="pills"><button class="pill" id="addFolder">Open the apps folder</button></div>`);
  $('#addFolder').onclick = async () => said(await api('appsfolder', {}));
  $$('#sheet [data-add]').forEach(b => b.onclick = () => {
    const f = found[+b.dataset.add];
    const go = async () => { const x = await api('appsadd', { path: f.path }); closeSheet(); toast('App Store', x.said || 'Done.'); appsStale(); };
    if (f.replaces) confirmSheet(`Replace ${f.name}?`, 'The house already has an app of that name. It is moved aside (to apps-removed), not deleted, and this one takes its place. What people did in it is kept.', 'Replace', go);
    else go();
  });
}
