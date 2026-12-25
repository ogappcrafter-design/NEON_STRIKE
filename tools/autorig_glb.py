# Hero OBJ + texture -> auto-rigged, animated GLB (same joint guesses and weights as Editor/AutoRigger.cs).
# python3 tools/autorig_glb.py model.obj texture.jpg out.glb [heightMetres]
# Bones use Mixamo-style names so Unity's Humanoid mapper, Blender and Mixamo recognise them. The model faces +Z
# (glTF), so the character's right side is -X. Clips: Idle, Walk, Run, Attack, Cast.
import sys, json, struct, numpy as np
from scipy.spatial.transform import Rotation as R
obj, tex, out = sys.argv[1], sys.argv[2], sys.argv[3]
HEIGHT = float(sys.argv[4]) if len(sys.argv) > 4 else 1.7

# ── load OBJ (split by position/uv/normal) ──
V, VT, VN, Fc = [], [], [], []
for line in open(obj):
    t = line.split()
    if not t: continue
    if t[0] == 'v': V.append([float(x) for x in t[1:4]])
    elif t[0] == 'vt': VT.append([float(x) for x in t[1:3]])
    elif t[0] == 'vn': VN.append([float(x) for x in t[1:4]])
    elif t[0] == 'f':
        c = [[int(i) if i else 0 for i in (p.split('/') + ['', ''])[:3]] for p in t[1:]]
        for k in range(1, len(c) - 1): Fc.append([c[0], c[k], c[k + 1]])
V, VT, VN = np.array(V), np.array(VT), np.array(VN) if VN else None
Fc = np.array(Fc) - 1
keys = Fc.reshape(-1, 3)
uniq, inv = np.unique(keys, axis=0, return_inverse=True)
pos = V[uniq[:, 0]]; uv = VT[uniq[:, 1]].copy(); uv[:, 1] = 1 - uv[:, 1]
nrm = VN[uniq[:, 2]] if VN is not None and len(VN) else None
idx = inv.reshape(-1).astype(np.uint32)

# ── normalise: feet on the floor, centred, 2 m tall (AutoRigger's working size) ──
TH = 2.0
mn, mx = pos.min(0), pos.max(0)
s = TH / (mx[1] - mn[1])
p = (pos - np.array([(mn[0] + mx[0]) / 2, mn[1], (mn[2] + mx[2]) / 2])) * s
# toes in front of the shins = facing +Z
foot = p[p[:, 1] < 0.04 * TH]; shin = p[(p[:, 1] > 0.12 * TH) & (p[:, 1] < 0.22 * TH) & (np.abs(p[:, 0]) < 0.25 * TH)]
if len(foot) and len(shin) and foot[:, 2].mean() < shin[:, 2].mean():
    p[:, 0] *= -1; p[:, 2] *= -1
    if nrm is not None: nrm = nrm * np.array([-1, 1, -1])   # a 180° turn, not a mirror: winding stays as it is
H = TH
def pct(a, q): return float(np.percentile(a, q * 100)) if len(a) else 0.0
torsoHalf = pct(np.abs(p[(p[:, 1] > 0.55 * H) & (p[:, 1] < 0.65 * H), 0]), 0.95)
zc = pct(p[(p[:, 1] > 0.55 * H) & (p[:, 1] < 0.75 * H), 2], 0.5)
torsoA = np.inf
for a0 in (0.56, 0.60, 0.64, 0.68):
    band = p[(p[:, 1] > a0 * H) & (p[:, 1] < (a0 + 0.04) * H) & (np.abs(p[:, 2] - zc) < 0.15 * H)]
    if len(band) > 10: torsoA = min(torsoA, pct(np.abs(band[:, 0]), 0.6))
