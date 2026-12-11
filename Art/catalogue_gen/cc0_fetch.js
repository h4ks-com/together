// Downloads free (CC0) models from Poly Haven for the build catalogue: the glTF at 1k textures, each into its own
// folder under Downloads_untrusted/polyhaven/<asset>/, checked against the checksum Poly Haven publishes.
// Which models: Art/catalogue_gen/cc0_items.json.   node Art/catalogue_gen/cc0_fetch.js [category]
// Nothing about this project is sent: only the asset names, with a generic client name.
const fs = require('fs'), path = require('path'), crypto = require('crypto');

const HERE = __dirname;
const ROOT = path.join(HERE, '..', '..');
const DEST = path.join(ROOT, 'Downloads_untrusted', 'polyhaven');
const AGENT = { 'User-Agent': 'asset-browser/1.0' };
const spec = JSON.parse(fs.readFileSync(path.join(HERE, 'cc0_items.json'), 'utf8'));
const onlyCat = process.argv[2];

async function get(url, tries = 4) {
  for (let i = 0; ; i++) {
    try {
      const r = await fetch(url, { headers: AGENT });
      if (!r.ok) throw new Error('HTTP ' + r.status);
      return Buffer.from(await r.arrayBuffer());
    } catch (e) {
      if (i >= tries - 1) throw e;
      await new Promise(ok => setTimeout(ok, 1500 * (i + 1)));
    }
  }
}

async function file(url, md5, to) {
  if (fs.existsSync(to) && crypto.createHash('md5').update(fs.readFileSync(to)).digest('hex') === md5) return false;
  const data = await get(url);
  const got = crypto.createHash('md5').update(data).digest('hex');
  if (md5 && got !== md5) throw new Error('checksum mismatch for ' + url);
  fs.mkdirSync(path.dirname(to), { recursive: true });
  fs.writeFileSync(to, data);
  return true;
}

(async () => {
  let ok = 0, failed = [];
  for (const it of spec.items) {
    if (onlyCat && it.cat !== onlyCat && it.id !== onlyCat) continue;
    const dir = path.join(DEST, it.src);
    try {
      const info = JSON.parse((await get('https://api.polyhaven.com/files/' + it.src)).toString('utf8'));
      const g = info.gltf && info.gltf['1k'] && info.gltf['1k'].gltf;
      if (!g) throw new Error('no 1k glTF');
      let fresh = await file(g.url, g.md5, path.join(dir, it.src + '.gltf'));
      for (const [rel, inc] of Object.entries(g.include || {})) {
        if (rel.includes('..') || path.isAbsolute(rel)) throw new Error('odd path ' + rel);
        if (/_(nor_gl|nor_dx|arm|rough|metal)_\dk\.\w+$/i.test(rel)) continue;      // the game only paints with the colour picture
        fresh = (await file(inc.url, inc.md5, path.join(dir, rel))) || fresh;
      }
      ok++;
      console.log((fresh ? 'fetched ' : 'have    ') + it.src);
    } catch (e) {
      failed.push(it.src + ': ' + e.message);
      console.log('FAILED  ' + it.src + ': ' + e.message);
    }
  }
  console.log(`[cc0] ${ok} models ready, ${failed.length} failed`);
})();
