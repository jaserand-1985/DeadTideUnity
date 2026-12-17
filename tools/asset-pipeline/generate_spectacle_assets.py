#!/usr/bin/env python3
"""
Procedural High-Detail glTF 2.0 (.glb) Generator for Dead Tide Unity 6.7 LTS
Generates:
  - 5 real 3D weapon pickups from tools/asset-pipeline/bake/guns.json
  - Sculpted articulated MagmaTitan kaiju boss (Torso, Head, Jaw, ArmL/R, LegL/R, Tail)
  - ExplosiveBarrel, SupplyCrate, MegaCache (with embedded procedural PNG PBR textures)
  - BridgeTower, BridgeTrussSegment, JerseyBarrier, WreckedCar, Gravestone, IronFence, SandstoneMesa
Stdlib + PIL only; 100% deterministic; zero WebP.
"""

import io
import json
import math
import os
import random
import struct
from PIL import Image, ImageDraw

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
GUNS_JSON = os.path.join(SCRIPT_DIR, "bake", "guns.json")
PROPS_DIR = os.path.join(REPO_ROOT, "Assets", "Art", "Props")
BOSSES_DIR = os.path.join(REPO_ROOT, "Assets", "Art", "Bosses")


def clamp(v, lo, hi):
    return lo if v < lo else hi if v > hi else v


def v_add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def v_sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def v_mul(a, s):
    return (a[0] * s, a[1] * s, a[2] * s)


def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def v_norm(a):
    l = math.sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2])
    if l < 1e-8:
        return (0.0, 1.0, 0.0)
    return (a[0] / l, a[1] / l, a[2] / l)


def png_bytes(img):
    buf = io.BytesIO()
    img.save(buf, format="PNG", optimize=True)
    return buf.getvalue()


