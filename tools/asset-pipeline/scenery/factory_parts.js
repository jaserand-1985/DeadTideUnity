// Usage: node tools/scenery/factory_parts.js path/to/old_factory_free.glb
// Cuts the uploaded "old factory FREE" (dasy444, Sketchfab Standard) into roadside pieces for the Factory District map, in the
// arena factory's frame (origin at the middle of the open end, floor at 0, the hall running down -z):
//   www/scenery/factory_hall.glb            the hall without its pipework (walls, roof, doors, the containers inside)
//   www/scenery/container_{orange,grey,blue}.glb   one shipping container each, standing at the origin
// Their materials name their textures, which are the arena factory's own (www/scenery/factory.glb): copied once into
// www/scenery/tex/factory_*.webp here, so the halls, the containers and nothing else load them a second time.
const { chromium } = require('playwright'); const fs = require('fs'), path = require('path');
const SRC = process.argv[2]; if (!SRC || !fs.existsSync(SRC)) { console.error('usage: node tools/scenery/factory_parts.js old_factory_free.glb'); process.exit(1); }
const ROOT = path.join(__dirname, '../..'), HOST = 'http://scenery.local/', OUT = path.join(ROOT, 'www/scenery');
const MIME = { '.html': 'text/html', '.js': 'text/javascript' };

// the arena factory's textures, by material: Material.00N's colour map -> factory_M00N.webp, the containers' shared normal map -> factory_container_n.webp
function copyTextures() {
  const b = fs.readFileSync(path.join(OUT, 'factory.glb')), len = b.readUInt32LE(12), j = JSON.parse(b.subarray(20, 20 + len)), bin = 20 + len + 8;
  const img = t => { const tex = j.textures[t.index], src = tex.source ?? tex.extensions.EXT_texture_webp.source, im = j.images[src], bv = j.bufferViews[im.bufferView];
    return { data: b.subarray(bin + (bv.byteOffset || 0), bin + (bv.byteOffset || 0) + bv.byteLength), mime: im.mimeType }; };
  fs.mkdirSync(path.join(OUT, 'tex'), { recursive: true }); const done = {};
  for (const m of j.materials) {
    const p = m.pbrMetallicRoughness || {}, key = 'factory_' + m.name.replace('Material.', 'M');
    for (const [name, t] of [[key, p.baseColorTexture], ['factory_container_n', m.normalTexture]]) {
      if (!t || done[name]) continue; const { data, mime } = img(t); if (mime !== 'image/webp') throw new Error(name + ' is ' + mime);
      fs.writeFileSync(path.join(OUT, 'tex', name + '.webp'), data); done[name] = data.length;
    }
  }
  return done;
}
(async () => {
  const tex = copyTextures(); for (const [k, n] of Object.entries(tex)) console.log((k + '.webp').padEnd(28), (n / 1024).toFixed(0).padStart(5), 'KB');
  const b = await chromium.launch(); const pg = await b.newPage(); const errs = []; pg.on('pageerror', e => errs.push(e.message)); pg.on('console', m => m.type() === 'error' && errs.push(m.text()));
  await pg.route(HOST + '**', r => { const u = new URL(r.request().url()).pathname;
    const f = u === '/src.glb' ? path.resolve(SRC) : path.join(ROOT, decodeURIComponent(u));
    if (!(f === path.resolve(SRC) || f.startsWith(ROOT)) || !fs.existsSync(f)) return r.fulfill({ status: 404 });
    r.fulfill({ body: fs.readFileSync(f), contentType: MIME[path.extname(f)] || 'application/octet-stream' }); });
  await pg.goto(HOST + 'tools/scenery/factory_parts.html'); await pg.waitForFunction(() => window.ready, null, { timeout: 30000 });
  const { out, stats } = await pg.evaluate(() => window.cut('/src.glb'));
  for (const [k, b64] of Object.entries(out)) { const buf = Buffer.from(b64, 'base64'); fs.writeFileSync(path.join(OUT, k + '.glb'), buf); console.log((k + '.glb').padEnd(28), (buf.length / 1024).toFixed(0).padStart(5), 'KB', Math.round(stats[k]), 'tris'); }
  console.log('hall bounds', JSON.stringify(stats.bounds), 'errors', errs); await b.close();
})();
