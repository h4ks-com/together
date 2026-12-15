// The house apps' little toolkit. Every page loads it with <script src="/kit/kit.js"></script>.
// (See How to make an app.md for the whole story, and the example app.)
//   Kit.app             this app's name on the house's web (its folder's name); Kit.site is the same
//   await Kit.me()       { name, host, players }
//   await Kit.list(name, since)            { seq, items: [{ id, seq, by, time, reactions, ...your fields }] }
//   await Kit.add(name, fields)            the new item
//   await Kit.update(name, id, fields)     (your own items, or anything if you're the host)
//   await Kit.remove(name, id)
//   await Kit.react(name, id, emoji)       toggles your reaction
//   await Kit.get(key) / Kit.set(key, value)   a shared value
//   Kit.live(fn)         calls fn() now and whenever anything in this app changes (for anyone)
//   await Kit.upload(blob)                 { url }
//   await Kit.pick({ kinds: ['photo'], verb: 'Post' })   photos/videos from the phone, uploaded: [{ url, type }]
//   await Kit.notify(text, ['Sam'])        a notification on their phones (leave out the names: everyone here);
//                                          only people who have the app get it, never yourself
//   Kit.open(path)       opens another app (or a page of one), e.g. Kit.open('/forum/?t=abc')
//   Kit.tv(path)         asks for a page of this app on the TV (for everyone)
//   Kit.castVideo(path)  plays a video file of this app on the TV for everyone, in sync
//   Kit.esc(text), Kit.ago(time)
// A link to another app's page (<a href="/news/">) opens that app, as Kit.open does.
(function () {
  const site = location.pathname.split('/')[1] || 'search';
  const base = '/' + site + '/api/';
  async function j(method, path, body, type) {
    const r = await fetch(base + path, { method, headers: body !== undefined ? { 'Content-Type': type || 'application/json' } : {}, body: body === undefined ? undefined : (type ? body : JSON.stringify(body)) });
    if (!r.ok) throw new Error(await r.text());
    return r.json();
  }
  const Kit = {
    site,
    app: site,
    me: () => j('GET', 'me'),
    notify: (text, to) => j('POST', 'notify', to ? { text, to } : { text }),
    open: path => parent !== window ? parent.postMessage({ kit: 'open', path }, '*') : (location.href = path),
    list: (name, since = -1, limit = 500) => j('GET', `list/${name}?since=${since}&limit=${limit}`),
    add: (name, fields) => j('POST', `list/${name}`, fields),
    update: (name, id, fields) => j('POST', `list/${name}/${id}/update`, fields),
    remove: (name, id) => j('POST', `list/${name}/${id}/delete`, {}),
    react: (name, id, emoji = '♥') => j('POST', `list/${name}/${id}/react`, { emoji }),
    get: key => j('GET', `kv/${key}`),
    set: (key, value) => j('POST', `kv/${key}`, value),
    upload: blob => fetch(base + 'upload', { method: 'POST', headers: { 'Content-Type': blob.type || 'application/octet-stream' }, body: blob }).then(r => r.json()),
    live(fn) {
      let seq = -1, stopped = false;
      (async () => {
        while (!stopped) {
          try {
            const r = await fetch(base + 'wait?since=' + seq).then(r => r.json());
            if (r.seq !== seq) { seq = r.seq; await fn(); }
          } catch (e) { await new Promise(r => setTimeout(r, 2000)); }
        }
      })();
      return () => { stopped = true; };
    },
    pick(opts = {}) {
      return new Promise(resolve => {
        const id = Math.random().toString(36).slice(2);
        const got = [];
        let timer;
        function on(e) {
          const d = e.data || {};
          if (d.kit !== 'picked' || d.id !== id) return;
          Kit.upload(new Blob([d.data], { type: d.type })).then(r => {
            got.push({ url: r.url, type: d.type });
            clearTimeout(timer);
            timer = setTimeout(() => { window.removeEventListener('message', on); resolve(got); }, 700);
          });
        }
        window.addEventListener('message', on);
        parent.postMessage({ kit: 'pick', id, kinds: opts.kinds || null, verb: opts.verb || 'Choose' }, '*');
      });
    },
    tv: path => parent.postMessage({ kit: 'tv', path: path || location.pathname + location.search }, '*'),
    castVideo: path => parent.postMessage({ kit: 'castvideo', path }, '*'),
    esc: s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c])),
    ago(t) {
      const d = Date.now() / 1000 - t;
      if (d < 60) return 'just now';
      if (d < 3600) return Math.floor(d / 60) + ' min ago';
      if (d < 86400) return Math.floor(d / 3600) + ' h ago';
      return new Date(t * 1000).toLocaleDateString([], { day: 'numeric', month: 'short' });
    },
  };
  window.Kit = Kit;
  // tell the phone (or computer) where we are; obey its back and forward buttons
  const tell = () => parent !== window && parent.postMessage({ kit: 'nav', url: location.href, title: document.title }, '*');
  addEventListener('load', tell);
  addEventListener('popstate', tell);
  // tell the phone (or computer) when a text box has the cursor, so the game sends the keyboard here
  const typingNow = () => { const el = document.activeElement; return !!el && (el.tagName === 'TEXTAREA' || el.isContentEditable || (el.tagName === 'INPUT' && !/^(checkbox|radio|button|submit|reset|range|file|color|image)$/i.test(el.type))); };
  const tellTyping = () => parent !== window && parent.postMessage({ kit: 'typing', on: typingNow() }, '*');
  addEventListener('focusin', tellTyping);
  addEventListener('focusout', () => setTimeout(tellTyping, 0));
  // a link to another app opens that app (in its own frame), not inside this one
  addEventListener('click', e => {
    const a = e.target.closest && e.target.closest('a[href]');
    if (!a || e.defaultPrevented || parent === window) return;
    const u = new URL(a.getAttribute('href'), location.href);
    const other = u.pathname.split('/')[1];
    if (u.origin !== location.origin || !other || other === site) return;
    e.preventDefault();
    Kit.open(u.pathname + u.search + u.hash);
  });
  addEventListener('message', e => {
    if (e.source !== parent) return;
    if ((e.data || {}).kit === 'back') history.back();
    if ((e.data || {}).kit === 'forward') history.forward();
  });
})();
