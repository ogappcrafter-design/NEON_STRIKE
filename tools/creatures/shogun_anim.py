"""SHOGUN UNIT: author Idle / Slash / Hit / Death / Wake / Taunt and export Unity FBXs.
usage: python3 -I shogun_anim.py <work.blend> <out_dir> [sheet]"""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from animkit import Clip, add, export_fbx, pose_sheet

src, out = sys.argv[1], sys.argv[2]
sheet = len(sys.argv) > 3 and sys.argv[3] == "sheet"
bpy.ops.wm.open_mainfile(filepath=src, load_ui=False, use_scripts=False)
arm = bpy.data.objects["ShogunRig"]
mesh = bpy.data.objects["ShogunMesh"]
FEET = ["LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase"]


def ring(deg):
    return {"UI_Ring": [("z", deg)]}


def torso(pitch=0, yaw=0, roll=0):
    """+pitch = lean forward, +yaw = turn to its left (+X side), +roll = tilt toward +X."""
    return {"Spine": [("x", pitch * 0.3), ("z", yaw * 0.3), ("y", roll * 0.3)],
            "Spine1": [("x", pitch * 0.35), ("z", yaw * 0.35), ("y", roll * 0.35)],
            "Spine2": [("x", pitch * 0.35), ("z", yaw * 0.35), ("y", roll * 0.35)]}


def head(pitch=0, yaw=0, roll=0):
    return {"Neck": [("x", pitch * 0.4), ("z", yaw * 0.4)], "Head": [("x", pitch * 0.6), ("z", yaw * 0.6), ("y", roll)]}


# Arms. Rest is an A-pose (arms 32 degrees below level). Lower = turn about Y; forward = turn about X (negative).
def l_arm(lower=40, fwd=10, elbow=25, out=0):
    return {"LeftArm": [("y", lower), ("x", -fwd), ("z", out)], "LeftForeArm": [("x", -elbow)]}


def r_arm(lower=30, fwd=25, elbow=45, across=0, twist=0, wrist=0, hand=None):
    return {"RightArm": [("y", -lower), ("x", -fwd), ("z", -across)], "RightForeArm": [("x", -elbow), ("y", twist)],
            "RightHand": hand if hand is not None else [("x", wrist)]}


SKY = [("x", 29.0), ("y", 15.8), ("z", -56.5)]   # solved: blade straight up from the raised fist


def legs(bend=0, spread=4):
    """bend: knees forward (thighs forward, shins back, feet flat)."""
    return {"LeftUpLeg": [("x", -bend), ("y", -spread)], "RightUpLeg": [("x", -bend), ("y", spread)],
            "LeftLeg": [("x", bend * 1.8)], "RightLeg": [("x", bend * 1.8)],
            "LeftFoot": [("x", -bend * 0.8)], "RightFoot": [("x", -bend * 0.8)]}


STANCE = add(torso(4), head(-2), l_arm(), r_arm(), legs(8))
clips = []

# ── Idle (60 f loop): breathing, blade bobbing, the halo turning ──
idle = Clip(arm, "Idle", 60, loop=True, ground=FEET, root="Hips")
for f in range(0, 61, 6):
    t = f / 60 * 2 * math.pi
    idle.key(f, add(torso(4 + 1.5 * math.sin(t), 2 * math.sin(t * 0.5 + 0.4) if False else 1.5 * math.sin(t + 0.5)),
                    head(-2 + 2 * math.sin(t + 1), 6 * math.sin(t)),
                    l_arm(40, 10 + 2 * math.sin(t), 25), r_arm(30, 25 + 3 * math.sin(t + 0.3), 45 + 3 * math.sin(t)),
                    legs(8), ring(f / 60 * 360)))
clips.append((idle, {"loop": True}))

# ── Slash (24 f): blade up over the right shoulder, cut down across, follow through (hit ~f12) ──
slash = Clip(arm, "Slash", 24, ground=FEET, root="Hips")
slash.key(0, add(STANCE, ring(0)))
slash.key(7, add(torso(-4, -28, 4), head(-4, 10), l_arm(30, 25, 40), r_arm(-10, 150, 30, across=-20), legs(10), ring(40)))
slash.key(11, add(torso(10, 22, -4), head(4, -10), l_arm(45, 5, 20), r_arm(20, 70, 5, across=45), legs(14), ring(80)))
slash.key(15, add(torso(14, 34, -6), head(6, -14), l_arm(48, 0, 15), r_arm(35, 30, 10, across=70), legs(16), ring(110)))
slash.key(24, add(STANCE, ring(160)))
clips.append((slash, {"events": [{"name": "Bite", "time": 0.37}]}))

# ── Hit (12 f): jolted back ──
hit = Clip(arm, "Hit", 12, ground=FEET, root="Hips")
hit.key(0, STANCE)
hit.key(3, add(torso(-12, 8, 6), head(-14, -8, 6), l_arm(30, 20, 40), r_arm(20, 35, 60), legs(10)))
hit.key(12, STANCE)
clips.append((hit, {}))

