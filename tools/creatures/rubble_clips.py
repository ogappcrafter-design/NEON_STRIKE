"""RUBBLE: bring Meshy's 60 fps clips onto the prepared rig (metres, 30 fps, in place) and export Unity FBXs.
usage: python3 -I rubble_clips.py <rubble_work.blend> <anims_dir> <out_dir> [sheet NAME...]"""
import sys, os, json, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from animkit import export_fbx, pose_sheet

src, adir, out = sys.argv[1], sys.argv[2], sys.argv[3]
sheet = sys.argv[4:] if len(sys.argv) > 4 and sys.argv[4] == "sheet" else None
if sheet: sheet = sheet[1:]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=src, load_ui=False, use_scripts=False)
arm = bpy.data.objects["RubbleRig"]
mesh = bpy.data.objects["RubbleMesh"]
SCALE = 0.01        # Meshy's armature was 0.01: hip translation keys are in its centimetres


def fcurves(act):
    if hasattr(act, "fcurves") and len(getattr(act, "fcurves", [])):
        return list(act.fcurves)
    out = []
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                out.extend(cb.fcurves)
    return out


def load(file_key, name, start=None, end=None, in_place=False, loop=False):
    """Import one Meshy clip: keep [start, end] (60 fps frames), retime to 30 fps from frame 0, scale hip moves to metres.
    in_place: remove the hips' drift across the ground (the camp holds the creature where it stands)."""
    path = glob.glob(os.path.join(adir, "**", f"Animation_{file_key}_frame_rate_60.fbx"), recursive=True)[0]
    before = set(bpy.data.objects); acts_before = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=path)
    new_objs = [o for o in bpy.data.objects if o not in before]
    act = next(a for a in bpy.data.actions if a not in acts_before)
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in [a for a in bpy.data.actions if a not in acts_before and a != act]:
        bpy.data.actions.remove(a)
    act.name = name
    # Meshy keys the armature OBJECT too (scale 0.01 every frame): drop everything that isn't a bone
    bags = [act] if hasattr(act, "fcurves") and len(getattr(act, "fcurves", [])) else \
           [cb for layer in act.layers for strip in layer.strips for cb in strip.channelbags]
    for bag in bags:
        for fc in [fc for fc in bag.fcurves if not fc.data_path.startswith("pose.bones")]:
            bag.fcurves.remove(fc)
    f0, f1 = act.frame_range
    s = f0 if start is None else start
    e = f1 if end is None else end
    for fc in fcurves(act):
        is_loc = fc.data_path.endswith(".location")
        pts = fc.keyframe_points
        # trim
        for i in range(len(pts) - 1, -1, -1):
            if pts[i].co.x < s - 0.01 or pts[i].co.x > e + 0.01:
                pts.remove(pts[i])
        for k in pts:
            k.co.x = (k.co.x - s) / 2.0
            k.handle_left.x = (k.handle_left.x - s) / 2.0; k.handle_right.x = (k.handle_right.x - s) / 2.0
            if is_loc:
                k.co.y *= SCALE; k.handle_left.y *= SCALE; k.handle_right.y *= SCALE
    if in_place:
        # hips location is bone-local; the bone points up the body (local Y ~ world Z), so drift lives in local X and Z.
        # Remove each of those channels' straight-line trend from the first key to the last (a loop/step stays in place).
        for fc in fcurves(act):
            if fc.data_path == 'pose.bones["Hips"].location' and fc.array_index in (0, 2):
                pts = fc.keyframe_points
                if len(pts) < 2: continue
                x0, y0 = pts[0].co.x, pts[0].co.y; x1, y1 = pts[-1].co.x, pts[-1].co.y
                for k in pts:
                    t = (k.co.x - x0) / max(1e-6, x1 - x0)
                    d = (y1 - y0) * t
                    k.co.y -= d; k.handle_left.y -= d; k.handle_right.y -= d
    for fc in fcurves(act):
        fc.update()
    act.frame_range = (0, (e - s) / 2.0)
    act.use_fake_user = True
    return act


from mathutils import Matrix, Quaternion, Vector
import math

FEET = ["LeftToeBase", "RightToeBase", "LeftFoot", "RightFoot"]


