# AutoRigger (Editor/AutoRigger.cs) as a standalone tool: static T-pose OBJ+JPG -> rigged, animated GLB.
# Same joint guesses and skin weights as the game's rig, exported as a normal glTF skin with
# humanoid bone names (Hips, Spine, Spine2, Neck, Head, Left/RightArm, ForeArm, Hand, UpLeg, Leg, Foot)
# and three clips: TPose, Idle, Walk.  python3 tools/autorig_glb.py model.obj texture.jpg height_m out.glb
import sys, json, struct, numpy as np
from scipy.spatial.transform import Rotation as R
obj, tex, height, out = sys.argv[1], sys.argv[2], float(sys.argv[3]), sys.argv[4]
V, VT, VN, F = [], [], [], []
for line in open(obj):
    if line.startswith('v '): V.append([float(x) for x in line.split()[1:4]])
    elif line.startswith('vt '): VT.append([float(x) for x in line.split()[1:3]])
    elif line.startswith('vn '): VN.append([float(x) for x in line.split()[1:4]])
    elif line.startswith('f '): F.append([[int(i) for i in t.split('/')] for t in line.split()[1:4]])
V, VT, VN, F = np.array(V), np.array(VT), np.array(VN), np.array(F) - 1
# one vertex per (position, uv) corner
keys = F[:, :, :2].reshape(-1, 2)
uniq, inv = np.unique(keys, axis=0, return_inverse=True)
pos = V[uniq[:, 0]]; uv = VT[uniq[:, 1]].copy(); uv[:, 1] = 1 - uv[:, 1]
nrm = VN[uniq[:, 0]] if len(VN) == len(V) else np.zeros_like(pos)
idx = inv.reshape(-1).astype(np.uint32)

# ── Normalize: feet on the floor, centred, 2 m tall (the rig maths is in these units), facing +Z ──
H = 2.0
lo, hi = pos.min(0), pos.max(0)
s = H / (hi[1] - lo[1])
v = (pos - np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])) * s
foot = v[v[:, 1] < 0.04 * H, 2]; shin = v[(v[:, 1] > 0.12 * H) & (v[:, 1] < 0.22 * H) & (np.abs(v[:, 0]) < 0.25 * H), 2]
if len(foot) and len(shin) and foot.mean() < shin.mean():      # toes behind the shins: it faces -Z, turn it round
    v[:, [0, 2]] *= -1; nrm[:, [0, 2]] *= -1
pct = lambda a, p: np.sort(a)[int(np.clip(round(p * (len(a) - 1)), 0, len(a) - 1))]

band = v[(v[:, 1] > 0.55 * H) & (v[:, 1] < 0.65 * H)]
torsoHalf = pct(np.abs(band[:, 0]), 0.95)
zc = np.median(v[(v[:, 1] > 0.55 * H) & (v[:, 1] < 0.75 * H), 2])
torsoA = 1e9
for a0 in (0.56, 0.60, 0.64, 0.68):
    m = (v[:, 1] > a0 * H) & (v[:, 1] < (a0 + 0.04) * H) & (np.abs(v[:, 2] - zc) < 0.15 * H)
    if m.sum() > 10: torsoA = min(torsoA, pct(np.abs(v[m, 0]), 0.6))
torsoA = torsoHalf if torsoA == 1e9 else torsoA * 1.25
arm = v[(np.abs(v[:, 0]) > torsoA * 2.6) & (v[:, 1] > 0.62 * H) & (v[:, 1] < 0.90 * H)]
assert len(arm) > 60, 'not a T-pose'
armY, armZ = np.median(arm[:, 1]), np.median(arm[:, 2])
armXs = np.abs(v[(np.abs(v[:, 0]) > torsoA * 1.6) & (np.abs(v[:, 1] - armY) < 0.08 * H), 0])
handTip = pct(armXs, 0.995); shoulderX = torsoA * 0.95
def legx(a, b, side):
    xs = v[(v[:, 1] > a * H) & (v[:, 1] < b * H) & (np.sign(v[:, 0]) == side), 0]
    return np.median(xs) if len(xs) else side * 0.1 * H