class MeshBuilder:
    def __init__(self, has_uv=True, has_color=True):
        self.has_uv = has_uv
        self.has_color = has_color
        self.positions = []
        self.normals = []
        self.uvs = []
        self.colors = []
        self.indices = []

    def add_triangle_flat(self, p0, p1, p2, col=(1.0, 1.0, 1.0, 1.0), uv0=(0, 0), uv1=(1, 0), uv2=(0, 1), col1=None, col2=None):
        n = v_norm(v_cross(v_sub(p1, p0), v_sub(p2, p0)))
        c0 = col
        c1 = col1 if col1 is not None else col
        c2 = col2 if col2 is not None else col
        base = len(self.positions)
        self.positions.extend([p0, p1, p2])
        self.normals.extend([n, n, n])
        self.uvs.extend([uv0, uv1, uv2])
        self.colors.extend([c0, c1, c2])
        self.indices.extend([base, base + 1, base + 2])

    def add_indexed_mesh(self, verts, tris, colors=None, uvs=None, smooth=True):
        if smooth:
            accum = [(0.0, 0.0, 0.0)] * len(verts)
            for i0, i1, i2 in tris:
                p0, p1, p2 = verts[i0], verts[i1], verts[i2]
                fn = v_cross(v_sub(p1, p0), v_sub(p2, p0))
                accum[i0] = v_add(accum[i0], fn)
                accum[i1] = v_add(accum[i1], fn)
                accum[i2] = v_add(accum[i2], fn)
            norms = [v_norm(n) for n in accum]
            base = len(self.positions)
            for idx, v in enumerate(verts):
                self.positions.append(v)
                self.normals.append(norms[idx])
                self.uvs.append(uvs[idx] if uvs else (0.0, 0.0))
                c = colors[idx] if colors else (0.5, 0.5, 0.5, 1.0)
                if len(c) == 3:
                    c = (c[0], c[1], c[2], 1.0)
                self.colors.append(c)
            for i0, i1, i2 in tris:
                self.indices.extend([base + i0, base + i1, base + i2])
        else:
            for i0, i1, i2 in tris:
                c0 = colors[i0] if colors else (0.5, 0.5, 0.5, 1.0)
                c1 = colors[i1] if colors else c0
                c2 = colors[i2] if colors else c0
                if len(c0) == 3: c0 = (c0[0], c0[1], c0[2], 1.0)
                if len(c1) == 3: c1 = (c1[0], c1[1], c1[2], 1.0)
                if len(c2) == 3: c2 = (c2[0], c2[1], c2[2], 1.0)
                uv0 = uvs[i0] if uvs else (0.0, 0.0)
                uv1 = uvs[i1] if uvs else (1.0, 0.0)
                uv2 = uvs[i2] if uvs else (0.0, 1.0)
                self.add_triangle_flat(verts[i0], verts[i1], verts[i2], c0, uv0, uv1, uv2, c1, c2)

    def add_box(self, center, size, col=(0.5, 0.5, 0.5, 1.0), rot_euler=(0.0, 0.0, 0.0), uv_box=True):
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        corners = [
            (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
            (-hx, -hy,  hz), (hx, -hy,  hz), (hx, hy,  hz), (-hx, hy,  hz),
        ]
        corners = [rotate_euler(v, rot_euler) for v in corners]
        corners = [v_add(v, center) for v in corners]
        # Faces in CCW outward winding
        faces = [
            (4, 5, 6, 7),  # +Z
            (1, 0, 3, 2),  # -Z
            (5, 1, 2, 6),  # +X
            (0, 4, 7, 3),  # -X
            (7, 6, 2, 3),  # +Y
            (0, 1, 5, 4),  # -Y
        ]
        for a, b, c, d in faces:
            self.add_triangle_flat(corners[a], corners[b], corners[c], col, (0, 1), (1, 1), (1, 0))
            self.add_triangle_flat(corners[a], corners[c], corners[d], col, (0, 1), (1, 0), (0, 0))

    def add_cylinder(self, p0, p1, r0, r1, segs=18, col=(0.5, 0.5, 0.5, 1.0), caps=True, smooth=True, uv_cyl=True):
        axis = v_sub(p1, p0)
        up = v_norm(axis)
        ref = (1.0, 0.0, 0.0) if abs(up[0]) < 0.85 else (0.0, 0.0, 1.0)
        tx = v_norm(v_cross(up, ref))
        tz = v_norm(v_cross(up, tx))

        verts = []
        uvs = []
        colors = []
        tris = []
        # Bottom ring (0..segs), Top ring (segs+1..2*segs+1)
        for ring_i, (cp, rad, vv) in enumerate([(p0, r0, 1.0), (p1, r1, 0.0)]):
            for s in range(segs + 1):
                ang = (s / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                off = v_add(v_mul(tx, ca * rad), v_mul(tz, sa * rad))
                verts.append(v_add(cp, off))
                uvs.append((s / segs, vv))
                colors.append(col)

        stride = segs + 1
        for s in range(segs):
            a = s
            b = s + 1
            c = stride + s + 1
            d = stride + s
            # Outward winding (note tx x tz = up? Check: cross(up, ref) = tx; cross(up, tx) = tz => (tx, up, tz) left/right handed):
            # Determinant check: cross(tx, tz) is parallel to up
            tris.append((a, c, b))
            tris.append((a, d, c))

        # Check face winding against outward radial direction
        if tris:
            i0, i1, i2 = tris[0]
            fn = v_cross(v_sub(verts[i1], verts[i0]), v_sub(verts[i2], verts[i0]))
            outward = v_sub(verts[i0], p0)
            if fn[0] * outward[0] + fn[1] * outward[1] + fn[2] * outward[2] < 0:
                tris = [(a, c, b) for (a, b, c) in tris]

        self.add_indexed_mesh(verts, tris, colors=colors, uvs=uvs, smooth=smooth)

        if caps:
            for is_top, (cp, rad) in enumerate([(p0, r0), (p1, r1)]):
                if rad <= 1e-5:
                    continue
                n_cap = up if is_top else v_mul(up, -1.0)
                base = len(self.positions)
                self.positions.append(cp)
                self.normals.append(n_cap)
                self.uvs.append((0.5, 0.5))
                self.colors.append(col)
                for s in range(segs + 1):
                    ang = (s / segs) * math.tau
                    ca, sa = math.cos(ang), math.sin(ang)
                    off = v_add(v_mul(tx, ca * rad), v_mul(tz, sa * rad))
                    self.positions.append(v_add(cp, off))
                    self.normals.append(n_cap)
                    self.uvs.append((0.5 + 0.45 * ca, 0.5 + 0.45 * sa))
                    self.colors.append(col)
                for s in range(segs):
                    pA = self.positions[base]
                    pB = self.positions[base + 1 + s]
                    pC = self.positions[base + 2 + s]
                    fn = v_cross(v_sub(pB, pA), v_sub(pC, pA))
                    dot = fn[0] * n_cap[0] + fn[1] * n_cap[1] + fn[2] * n_cap[2]
                    if dot >= 0:
                        self.indices.extend([base, base + 1 + s, base + 2 + s])
                    else:
                        self.indices.extend([base, base + 2 + s, base + 1 + s])

    def add_loft(self, rings, smooth=True, close_start=True, close_end=True, colors_rings=None, uvs_rings=None):
        """
        Loft a closed tube across rings of equal length N.
        """
        n_rings = len(rings)
        n_pts = len(rings[0])
        verts = []
        cols = []
        uvs = []
        tris = []

        for r in range(n_rings):
            for i in range(n_pts):
                verts.append(rings[r][i])
                cols.append(colors_rings[r][i] if colors_rings else (0.5, 0.5, 0.5, 1.0))
                uvs.append(uvs_rings[r][i] if uvs_rings else (i / n_pts, r / max(1, n_rings - 1)))

        for r in range(n_rings - 1):
            row0 = r * n_pts
            row1 = (r + 1) * n_pts
            for i in range(n_pts):
                j = (i + 1) % n_pts
                a = row0 + i
                b = row0 + j
                c = row1 + j
                d = row1 + i
                tris.append((a, b, c))
                tris.append((a, c, d))

        # Verify signed volume / outward normal vs ring center
        if tris:
            mid_r = n_rings // 2
            cx = sum(v[0] for v in rings[mid_r]) / n_pts
            cy = sum(v[1] for v in rings[mid_r]) / n_pts
            cz = sum(v[2] for v in rings[mid_r]) / n_pts
            test_i = (mid_r * n_pts)
            t0 = test_i
            t1 = test_i + 1
            t2 = min(len(verts) - 1, test_i + n_pts)
            if t2 != t0 and t2 != t1:
                fn = v_cross(v_sub(verts[t1], verts[t0]), v_sub(verts[t2], verts[t0]))
                out = v_sub(verts[t0], (cx, cy, cz))
                if fn[0] * out[0] + fn[1] * out[1] + fn[2] * out[2] < 0:
                    tris = [(a, c, b) for (a, b, c) in tris]

        if close_start:
            cx = sum(v[0] for v in rings[0]) / n_pts
            cy = sum(v[1] for v in rings[0]) / n_pts
            cz = sum(v[2] for v in rings[0]) / n_pts
            c_idx = len(verts)
            verts.append((cx, cy, cz))
            cols.append(colors_rings[0][0] if colors_rings else (0.5, 0.5, 0.5, 1.0))
            uvs.append((0.5, 0.0))
            nxt_c = (
                sum(v[0] for v in rings[1]) / n_pts,
                sum(v[1] for v in rings[1]) / n_pts,
                sum(v[2] for v in rings[1]) / n_pts,
            )
            out_dir = v_sub((cx, cy, cz), nxt_c)
            for i in range(n_pts):
                j = (i + 1) % n_pts
                fn = v_cross(v_sub(verts[i], verts[c_idx]), v_sub(verts[j], verts[c_idx]))
                if fn[0] * out_dir[0] + fn[1] * out_dir[1] + fn[2] * out_dir[2] >= 0:
                    tris.append((c_idx, i, j))
                else:
                    tris.append((c_idx, j, i))

        if close_end:
            last = (n_rings - 1) * n_pts
            cx = sum(v[0] for v in rings[-1]) / n_pts
            cy = sum(v[1] for v in rings[-1]) / n_pts
            cz = sum(v[2] for v in rings[-1]) / n_pts
            c_idx = len(verts)
            verts.append((cx, cy, cz))
            cols.append(colors_rings[-1][0] if colors_rings else (0.5, 0.5, 0.5, 1.0))
            uvs.append((0.5, 1.0))
            prv_c = (
                sum(v[0] for v in rings[-2]) / n_pts,
                sum(v[1] for v in rings[-2]) / n_pts,
                sum(v[2] for v in rings[-2]) / n_pts,
            )
            out_dir = v_sub((cx, cy, cz), prv_c)
            for i in range(n_pts):
                j = (i + 1) % n_pts
                fn = v_cross(v_sub(verts[last + i], verts[c_idx]), v_sub(verts[last + j], verts[c_idx]))
                if fn[0] * out_dir[0] + fn[1] * out_dir[1] + fn[2] * out_dir[2] >= 0:
                    tris.append((c_idx, last + i, last + j))
                else:
                    tris.append((c_idx, last + j, last + i))

        self.add_indexed_mesh(verts, tris, colors=cols, uvs=uvs, smooth=smooth)

    def add_spike(self, base_center, tip, base_rx, base_rz, sides=6, col=(1.0, 0.25, 0.0, 1.0), base_col=None):
        if base_col is None:
            base_col = col
        axis = v_norm(v_sub(tip, base_center))
        ref = (1.0, 0.0, 0.0) if abs(axis[0]) < 0.85 else (0.0, 0.0, 1.0)
        tx = v_norm(v_cross(axis, ref))
        tz = v_norm(v_cross(axis, tx))

        ring = []
        for s in range(sides):
            ang = (s / sides) * math.tau
            p = v_add(base_center, v_add(v_mul(tx, math.cos(ang) * base_rx), v_mul(tz, math.sin(ang) * base_rz)))
            ring.append(p)
        mid = v_add(base_center, v_mul(v_sub(tip, base_center), 0.52))
        ring_mid = [v_add(mid, v_mul(v_sub(p, base_center), 0.45)) for p in ring]

        for s in range(sides):
            ns = (s + 1) % sides
            # Base quad split into 2 tris
            self._orient_and_add_tri(ring[s], ring[ns], ring_mid[ns], base_center, base_col, base_col, col)
            self._orient_and_add_tri(ring[s], ring_mid[ns], ring_mid[s], base_center, base_col, col, col)
            # Tip tri
            self._orient_and_add_tri(ring_mid[s], ring_mid[ns], tip, base_center, col, col, col)

    def _orient_and_add_tri(self, p0, p1, p2, inside_ref, c0, c1, c2):
        fn = v_cross(v_sub(p1, p0), v_sub(p2, p0))
        out = v_sub(p0, inside_ref)
        if fn[0] * out[0] + fn[1] * out[1] + fn[2] * out[2] < 0:
            p1, p2 = p2, p1
            c1, c2 = c2, c1
        self.add_triangle_flat(p0, p1, p2, c0, (0, 0), (1, 0), (0, 1), c1, c2)


def rotate_euler(v, euler_rad):
    rx, ry, rz = euler_rad
    x, y, z = v
    if rx != 0.0:
        c, s = math.cos(rx), math.sin(rx)
        y, z = y * c - z * s, y * s + z * c
    if ry != 0.0:
        c, s = math.cos(ry), math.sin(ry)
        x, z = x * c + z * s, -x * s + z * c
    if rz != 0.0:
        c, s = math.cos(rz), math.sin(rz)
        x, y = x * c - y * s, x * s + y * c
    return (x, y, z)


class GlbWriter:
    def __init__(self):
        self.bin = bytearray()
        self.buffer_views = []
        self.accessors = []
        self.images = []
        self.textures = []
        self.materials = []
        self.meshes = []
        self.nodes = []

    def _append_bytes(self, data, target=None):
        while len(self.bin) % 4 != 0:
            self.bin.append(0)
        offset = len(self.bin)
        self.bin.extend(data)
        bv = {"buffer": 0, "byteOffset": offset, "byteLength": len(data)}
        if target is not None:
            bv["target"] = target
        idx = len(self.buffer_views)
        self.buffer_views.append(bv)
        return idx

    def add_image_png(self, png_data):
        bv = self._append_bytes(png_data)
        img_idx = len(self.images)
        self.images.append({"bufferView": bv, "mimeType": "image/png"})
        tex_idx = len(self.textures)
        self.textures.append({"source": img_idx})
        return tex_idx

    def add_material(self, name="Mat", base_color=(1, 1, 1, 1), metallic=0.1, roughness=0.6, tex_idx=None, emissive=None):
        mat = {
            "name": name,
            "pbrMetallicRoughness": {
                "baseColorFactor": [float(c) for c in base_color],
                "metallicFactor": float(metallic),
                "roughnessFactor": float(roughness),
            },
        }
        if tex_idx is not None:
            mat["pbrMetallicRoughness"]["baseColorTexture"] = {"index": tex_idx}
        if emissive is not None:
            mat["emissiveFactor"] = [float(e) for e in emissive]
        idx = len(self.materials)
        self.materials.append(mat)
        return idx

    def add_mesh(self, name, mb: MeshBuilder, material_idx=0):
        pos_data = bytearray()
        min_p = [1e9, 1e9, 1e9]
        max_p = [-1e9, -1e9, -1e9]
        for x, y, z in mb.positions:
            pos_data.extend(struct.pack("<fff", x, y, z))
            if x < min_p[0]: min_p[0] = x
            if y < min_p[1]: min_p[1] = y
            if z < min_p[2]: min_p[2] = z
            if x > max_p[0]: max_p[0] = x
            if y > max_p[1]: max_p[1] = y
            if z > max_p[2]: max_p[2] = z

        norm_data = bytearray()
        for nx, ny, nz in mb.normals:
            norm_data.extend(struct.pack("<fff", nx, ny, nz))

        idx_data = bytearray()
        for idx in mb.indices:
            idx_data.extend(struct.pack("<I", idx))

        bv_pos = self._append_bytes(pos_data, 34962)
        bv_norm = self._append_bytes(norm_data, 34962)
        bv_idx = self._append_bytes(idx_data, 34963)

        acc_pos = len(self.accessors)
        self.accessors.append({
            "bufferView": bv_pos, "byteOffset": 0, "componentType": 5126,
            "count": len(mb.positions), "type": "VEC3",
            "min": [float(v) for v in min_p], "max": [float(v) for v in max_p]
        })
        acc_norm = len(self.accessors)
        self.accessors.append({
            "bufferView": bv_norm, "byteOffset": 0, "componentType": 5126,
            "count": len(mb.normals), "type": "VEC3"
        })
        acc_idx = len(self.accessors)
        self.accessors.append({
            "bufferView": bv_idx, "byteOffset": 0, "componentType": 5125,
            "count": len(mb.indices), "type": "SCALAR"
        })

        attrs = {"POSITION": acc_pos, "NORMAL": acc_norm}

        if mb.has_uv:
            uv_data = bytearray()
            for u, v in mb.uvs:
                uv_data.extend(struct.pack("<ff", u, v))
            bv_uv = self._append_bytes(uv_data, 34962)
            acc_uv = len(self.accessors)
            self.accessors.append({
                "bufferView": bv_uv, "byteOffset": 0, "componentType": 5126,
                "count": len(mb.uvs), "type": "VEC2"
            })
            attrs["TEXCOORD_0"] = acc_uv

        if mb.has_color:
            col_data = bytearray()
            for r, g, b, a in mb.colors:
                col_data.extend(struct.pack("<ffff", r, g, b, a))
            bv_col = self._append_bytes(col_data, 34962)
            acc_col = len(self.accessors)
            self.accessors.append({
                "bufferView": bv_col, "byteOffset": 0, "componentType": 5126,
                "count": len(mb.colors), "type": "VEC4"
            })
            attrs["COLOR_0"] = acc_col

        m_idx = len(self.meshes)
        self.meshes.append({
            "name": name,
            "primitives": [{"attributes": attrs, "indices": acc_idx, "material": material_idx}]
        })
        return m_idx

    def add_node(self, name, mesh_idx=None, translation=None, children=None):
        node = {"name": name}
        if mesh_idx is not None:
            node["mesh"] = mesh_idx
        if translation is not None:
            node["translation"] = [float(x) for x in translation]
        if children:
            node["children"] = list(children)
        idx = len(self.nodes)
        self.nodes.append(node)
        return idx

    def write(self, out_path, root_nodes):
        while len(self.bin) % 4 != 0:
            self.bin.append(0)
        gltf = {
            "asset": {"version": "2.0", "generator": "DeadTide Spectacle Asset Pipeline"},
            "scene": 0,
            "scenes": [{"nodes": root_nodes}],
            "nodes": self.nodes,
            "meshes": self.meshes,
            "materials": self.materials,
            "accessors": self.accessors,
            "bufferViews": self.buffer_views,
            "buffers": [{"byteLength": len(self.bin)}],
        }
        if self.images:
            gltf["images"] = self.images
        if self.textures:
            gltf["textures"] = self.textures

        json_bytes = json.dumps(gltf, separators=(",", ":")).encode("utf-8")
        while len(json_bytes) % 4 != 0:
            json_bytes += b" "

        total_len = 12 + 8 + len(json_bytes) + 8 + len(self.bin)
        os.makedirs(os.path.dirname(out_path), exist_ok=True)
        with open(out_path, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, total_len))
            f.write(struct.pack("<II", len(json_bytes), 0x4E4F534A))
            f.write(json_bytes)
            f.write(struct.pack("<II", len(self.bin), 0x004E4942))
            f.write(self.bin)
        return total_len, sum(len(m["primitives"]) for m in self.meshes)


# ==============================================================================
# 1. WEAPON PICKUP GLBS (from bake/guns.json parts 1..5)
# ==============================================================================
def build_weapons():
    with open(GUNS_JSON, "r", encoding="utf-8") as f:
        gun_items = json.load(f)

    part_names = {
        1: "Weapon_Rifle",
        2: "Weapon_Minigun",
        3: "Weapon_Rocket",
        4: "Weapon_Shotgun",
        5: "Weapon_Flamer",
    }

    for part_id, fname in part_names.items():
        items = [it for it in gun_items if it.get("part") == part_id]
        all_pts = []
        for it in items:
            p = it["pos"]
            for i in range(0, len(p), 3):
                all_pts.append((p[i], p[i + 1], p[i + 2]))
        xs = [q[0] for q in all_pts]
        ys = [q[1] for q in all_pts]
        zs = [q[2] for q in all_pts]
        cx = 0.5 * (min(xs) + max(xs))
        cy = 0.5 * (min(ys) + max(ys))
        cz = 0.5 * (min(zs) + max(zs))
        span = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs), 1e-4)
        sc = 1.15 / span  # ~1.15m showcase pickup length

        mb = MeshBuilder(has_uv=True, has_color=True)
        for it in items:
            pos = it["pos"]
            c = it.get("color", [0.4, 0.4, 0.45])
            col = (c[0], c[1], c[2], 1.0)
            for i in range(0, len(pos), 9):
                p0 = ((pos[i + 0] - cx) * sc, (pos[i + 1] - cy) * sc, (pos[i + 2] - cz) * sc)
                p1 = ((pos[i + 3] - cx) * sc, (pos[i + 4] - cy) * sc, (pos[i + 5] - cz) * sc)
                p2 = ((pos[i + 6] - cx) * sc, (pos[i + 7] - cy) * sc, (pos[i + 8] - cz) * sc)
                mb.add_triangle_flat(p0, p1, p2, col)

        w = GlbWriter()
        mat = w.add_material("WeaponMetal", base_color=(1, 1, 1, 1), metallic=0.68, roughness=0.34)
        mesh = w.add_mesh(fname, mb, mat)
        root = w.add_node(fname, mesh_idx=mesh)
        out = os.path.join(PROPS_DIR, f"{fname}.glb")
        sz, _ = w.write(out, [root])
        print(f"  wrote {fname}.glb ({len(mb.indices)//3} tris, {sz//1024} KB)")


