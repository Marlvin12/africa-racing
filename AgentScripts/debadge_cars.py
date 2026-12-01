#!/usr/bin/env python3
"""B15 (owner decision 19:2x Nov 30): de-badge the CC-BY roster cars.

Reads the untouched originals from SketchfabStaging/cars_originals/<file>.glb (copied there from Assets the first
time this runs), paints brand marks out of the embedded textures with PIL/numpy (logos, livery text, sponsor names,
tyre-wall brand text, watermarks) and writes the edited glb back to Assets/SunscarRun/Art/Vehicles/<dir>/<file>.glb.
Geometry, node and material names are untouched (CarModelProfile rules keep matching). Re-run = same output.

Ops per image (pixel boxes in that image's own resolution):
  fill   box colour            flat colour
  inpaint box                  diffusion fill from the box border (smooth backgrounds)
  erase  box mode [k]          only glyph pixels (mode 'bright' / 'dark' / 'sat', k = luminance delta from the box
                               median) are inpainted from their unflagged neighbours; background texture is kept
  poly   points colour         flat polygon
Usage: python3 AgentScripts/debadge_cars.py [--preview DIR]
"""
import io, json, os, shutil, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

P = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
VEH = os.path.join(P, 'Assets/SunscarRun/Art/Vehicles')
ORIG = os.path.join(P, 'SketchfabStaging/cars_originals')

def load(path):
    d = open(path, 'rb').read(); o = 12; js = bn = None
    while o < len(d):
        cl, ct = struct.unpack('<II', d[o:o + 8]); c = d[o + 8:o + 8 + cl]
        if ct == 0x4E4F534A: js = json.loads(c)
        else: bn = c
        o += 8 + cl
    return js, bn

def save(path, js, bn):
    j = json.dumps(js, separators=(',', ':')).encode()
    j += b' ' * ((4 - len(j) % 4) % 4); bn += b'\0' * ((4 - len(bn) % 4) % 4)
    out = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(j) + 8 + len(bn))
    out += struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(bn), 0x004E4942) + bn
    open(path, 'wb').write(out)

def replace_images(js, bn, new):  # new: {image index: bytes}; rebuilds the BIN chunk with 4-byte aligned views
    views = js['bufferViews']; repl = {js['images'][i]['bufferView']: b for i, b in new.items()}
    order = sorted(range(len(views)), key=lambda k: views[k].get('byteOffset', 0)); out = bytearray()
    for k in order:
        v = views[k]; data = repl.get(k, bn[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])
        out += b'\0' * ((4 - len(out) % 4) % 4); v['byteOffset'] = len(out); v['byteLength'] = len(data); out += data
    js['buffers'][0]['byteLength'] = len(out)
    return bytes(out)

def lum(a): return a[..., 0] * 0.299 + a[..., 1] * 0.587 + a[..., 2] * 0.114

def diffuse(a, mask, iters=None):
    """Fill mask pixels from their known neighbours (Jacobi diffusion), then smooth the filled area."""
    a = a.copy(); known = ~mask; h, w = mask.shape
    if not mask.any(): return a
    vals = np.where(known[..., None], a, 0.0); cnt = known.astype(np.float32)
    for _ in range(iters or (max(h, w))):
        if known.all(): break
        s = np.zeros_like(vals); c = np.zeros_like(cnt)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            s += np.roll(np.roll(vals, dy, 0), dx, 1); c += np.roll(np.roll(cnt, dy, 0), dx, 1)
        grow = (~known) & (c > 0)
        vals[grow] = s[grow] / c[grow][:, None]; cnt[grow] = 1; known = known | grow
    for _ in range(12):  # relax the filled pixels so the seams soften
        s = sum(np.roll(np.roll(vals, dy, 0), dx, 1) for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1))) / 4
        vals[mask] = s[mask]
    return vals