J = {'Hips': [0, 0.52 * H, 0], 'Spine': [0, 0.62 * H, 0], 'Spine2': [0, 0.72 * H, 0],
     'Neck': [0, armY + 0.05 * H, 0], 'Head': [0, armY + 0.12 * H, 0]}
J['HeadTop'] = [0, armY + 0.27 * H, 0]
# Facing +Z, the character's right hand is on -X
for side, sx in (('Right', -1), ('Left', 1)):
    J[side + 'Arm'] = [sx * shoulderX, armY, armZ]
    J[side + 'ForeArm'] = [sx * (shoulderX + (handTip - shoulderX) * 0.45), armY, armZ]
    J[side + 'Hand'] = [sx * (shoulderX + (handTip - shoulderX) * 0.82), armY, armZ]
    J[side + 'HandTip'] = [sx * handTip, armY, armZ]
    J[side + 'UpLeg'] = [legx(0.40, 0.46, sx), 0.48 * H, 0]
    J[side + 'Leg'] = [legx(0.24, 0.30, sx), 0.27 * H, 0]
    J[side + 'Foot'] = [legx(0.04, 0.08, sx), 0.06 * H, 0]
    J[side + 'Toe'] = list(np.array(J[side + 'Foot']) + [0, -0.025 * H, 0.08 * H])
J = {k: np.array(x, float) for k, x in J.items()}
BONES = ['Hips', 'Spine', 'Spine2', 'Neck', 'Head', 'RightArm', 'RightForeArm', 'RightHand', 'LeftArm', 'LeftForeArm', 'LeftHand',
         'RightUpLeg', 'RightLeg', 'RightFoot', 'LeftUpLeg', 'LeftLeg', 'LeftFoot']
PARENT = [-1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15]
segs = [(J['Hips'], J['Spine'], 0, 0, 0), (J['Spine'], J['Spine2'], 1, 0, 0), (J['Spine2'], J['Neck'], 2, 0, 0),
        (J['Neck'], J['Head'], 3, 0, 0), (J['Head'], J['HeadTop'], 4, 0, 0)]
for side, sx, b0, l0 in (('Right', -1, 5, 11), ('Left', 1, 8, 14)):
    segs += [(J['Spine2'], J[side + 'Arm'], 2, sx, 1), (J[side + 'Arm'], J[side + 'ForeArm'], b0, sx, 2),
             (J[side + 'ForeArm'], J[side + 'Hand'], b0 + 1, sx, 2), (J[side + 'Hand'], J[side + 'HandTip'], b0 + 2, sx, 2),
             (J[side + 'UpLeg'], J[side + 'Leg'], l0, sx, 3), (J[side + 'Leg'], J[side + 'Foot'], l0 + 1, sx, 3),
             (J[side + 'Foot'], J[side + 'Toe'], l0 + 2, sx, 3)]
# ── Skin weights: distance to bone segments, gated so limbs don't bleed (as in the game) ──
vSide = np.where(v[:, 0] > 0.02, 1, np.where(v[:, 0] < -0.02, -1, 0))
score = np.zeros((len(v), len(BONES)))
for a, b, bone, side, kind in segs:
    ok = np.ones(len(v), bool)
    if side: ok &= ~((vSide != 0) & (vSide != side))
    if kind == 2: ok &= (np.abs(v[:, 2] - a[2]) <= 0.10 * H) | (np.abs(v[:, 0]) >= torsoA * 1.6)   # hair behind the arms stays on the body; out past the shoulders it's all arm
    if kind == 0 and bone >= 3: ok &= np.abs(v[:, 0]) <= torsoA * 1.2
    if kind == 3: ok &= v[:, 1] <= J['Hips'][1]
    ab = b - a; t = np.clip(((v - a) @ ab) / max(ab @ ab, 1e-9), 0, 1)
    d = np.linalg.norm(v - (a + t[:, None] * ab), axis=1) + 0.01
    w = np.where(ok, 1 / d ** 4, 0)
    score[:, bone] = np.maximum(score[:, bone], w)