# ── Taunt / roar (40 f): blade raised to the sky, the halo spinning up ──
taunt = Clip(arm, "Taunt", 40, ground=FEET, root="Hips")
taunt.key(0, add(STANCE, ring(0)))
taunt.key(8, add(torso(-8, -6), head(-16), l_arm(10, 0, 10, out=10), r_arm(-122, 0, 0, hand=SKY), legs(4), ring(120)))
for i, f in enumerate(range(12, 33, 4)):
    s = 1 if i % 2 == 0 else -1
    taunt.key(f, add(torso(-9, -6 + 2 * s), head(-18, 3 * s), l_arm(10, 0, 10, out=10),
                     r_arm(-122 + 3 * s, 0, 0, across=2 * s, hand=SKY), legs(4), ring(120 + (f - 8) * 22)))
taunt.key(40, add(STANCE, ring(720)))
clips.append((taunt, {"events": [{"name": "Roar", "time": 0.3}]}))

# ── Wake (spawn, 36 f): powered down and bowed, rises and comes on line ──
wake = Clip(arm, "Wake", 36, ground=FEET, root="Hips")
wake.key(0, add(torso(38), head(34), l_arm(55, 20, 10), r_arm(50, 20, 10), legs(32), ring(0)))
wake.key(14, add(torso(20), head(20), l_arm(50, 15, 15), r_arm(40, 20, 25), legs(20), ring(30)))
wake.key(24, add(torso(-4), head(-10, 8), l_arm(40, 10, 25), r_arm(30, 25, 45), legs(6), ring(120)))
wake.key(30, add(torso(4), head(-2, -6), l_arm(40, 10, 25), r_arm(30, 25, 45), legs(8), ring(220)))
wake.key(36, add(STANCE, ring(300)))
clips.append((wake, {}))

# ── Death (45 f): knees go, falls back flat, holds ──
death = Clip(arm, "Death", 45)
death.key(0, STANCE)
death.key(8, add(torso(-10, 10, 6), head(-18, 10), l_arm(20, 40, 50), r_arm(10, 50, 60), legs(20)),
          loc={"Hips": (0, 0.05, -0.12)})
death.key(20, add({"Hips": [("x", -55)]}, torso(-6, 6, 4), head(-10, 16), l_arm(-30, 20, 30, out=-10), r_arm(-25, 30, 40, wrist=50),
                  legs(30)), loc={"Hips": (0, 0.32, -0.38)})
death.key(27, add({"Hips": [("x", -86)]}, torso(4, 4, 2), head(6, 30), l_arm(-50, -10, 10, out=-20), r_arm(-45, 0, 15, wrist=105),
                  legs(14)), loc={"Hips": (0, 0.5, -0.56)})
death.key(32, add({"Hips": [("x", -80)]}, torso(2, 4, 2), head(4, 32), l_arm(-48, -8, 12, out=-20), r_arm(-42, 2, 18, wrist=105),
                  legs(16)), loc={"Hips": (0, 0.5, -0.53)})
death.key(45, add({"Hips": [("x", -83)]}, torso(3, 4, 2), head(5, 34), l_arm(-50, -10, 10, out=-22), r_arm(-44, 0, 16, wrist=105),
                  legs(15)), loc={"Hips": (0, 0.5, -0.55)})
clips.append((death, {"events": [{"name": "Dead", "time": 1.0}]}))

actions = {c.name: c.build() for c, _ in clips}
os.makedirs(out, exist_ok=True)
if sheet:
    import cv2, numpy as np
    rows = []
    for name, frames in (("Idle", [0, 15, 30, 45]), ("Slash", [0, 7, 11, 15, 24]), ("Hit", [0, 3, 8]),
                         ("Taunt", [0, 8, 20, 32, 40]), ("Wake", [0, 14, 24, 36]), ("Death", [0, 8, 20, 27, 45])):
        files = pose_sheet(arm, actions[name], frames, None, (2.6, -3.4, 1.7), (0, 0, 0.8), res=(240, 260), lens=32)
        ims = [cv2.imread(p) for _, p in files]
        for (f, _), im in zip(files, ims):
            cv2.putText(im, f"{name} {f}", (4, 14), 0, 0.45, (255, 255, 255), 1)
        while len(ims) < 5:
            ims.append(np.zeros_like(ims[0]))
        rows.append(np.concatenate(ims, 1))
    cv2.imwrite(os.path.join(out, "shogun_poses.png"), np.concatenate(rows, 0))
    sys.exit(0)

export_fbx(os.path.join(out, "Shogun.fbx"), [arm, mesh])
for c, meta in clips:
    export_fbx(os.path.join(out, f"Shogun@{c.name}.fbx"), [arm], actions[c.name])
info = {"clips": [{"name": c.name, "frames": c.frames, "fps": 30, "loop": bool(meta.get("loop")), "rootMotion": False,
                   "events": meta.get("events", [])} for c, meta in clips]}
with open(os.path.join(out, "shogun_clips.json"), "w") as f:
    json.dump(info, f, indent=1)
print("exported", [c.name for c, _ in clips])