# ==============================================================================
# 2. SCULPTED ARTICULATED MAGMA TITAN KAIJU (Assets/Art/Bosses/MagmaTitan.glb)
# ==============================================================================
def elliptical_ring(cx, cy, cz, rx, rz, segs=16, pitch=0.0, ridge_amp=0.0, dorsal_pinch=0.0, color_fn=None):
    pts = []
    cols = []
    for i in range(segs):
        a = (i / segs) * math.tau
        ca, sa = math.cos(a), math.sin(a)
        ridge = 1.0 + ridge_amp * math.cos(a * 6.0)
        # Pinch back (-Z) slightly for kaiju spine ridge
        z_local = sa * rz * ridge
        if sa < 0.0:
            z_local *= (1.0 + dorsal_pinch * (-sa))
        x_local = ca * rx * ridge
        y_local = 0.0
        # Tilt cross-section by pitch around X
        yr = y_local * math.cos(pitch) - z_local * math.sin(pitch)
        zr = y_local * math.sin(pitch) + z_local * math.cos(pitch)
        p = (cx + x_local, cy + yr, cz + zr)
        pts.append(p)
        cols.append(color_fn(a, ca, sa, p) if color_fn else (0.20, 0.18, 0.21, 1.0))
    return pts, cols


def basalt_vein_color(a, ca, sa, p, glow_back=False):
    # Neutral gray-charcoal gives spineMask ~0 (shader basalt + magma crack); red/orange gives spineMask=1 HDR magma
    vein = math.sin(p[1] * 14.0 + a * 3.0) * math.cos(p[0] * 11.0 - p[2] * 9.0)
    if (glow_back and sa < -0.65) or vein > 0.72:
        return (0.95, 0.28, 0.02, 1.0)
    return (0.20, 0.19, 0.22, 1.0)