torsoA = torsoHalf if torsoA == np.inf else torsoA * 1.25
arms = p[(np.abs(p[:, 0]) > torsoA * 2.6) & (p[:, 1] > 0.62 * H) & (p[:, 1] < 0.90 * H)]
tpose = len(arms) > 60
armY = pct(arms[:, 1], 0.5) if tpose else 0.80 * H
armZ = pct(arms[:, 2], 0.5) if len(arms) else zc
ax = np.abs(p[(np.abs(p[:, 0]) > torsoA * 1.6) & (np.abs(p[:, 1] - armY) < 0.08 * H), 0])
handTip = pct(ax, 0.995) if len(ax) else torsoA * 3
shX = torsoA * 0.95
def legx(lo, hi, side):
    xs = p[(p[:, 1] > lo * H) & (p[:, 1] < hi * H) & (np.sign(p[:, 0]) == side), 0]
    return pct(xs, 0.5) if len(xs) else side * 0.1 * H
J = {'Hips': [0, .52 * H, 0], 'Spine': [0, .62 * H, 0], 'Spine2': [0, .72 * H, 0], 'Neck': [0, armY + .05 * H, 0], 'Head': [0, armY + .12 * H, 0]}
J['HeadTop_End'] = [0, J['Head'][1] + .15 * H, 0]
for side, sg in (('Left', 1), ('Right', -1)):   # facing +Z: the character's left is +X
    J[side + 'Arm'] = [sg * shX, armY, armZ]
    J[side + 'ForeArm'] = [sg * (shX + (handTip - shX) * .45), armY, armZ]
    J[side + 'Hand'] = [sg * (shX + (handTip - shX) * .82), armY, armZ]
    J[side + 'HandTip_End'] = [sg * handTip, armY, armZ]
    J[side + 'UpLeg'] = [legx(.40, .46, sg), .48 * H, 0]
    J[side + 'Leg'] = [legx(.24, .30, sg), .27 * H, 0]
    J[side + 'Foot'] = [legx(.04, .08, sg), .06 * H, 0]
    J[side + 'ToeBase'] = [J[side + 'Foot'][0], .06 * H - .025 * H, .08 * H]
J = {k: np.array(v, float) for k, v in J.items()}
print(f'tpose={tpose} armY={armY:.2f} handTip={handTip:.2f} torsoA={torsoA:.2f}')

BONES = ['Hips', 'Spine', 'Spine2', 'Neck', 'Head', 'LeftArm', 'LeftForeArm', 'LeftHand', 'RightArm', 'RightForeArm', 'RightHand',
         'LeftUpLeg', 'LeftLeg', 'LeftFoot', 'RightUpLeg', 'RightLeg', 'RightFoot',
         'HeadTop_End', 'LeftHandTip_End', 'RightHandTip_End', 'LeftToeBase', 'RightToeBase']
PARENT = {'Spine': 'Hips', 'Spine2': 'Spine', 'Neck': 'Spine2', 'Head': 'Neck', 'HeadTop_End': 'Head',
          'LeftArm': 'Spine2', 'LeftForeArm': 'LeftArm', 'LeftHand': 'LeftForeArm', 'LeftHandTip_End': 'LeftHand',
          'RightArm': 'Spine2', 'RightForeArm': 'RightArm', 'RightHand': 'RightForeArm', 'RightHandTip_End': 'RightHand',
          'LeftUpLeg': 'Hips', 'LeftLeg': 'LeftUpLeg', 'LeftFoot': 'LeftLeg', 'LeftToeBase': 'LeftFoot',
          'RightUpLeg': 'Hips', 'RightLeg': 'RightUpLeg', 'RightFoot': 'RightLeg', 'RightToeBase': 'RightFoot'}
BI = {b: i for i, b in enumerate(BONES)}

# ── weights: distance to bone segments, gated like AutoRigger ──
segs = [('Hips', 'Spine', 'Hips', 0, 0), ('Spine', 'Spine2', 'Spine', 0, 0), ('Spine2', 'Neck', 'Spine2', 0, 0),
        ('Neck', 'Head', 'Neck', 0, 0), ('Head', 'HeadTop_End', 'Head', 0, 0)]
