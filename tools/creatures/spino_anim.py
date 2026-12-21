"""EMERALD BLADE (Kayla's Spinosaurus): author Idle / Bite / Hit / Death / Wake / Roar and export Unity FBXs.
usage: python3 -I spino_anim.py <work.blend> <out_dir> [sheet]"""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from animkit import Clip, add, scale, export_fbx, pose_sheet

src, out = sys.argv[1], sys.argv[2]
sheet = len(sys.argv) > 3 and sys.argv[3] == "sheet"
bpy.ops.wm.open_mainfile(filepath=src, load_ui=False, use_scripts=False)
arm = bpy.data.objects["SpinoRig"]
mesh = bpy.data.objects["SpinoMesh"]
NECK = ["Neck1", "Neck2", "Neck3", "Neck4"]
TAIL = [f"Tail{i}" for i in range(1, 11)]


def neck(pitch=0, yaw=0, roll=0):
    """+pitch = snout down. Spread over the neck, most at the top."""
    w = [0.18, 0.22, 0.26, 0.34]
    return {b: [("x", pitch * k), ("z", yaw * k), ("y", roll * k)] for b, k in zip(NECK, w)}


def head(pitch=0, yaw=0, roll=0):
    return {"Head": [("x", pitch), ("z", yaw), ("y", roll)]}


def tail(phase, amp=5.0, lift=0.0, travel=0.55):
    """Sideways wave travelling down the tail; +lift raises it."""
    out = {}
    for i, b in enumerate(TAIL):
        k = 0.5 + i * 0.08
        out[b] = [("z", amp * k * math.sin(phase - i * travel)), ("x", lift * (0.6 if i < 4 else 0.3))]
    return out


def spine(pitch=0, yaw=0, roll=0):
    """+pitch = chest down. Spread over Spine1, Spine2, Chest (never the hips: they carry the legs)."""
    return {"Spine1": [("x", pitch * 0.25), ("z", yaw * 0.3), ("y", roll * 0.3)],
            "Spine2": [("x", pitch * 0.35), ("z", yaw * 0.3), ("y", roll * 0.3)],
            "Chest": [("x", pitch * 0.4), ("z", yaw * 0.4), ("y", roll * 0.4)]}


def arms(swing_a=0, swing_b=0, spread=0, curl=0):
    """-swing = arm reaches forward/up. curl closes the claws."""
    p = {"UpperArmA": [("x", swing_a), ("y", -spread)], "UpperArmB": [("x", swing_b), ("y", spread)],
         "ForearmA": [("x", swing_a * 0.5)], "ForearmB": [("x", swing_b * 0.5)]}
    if curl:
        for s in "AB":
            for f in range(1, 5):
                p[f"Claw{s}{f}_2"] = [("x", curl)]
                p[f"Claw{s}{f}_3"] = [("x", curl * 0.8)]
    return p


clips = []

# ── Idle: slow breathing, the head looking about, the tail never quite still (72 f loop) ──
idle = Clip(arm, "Idle", 72, loop=True)
for f in range(0, 73, 6):
    t = f / 72 * 2 * math.pi
    idle.key(f, add(spine(-1.5 * math.sin(t)),
                    neck(2.0 * math.sin(t + 0.6), 6 * math.sin(t * 0.5 + 0.3) if False else 5 * math.sin(t)),
                    head(-2.5 * math.sin(t + 1.0), 4 * math.sin(t + 0.5)),
                    tail(t, 5.0),
                    arms(1.5 * math.sin(t + 0.4), 1.5 * math.sin(t + 2.0))))
clips.append((idle, {"loop": True}))

# ── Bite: rear back, snap forward and down, recover (30 f; the hit lands ~f13) ──
bite = Clip(arm, "Bite", 30)
bite.key(0, add(tail(0, 3)))
bite.key(7, add(spine(-9), neck(-24, 4), head(-14), arms(-18, -18, 6), tail(0.8, 6, lift=4)))
bite.key(12, add(spine(10), neck(30, -6), head(16), arms(22, 26, 0, curl=25), tail(1.6, 8, lift=-4)))
bite.key(16, add(spine(7), neck(22, -4), head(12), arms(14, 18, 0, curl=20), tail(2.2, 7, lift=-2)))
bite.key(30, add(tail(3.0, 3)))
clips.append((bite, {"events": [{"name": "Bite", "time": 0.4}]}))

# ── Hit: flinch away (12 f) ──
hit = Clip(arm, "Hit", 12)
hit.key(0, {})
hit.key(3, add(spine(-5, 0, 5), neck(-14, -10), head(-12, -6), tail(1.0, 9), arms(-6, -4)))
hit.key(12, {})
clips.append((hit, {}))