def use(act):
    arm.animation_data_create(); arm.animation_data.action = act
    if getattr(act, "slots", None) and len(act.slots):
        arm.animation_data.action_slot = act.slots[0]


def pose_at(f):
    bpy.context.scene.frame_set(int(f)); bpy.context.view_layer.update()
    pb = arm.pose.bones
    s = pb["LeftArm"].head - pb["RightArm"].head
    face = Vector((s.y, -s.x, 0.0))            # cross(s, Z): shoulders +X -> facing -Y
    low = min(min(pb[g].head.z, pb[g].tail.z) for g in FEET)
    return face.normalized() if face.length > 1e-6 else Vector((0, -1, 0)), low, pb["Hips"].head.copy()


def rest_low():
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"; pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0)
    bpy.context.view_layer.update()
    return min(min(arm.pose.bones[g].head.z, arm.pose.bones[g].tail.z) for g in FEET), arm.pose.bones["Hips"].head.copy()


REST_LOW, REST_HIPS = rest_low()


def settle(act, face_frames="start", center=True, detrend=False, ground="min"):
    """Turn the whole clip about Z so the rat faces -Y (Meshy's clips face all over: profile, 3/4), put the hips over the
    model's origin, optionally cancel travel, and drop/raise it so the feet sit where they do at rest."""
    use(act)
    n = act.frame_range[1]
    sample = [0.0] if face_frames == "start" else [n * k / 8 for k in range(9)]
    fs = Vector((0, 0, 0))
    for f in sample:
        fs += pose_at(f)[0]
    ang = math.atan2(fs.y, fs.x)
    yaw = Quaternion((0, 0, 1), -math.pi / 2 - ang)       # rotate the average facing onto -Y
    hb = arm.data.bones["Hips"]
    Rb = hb.matrix_local.to_3x3(); Rbq = Rb.to_quaternion(); Rinv = Rb.inverted()
    Ry = yaw.to_matrix()
    chans = {}
    for fc in fcurves(act):
        if fc.data_path == 'pose.bones["Hips"].rotation_quaternion': chans[("r", fc.array_index)] = fc
        if fc.data_path == 'pose.bones["Hips"].location': chans[("l", fc.array_index)] = fc
    frames = sorted({round(k.co.x, 4) for fc in chans.values() for k in fc.keyframe_points})
    rows = []
    for f in frames:
        q = Quaternion([chans[("r", i)].evaluate(f) for i in range(4)])
        l = Vector([chans[("l", i)].evaluate(f) for i in range(3)])
        q2 = Rbq.inverted() @ yaw @ Rbq @ q
        d = Ry @ (Rb @ l)                                   # hips offset in armature space, turned
        rows.append([f, q2, d])
    # travel: straight-line drift from first to last key, flat (xy) only
    if detrend and len(rows) > 1:
        d0, d1 = rows[0][2], rows[-1][2]; f0, f1 = rows[0][0], rows[-1][0]
        for r in rows:
            t = (r[0] - f0) / max(1e-6, f1 - f0)
            r[2] = r[2] - Vector(((d1.x - d0.x) * t, (d1.y - d0.y) * t, 0.0))
    if center:
        off = Vector((rows[0][2].x, rows[0][2].y, 0.0)) if not detrend or True else Vector()
        if face_frames != "start":                         # loops: centre on the average
            off = Vector((sum(r[2].x for r in rows) / len(rows), sum(r[2].y for r in rows) / len(rows), 0.0))
        for r in rows:
            r[2] = r[2] - off
    for key, fc in chans.items():
        fc.keyframe_points.clear()
        fc.keyframe_points.add(len(rows))
    for i, (f, q2, d) in enumerate(rows):
        l2 = Rinv @ d
        for j in range(4):
            k = chans[("r", j)].keyframe_points[i]; k.co = (f, q2[j]); k.interpolation = "LINEAR"
        for j in range(3):
            k = chans[("l", j)].keyframe_points[i]; k.co = (f, l2[j]); k.interpolation = "LINEAR"
    for fc in chans.values():
        fc.update()
    # feet on the floor
    if ground:
        use(act)
        lows = [pose_at(f)[1] for f in ([0.0] if ground == "start" else [n * k / 12 for k in range(13)])]
        dz = REST_LOW - min(lows)
        for r in rows:
            r[2] = r[2] + Vector((0, 0, dz))
        for i, (f, q2, d) in enumerate(rows):
            l2 = Rinv @ d
            for j in range(3):
                chans[("l", j)].keyframe_points[i].co = (f, l2[j])
        for fc in chans.values():
            fc.update()
    use(act)
    face, low, hips = pose_at(0)
    print(f"{act.name}: turned {math.degrees(-math.pi / 2 - ang):.0f} deg, start facing ({face.x:.2f},{face.y:.2f}), "
          f"feet {low - REST_LOW:+.3f} m, hips at ({hips.x - REST_HIPS.x:+.2f},{hips.y - REST_HIPS.y:+.2f})")
    return act