for side, sg in (('Left', 1), ('Right', -1)):
    segs += [('Spine2', side + 'Arm', 'Spine2', sg, 1), (side + 'Arm', side + 'ForeArm', side + 'Arm', sg, 2),
             (side + 'ForeArm', side + 'Hand', side + 'ForeArm', sg, 2), (side + 'Hand', side + 'HandTip_End', side + 'Hand', sg, 2),
             (side + 'UpLeg', side + 'Leg', side + 'UpLeg', sg, 3), (side + 'Leg', side + 'Foot', side + 'Leg', sg, 3),
             (side + 'Foot', side + 'ToeBase', side + 'Foot', sg, 3)]
def segdist(P, a, b):
    ab = b - a; t = np.clip(((P - a) @ ab) / max(ab @ ab, 1e-9), 0, 1)
    return np.linalg.norm(P - (a + t[:, None] * ab), axis=1)
score = np.zeros((len(p), len(BONES)))
vside = np.where(p[:, 0] > 0.02, 1, np.where(p[:, 0] < -0.02, -1, 0))
for a, b, bone, sg, kind in segs:
    ok = np.ones(len(p), bool)
    if sg: ok &= ~((vside != 0) & (vside != sg))
    if kind == 2: ok &= ~((np.abs(p[:, 2] - J[a][2]) > 0.10 * H) & (np.abs(p[:, 0]) < torsoA * 1.6)) if tpose else ok
    if kind == 2 and tpose: ok &= np.abs(p[:, 0]) >= torsoA * 0.9
    if kind == 0 and BI[bone] >= 3: ok &= np.abs(p[:, 0]) <= torsoA * 1.2
    if kind == 3: ok &= p[:, 1] <= J['Hips'][1]
    w = 1 / (segdist(p, J[a], J[b]) + 0.01) ** 4
    score[:, BI[bone]] = np.maximum(score[:, BI[bone]], np.where(ok, w, 0))
top = np.argsort(-score, axis=1)[:, :4]
tw = np.take_along_axis(score, top, 1)
tw = tw / np.maximum(tw.sum(1, keepdims=True), 1e-12)
none = score.max(1) == 0
top[none] = [0, 0, 0, 0]; tw[none] = [1, 0, 0, 0]

# ── final scale ──
k = HEIGHT / TH
p *= k
for n in J: J[n] = J[n] * k
if nrm is None:
    nrm = np.zeros_like(p); F3 = idx.reshape(-1, 3)
    fn = np.cross(p[F3[:, 1]] - p[F3[:, 0]], p[F3[:, 2]] - p[F3[:, 0]])
    for c in range(3): np.add.at(nrm, F3[:, c], fn)
nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-9)

# ── animations (local rotations per bone; rest pose = T-pose, identity rotations) ──
FPS = 30
def q(axis, deg): return R.from_rotvec(np.radians(deg) * np.array(axis, float))
def arms_down(lower, swingL=0, swingR=0, elbow=0, side_out=0):
    return {'LeftArm': q([1, 0, 0], swingL) * q([0, 0, 1], -lower + side_out), 'RightArm': q([1, 0, 0], swingR) * q([0, 0, 1], lower - side_out),
            'LeftForeArm': q([0, 1, 0], -elbow), 'RightForeArm': q([0, 1, 0], elbow)}
def clip_idle(t):
    b = np.sin(2 * np.pi * t / 2.4)
    r = arms_down(72 + 2 * b, elbow=12)
    r['Spine2'] = q([1, 0, 0], 1.5 * b); r['Head'] = q([1, 0, 0], -1.0 * b)
    return r, np.array([0, 0.008 * b, 0])
