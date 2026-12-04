// The catalogue review page: every model as a picture; click one to turn it around in 3D; mark it good or for redoing,
// with a note. Verdicts are saved to Art/catalogue/review.json.   node review_server.js  ->  http://127.0.0.1:8765/
const http = require('http'), fs = require('fs'), path = require('path');
const ROOT = path.join(__dirname, '..', 'catalogue');
const ITEMS = JSON.parse(fs.readFileSync(path.join(__dirname, 'items.json'), 'utf8')).items;
const REVIEW = path.join(ROOT, 'review.json');
const types = { '.png': 'image/png', '.glb': 'model/gltf-binary', '.json': 'application/json', '.html': 'text/html; charset=utf-8' };

function page() {
  const verdicts = fs.existsSync(REVIEW) ? JSON.parse(fs.readFileSync(REVIEW, 'utf8')) : {};
  const ready = ITEMS.filter(i => fs.existsSync(path.join(ROOT, 'final', i.cat, i.id + '.glb')));
  const cats = [...new Set(ready.map(i => i.cat))];
  const card = i => {
    const v = verdicts[i.id] || {};
    return `<div class="card ${v.verdict || ''}" data-id="${i.id}" data-cat="${i.cat}">
      <img src="/final/${i.cat}/${i.id}.png" loading="lazy" onclick="openModel('${i.cat}','${i.id}')">
      <div class="name">${i.p}</div>
      <div class="row"><button onclick="mark('${i.id}','good')">Looks good</button><button onclick="mark('${i.id}','redo')">Redo</button></div>
      <input placeholder="note (what's wrong)" value="${(v.note || '').replace(/"/g, '&quot;')}" onchange="note('${i.id}', this.value)"></div>`;
  };
  return `<!doctype html><html><head><meta charset="utf-8"><title>Together catalogue review</title>
<script type="module" src="https://ajax.googleapis.com/ajax/libs/model-viewer/4.0.0/model-viewer.min.js"></script>
<style>
body{font-family:Segoe UI,sans-serif;background:#2a1730;color:#ffe3f5;margin:0;padding:18px}
h1{margin:0 0 6px} .hint{opacity:.8;margin-bottom:12px} h2{margin:22px 0 8px;text-transform:capitalize}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:12px}
.card{background:#4b2650;border-radius:12px;padding:8px;border:3px solid transparent}
.card.good{border-color:#7fd49a}.card.redo{border-color:#ff7a9c}
.card img{width:100%;aspect-ratio:1;object-fit:contain;background:#f7eef2;border-radius:8px;cursor:pointer}
.name{font-size:13px;margin:6px 0;min-height:34px}
.row{display:flex;gap:6px}.row button{flex:1;border:0;border-radius:8px;padding:6px;background:#c2185b;color:#fff;cursor:pointer;font-size:14px}
.row button:first-child{background:#3d8a5a}
input{width:100%;box-sizing:border-box;margin-top:6px;border-radius:6px;border:0;padding:5px;font-size:13px}
#view{position:fixed;inset:0;background:rgba(20,8,24,.92);display:none;flex-direction:column;align-items:center;justify-content:center}
#view model-viewer{width:min(90vw,900px);height:78vh;background:#f7eef2;border-radius:14px}
#view .bar{margin-top:10px;font-size:18px}
#count{font-weight:bold}
</style></head><body>
<h1>Catalogue review</h1>
<div class="hint">Click a picture to turn the model around in 3D (drag to rotate, scroll to zoom, Esc to close). <span id="count"></span></div>
${cats.map(c => `<h2>${c}</h2><div class="grid">${ready.filter(i => i.cat === c).map(card).join('')}</div>`).join('')}
<div id="view" onclick="if(event.target.id==='view')closeModel()"><model-viewer id="mv" camera-controls auto-rotate shadow-intensity="1" exposure="1.1"></model-viewer><div class="bar" id="vname"></div></div>
<script>
const verdicts = ${JSON.stringify(verdicts)};
function save(){ fetch('/save',{method:'POST',body:JSON.stringify(verdicts)}); count(); }
function mark(id,v){ verdicts[id]=Object.assign(verdicts[id]||{}, {verdict:v}); const c=document.querySelector('[data-id="'+id+'"]'); c.classList.remove('good','redo'); c.classList.add(v); save(); }
function note(id,t){ verdicts[id]=Object.assign(verdicts[id]||{}, {note:t}); save(); }
function openModel(cat,id){ document.getElementById('mv').src='/final/'+cat+'/'+id+'.glb'; document.getElementById('vname').textContent=id; document.getElementById('view').style.display='flex'; }
function closeModel(){ document.getElementById('view').style.display='none'; }
document.addEventListener('keydown',e=>{ if(e.key==='Escape') closeModel(); });
function count(){ const v=Object.values(verdicts); document.getElementById('count').textContent = v.filter(x=>x.verdict==='good').length+' good, '+v.filter(x=>x.verdict==='redo').length+' to redo, of ${ready.length}'; }
count();
</script></body></html>`;
}

http.createServer((req, res) => {
  if (req.method === 'POST' && req.url === '/save') {
    let b = ''; req.on('data', c => b += c); req.on('end', () => { fs.writeFileSync(REVIEW, JSON.stringify(JSON.parse(b), null, 1)); res.end('ok'); });
    return;
  }
  if (req.url === '/' || req.url === '/index.html') { res.writeHead(200, { 'Content-Type': types['.html'] }); res.end(page()); return; }
  const file = path.normalize(path.join(ROOT, decodeURIComponent(req.url.split('?')[0])));
  if (!file.startsWith(ROOT) || !fs.existsSync(file)) { res.writeHead(404); res.end(); return; }
  res.writeHead(200, { 'Content-Type': types[path.extname(file)] || 'application/octet-stream' });
  fs.createReadStream(file).pipe(res);
}).listen(8765, '127.0.0.1', () => console.log('review page: http://127.0.0.1:8765/'));