if sheet is not None:
    import cv2, numpy as np
    rows = []
    for key in sheet:
        a = load(key, key)
        arm.animation_data_create(); arm.animation_data.action = a
        n = a.frame_range[1]
        frames = [int(round(n * t)) for t in (0, 0.2, 0.4, 0.6, 0.8, 1.0)]
        files = pose_sheet(arm, a, frames, None, (1.4, -4.2, 1.6), (0, -0.2, 0.85), res=(200, 230), lens=30)
        ims = [cv2.imread(p) for _, p in files]
        for (f, _), im in zip(files, ims):
            cv2.putText(im, f"{key[:10]} {f}", (4, 14), 0, 0.42, (255, 255, 255), 1)
        rows.append(np.concatenate(ims, 1))
    cv2.imwrite(os.path.join(out, "rubble_sheet.png"), np.concatenate(rows, 0))
    sys.exit(0)

# ── the six clips the jungle camp plays ─────────────────────────────────────────
PLAN = [  # (unity name, meshy file key, start, end (60 fps frames), loop, facing, detrend, ground)
    ("Idle",  "Idle_8",       None, None, True,  "avg",   False, "min"),
    ("Spin",  "Spin_attack",  None, None, False, "start", True,  "min"),
    ("Hit",   "Block3",       None, None, False, "start", True,  "min"),
    ("Death", "Dead",         None, None, False, "start", False, "start"),
    ("Leap",  "Basic_Jump",   40,   262,  False, "start", True,  "start"),
    ("Guard", "Block1",       0,    130,  False, "start", True,  "min"),
]
acts = []
for name, key, a, b, loop, face, det, gr in PLAN:
    act = load(key, name, a, b)
    settle(act, face_frames=face, center=True, detrend=det, ground=gr)
    acts.append((name, act, loop))

if len(sys.argv) > 4 and sys.argv[4] == "check":
    import cv2, numpy as np
    rows = []
    for name, act, _ in acts:
        n = act.frame_range[1]
        frames = [int(round(n * t)) for t in (0, 0.2, 0.4, 0.6, 0.8, 1.0)]
        files = pose_sheet(arm, act, frames, None, (0.0, -4.4, 1.7), (0, 0, 0.85), res=(200, 230), lens=30)
        ims = [cv2.imread(p) for _, p in files]
        for (f, _), im in zip(files, ims):
            cv2.putText(im, f"{name} {f}", (4, 14), 0, 0.42, (255, 255, 255), 1)
        rows.append(np.concatenate(ims, 1))
    cv2.imwrite(os.path.join(out, "rubble_final_sheet.png"), np.concatenate(rows, 0))
    sys.exit(0)

export_fbx(os.path.join(out, "Rubble.fbx"), [arm, mesh])
info = {"clips": []}
for name, act, loop in acts:
    use(act)
    export_fbx(os.path.join(out, f"Rubble@{name}.fbx"), [arm], act)
    ev = {"Spin": [{"name": "Hit", "time": 0.4}], "Death": [{"name": "Dead", "time": 1.0}], "Guard": [{"name": "Roar", "time": 0.2}]}.get(name, [])
    info["clips"].append({"name": name, "frames": int(act.frame_range[1]), "fps": 30, "loop": loop, "rootMotion": False, "events": ev})
with open(os.path.join(out, "rubble_clips.json"), "w") as f:
    json.dump(info, f, indent=1)
print("exported", [a[0] for a in acts])