top = np.argsort(-score, axis=1)[:, :4]
tw = np.take_along_axis(score, top, 1); tw[tw < 0] = 0
sw = tw.sum(1, keepdims=True); none = sw[:, 0] <= 0
tw = np.where(none[:, None], np.array([1, 0, 0, 0]), tw / np.where(sw > 0, sw, 1))
top = np.where(none[:, None], 0, top)

# ── To metres ──
k = height / H
vm = (v * k).astype(np.float32); Jm = {n: J[n] * k for n in J}
local = [Jm[BONES[i]] - (Jm[BONES[PARENT[i]]] if PARENT[i] >= 0 else 0) for i in range(len(BONES))]

# ── Clips (local rotations on identity-rest bones; Hips also moves) ──
def q(axis, deg): return R.from_euler(axis, deg, degrees=True)
down = 72
def pose(t, walk):
    """Rotation per bone (scipy Rotation) and hips offset, at time t (s)."""
    rot = [R.identity()] * len(BONES); hip = np.zeros(3)
    if walk is None: return rot, hip
    w = 2 * np.pi * t / walk if walk > 0 else 2 * np.pi * t / 3.0
    if walk > 0:
        sw = np.sin(w)
        rot[11] = q('x', -28 * sw); rot[14] = q('x', 28 * sw)                       # thighs swing (forward = -x rot)
        rot[12] = q('x', 30 * max(0, np.sin(w + 1.3))); rot[15] = q('x', 30 * max(0, np.sin(w + 1.3 + np.pi)))  # knees
        rot[13] = q('x', -10 * sw); rot[16] = q('x', 10 * sw)
        rot[5] = q('x', 22 * sw) * q('z', down); rot[8] = q('x', -22 * sw) * q('z', -down)
        rot[6] = q('x', -12); rot[9] = q('x', -12)
        rot[1] = q('y', 6 * sw); rot[2] = q('x', 4)
        hip = np.array([0, -0.03 * k * H / 2 + 0.03 * k * H / 2 * abs(np.cos(w)), 0])
    else:   # idle: arms down, breathing, slight sway
        b = np.sin(w)
        rot[5] = q('z', down + 3 * b); rot[8] = q('z', -down - 3 * b)
        rot[6] = q('x', -10); rot[9] = q('x', -10)
        rot[2] = q('x', 2 * b); rot[4] = q('x', -2 * b)
        rot[1] = q('z', 1.5 * np.sin(w / 2))
        hip = np.array([0, 0.006 * b, 0])
    return rot, hip
clips = {'TPose': (None, 1.0), 'Idle': (-1, 3.0), 'Walk': (0.9, 0.9)}

# ── GLB ──
BIN = bytearray(); bvs = []; accs = []
def add(arr, ctype, typ, target=None, mm=False):
    while len(BIN) % 4: BIN.append(0)
    o = len(BIN); BIN.extend(arr.tobytes())
    bvs.append({'buffer': 0, 'byteOffset': o, 'byteLength': arr.nbytes, **({'target': target} if target else {})})
    a = {'bufferView': len(bvs) - 1, 'componentType': ctype, 'count': int(arr.shape[0]),
         'type': {1: 'SCALAR', 2: 'VEC2', 3: 'VEC3', 4: 'VEC4', 16: 'MAT4'}[arr.shape[1] if arr.ndim > 1 else 1]}
    if mm: a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
    accs.append(a); return len(accs) - 1
nn = nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-8)
attrs = {'POSITION': add(vm, 5126, 'VEC3', 34962, True), 'NORMAL': add(nn.astype(np.float32), 5126, 'VEC3', 34962),
         'TEXCOORD_0': add(uv.astype(np.float32), 5126, 'VEC2', 34962),
         'JOINTS_0': add(top.astype(np.uint16), 5123, 'VEC4', 34962), 'WEIGHTS_0': add(tw.astype(np.float32), 5126, 'VEC4', 34962)}
