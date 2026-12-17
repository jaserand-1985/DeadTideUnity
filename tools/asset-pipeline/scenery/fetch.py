"""Fetch only the Quaternius files the scenery uses (models.json) from the CC0 mirror into tools/scenery/src,
keeping the mirror's folder layout, which run.js and textures.py read. Files already there are kept.
Run: python3 tools/scenery/fetch.py"""
import json, os, re, urllib.parse, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
CFG = json.load(open(os.path.join(HERE, 'models.json')))
SRC = os.path.join(HERE, 'src')

def get(rel):
    dst = os.path.join(SRC, rel)
    if os.path.exists(dst): return dst
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    url = CFG['mirror'] + urllib.parse.quote(rel)
    with urllib.request.urlopen(url, timeout=60) as r, open(dst + '.part', 'wb') as f: f.write(r.read())
    os.replace(dst + '.part', dst); print('fetched', rel); return dst

for folder, names in CFG['packs'].items():
    for n in names:
        if folder.endswith('OBJ/'):
            get(folder + n + '.obj'); mtl = open(get(folder + n + '.mtl'), encoding='utf-8', errors='replace').read()
            for t in sorted(set(re.findall(r'^\s*map_\w+\s+(?:-\S+\s+\S+\s+)*(\S+)\s*$', mtl, re.M))): get(folder + t)
        else:
            g = json.load(open(get(folder + n + '.gltf')))
            for u in [b['uri'] for b in g.get('buffers', [])] + [i['uri'] for i in g.get('images', []) if 'uri' in i]:
                if not u.startswith('data:'): get(folder + urllib.parse.unquote(u))
print('ok')