def apply(img, ops):
    mode = img.mode; has_a = 'A' in mode
    rgba = img.convert('RGBA'); a = np.asarray(rgba).astype(np.float32); rgb = a[..., :3]
    for op in ops:
        kind = op[0]
        if kind == 'fill':
            x0, y0, x1, y1 = op[1]; rgb[y0:y1, x0:x1] = op[2]
        elif kind == 'poly':
            m = Image.new('L', img.size, 0); ImageDraw.Draw(m).polygon(op[1], fill=255)
            rgb[np.asarray(m) > 0] = op[2]
        elif kind in ('inpaint', 'erase'):
            x0, y0, x1, y1 = op[1]; pad = 6
            X0, Y0, X1, Y1 = max(0, x0 - pad), max(0, y0 - pad), min(img.width, x1 + pad), min(img.height, y1 + pad)
            sub = rgb[Y0:Y1, X0:X1]; m = np.zeros(sub.shape[:2], bool)
            if kind == 'inpaint':
                m[y0 - Y0:y1 - Y0, x0 - X0:x1 - X0] = True
            else:
                md, k = op[2], (op[3] if len(op) > 3 else 35)
                box = sub[y0 - Y0:y1 - Y0, x0 - X0:x1 - X0]; L = lum(box); med = np.median(L)
                mx, mn = box.max(-1), box.min(-1); sat = (mx - mn) / np.maximum(mx, 1)
                f = np.zeros_like(L, bool)
                if 'bright' in md: f |= L > med + k
                if 'dark' in md: f |= L < med - k
                if 'sat' in md: f |= sat > 0.35
                if md.startswith('gt:'): f |= L > float(md[3:])            # absolute: lum above T
                if md.startswith('rlt:'): f |= box[..., 0] < float(md[4:])  # absolute: red channel below T (text on red)
                g = f.copy()
                for dy in range(-2, 3):
                    for dx in range(-2, 3): g |= np.roll(np.roll(f, dy, 0), dx, 1)   # dilate 2 px (glyph edges)
                m[y0 - Y0:y1 - Y0, x0 - X0:x1 - X0] = g
            rgb[Y0:Y1, X0:X1] = diffuse(sub, m)
        elif kind == 'ring':   # ('ring', (cx, cy, r0, r1), colour): flat annulus (tyre wall with moulded brand text)
            cx, cy, r0, r1 = op[1]; yy, xx = np.mgrid[0:img.height, 0:img.width]; R = np.hypot(xx - cx, yy - cy)
            m = (R >= r0) & (R < r1); noise = np.random.default_rng(15).normal(0, 3, m.sum())[:, None]
            rgb[m] = np.array(op[2], np.float32)[None, :] + noise
        elif kind == 'flatnormal':
            x0, y0, x1, y1 = op[1]; rgb[y0:y1, x0:x1] = (128, 128, 255)
    a[..., :3] = np.clip(rgb, 0, 255)
    out = Image.fromarray(a.astype(np.uint8), 'RGBA')
    if not has_a: out = out.convert('L' if mode in ('L', '1') else 'RGB')
    return out


# ---------------- geometry: badge meshes (letters / emblems modelled in 3D) ----------------
def _acc(js, bn, i):
    a = js['accessors'][i]; v = js['bufferViews'][a['bufferView']]
    n = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
    dt = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}[a['componentType']]
    off = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride', 0); sz = n * np.dtype(dt).itemsize
    if st and st != sz:
        raw = np.frombuffer(bn, np.uint8, count=st * a['count'], offset=off).reshape(a['count'], st)[:, :sz]
        return raw.copy().view(dt).reshape(a['count'], n)
    return np.frombuffer(bn, dt, count=a['count'] * n, offset=off).reshape(a['count'], n)

def _world(js):
    def q2m(q):
        x, y, z, w = q
        return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    def local(n):
        if 'matrix' in n: return np.array(n['matrix']).reshape(4, 4).T
        T = np.eye(4); R = np.eye(4); S = np.eye(4)
        if 'translation' in n: T[:3, 3] = n['translation']
        if 'rotation' in n: R[:3, :3] = q2m(n['rotation'])
        if 'scale' in n: S[:3, :3] = np.diag(n['scale'])
        return T @ R @ S
    M = {}
    def walk(i, P):
        W = P @ local(js['nodes'][i]); M[i] = W
        for c in js['nodes'][i].get('children', []): walk(c, W)
    for r in js['scenes'][js.get('scene', 0)]['nodes']: walk(r, np.eye(4))
    return M