ind = add(idx.reshape(-1, 1), 5125, 'SCALAR', 34963)
ibm = np.stack([np.eye(4) for _ in BONES]).astype(np.float32)
for i, n in enumerate(BONES): ibm[i, :3, 3] = -Jm[n]
ibm_acc = add(ibm.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32), 5126, 'MAT4')
img = open(tex, 'rb').read()
while len(BIN) % 4: BIN.append(0)
bvs.append({'buffer': 0, 'byteOffset': len(BIN), 'byteLength': len(img)}); BIN.extend(img); img_bv = len(bvs) - 1
nodes = [{'name': 'Nine', 'children': [1, 2]}, {'name': 'Body', 'mesh': 0, 'skin': 0}]
for i, n in enumerate(BONES):
    nodes.append({'name': n, 'translation': [float(x) for x in local[i]]})
for i in range(len(BONES)):
    kids = [2 + c for c in range(len(BONES)) if PARENT[c] == i]
    if kids: nodes[2 + i]['children'] = kids
nodes[0]['children'] = [1, 2]
anims = []
for name, (walk, dur) in clips.items():
    T = np.linspace(0, dur, int(dur * 30) + 1).astype(np.float32)
    tin = add(T.reshape(-1, 1), 5126, 'SCALAR'); accs[tin]['min'] = [float(T[0])]; accs[tin]['max'] = [float(T[-1])]
    samplers, channels = [], []
    poses = [pose(t, walk) for t in T]
    for i in range(len(BONES)):
        qs = np.array([p[0][i].as_quat() for p in poses], np.float32)
        for j in range(1, len(qs)):
            if np.dot(qs[j], qs[j - 1]) < 0: qs[j] = -qs[j]
        samplers.append({'input': tin, 'output': add(qs, 5126, 'VEC4'), 'interpolation': 'LINEAR'})
        channels.append({'sampler': len(samplers) - 1, 'target': {'node': 2 + i, 'path': 'rotation'}})
    hp = np.array([local[0] + p[1] for p in poses], np.float32)
    samplers.append({'input': tin, 'output': add(hp, 5126, 'VEC3'), 'interpolation': 'LINEAR'})
    channels.append({'sampler': len(samplers) - 1, 'target': {'node': 2, 'path': 'translation'}})
    anims.append({'name': name, 'samplers': samplers, 'channels': channels})
G = {'asset': {'version': '2.0', 'generator': 'Neon Strike autorig_glb.py'}, 'scene': 0, 'scenes': [{'nodes': [0]}], 'nodes': nodes,
     'meshes': [{'name': 'Body', 'primitives': [{'attributes': attrs, 'indices': ind, 'material': 0}]}],
     'skins': [{'name': 'Rig', 'joints': list(range(2, 2 + len(BONES))), 'skeleton': 2, 'inverseBindMatrices': ibm_acc}],
     'materials': [{'name': 'Nine', 'pbrMetallicRoughness': {'baseColorTexture': {'index': 0}, 'metallicFactor': 0.0, 'roughnessFactor': 0.8}}],
     'textures': [{'source': 0, 'sampler': 0}], 'samplers': [{'magFilter': 9729, 'minFilter': 9987}],
     'images': [{'bufferView': img_bv, 'mimeType': 'image/jpeg'}],
     'animations': anims, 'accessors': accs, 'bufferViews': bvs, 'buffers': [{'byteLength': len(BIN)}]}
js = json.dumps(G, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
while len(BIN) % 4: BIN.append(0)
with open(out, 'wb') as f:
    f.write(struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(BIN)))
    f.write(struct.pack('<II', len(js), 0x4E4F534A)); f.write(js)
    f.write(struct.pack('<II', len(BIN), 0x004E4942)); f.write(BIN)
print('rigged', len(vm), 'verts', len(idx) // 3, 'tris', len(BONES), 'bones, clips', list(clips), '->', out)
print('joints (m):', {n: np.round(Jm[n], 3).tolist() for n in ('Hips', 'Head', 'RightHand', 'LeftHand', 'RightFoot')})