def clip_walk(t, period=1.0, amp=28, run=False):
    ph = 2 * np.pi * t / period; s1 = np.sin(ph)
    r = arms_down(70 if not run else 62, swingL=amp * 0.8 * s1, swingR=-amp * 0.8 * s1, elbow=18 if not run else 70)
    r['LeftUpLeg'] = q([1, 0, 0], -amp * s1); r['RightUpLeg'] = q([1, 0, 0], amp * s1)
    r['LeftLeg'] = q([1, 0, 0], (1.6 if run else 1.1) * amp * max(0, np.sin(ph + 0.6)))
    r['RightLeg'] = q([1, 0, 0], (1.6 if run else 1.1) * amp * max(0, np.sin(ph + np.pi + 0.6)))
    r['Spine'] = q([0, 1, 0], 4 * s1) * q([1, 0, 0], 10 if run else 3)
    return r, np.array([0, 0.025 * abs(np.cos(ph)) * (1.6 if run else 1), 0])
def clip_attack(t, dur=0.7):
    u = min(t / dur, 1); wind = np.sin(np.pi * min(u / 0.4, 1)) if u < 0.4 else 0
    hit = np.sin(np.pi * max(0, (u - 0.35) / 0.65))
    r = arms_down(70, elbow=15)
    r['RightArm'] = q([0, 1, 0], -60 * wind + 75 * hit) * q([0, 0, 1], 70 - 60 * hit)
    r['RightForeArm'] = q([0, 1, 0], 70 * wind - 10 * hit)
    r['Spine2'] = q([0, 1, 0], 25 * wind - 30 * hit)
    return r, np.zeros(3)
def clip_cast(t, dur=1.0):
    u = min(t / dur, 1); up = np.sin(np.pi * u)
    r = arms_down(70 - 100 * up, elbow=20 * (1 - up))
    r['Spine2'] = q([1, 0, 0], -8 * up); r['Head'] = q([1, 0, 0], -10 * up)
    return r, np.array([0, 0.05 * up, 0])
CLIPS = [('Idle', 2.4, clip_idle), ('Walk', 1.0, lambda t: clip_walk(t)), ('Run', 0.66, lambda t: clip_walk(t, 0.66, 38, True)),
         ('Attack', 0.7, clip_attack), ('Cast', 1.0, clip_cast)]

# ── write GLB ──
BIN = bytearray(); gl = {'asset': {'version': '2.0', 'generator': 'WeWhoRemain autorig_glb.py'}, 'scene': 0, 'scenes': [{'nodes': [0]}],
                         'nodes': [], 'meshes': [], 'skins': [], 'accessors': [], 'bufferViews': [], 'buffers': [], 'animations': [],
                         'materials': [], 'textures': [], 'images': [], 'samplers': [{'magFilter': 9729, 'minFilter': 9987}]}
def view(data, target=None):
    while len(BIN) % 4: BIN.append(0)
    o = len(BIN); BIN.extend(data)
    gl['bufferViews'].append({'buffer': 0, 'byteOffset': o, 'byteLength': len(data), **({'target': target} if target else {})})
    return len(gl['bufferViews']) - 1
def accessor(arr, ctype, typ, target=None, mm=False, norm=False):
    a = {'bufferView': view(arr.tobytes(), target), 'componentType': ctype, 'count': int(len(arr)), 'type': typ}
    if norm: a['normalized'] = True
    if mm: a['min'] = np.asarray(arr).reshape(len(arr), -1).min(0).tolist(); a['max'] = np.asarray(arr).reshape(len(arr), -1).max(0).tolist()
    gl['accessors'].append(a); return len(gl['accessors']) - 1
# nodes: 0 = scene root "Nine", 1 = mesh, 2.. = bones
gl['nodes'].append({'name': 'Nine', 'children': [1, 2]})
gl['nodes'].append({'name': 'NineMesh', 'mesh': 0, 'skin': 0})
node_of = {}
for i, b in enumerate(BONES): node_of[b] = 2 + i
for b in BONES:
    par = PARENT.get(b)
    t = J[b] - (J[par] if par else 0)
    gl['nodes'].append({'name': b, 'translation': [float(x) for x in t]})
