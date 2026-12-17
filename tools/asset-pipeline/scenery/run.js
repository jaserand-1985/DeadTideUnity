// Usage: python3 tools/scenery/fetch.py (the kit files listed in models.json, from the CC0 Quaternius mirror at
// github.com/tilakpatell/tilakverse-assets, into tools/scenery/src), python3 tools/scenery/textures.py (their textures,
// shared, into www/scenery/tex), then: node tools/scenery/run.js (the page reads the repository's files straight from disk)
const { chromium } = require('playwright'); const fs = require('fs'), path = require('path');
const ROOT = path.join(__dirname, '../..'), HOST = 'http://scenery.local/', SRC = process.env.SRC || 'tools/scenery/src', OUT = path.join(ROOT, 'www/scenery');
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.gltf': 'model/gltf+json', '.bin': 'application/octet-stream', '.png': 'image/png', '.jpg': 'image/jpeg', '.obj': 'text/plain', '.mtl': 'text/plain' };
const { packs } = require('./models.json');
const jobs = Object.entries(packs).flatMap(([dir, names]) => names.map(n => ({ name: n, src: `${SRC}/${dir}${n}${dir.endsWith('OBJ/') ? '.obj' : '.gltf'}` })));
(async () => {
  const b = await chromium.launch(); const pg = await b.newPage(); const errs = []; pg.on('pageerror', e => errs.push(e.message)); pg.on('console', m => m.type() === 'error' && errs.push(m.text()));
  await pg.route(HOST + '**', r => { const f = path.join(ROOT, decodeURIComponent(new URL(r.request().url()).pathname));
    if (!f.startsWith(ROOT) || !fs.existsSync(f)) return r.fulfill({ status: 404 }); r.fulfill({ body: fs.readFileSync(f), contentType: MIME[path.extname(f)] || 'application/octet-stream' }); });
  await pg.goto(HOST + 'tools/scenery/export.html'); await pg.waitForFunction(() => window.ready, null, { timeout: 30000 });
  const out = await pg.evaluate(([j, t]) => window.convert(j.map(x => ({ name: x.name, src: encodeURI('../../' + x.src) })), t), [jobs, 512]);
  fs.mkdirSync(OUT, { recursive: true }); let total = 0;
  for (const [k, r] of Object.entries(out)) { const buf = Buffer.from(r.b64, 'base64'); fs.writeFileSync(path.join(OUT, k + '.glb'), buf); total += buf.length; console.log(k.padEnd(24), String(r.tris).padStart(6), 'tris', (buf.length / 1024).toFixed(0).padStart(5), 'KB'); }
  console.log('total', (total / 1e6).toFixed(2), 'MB', 'errors', errs); await b.close();
})();
