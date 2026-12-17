"""Shared texture library for the scenery models: every colour, normal and roughness map the kept materials use,
written once to www/scenery/tex/<image name>.webp at up to 1024 px, however many models share it (trees share their
bark, buildings their brick and trim). The GLBs made by run.js carry only the names (material extras), and the game
loads each texture once. Run after fetch.py: python3 tools/scenery/textures.py
"""
import json, os, re, urllib.parse
from PIL import Image, ImageStat

HERE = os.path.dirname(os.path.abspath(__file__))
CFG = json.load(open(os.path.join(HERE, 'models.json')))
SRC = os.path.join(HERE, 'src')
OUT = os.path.join(HERE, '..', '..', 'www', 'scenery', 'tex')
DROP = re.compile(r'Interior|FakeInterior|Asphalt')  # the same materials export.html drops
MAX = 1024
os.makedirs(OUT, exist_ok=True)

want = {}  # image file -> (kind, has alpha)
for folder, names in CFG['packs'].items():
    if folder.endswith('OBJ/'): continue
    for n in names:
        g = json.load(open(os.path.join(SRC, folder, n + '.gltf')))
        uri = lambda t: os.path.join(SRC, folder, urllib.parse.unquote(g['images'][g['textures'][t['index']]['source']]['uri']))
        for m in g['materials']:
            if DROP.search(m.get('name', '')): continue
            p = m.get('pbrMetallicRoughness', {})
            if 'baseColorTexture' in p: want[uri(p['baseColorTexture'])] = ('c', m.get('alphaMode') == 'MASK' and not m['name'].startswith('Bark'))
            if 'normalTexture' in m: want[uri(m['normalTexture'])] = ('n', False)
            if 'metallicRoughnessTexture' in p: want[uri(p['metallicRoughnessTexture'])] = ('orm', False)

total = 0
for src, (kind, alpha) in sorted(want.items()):
    im = Image.open(src); im = im.convert('RGBA' if alpha else 'RGB')
    if kind == 'orm' and ImageStat.Stat(im.getchannel('R')).mean[0] < 40:
        im = Image.merge('RGB', (Image.new('L', im.size, 255), im.getchannel('G'), im.getchannel('B')))  # no occlusion baked in (T_Dirt): leave the AO channel white
    s = min(1, MAX / max(im.size))
    if s < 1: im = im.resize((round(im.width * s), round(im.height * s)), Image.LANCZOS)
    dst = os.path.join(OUT, os.path.splitext(os.path.basename(src))[0] + '.webp')
    im.save(dst, quality={'c': 88, 'n': 92, 'orm': 90}[kind], alpha_quality=100, method=6)
    total += os.path.getsize(dst); print(f'{os.path.basename(dst):36s} {kind:3s} {im.size[0]}x{im.size[1]} {os.path.getsize(dst) // 1024:5d} KB')
print(len(want), 'textures', round(total / 1e6, 2), 'MB')