for b in BONES:
    kids = [node_of[c] for c, pr in PARENT.items() if pr == b]
    if kids: gl['nodes'][node_of[b]]['children'] = kids
ibm = np.zeros((len(BONES), 16), np.float32)
for i, b in enumerate(BONES):
    M = np.eye(4); M[:3, 3] = -J[b]; ibm[i] = M.T.reshape(-1)
gl['skins'].append({'joints': [node_of[b] for b in BONES], 'skeleton': node_of['Hips'], 'inverseBindMatrices': accessor(ibm, 5126, 'MAT4')})
img = open(tex, 'rb').read()
gl['images'].append({'bufferView': view(img), 'mimeType': 'image/jpeg', 'name': 'NineTexture'})
gl['textures'].append({'source': 0, 'sampler': 0})
gl['materials'].append({'name': 'Nine', 'pbrMetallicRoughness': {'baseColorTexture': {'index': 0}, 'metallicFactor': 0.0, 'roughnessFactor': 0.8}})
attrs = {'POSITION': accessor(p.astype(np.float32), 5126, 'VEC3', 34962, mm=True), 'NORMAL': accessor(nrm.astype(np.float32), 5126, 'VEC3', 34962),
         'TEXCOORD_0': accessor(uv.astype(np.float32), 5126, 'VEC2', 34962),
         'JOINTS_0': accessor(top.astype(np.uint8), 5121, 'VEC4', 34962), 'WEIGHTS_0': accessor(tw.astype(np.float32), 5126, 'VEC4', 34962)}
gl['meshes'].append({'name': 'Nine', 'primitives': [{'attributes': attrs, 'indices': accessor(idx, 5125, 'SCALAR', 34963), 'material': 0}]})
for name, dur, fn in CLIPS:
    n = int(round(dur * FPS)) + 1; ts = np.linspace(0, dur, n).astype(np.float32)
    frames = [fn(t) for t in ts]
    tacc = accessor(ts, 5126, 'SCALAR', mm=True)
    chans, samps = [], []
    for b in BONES:
        rots = []
        for r, _ in frames:
            rots.append((r[b] if b in r else R.identity()).as_quat())
        rots = np.array(rots, np.float32)
        for i in range(1, len(rots)):
            if np.dot(rots[i], rots[i - 1]) < 0: rots[i] = -rots[i]
        if np.allclose(rots, [0, 0, 0, 1], atol=1e-6) and b != 'Hips': continue
        samps.append({'input': tacc, 'output': accessor(rots, 5126, 'VEC4'), 'interpolation': 'LINEAR'})
        chans.append({'sampler': len(samps) - 1, 'target': {'node': node_of[b], 'path': 'rotation'}})
    hip = np.array([J['Hips'] + off for _, off in frames], np.float32)
    samps.append({'input': tacc, 'output': accessor(hip, 5126, 'VEC3'), 'interpolation': 'LINEAR'})
    chans.append({'sampler': len(samps) - 1, 'target': {'node': node_of['Hips'], 'path': 'translation'}})
    gl['animations'].append({'name': name, 'channels': chans, 'samplers': samps})
gl['buffers'].append({'byteLength': len(BIN)})
js = json.dumps(gl, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
while len(BIN) % 4: BIN.append(0)
with open(out, 'wb') as f:
    f.write(struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(BIN)))
    f.write(struct.pack('<II', len(js), 0x4E4F534A)); f.write(js)
    f.write(struct.pack('<II', len(BIN), 0x004E4942)); f.write(BIN)
print('wrote', out, f'{len(p)} verts {len(idx)//3} tris {len(BONES)} bones {len(CLIPS)} clips, {(12+8+len(js)+8+len(BIN))/1e6:.1f} MB')