def geometry(js, bn, ops):
    """ops: ('dropnode', name) empties a node's mesh (badge-only meshes; the mesh asset stays so scenes that hold unpacked
    copies of the car pick the change up on reimport); ('droptris', name, [(lo, hi), ...]) removes the
    triangles of that node whose 3 vertices all lie in one of the boxes (glb scene coordinates). New index data is
    appended to the BIN chunk; returns the new BIN."""
    W = _world(js); extra = bytearray(bn)
    for op in ops:
        idx = [i for i, n in enumerate(js['nodes']) if n.get('name') == op[1]]
        assert idx, op
        for ni in idx:
            node = js['nodes'][ni]
            boxes = [((-1e9,) * 3, (1e9,) * 3)] if op[0] == 'dropnode' else op[2]   # all triangles
            for pr in js['meshes'][node['mesh']]['primitives']:
                v = _acc(js, bytes(extra), pr['attributes']['POSITION']).astype(np.float64)
                v = (np.c_[v, np.ones(len(v))] @ W[ni].T)[:, :3]
                tri = _acc(js, bytes(extra), pr['indices']).reshape(-1, 3).astype(np.uint32)
                inside = np.zeros(len(v), bool)
                for lo, hi in boxes: inside |= np.all((v >= lo) & (v <= hi), 1)
                keep = tri[~inside[tri].all(1)]
                if len(keep) == len(tri): continue
                if len(keep) == 0: keep = np.zeros((1, 3), np.uint32)   # glTF needs count >= 1: one degenerate triangle
                data = keep.astype(np.uint32).tobytes()
                extra += b'\0' * ((4 - len(extra) % 4) % 4)
                js['bufferViews'].append({'buffer': 0, 'byteOffset': len(extra), 'byteLength': len(data), 'target': 34963}); extra += data
                js['accessors'].append({'bufferView': len(js['bufferViews']) - 1, 'componentType': 5125, 'count': int(keep.size), 'type': 'SCALAR'})
                print(f'  {op[1]}: {len(tri) - len(keep)} badge triangles removed')
                pr['indices'] = len(js['accessors']) - 1
    js['buffers'][0]['byteLength'] = len(extra)
    return bytes(extra)

GEOMETRY = {
 'ai_nissan_r34_gtr': [('dropnode', 'Object_8'), ('dropnode', 'Object_15'), ('dropnode', 'Object_16'),   # maker emblem, model-badge plates
                       ('droptris', 'Object_10', [((1.74, 0.68, 2.33), (1.81, 0.73, 2.38)), ((1.56, 0.80, -0.87), (1.63, 0.85, -0.83))])],  # badge letters
 'car_bugatti_chiron': [('droptris', 'Engine_Silver_0', [((-1.49, 0.49, -0.035), (-1.43, 0.525, 0.035))])],   # rear maker badge
}