def build_magma_titan():
    """
    Real-world scale ~1.85m standing tall from Y=0.0 to Y=1.85.
    Child node translations sit at joint pivots so CrowdRenderer animates & severs limbs cleanly!
    """
    w = GlbWriter()
    mat = w.add_material("MagmaTitanSkin", base_color=(1, 1, 1, 1), metallic=0.18, roughness=0.55)

    # --- TORSO & CHEST & DORSAL FIN PLATES (origin at pelvic base y=0.68) ---
    mb_torso = MeshBuilder()
    torso_spec = [
        # cy,   cz,   rx,   rz,   pitch, ridge, pinch
        (0.58, -0.02, 0.22, 0.18, 0.05, 0.04, 0.12),
        (0.70,  0.00, 0.24, 0.20, 0.08, 0.05, 0.15),
        (0.84,  0.03, 0.29, 0.24, 0.12, 0.07, 0.18),
        (1.00,  0.06, 0.36, 0.28, 0.16, 0.08, 0.22),
        (1.16,  0.10, 0.42, 0.31, 0.22, 0.07, 0.25),
        (1.29,  0.14, 0.38, 0.26, 0.28, 0.05, 0.22),
        (1.40,  0.18, 0.24, 0.20, 0.32, 0.04, 0.15),
        (1.48,  0.22, 0.18, 0.16, 0.34, 0.03, 0.10),
    ]
    rings, crings = [], []
    for cy, cz, rx, rz, pitch, rdg, pch in torso_spec:
        pts, cols = elliptical_ring(0.0, cy, cz, rx, rz, segs=20, pitch=pitch, ridge_amp=rdg, dorsal_pinch=pch,
                                    color_fn=lambda a, ca, sa, p: basalt_vein_color(a, ca, sa, p, glow_back=True))
        rings.append(pts)
        crings.append(cols)
    mb_torso.add_loft(rings, smooth=True, colors_rings=crings)

    # Armored basalt shoulder pauldrons & jagged chest ridges
    for side in (-1.0, 1.0):
        p_rings, p_cols = [], []
        for t_i in range(5):
            u = t_i / 4.0
            pts, cols = elliptical_ring(side * (0.28 + u * 0.14), 1.24 - u * 0.08, 0.08 - u * 0.04,
                                        0.16 * (1.0 - 0.35 * u), 0.17 * (1.0 - 0.3 * u), segs=12, pitch=0.2,
                                        ridge_amp=0.10, color_fn=lambda a, ca, sa, p: (0.22, 0.20, 0.23, 1.0))
            p_rings.append(pts)
            p_cols.append(cols)
        mb_torso.add_loft(p_rings, smooth=False, colors_rings=p_cols)

    # Glowing magma dorsal crystal fin plates down the spine! (R=1, B=0 -> HDR glowing orange-white!)
    for idx in range(8):
        u = idx / 7.0
        sy = 1.44 - u * 0.88
        sz = 0.04 - u * 0.24 - math.sin(u * math.pi) * 0.12
        spike_h = 0.18 + math.sin(u * math.pi) * 0.24
        mb_torso.add_spike((0.0, sy, sz), (0.0, sy + spike_h * 0.42, sz - spike_h),
                           0.055 + math.sin(u * math.pi) * 0.035, 0.095 + math.sin(u * math.pi) * 0.05,
                           sides=6, col=(1.0, 0.24, 0.0, 1.0), base_col=(0.45, 0.08, 0.02, 1.0))
        if 1 <= idx <= 5:
            for side in (-1.0, 1.0):
                mb_torso.add_spike((side * 0.09, sy, sz + 0.02),
                                   (side * 0.15, sy + spike_h * 0.22, sz - spike_h * 0.65),
                                   0.035, 0.06, sides=5, col=(1.0, 0.2, 0.0, 1.0), base_col=(0.3, 0.08, 0.05, 1.0))

    mesh_torso = w.add_mesh("Torso", mb_torso, mat)

    # --- HEAD (pivot at neck top (0, 1.48, 0.22)) ---
    mb_head = MeshBuilder()
    head_spec = [
        (0.00, 0.00, 0.17, 0.16, -0.10),
        (0.09, 0.05, 0.19, 0.19,  0.00),
        (0.16, 0.12, 0.16, 0.18,  0.15),
        (0.14, 0.22, 0.12, 0.14,  0.25),
        (0.10, 0.30, 0.08, 0.09,  0.28),
    ]
    h_rings, h_cols = [], []
    for cy, cz, rx, rz, pt in head_spec:
        pts, cols = elliptical_ring(0.0, cy, cz, rx, rz, segs=16, pitch=pt, ridge_amp=0.07,
                                    color_fn=lambda a, ca, sa, p: (0.20, 0.18, 0.21, 1.0))
        h_rings.append(pts)
        h_cols.append(cols)
    mb_head.add_loft(h_rings, smooth=True, colors_rings=h_cols)
    # Brow horns, crown crests & glowing magma eyes
    for side in (-1.0, 1.0):
        mb_head.add_spike((side * 0.12, 0.19, 0.08), (side * 0.24, 0.38, -0.12),
                          0.045, 0.05, sides=6, col=(0.95, 0.24, 0.02, 1.0), base_col=(0.22, 0.20, 0.22, 1.0))
        mb_head.add_spike((side * 0.07, 0.17, 0.18), (side * 0.09, 0.20, 0.24),
                          0.025, 0.025, sides=6, col=(1.0, 0.5, 0.0, 1.0))
        # Upper teeth
        for ti in range(4):
            fz = 0.17 + ti * 0.036
            mb_head.add_spike((side * (0.07 - ti * 0.009), 0.08, fz),
                              (side * (0.07 - ti * 0.009), 0.03, fz + 0.01),
                              0.012, 0.012, sides=4, col=(0.88, 0.72, 0.55, 1.0))
    mesh_head = w.add_mesh("Head", mb_head, mat)

    # --- HINGED LOWER JAW (pivot at (0, 1.54, 0.26)) ---
    mb_jaw = MeshBuilder()
    jaw_spec = [
        (0.00, 0.00, 0.13, 0.12, 0.05),
        (-0.02, 0.12, 0.10, 0.11, 0.05),
        (-0.01, 0.23, 0.06, 0.07, 0.0),
    ]
    j_rings, j_cols = [], []
    for cy, cz, rx, rz, pt in jaw_spec:
        pts, cols = elliptical_ring(0.0, cy, cz, rx, rz, segs=12, pitch=pt, ridge_amp=0.05,
                                    color_fn=lambda a, ca, sa, p: (0.95, 0.24, 0.02, 1.0) if p[1] > -0.005 else (0.20, 0.18, 0.20, 1.0))
        j_rings.append(pts)
        j_cols.append(cols)
    mb_jaw.add_loft(j_rings, smooth=True, colors_rings=j_cols)
    for side in (-1.0, 1.0):
        for ti in range(3):
            fz = 0.10 + ti * 0.045
            mb_jaw.add_spike((side * (0.06 - ti * 0.01), 0.04, fz),
                             (side * (0.06 - ti * 0.01), 0.09, fz + 0.008),
                             0.011, 0.011, sides=4, col=(0.90, 0.76, 0.58, 1.0))
    mesh_jaw = w.add_mesh("Jaw", mb_jaw, mat)

    # --- ARMS (Left & Right pivots at shoulder (+/-0.42, 1.18, 0.08)) ---
    def build_arm(side):
        mb = MeshBuilder()
        arm_spec = [
            # cx,       cy,    cz,   rx,   rz
            (side * 0.00,  0.00, 0.00, 0.15, 0.15),
            (side * 0.07, -0.18, 0.02, 0.13, 0.13),
            (side * 0.11, -0.36, 0.06, 0.14, 0.15),
            (side * 0.12, -0.56, 0.16, 0.16, 0.17),
            (side * 0.10, -0.72, 0.24, 0.13, 0.15),
        ]
        ar, ac = [], []
        for cx, cy, cz, rx, rz in arm_spec:
            pts, cols = elliptical_ring(cx, cy, cz, rx, rz, segs=14, ridge_amp=0.09,
                                        color_fn=lambda a, ca, sa, p: basalt_vein_color(a, ca, sa, p))
            ar.append(pts)
            ac.append(cols)
        mb.add_loft(ar, smooth=True, colors_rings=ac)
        # Elbow obsidian spur + 3 molten claws
        mb.add_spike((side * 0.12, -0.35, -0.04), (side * 0.20, -0.26, -0.19),
                     0.04, 0.04, sides=5, col=(1.0, 0.25, 0.0, 1.0), base_col=(0.25, 0.15, 0.15, 1.0))
        for ci in (-1, 0, 1):
            bx = side * 0.10 + ci * 0.055
            mb.add_spike((bx, -0.71, 0.28), (bx + side * 0.02, -0.88, 0.42),
                         0.025, 0.03, sides=5, col=(1.0, 0.3, 0.02, 1.0), base_col=(0.3, 0.1, 0.08, 1.0))
        return mb

    mesh_armL = w.add_mesh("ArmL", build_arm(-1.0), mat)
    mesh_armR = w.add_mesh("ArmR", build_arm(1.0), mat)

    # --- LEGS (Left & Right pivots at hip (+/-0.21, 0.64, 0.0), soles end flush at y = -0.64 -> world Y=0) ---
    def build_leg(side):
        mb = MeshBuilder()
        leg_spec = [
            (0.00,  0.00, 0.00, 0.18, 0.19),
            (side * 0.02, -0.20, 0.04, 0.17, 0.18),
            (side * 0.03, -0.40, -0.02, 0.14, 0.16),
            (side * 0.03, -0.58, 0.03, 0.16, 0.21),
            (side * 0.03, -0.64, 0.06, 0.18, 0.25),
        ]
        lr, lc = [], []
        for cx, cy, cz, rx, rz in leg_spec:
            pts, cols = elliptical_ring(cx, cy, cz, rx, rz, segs=14, ridge_amp=0.07,
                                        color_fn=lambda a, ca, sa, p: basalt_vein_color(a, ca, sa, p))
            lr.append(pts)
            lc.append(cols)
        mb.add_loft(lr, smooth=True, colors_rings=lc)
        # Heavy 3-toed kaiju foot talons at ground plane (y = -0.64)
        for ti in (-1, 0, 1):
            tx = side * 0.03 + ti * 0.07
            mb.add_spike((tx, -0.61, 0.21), (tx + ti * 0.02, -0.635, 0.36),
                         0.032, 0.028, sides=5, col=(0.95, 0.28, 0.02, 1.0), base_col=(0.24, 0.18, 0.18, 1.0))
        return mb

    mesh_legL = w.add_mesh("LegL", build_leg(-1.0), mat)
    mesh_legR = w.add_mesh("LegR", build_leg(1.0), mat)

    # --- TAIL (pivot at lower spine base (0, 0.68, -0.14)) ---
    mb_tail = MeshBuilder()
    t_rings, t_cols = [], []
    segs = 12
    for i in range(segs):
        u = i / (segs - 1)
        z = -u * 1.15
        y = -0.28 * math.sin(u * 2.1) - u * 0.18
        x = 0.14 * math.sin(u * 3.6)
        rad = 0.18 * ((1.0 - u * 0.85) ** 0.85) + 0.025
        pts, cols = elliptical_ring(x, y, z, rad, rad * 1.1, segs=12, pitch=0.35, ridge_amp=0.08,
                                    color_fn=lambda a, ca, sa, p: basalt_vein_color(a, ca, sa, p, glow_back=True))
        t_rings.append(pts)
        t_cols.append(cols)
    mb_tail.add_loft(t_rings, smooth=True, colors_rings=t_cols)
    for i in range(1, segs - 2, 2):
        u = i / (segs - 1)
        z = -u * 1.15
        y = -0.28 * math.sin(u * 2.1) - u * 0.18
        x = 0.14 * math.sin(u * 3.6)
        mb_tail.add_spike((x, y + 0.08 * (1 - u), z), (x, y + 0.22 * (1 - 0.5 * u), z - 0.12),
                          0.035 * (1 - 0.4 * u), 0.055 * (1 - 0.4 * u), sides=5, col=(1.0, 0.26, 0.0, 1.0))
    mesh_tail = w.add_mesh("Tail", mb_tail, mat)

    # Assemble hierarchy with clean pivot translations
    n_torso = w.add_node("Torso", mesh_idx=mesh_torso)
    n_head = w.add_node("Head", mesh_idx=mesh_head, translation=(0.0, 1.48, 0.22))
    n_jaw = w.add_node("Jaw", mesh_idx=mesh_jaw, translation=(0.0, 1.54, 0.26))
    n_armL = w.add_node("ArmL", mesh_idx=mesh_armL, translation=(-0.42, 1.18, 0.08))
    n_armR = w.add_node("ArmR", mesh_idx=mesh_armR, translation=(0.42, 1.18, 0.08))
    n_legL = w.add_node("LegL", mesh_idx=mesh_legL, translation=(-0.21, 0.64, 0.0))
    n_legR = w.add_node("LegR", mesh_idx=mesh_legR, translation=(0.21, 0.64, 0.0))
    n_tail = w.add_node("Tail", mesh_idx=mesh_tail, translation=(0.0, 0.68, -0.14))
    n_root = w.add_node("MagmaTitan", children=[n_torso, n_head, n_jaw, n_armL, n_armR, n_legL, n_legR, n_tail])

    out = os.path.join(BOSSES_DIR, "MagmaTitan.glb")
    sz, _ = w.write(out, [n_root])
    total_tris = sum(len(m["primitives"][0]["attributes"]) for m in w.meshes)
    tri_cnt = sum(w.accessors[m["primitives"][0]["indices"]]["count"] // 3 for m in w.meshes)
    print(f"  wrote MagmaTitan.glb ({tri_cnt} tris, {sz//1024} KB)")


# ==============================================================================
# 3. GAMEPLAY PROPS WITH EMBEDDED PBR TEXTURES (ExplosiveBarrel, SupplyCrate, MegaCache)
# ==============================================================================
def make_barrel_texture():
    img = Image.new("RGB", (512, 512), (205, 28, 22))
    dr = ImageDraw.Draw(img)
    # Grime & weathered steel ribs
    rng = random.Random(77)
    for y in range(0, 512, 4):
        shade = rng.randint(-10, 10)
        dr.line([(0, y), (512, y)], fill=(clamp(205 + shade, 0, 255), clamp(28 + shade // 2, 0, 255), 22), width=4)
    # Dark steel rib bands
    for y in (128, 256, 384):
        dr.rectangle([(0, y - 14), (512, y + 14)], fill=(125, 18, 16))
    # Bright yellow & black hazard chevron stripe around upper-mid drum
    dr.rectangle([(0, 158), (512, 232)], fill=(248, 198, 28))
    for x in range(-64, 576, 48):
        poly = [(x, 158), (x + 24, 158), (x + 56, 232), (x + 32, 232)]
        dr.polygon(poly, fill=(24, 24, 28))
    # Top/bottom soot & rust stains
    for i in range(90):
        rx = rng.randint(0, 511)
        ry = rng.choice([rng.randint(0, 70), rng.randint(435, 511)])
        r = rng.randint(4, 18)
        dr.ellipse([(rx - r, ry - r), (rx + r, ry + r)], fill=(110, 22, 18))
    return png_bytes(img)


def build_explosive_barrel():
    w = GlbWriter()
    tex = w.add_image_png(make_barrel_texture())
    mat_red = w.add_material("HazardDrum", base_color=(1, 1, 1, 1), metallic=0.38, roughness=0.42, tex_idx=tex)
    mat_steel = w.add_material("SteelTrim", base_color=(0.24, 0.26, 0.30, 1), metallic=0.82, roughness=0.32)

    mb_body = MeshBuilder()
    # Main cylindrical shell (h=1.18, r=0.43)
    mb_body.add_cylinder((0, 0.02, 0), (0, 1.16, 0), 0.42, 0.42, segs=24, col=(1, 1, 1, 1), caps=True, smooth=True)
    m_body = w.add_mesh("DrumShell", mb_body, mat_red)

    mb_trim = MeshBuilder()
    # 3 raised rolling ribs + top & bottom chimes + bung caps
    for ry in (0.025, 0.38, 0.78, 1.155):
        mb_trim.add_cylinder((0, ry - 0.022, 0), (0, ry + 0.022, 0), 0.445, 0.445, segs=24, col=(0.35, 0.38, 0.42, 1), caps=True)
    mb_trim.add_cylinder((-0.18, 1.16, 0.08), (-0.18, 1.21, 0.08), 0.048, 0.048, segs=12, col=(0.75, 0.75, 0.78, 1))
    mb_trim.add_cylinder((0.18, 1.16, -0.08), (0.18, 1.20, -0.08), 0.032, 0.032, segs=12, col=(0.75, 0.75, 0.78, 1))
    m_trim = w.add_mesh("DrumTrim", mb_trim, mat_steel)

    n0 = w.add_node("DrumShell", mesh_idx=m_body)
    n1 = w.add_node("DrumTrim", mesh_idx=m_trim)
    root = w.add_node("ExplosiveBarrel", children=[n0, n1])
    sz, _ = w.write(os.path.join(PROPS_DIR, "ExplosiveBarrel.glb"), [root])
    print(f"  wrote ExplosiveBarrel.glb ({sz//1024} KB)")


def make_crate_texture(is_mega=False):
    base = (212, 156, 36) if is_mega else (152, 102, 54)
    dark = (42, 46, 54) if is_mega else (92, 58, 28)
    img = Image.new("RGB", (512, 512), base)
    dr = ImageDraw.Draw(img)
    rng = random.Random(99 if is_mega else 42)
    # Wood plank lines or brushed metal panels
    for y in range(0, 512, 64):
        dr.line([(0, y), (512, y)], fill=dark, width=6)
    for _ in range(180):
        y = rng.randint(0, 511)
        dr.line([(0, y), (512, y)], fill=(clamp(base[0] + rng.randint(-18, 12), 0, 255),
                                          clamp(base[1] + rng.randint(-14, 10), 0, 255),
                                          clamp(base[2] + rng.randint(-10, 10), 0, 255)), width=2)
    # Outer border frame
    dr.rectangle([(0, 0), (511, 511)], outline=dark, width=36)
    # Diagonal brace
    dr.line([(28, 28), (484, 484)], fill=dark, width=28)
    if is_mega:
        # Gold-black hazard stripes on lower frame
        for x in range(36, 476, 44):
            dr.polygon([(x, 456), (x + 22, 456), (x + 38, 496), (x + 16, 496)], fill=(255, 204, 48))
    return png_bytes(img)


def build_crates():
    # SupplyCrate.glb (1.0m x 1.0m x 1.0m centered at y=0.5m bottom y=0)
    for fname, is_mega in [("SupplyCrate", False), ("MegaCache", True)]:
        w = GlbWriter()
        tex = w.add_image_png(make_crate_texture(is_mega))
        mat_wood = w.add_material("CrateBody", base_color=(1, 1, 1, 1), metallic=(0.55 if is_mega else 0.08), roughness=(0.35 if is_mega else 0.72), tex_idx=tex)
        mat_iron = w.add_material("CrateSteel", base_color=(0.20, 0.22, 0.26, 1), metallic=0.80, roughness=0.35)
        mat_gold = w.add_material("CrateGoldGlow", base_color=(1.0, 0.75, 0.18, 1), metallic=0.5, roughness=0.3, emissive=(0.8, 0.52, 0.06))

        sx, sy, sz = (1.30, 1.02, 0.96) if is_mega else (1.00, 1.00, 1.00)
        mb_main = MeshBuilder()
        mb_main.add_box((0, sy * 0.5, 0), (sx, sy, sz), col=(1, 1, 1, 1))
        if is_mega:
            mb_main.add_box((0, sy + 0.07, 0), (sx * 1.04, 0.16, sz * 1.04), col=(0.95, 0.78, 0.25, 1))
        m_main = w.add_mesh(fname + "Body", mb_main, mat_wood)

        mb_trim = MeshBuilder()
        # Corner reinforcement brackets & center clasp
        for ix in (-1, 1):
            for iz in (-1, 1):
                mb_trim.add_box((ix * (sx * 0.5 - 0.04), sy * 0.5, iz * (sz * 0.5 - 0.04)), (0.11, sy + 0.02, 0.11), col=(0.22, 0.24, 0.28, 1))
        if is_mega:
            for ix in (-0.35, 0.35):
                mb_trim.add_box((ix, sy * 0.75, -sz * 0.52), (0.16, 0.28, 0.07), col=(0.95, 0.75, 0.2, 1))
                mb_trim.add_box((ix, sy * 0.75,  sz * 0.52), (0.16, 0.28, 0.07), col=(0.95, 0.75, 0.2, 1))
        m_trim = w.add_mesh(fname + "Trim", mb_trim, mat_gold if is_mega else mat_iron)

        root = w.add_node(fname, children=[w.add_node("Body", mesh_idx=m_main), w.add_node("Trim", mesh_idx=m_trim)])
        bytes_sz, _ = w.write(os.path.join(PROPS_DIR, f"{fname}.glb"), [root])
        print(f"  wrote {fname}.glb ({bytes_sz//1024} KB)")


# ==============================================================================
# 4. ARCHITECTURAL & ENVIRONMENT PROPS
# ==============================================================================
def build_bridge_tower():
    """Soaring 38m twin-pylon suspension bridge tower with X-bracing, arched portal beams, cable saddles & beacons."""
    w = GlbWriter()
    mat_steel = w.add_material("BridgeSteel", base_color=(0.30, 0.36, 0.45, 1), metallic=0.65, roughness=0.42)
    mat_beacon = w.add_material("RedBeacon", base_color=(1.0, 0.18, 0.10, 1), metallic=0.1, roughness=0.3, emissive=(1.6, 0.18, 0.05))

    mb = MeshBuilder()
    half_span = 6.35
    leg_h = 38.0
    for side in (-1.0, 1.0):
        lx = side * half_span
        # Concrete caisson plinth + tapered main tower pylon + side flange fins
        mb.add_box((lx, -14.0, 0), (2.4, 28.0, 3.0), col=(0.45, 0.48, 0.52, 1))
        mb.add_box((lx, leg_h * 0.5, 0), (1.45, leg_h, 2.2), col=(0.28, 0.34, 0.42, 1))
        mb.add_box((lx, leg_h * 0.42, 0), (1.72, leg_h * 0.84, 0.42), col=(0.36, 0.42, 0.50, 1))
        # Top cable saddle housing
        mb.add_box((lx, leg_h + 0.55, 0), (1.9, 1.1, 2.9), col=(0.22, 0.26, 0.34, 1))

    # Crossbeams & diagonal steel X-braces
    for by in (12.0, 22.5, 34.5):
        mb.add_box((0, by, 0), (half_span * 2.0 - 0.8, 1.65, 1.7), col=(0.32, 0.38, 0.48, 1))
        if by > 15.0:
            diag_len = math.hypot(half_span * 1.9, 9.2)
            mb.add_box((0, by - 5.2, 0), (diag_len, 0.48, 0.48), col=(0.24, 0.30, 0.38, 1), rot_euler=(0, 0, 0.64))
            mb.add_box((0, by - 5.2, 0), (diag_len, 0.48, 0.48), col=(0.24, 0.30, 0.38, 1), rot_euler=(0, 0, -0.64))

    m_steel = w.add_mesh("TowerSteel", mb, mat_steel)

    mb_b = MeshBuilder()
    for side in (-1.0, 1.0):
        mb_b.add_cylinder((side * half_span, leg_h + 1.1, 0), (side * half_span, leg_h + 1.7, 0), 0.25, 0.18, segs=10, col=(1, 0.2, 0.1, 1))
    m_b = w.add_mesh("TowerBeacons", mb_b, mat_beacon)

    root = w.add_node("BridgeTower", children=[w.add_node("Steel", mesh_idx=m_steel), w.add_node("Beacons", mesh_idx=m_b)])
    sz, _ = w.write(os.path.join(PROPS_DIR, "BridgeTower.glb"), [root])
    print(f"  wrote BridgeTower.glb ({sz//1024} KB)")


def build_bridge_truss_and_barrier():
    # BridgeTrussSegment.glb (18m length along Z from -9..+9, steel side truss + yellow/amber hazard posts)
    w = GlbWriter()
    mat = w.add_material("TrussSteel", base_color=(0.35, 0.38, 0.44, 1), metallic=0.62, roughness=0.45)
    mb = MeshBuilder()
    seg_len = 18.0
    # Lower curb beam & top handrail chord
    mb.add_box((0, 0.32, 0), (0.48, 0.64, seg_len), col=(0.56, 0.57, 0.60, 1))
    mb.add_box((0, 1.55, 0), (0.28, 0.20, seg_len), col=(0.24, 0.28, 0.35, 1))
    mb.add_box((0, 1.05, 0), (0.16, 0.12, seg_len), col=(0.30, 0.34, 0.42, 1))
    for i in range(6):
        z0 = -seg_len * 0.5 + i * 3.0 + 1.5
        mb.add_box((0, 0.95, z0 - 1.5), (0.22, 1.25, 0.20), col=(0.26, 0.30, 0.38, 1))
        mb.add_box((0, 1.05, z0), (0.14, 0.14, 3.15), col=(0.76, 0.62, 0.22, 1), rot_euler=(0.38, 0, 0))
    m = w.add_mesh("BridgeTrussSegment", mb, mat)
    root = w.add_node("BridgeTrussSegment", mesh_idx=m)
    sz, _ = w.write(os.path.join(PROPS_DIR, "BridgeTrussSegment.glb"), [root])
    print(f"  wrote BridgeTrussSegment.glb ({sz//1024} KB)")

    # JerseyBarrier.glb (4m long sloped concrete highway barrier)
    w2 = GlbWriter()
    mat2 = w2.add_material("ConcreteBarrier", base_color=(0.64, 0.65, 0.67, 1), metallic=0.05, roughness=0.85)
    mb2 = MeshBuilder()
    # Bottom skirt + sloped mid + narrow top crown
    mb2.add_box((0, 0.16, 0), (0.64, 0.32, 3.95), col=(0.54, 0.55, 0.57, 1))
    mb2.add_box((0, 0.55, 0), (0.42, 0.48, 3.95), col=(0.68, 0.69, 0.71, 1))
    mb2.add_box((0, 0.92, 0), (0.26, 0.28, 3.95), col=(0.74, 0.75, 0.77, 1))
    mb2.add_box((-0.14, 0.95, 0), (0.04, 0.10, 0.45), col=(1.0, 0.75, 0.15, 1))
    m2 = w2.add_mesh("JerseyBarrier", mb2, mat2)
    sz2, _ = w2.write(os.path.join(PROPS_DIR, "JerseyBarrier.glb"), [w2.add_node("JerseyBarrier", mesh_idx=m2)])
    print(f"  wrote JerseyBarrier.glb ({sz2//1024} KB)")


def build_wrecked_car():
    w = GlbWriter()
    mat = w.add_material("CarMetal", base_color=(1, 1, 1, 1), metallic=0.45, roughness=0.58)
    mb = MeshBuilder()
    body_col = (0.36, 0.39, 0.44, 1)
    rust_col = (0.42, 0.22, 0.14, 1)
    glass_col = (0.14, 0.20, 0.28, 1)
    tire_col = (0.10, 0.10, 0.11, 1)

    # Lower chassis, front hood (sloped slightly), trunk, upper cabin & pillars
    mb.add_box((0, 0.46, 0.0), (1.76, 0.48, 4.25), col=body_col)
    mb.add_box((0, 0.58, 1.32), (1.68, 0.24, 1.40), col=rust_col, rot_euler=(0.08, 0, 0))
    mb.add_box((0, 0.62, -1.45), (1.66, 0.22, 1.15), col=body_col)
    mb.add_box((0, 1.02, -0.18), (1.46, 0.58, 1.82), col=glass_col)
    mb.add_box((0, 1.30, -0.22), (1.48, 0.08, 1.72), col=body_col)
    # Front/rear bumpers & grill
    mb.add_box((0, 0.32, 2.15), (1.80, 0.20, 0.16), col=(0.22, 0.22, 0.24, 1))
    mb.add_box((0, 0.32, -2.14), (1.80, 0.20, 0.16), col=(0.22, 0.22, 0.24, 1))
    # 4 Wheels aligned sideways along X
    for sx in (-0.86, 0.86):
        for sz in (-1.32, 1.32):
            pL = (sx - 0.11, 0.33, sz)
            pR = (sx + 0.11, 0.33, sz)
            mb.add_cylinder(pL, pR, 0.33, 0.33, segs=16, col=tire_col, caps=True)
            mb.add_cylinder((sx - 0.12, 0.33, sz), (sx + 0.12, 0.33, sz), 0.18, 0.18, segs=10, col=(0.65, 0.66, 0.70, 1), caps=True)

    m = w.add_mesh("WreckedCar", mb, mat)
    sz, _ = w.write(os.path.join(PROPS_DIR, "WreckedCar.glb"), [w.add_node("WreckedCar", mesh_idx=m)])
    print(f"  wrote WreckedCar.glb ({sz//1024} KB)")


def build_cemetery_and_desert_props():
    # Gravestone.glb
    w = GlbWriter()
    mat = w.add_material("Stone", base_color=(0.56, 0.56, 0.60, 1), metallic=0.05, roughness=0.9)
    mb = MeshBuilder()
    mb.add_box((0, 0.12, 0), (0.95, 0.24, 0.52), col=(0.48, 0.48, 0.52, 1))
    mb.add_box((0, 0.72, 0), (0.72, 0.96, 0.26), col=(0.62, 0.62, 0.66, 1))
    mb.add_cylinder((0, 1.20, -0.13), (0, 1.20, 0.13), 0.36, 0.36, segs=14, col=(0.62, 0.62, 0.66, 1), caps=True)
    # Recessed cross relief on front face
    mb.add_box((0, 0.85, 0.15), (0.09, 0.44, 0.05), col=(0.42, 0.42, 0.46, 1))
    mb.add_box((0, 0.95, 0.15), (0.28, 0.09, 0.05), col=(0.42, 0.42, 0.46, 1))
    sz, _ = w.write(os.path.join(PROPS_DIR, "Gravestone.glb"), [w.add_node("Gravestone", mesh_idx=w.add_mesh("Gravestone", mb, mat))])
    print(f"  wrote Gravestone.glb ({sz//1024} KB)")

    # IronFence.glb (4m segment)
    w2 = GlbWriter()
    mat2 = w2.add_material("IronFence", base_color=(0.18, 0.19, 0.22, 1), metallic=0.72, roughness=0.48)
    mb2 = MeshBuilder()
    mb2.add_box((-1.95, 0.95, 0), (0.34, 1.90, 0.34), col=(0.45, 0.45, 0.48, 1))
    mb2.add_box(( 1.95, 0.95, 0), (0.34, 1.90, 0.34), col=(0.45, 0.45, 0.48, 1))
    mb2.add_box((0, 0.42, 0), (3.85, 0.08, 0.08), col=(0.16, 0.17, 0.20, 1))
    mb2.add_box((0, 1.48, 0), (3.85, 0.08, 0.08), col=(0.16, 0.17, 0.20, 1))
    for i in range(11):
        px = -1.6 + i * 0.32
        mb2.add_cylinder((px, 0.15, 0), (px, 1.65, 0), 0.03, 0.03, segs=6, col=(0.16, 0.17, 0.20, 1), caps=True)
        mb2.add_spike((px, 1.65, 0), (px, 1.88, 0), 0.045, 0.045, sides=4, col=(0.22, 0.23, 0.26, 1))
    sz2, _ = w2.write(os.path.join(PROPS_DIR, "IronFence.glb"), [w2.add_node("IronFence", mesh_idx=w2.add_mesh("IronFence", mb2, mat2))])
    print(f"  wrote IronFence.glb ({sz2//1024} KB)")

    # SandstoneMesa.glb (multi-tiered stratified desert rock plateau, h ~18m)
    w3 = GlbWriter()
    mat3 = w3.add_material("Sandstone", base_color=(1, 1, 1, 1), metallic=0.04, roughness=0.92)
    mb3 = MeshBuilder()
    rng = random.Random(404)
    tiers = [
        (0.0, 14.0, (0.74, 0.42, 0.24, 1)),
        (3.5, 11.2, (0.82, 0.48, 0.28, 1)),
        (7.5, 8.6,  (0.70, 0.38, 0.21, 1)),
        (12.0, 6.8, (0.85, 0.54, 0.34, 1)),
        (16.5, 5.5, (0.76, 0.44, 0.25, 1)),
        (18.0, 4.9, (0.68, 0.39, 0.23, 1)),
    ]
    rings, crings = [], []
    segs = 20
    for y, rad, col in tiers:
        pts, cols = [], []
        for s in range(segs):
            a = (s / segs) * math.tau
            jag = 1.0 + 0.16 * math.sin(a * 3.0 + y * 0.2) + 0.10 * math.cos(a * 7.0)
            pts.append((math.cos(a) * rad * jag, y, math.sin(a) * rad * jag * 0.85))
            cols.append(col)
        rings.append(pts)
        crings.append(cols)
    mb3.add_loft(rings, smooth=False, colors_rings=crings)
    sz3, _ = w3.write(os.path.join(PROPS_DIR, "SandstoneMesa.glb"), [w3.add_node("SandstoneMesa", mesh_idx=w3.add_mesh("SandstoneMesa", mb3, mat3))])
    print(f"  wrote SandstoneMesa.glb ({sz3//1024} KB)")


def main():
    os.makedirs(PROPS_DIR, exist_ok=True)
    os.makedirs(BOSSES_DIR, exist_ok=True)
    print("Generating Dead Tide 3D spectacle assets (.glb)...")
    build_weapons()
    build_magma_titan()
    build_explosive_barrel()
    build_crates()
    build_bridge_tower()
    build_bridge_truss_and_barrier()
    build_wrecked_car()
    build_cemetery_and_desert_props()
    print("Done.")


if __name__ == "__main__":
    main()
