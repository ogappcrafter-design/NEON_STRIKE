"""SIGNAL STAG (Kayla's Mech Deer): pack clips retimed 24 -> 30 fps and trimmed, plus an authored Hit and Death
(the pack has neither). Exports Unity FBXs.  usage: python3 -I deer_anim.py <deer_work.blend> <out_dir> [sheet]"""
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from animkit import Clip, add, export_fbx, pose_sheet

src, out = sys.argv[1], sys.argv[2]
sheet = len(sys.argv) > 3 and sys.argv[3] == "sheet"
os.makedirs(out, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=src, load_ui=False, use_scripts=False)
arm = bpy.data.objects["DeerRig"]
mesh = bpy.data.objects["DeerMesh"]
for t in list(arm.animation_data.nla_tracks):
    arm.animation_data.nla_tracks.remove(t)
K = 30.0 / 24.0


def bags(act):
    return [cb for layer in act.layers for strip in layer.strips for cb in strip.channelbags]


def pack_clip(src_name, name, start, end):
    """Copy a pack clip, keep [start, end] (24 fps frames), retime to 30 fps from 0."""
    a = bpy.data.actions[src_name].copy(); a.name = name
    for cb in bags(a):
        for fc in cb.fcurves:
            pts = fc.keyframe_points
            for i in range(len(pts) - 1, -1, -1):
                if pts[i].co.x < start - 0.01 or pts[i].co.x > end + 0.01:
                    pts.remove(pts[i])
            for k in pts:
                k.co.x = (k.co.x - start) * K
                k.handle_left.x = (k.handle_left.x - start) * K; k.handle_right.x = (k.handle_right.x - start) * K
            fc.update()
    a.frame_range = (0, round((end - start) * K))
    a.use_fake_user = True
    return a


LEGS = [s + p for s in ("FR_", "FL_", "BR_", "BL_") for p in ("Upper", "Middle", "Shin", "Hoof")]


def legs_limp(right_droop=-8, left_droop=32, bend=18):
    """Lying on the right side (legs now point +X): left legs drop onto the right ones, knees a little bent."""
    p = {}
    for side, droop in (("R", right_droop), ("L", left_droop)):
        for end in ("F", "B"):
            p[f"{end}{side}_Upper"] = [("y", droop)]
            p[f"{end}{side}_Middle"] = [("z", bend if end == "F" else -bend)]
            p[f"{end}{side}_Shin"] = [("z", -bend * 0.8 if end == "F" else bend * 0.8)]
    return p


clips = []
idle = pack_clip("Idle", "Idle", 0, 96); clips.append(("Idle", idle, True, []))
ram = pack_clip("Ram", "Ram", 42, 72); clips.append(("Ram", ram, False, [{"name": "Hit", "time": 0.5}]))
prance = pack_clip("Prance", "Prance", 0, 48); clips.append(("Prance", prance, False, []))
slam = pack_clip("GroundSlam", "Slam", 0, 84); clips.append(("Slam", slam, False, [{"name": "Roar", "time": 0.5}]))

# ── Hit (10 f): jolted back, head snaps up ──
hit = Clip(arm, "Hit", 10)
hit.key(0, {})
hit.key(3, {"Body": [("x", -9)], "Neck": [("x", -14)], "Head": [("x", -10)], "Ear_L": [("y", 25)], "Ear_R": [("y", -25)]},
        loc={"Body": (0, 0.035, 0.022)})
hit.key(10, {})
clips.append(("Hit", hit.build(), False, []))

# ── Death (40 f): knees buckle, tips onto its right side, settles, lies still ──
NK, HD = float(os.environ.get("DEER_NECK", "14")), float(os.environ.get("DEER_HEAD", "30"))
death = Clip(arm, "Death", 40, ground=["FR_Hoof", "FL_Hoof", "BR_Hoof", "BL_Hoof"], root="Body")
death.key(0, {})
death.key(7, add({"Body": [("x", 8)], "Neck": [("x", 14)], "Head": [("x", 8)]},
                 {l: [("x", 22 if "Middle" in l else -18 if "Shin" in l else 0)] for l in LEGS}))
death.key(15, add({"Body": [("y", -48), ("x", 6)], "Neck": [("y", NK * 0.5)], "Head": [("y", HD * 0.5)]}, legs_limp(-4, 16, 10)),
          loc={"Body": (0, 0, -0.04)})
death.key(21, add({"Body": [("y", -88)], "Neck": [("y", NK), ("x", 6)], "Head": [("y", HD)]}, legs_limp()),
          loc={"Body": (0, 0, -0.19)})
death.key(25, add({"Body": [("y", -84)], "Neck": [("y", NK + 3), ("x", 6)], "Head": [("y", HD + 2)]}, legs_limp(-6, 28, 16)),
          loc={"Body": (0, 0, -0.178)})
death.key(40, add({"Body": [("y", -87)], "Neck": [("y", NK - 1), ("x", 6)], "Head": [("y", HD - 1)], "Jaw": [("x", 12)]}, legs_limp()),
          loc={"Body": (0, 0, -0.188)})
clips.append(("Death", death.build(), False, [{"name": "Dead", "time": 1.0}]))

if sheet:
    import cv2, numpy as np
    rows = []
    for name, act, _, _ in clips:
        n = int(act.frame_range[1])
        frames = [int(round(n * t)) for t in (0, 0.2, 0.4, 0.6, 0.8, 1.0)]
        files = pose_sheet(arm, act, frames, None, (1.15, -0.95, 0.5), (0, -0.05, 0.25), res=(190, 170), lens=30)
        ims = [cv2.imread(p) for _, p in files]
        for (f, _), im in zip(files, ims):
            cv2.putText(im, f"{name} {f}", (4, 14), 0, 0.42, (255, 255, 255), 1)
        rows.append(np.concatenate(ims, 1))
    cv2.imwrite(os.path.join(out, "deer_sheet.png"), np.concatenate(rows, 0))
    sys.exit(0)

export_fbx(os.path.join(out, "Deer.fbx"), [arm, mesh])
info = {"clips": []}
for name, act, loop, ev in clips:
    arm.animation_data.action = act
    if getattr(act, "slots", None) and len(act.slots):
        arm.animation_data.action_slot = act.slots[0]
    export_fbx(os.path.join(out, f"Deer@{name}.fbx"), [arm], act)
    info["clips"].append({"name": name, "frames": int(act.frame_range[1]), "fps": 30, "loop": loop, "rootMotion": False, "events": ev})
with open(os.path.join(out, "deer_clips.json"), "w") as f:
    json.dump(info, f, indent=1)
print("exported", [c[0] for c in clips])