# ---------------- per car: (Assets subdir, file, {image index: ops}) ----------------
CARS = [
 ('Porsche911GT3R', 'player_porsche_911_gt3r', {
   0: [('inpaint', (936, 12, 1004, 392)), ('erase', (490, 330, 570, 620), 'bright', 60),   # PORSCHE side + door plate
       ('inpaint', (92, 64, 166, 104)), ('inpaint', (600, 64, 662, 104)), ('inpaint', (790, 455, 840, 535)),
       ('inpaint', (796, 862, 836, 945)), ('inpaint', (344, 104, 404, 128)),                # Mobil 1 x4, GT3R
       ('inpaint', (30, 395, 54, 435)), ('inpaint', (680, 390, 704, 430))],                  # BOSS x2
   1: [('fill', (392, 417, 956, 572), (12, 12, 12))],                                       # PORSCHE MOTORSPORT plate
   5: [],
   8: [('erase', (397, 315, 960, 486), 'dark', 40)],                                        # "Proton Competition"
   9: [('inpaint', (28, 22, 452, 424))],                                                    # MICHELIN band + mascot
   10: [('inpaint', (936, 12, 1004, 392))],
 }),
 ('BMWM4GT3', 'ai_bmw_m4_gt3', {
   0: [('fill', (0, 0, 284, 284), (62, 62, 64)), ('fill', (458, 0, 512, 284), (62, 62, 64))],  # roundel, M4GT3
   3: [('erase', (280, 26, 600, 62), 'bright', 40), ('erase', (505, 56, 580, 82), 'bright', 40),  # top sponsor strip
       ('fill', (316, 92, 384, 110), (22, 22, 22)), ('erase', (328, 136, 394, 162), 'bright', 40), ('erase', (300, 118, 326, 168), 'bright', 40),  # door M4GT3, url
       ('poly', [(498, 410), (636, 343), (646, 372), (512, 438)], (22, 22, 22)),             # roundel + "M BMW Motorsport"
       ('inpaint', (212, 220, 252, 270)), ('inpaint', (208, 455, 250, 505)),                  # E-triangle emblems
       ('erase', (304, 564, 386, 584), 'bright', 40), ('erase', (312, 612, 380, 636), 'bright', 40),  # url, M4GT3
       ('erase', (244, 672, 585, 704), 'bright', 40), ('erase', (505, 648, 580, 684), 'bright', 40),  # bottom strip
       ('inpaint', (298, 724, 398, 820)), ('inpaint', (392, 722, 448, 884)), ('inpaint', (486, 708, 524, 884)),  # roundel, M4 GT3 x2
       ('erase', (72, 852, 300, 910), 'bright', 40),                                         # BMW Motorsport plate
       ('erase', (764, 952, 904, 980), 'bright', 40), ('inpaint', (366, 980, 444, 1004))],   # url, fuel-cap maker
   5: [('inpaint', (380, 388, 414, 430)), ('inpaint', (384, 352, 414, 374)), ('erase', (200, 366, 280, 470), 'bright', 40),
       ('inpaint', (424, 316, 466, 334)), ('inpaint', (336, 316, 380, 334))],                # wheel roundel/logo, dash text
   7: [('erase', (0, 0, 1024, 262), 'bright sat', 30), ('erase', (0, 762, 1024, 1024), 'bright sat', 30),
       ('erase', (0, 262, 262, 762), 'bright sat', 30), ('erase', (762, 262, 1024, 762), 'bright sat', 30)],  # MICHELIN ring
   8: [('erase', (0, 0, 190, 205), 'bright', 14), ('erase', (425, 55, 512, 195), 'bright', 14),
       ('erase', (85, 465, 175, 512), 'bright', 14)],                                         # RIMSTOCK FRONT/REAR, W///
 }),
 ('Porsche930Turbo', 'ai_porsche_930_turbo', {
   2: [('erase', (40, 204, 474, 262), 'rlt:120')],                                            # PORSCHE reflector strip
   3: [('erase', (180, 40, 300, 80), 'dark', 30)],                                           # headlamp maker text
   4: [('flatnormal', (180, 40, 300, 80))],
 }),
 ('NissanR34GTR', 'ai_nissan_r34_gtr', {
   2: [('ring', (511.5, 511.5, 404, 449), (127, 127, 127)), ('ring', (511.5, 511.5, 449, 508), (42, 42, 42))],  # BRIDGESTONE / POTENZA
   5: [('fill', (0, 0, 512, 256), (38, 38, 38))],                                            # NISSAN grille badge
 }),
 ('BMWE36M3', 'ai_bmw_e36_m3', {
   2: [('fill', (320, 150, 480, 480), (0, 0, 0)),                                            # BMW roundels (plate atlas)
       ('fill', (39, 192, 282, 309), (226, 224, 216)), ('fill', (39, 364, 282, 479), (226, 224, 216))],  # B18a (E36 rider): Japanese plates -> blank off-white, no country
   3: [('fill', (320, 150, 480, 480), (0, 0, 0)), ('flatnormal', (39, 192, 282, 309)), ('flatnormal', (39, 364, 282, 479))],
   6: [('fill', (40, 135, 380, 265), (0, 0, 0)), ('fill', (590, 770, 900, 1015), (0, 0, 0))],   # BBS, M3 badge
   7: [('fill', (40, 135, 380, 265), (0, 0, 0)), ('fill', (590, 770, 900, 1015), (0, 0, 0))],
   8: [('erase', (0, 0, 708, 610), 'bright', 30)],                                           # tyre-wall text
 }),
 ('BugattiChiron', 'car_bugatti_chiron', {
   7: [('inpaint', (140, 482, 890, 526)), ('inpaint', (474, 834, 536, 876)), ('inpaint', (186, 62, 246, 112))],  # watermark, EB x2
 }),
]

def main():
    prev = sys.argv[sys.argv.index('--preview') + 1] if '--preview' in sys.argv else None
    os.makedirs(ORIG, exist_ok=True)
    for sub, name, ops in CARS:
        dst = os.path.join(VEH, sub, name + '.glb'); src = os.path.join(ORIG, name + '.glb')
        if not os.path.exists(src): shutil.copy2(dst, src); print('kept original ->', src)
        js, bn = load(src); new = {}
        for i, o in ops.items():
            if not o: continue
            im = js['images'][i]; v = js['bufferViews'][im['bufferView']]
            raw = bn[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']]
            img = Image.open(io.BytesIO(raw)); out = apply(img, o); buf = io.BytesIO()
            if im.get('mimeType') == 'image/jpeg': out.convert('RGB').save(buf, 'JPEG', quality=92)
            else: out.save(buf, 'PNG', optimize=True)
            new[i] = buf.getvalue()
            if prev:
                os.makedirs(prev, exist_ok=True); out.save(os.path.join(prev, f'{name}_img{i:02d}.png'))
        bn2 = replace_images(js, bn, new)
        if name in GEOMETRY: bn2 = geometry(js, bn2, GEOMETRY[name])
        save(dst, js, bn2)
        print(f'{name}: {len(new)} textures edited -> {os.path.relpath(dst, P)} ({len(bn2) // 1024} KB bin)')

if __name__ == '__main__':
    main()