# ── Roar: rear the chest up, snout to the sky, shake, settle (48 f; roar at ~f9) ──
roar = Clip(arm, "Roar", 48)
roar.key(0, {})
roar.key(8, add(spine(-14), neck(-34), head(-26), arms(-30, -30, 14, curl=-10), tail(0.5, 10, lift=6)))
for i, f in enumerate(range(12, 37, 4)):
    s = 1 if i % 2 == 0 else -1
    roar.key(f, add(spine(-16, 2 * s), neck(-36, 6 * s), head(-28, 5 * s, 4 * s), arms(-32, -32, 16, curl=-10),
                    tail(1.0 + i * 0.9, 12, lift=6)))
roar.key(48, add(tail(7.0, 4)))
clips.append((roar, {"events": [{"name": "Roar", "time": 0.3}]}))

# ── Wake (spawn): low and head down, then rises with a shake (36 f) ──
wake = Clip(arm, "Wake", 36)
wake.key(0, add(spine(12), neck(40, 0), head(20), arms(10, 10, 0, curl=15), tail(0, 2, lift=-6)))
wake.key(14, add(spine(-6), neck(-14), head(-10), arms(-8, -8), tail(1.5, 6, lift=3)))
wake.key(20, add(spine(-3), neck(-6, 12), head(-4, 10, 8), tail(2.5, 8)))
wake.key(25, add(spine(-2), neck(-4, -12), head(-2, -10, -8), tail(3.5, 8)))
wake.key(30, add(neck(0, 5), head(0, 4, 3), tail(4.5, 5)))
wake.key(36, add(tail(5.5, 4)))
clips.append((wake, {}))

# ── Death: stagger, then rolls onto its side and goes limp (48 f, holds the last frame) ──
death = Clip(arm, "Death", 48)
death.key(0, {})
death.key(8, add(spine(-10, 0, 6), neck(-22, 8), head(-18, 6), arms(-20, -12, 8), tail(1.0, 10, lift=5)))
death.key(22, add({"Base": [("y", 70)]}, spine(4, 0, 8), neck(12, 20), head(10, 14), arms(8, 20, -10, curl=30),
                  {"ThighA": [("x", -18)], "ThighB": [("x", 12)]}, tail(2.0, 6, lift=-3)),
          loc={"Base": (0.12, 0, -0.42)})
death.key(28, add({"Base": [("y", 86)]}, spine(6, 0, 10), neck(18, 24), head(14, 18), arms(10, 24, -12, curl=35),
                  {"ThighA": [("x", -22)], "ThighB": [("x", 16)]}, tail(2.4, 5, lift=-5)),
          loc={"Base": (0.16, 0, -0.52)})
death.key(34, add({"Base": [("y", 80)]}, spine(5, 0, 9), neck(16, 26), head(12, 20), arms(9, 22, -12, curl=35),
                  {"ThighA": [("x", -20)], "ThighB": [("x", 14)]}, tail(2.6, 4, lift=-5)),
          loc={"Base": (0.15, 0, -0.48)})
death.key(48, add({"Base": [("y", 82)]}, spine(5, 0, 9), neck(17, 26), head(13, 20), arms(9, 22, -12, curl=38),
                  {"ThighA": [("x", -20)], "ThighB": [("x", 14)]}, tail(2.6, 3, lift=-6)),
          loc={"Base": (0.15, 0, -0.49)})
clips.append((death, {"events": [{"name": "Dead", "time": 1.1}]}))

actions = {}
for c, _ in clips:
    actions[c.name] = c.build()

os.makedirs(out, exist_ok=True)
if sheet:
    import cv2, numpy as np
    rows = []
    for name, frames in (("Idle", [0, 18, 36, 54]), ("Bite", [0, 7, 12, 16, 24]), ("Hit", [0, 3, 8]),
                         ("Roar", [0, 8, 16, 28, 44]), ("Wake", [0, 8, 14, 22, 36]), ("Death", [0, 8, 22, 28, 48])):
        files = pose_sheet(arm, actions[name], frames, None, (6.5, -0.6, 2.2), (0, -0.2, 0.7), res=(260, 200), lens=30)
        ims = [cv2.imread(p) for _, p in files]
        for (f, _), im in zip(files, ims):
            cv2.putText(im, f"{name} {f}", (4, 14), 0, 0.45, (255, 255, 255), 1)
        while len(ims) < 5:
            ims.append(np.zeros_like(ims[0]))
        rows.append(np.concatenate(ims, 1))
    cv2.imwrite(os.path.join(out, "spino_poses.png"), np.concatenate(rows, 0))
    sys.exit(0)

# Model (mesh + skeleton, rest pose) and one FBX per clip (skeleton only)
export_fbx(os.path.join(out, "Spino.fbx"), [arm, mesh])
for c, meta in clips:
    export_fbx(os.path.join(out, f"Spino@{c.name}.fbx"), [arm], actions[c.name])
info = {"clips": [{"name": c.name, "frames": c.frames, "fps": 30, "loop": bool(meta.get("loop")), "rootMotion": False,
                   "events": meta.get("events", [])} for c, meta in clips]}
with open(os.path.join(out, "spino_clips.json"), "w") as f:
    json.dump(info, f, indent=1)
print("exported", [c.name for c, _ in clips])
