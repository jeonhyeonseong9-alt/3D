# Blender 4.5: 용사5.blend의 Aster 메시를 게임용 부위(몸 · 다리 L/R · 망토 · 검)로 나눠 바이너리(.bytes)로 내보냄.
# 사용: blender -b 용사5.blend --python export_aster.py -- <출력 폴더>
# 좌표: Unity x = -Blender x, y = Blender z, z = -Blender y (앞 = +z), 키 1.55m로 축소.
import bpy, bmesh, struct, sys, os, math
from mathutils import Vector

out = sys.argv[-1]
o = bpy.data.objects['Aster']
me = o.data
H = 1.55 / o.dimensions.z
S = H

def U(v):  # Blender 좌표 → Unity 좌표(축소 포함)
    return Vector((-v.x * S, v.z * S, -v.y * S))

mats = [m.name if m else 'none' for m in me.materials]
GRIP = Vector((-0.97, -0.48, 1.37))      # 오른손(검 손잡이) 근처
SWORD_M = {'steel', 'pewter', 'edge', 'tan', 'ink', 'gold'}
CAPE_M = {'blue', 'trim'}

def part_of(p):
    c = p.center; m = mats[p.material_index]
    near = (c - GRIP).length < 0.2
    inSword = c.x < -0.86 and c.z < 1.47 and m in SWORD_M | {"night", "dusk"}
    if near or inSword:
        if m in ("steel", "edge") and not near: return "blade"
        if m in ("night", "dusk", "skin") and near: return "hand"
        return "hilt"
    if m in CAPE_M and c.z < 2.62 and (c.y > 0.12 or abs(c.x) > 0.78): return 'cape'
    if c.z < 1.2 and abs(c.x) < 0.8 and c.y < 0.55 and m not in CAPE_M:
        return 'legR' if c.x < 0 else 'legL'      # 캐릭터 오른쪽 = Blender -x
    return 'body'

uvl = me.uv_layers.active.data if me.uv_layers.active else None
cn = me.corner_normals
parts = {}
for p in me.polygons:
    parts.setdefault(part_of(p), []).append(p)

# 부위별 기준점(Unity 좌표, 축소 후)
def bbox(polys):
    vs = [me.vertices[i].co for p in polys for i in p.vertices]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    return mn, mx
piv = {'body': Vector((0, 0, 0))}
for k in ('legL', 'legR'):
    mn, mx = bbox(parts[k]); piv[k] = U(Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mx.z)))
mn, mx = bbox(parts['cape']); piv['cape'] = U(Vector((0, 0.15, mx.z - 0.05)))
for k in ('hand', 'hilt', 'blade'): piv[k] = U(GRIP)

# 검: 손잡이 → 칼끝 방향을 +y로 세움
svs = [me.vertices[i].co for k in ('blade', 'hilt') for p in parts[k] for i in p.vertices]
tip = max(svs, key=lambda v: (v - GRIP).length)
axis = (U(tip) - U(GRIP)).normalized()
print('SWORD_LEN', (U(tip) - U(GRIP)).length, 'axis', axis)
up = Vector((0, 1, 0))
rot = axis.rotation_difference(up)   # axis → +y
bvs = [rot @ (U(me.vertices[i].co) - U(GRIP)) for p in parts['blade'] for i in p.vertices]
T0 = min(v.y for v in bvs); T1 = max(v.y for v in bvs)
print('BLADE t0', T0, 't1', T1, 'width', max(abs(v.x) for v in bvs))

def write_str(f, s):
    b = s.encode('utf-8'); f.write(struct.pack('<i', len(b))); f.write(b)

os.makedirs(out, exist_ok=True)
with open(os.path.join(out, 'aster.bytes'), 'wb') as f:
    f.write(b'PTCM'); f.write(struct.pack('<i', len(parts)))
    for name, polys in parts.items():
        P = piv[name]
        verts = {}; pos = []; nor = []; uv = []; subs = {}
        for p in polys:
            idx = []
            for li in p.loop_indices:
                vi = me.loops[li].vertex_index
                n = cn[li].vector
                t = tuple(uvl[li].uv) if uvl else (0.0, 0.0)
                key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(t[0], 4), round(t[1], 4))
                j = verts.get(key)
                if j is None:
                    q = U(me.vertices[vi].co) - P
                    nn = Vector((-n.x, n.z, -n.y))
                    if name in ('hand', 'hilt', 'blade'): q = rot @ q; nn = rot @ nn
                    if name == 'blade': q = q - Vector((0, T0, 0))   # 칼날 기준점 = 날밑
                    j = len(pos); verts[key] = j
                    pos.append(q); nor.append(nn.normalized()); uv.append(t)
                idx.append(j)
            sl = subs.setdefault(mats[p.material_index], [])
            for k in range(1, len(idx) - 1):
                sl += [idx[0], idx[k], idx[k + 1]]
        write_str(f, name)
        if name == 'blade': P = Vector((0, T0, 0))   # 검 공간에서 날밑 위치
        f.write(struct.pack('<3f', *P))
        f.write(struct.pack('<i', len(pos)))
        for q in pos: f.write(struct.pack('<3f', q.x, q.y, q.z))
        for q in nor: f.write(struct.pack('<3f', q.x, q.y, q.z))
        for t in uv: f.write(struct.pack('<2f', t[0], t[1]))
        f.write(struct.pack('<i', len(subs)))
        for mn_, tri in subs.items():
            write_str(f, mn_); f.write(struct.pack('<i', len(tri))); f.write(struct.pack('<%di' % len(tri), *tri))
        print('PART', name, 'verts', len(pos), 'tris', sum(len(t) for t in subs.values()) // 3, 'pivot', tuple(round(x, 3) for x in P), 'mats', list(subs.keys()))
    # 기준점: 머리 가운데 · 정수리(뿔 붙일 곳)
    head = [me.vertices[i].co for p in parts['body'] if mats[p.material_index] == 'Aster · Eyes & cheeks' for i in p.vertices]
    hc = sum(head, Vector()) / len(head)
    hair = [me.vertices[i].co for p in parts['body'] if mats[p.material_index] == 'rose' for i in p.vertices]
    top = max(v.z for v in hair)
    anchors = {'head': U(Vector((0, hc.y + 0.25, hc.z + 0.2))), 'crown': U(Vector((0, hc.y + 0.3, top - 0.35)))}
    f.write(struct.pack('<i', len(anchors)))
    for k, v in anchors.items(): write_str(f, k); f.write(struct.pack('<3f', v.x, v.y, v.z))
    print('ANCHORS', {k: tuple(round(x, 3) for x in v) for k, v in anchors.items()})

# 눈 텍스처
for im in bpy.data.images:
    if im.name == 'Eyes.png':
        im.filepath_raw = os.path.join(out, 'AsterEyes.png'); im.file_format = 'PNG'; im.save()
        print('SAVED_EYES')
print('SCALE', S, 'MATCOLORS')
for m in bpy.data.materials:
    if not (m.use_nodes and m.node_tree): continue
    r = [n for n in m.node_tree.nodes if n.type == 'VALTORGB']
    if r: e = r[0].color_ramp.elements; c = e[min(2, len(e) - 1)].color; print('MC', m.name, round(c[0], 4), round(c[1], 4), round(c[2], 4))
