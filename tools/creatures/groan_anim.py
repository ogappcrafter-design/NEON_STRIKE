"""GROAN: author Idle / Walk / Slam / Grab / Hit / Groan / Wake / Death and export Unity FBXs.
usage: python3 groan_anim.py <groan_work.blend> <out_dir> [sheet]"""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector, Quaternion
from animkit import Clip, add, export_fbx, pose_sheet

src, out = sys.argv[1], sys.argv[2]
sheet = len(sys.argv) > 3 and sys.argv[3] == "sheet"
bpy.ops.wm.open_mainfile(filepath=src, load_ui=False, use_scripts=False)
arm = bpy.data.objects["GroanRig"]; mesh = bpy.data.objects["GroanMesh"]
FEET = ["R_Foot", "L_Foot"]
S = lambda deg: math.sin(math.radians(deg))


def torso(pitch=0, yaw=0, roll=0):
    """+pitch leans forward, +yaw brings his right shoulder forward, +roll tips toward his left."""
    return {"Chest": [("y", roll), ("x", pitch), ("z", yaw)]}

def head(pitch=0, yaw=0, roll=0):
    return {"Head": [("y", roll), ("x", pitch), ("z", yaw)]}

def r_arm(fwd=0, out=0, elbow=0, grip=0, turn=0):
    """fwd raises it in front, out lifts it sideways, elbow bends it up, grip closes the claw (negative opens)."""
    return {"R_Arm": [("y", out), ("x", -fwd), ("z", turn)], "R_Fore": [("x", -elbow)],
            "R_Fingers": [("y", -grip)], "R_Thumb": [("y", grip * 0.8), ("x", grip * 0.4)]}

def l_arm(fwd=0, out=0, elbow=0, turn=0):
    return {"L_Arm": [("y", -out), ("x", -fwd), ("z", -turn)], "L_Fore": [("x", -elbow)]}

def leg(s, thigh, knee, foot=None, out=0):
    """thigh + = knee forward; knee + = heel back; the foot stays level unless told otherwise."""
    return {s + "_Thigh": [("x", -thigh), ("y", out if s == "R" else -out)], s + "_Shin": [("x", knee)],
            s + "_Foot": [("x", (thigh - knee) if foot is None else foot)]}

def squat(b, out=0):
    return add(leg("R", b, b * 1.7, out=out), leg("L", b, b * 1.7, out=out))

STANCE = add(torso(3), head(-3), r_arm(4, 0, 6), l_arm(4, 0, 6), squat(6))
clips = []

# ── Idle (96 f loop): the furnace breathing, servos hunting, one nervous head twitch ──
idle = Clip(arm, "Idle", 96, loop=True, ground=FEET, root="Hips")
for f in range(0, 97, 4):
    a = f / 96 * 360
    tw = {52: (14, 5), 56: (15, 6), 60: (-9, -3), 64: (-8, -3)}.get(f, (0, 0))
    idle.key(f, add(torso(3 + 2.2 * S(a), 1.5 * S(a + 60), 1.2 * S(a + 30)), head(-3 - 2 * S(a + 20), 4 * S(a) + tw[0], tw[1]),
                    r_arm(4 + 3 * S(a + 40), 1.5 * S(a), 6 + 3 * S(a), grip=8 * S(2 * a)),
                    l_arm(4 + 3 * S(a + 80), 1.5 * S(a), 6 + 3 * S(a + 30)), squat(6 + 1.5 * S(a))))
clips.append((idle, {"loop": True}))

# ── Walk (44 f loop, two stomps): heavy, rolling from foot to foot ──
walk = Clip(arm, "Walk", 44, loop=True, ground=FEET, root="Hips")
def step(s, ph):
    ph %= 1.0                              # 0-0.6 planted and sliding back, 0.6-1 lifted and swinging through
    if ph < 0.6:
        k = ph / 0.6; return leg(s, 20 - 40 * k, 8 + 6 * math.sin(k * math.pi))
    k = (ph - 0.6) / 0.4; return leg(s, -20 + 40 * (k * k * (3 - 2 * k)) + 16 * math.sin(k * math.pi), 8 + 46 * math.sin(k * math.pi))
for f in range(0, 45, 2):
    p = f / 44; a = p * 360
    walk.key(f, add(torso(8 + 3 * S(2 * a + 40), 9 * S(a + 90), 6 * S(a + 20)), head(-7 - 2 * S(2 * a), -6 * S(a + 90), -4 * S(a + 20)),
                    r_arm(4 - 16 * S(a + 90), 2, 12), l_arm(4 + 16 * S(a + 90), 2, 12), step("R", p), step("L", p + 0.5)))
clips.append((walk, {"loop": True}))

# ── Slam (56 f): both fists up over his head, everything he weighs comes down (hit at f30 = 1.0 s) ──
slam = Clip(arm, "Slam", 56, ground=FEET, root="Hips")
slam.key(0, STANCE)
slam.key(8, add(torso(16), head(4), r_arm(-22, 6, 18, grip=30), l_arm(-22, 6, 18), squat(24)))
slam.key(18, add(torso(-20), head(-14), r_arm(142, 14, 34, grip=45), l_arm(142, 14, 34), squat(4)))
slam.key(25, add(torso(-25), head(-18), r_arm(152, 12, 42, grip=45), l_arm(152, 12, 42), squat(3)))
slam.key(28, add(torso(18), head(-8), r_arm(112, 4, 14, grip=45), l_arm(112, 4, 14), squat(20)))
slam.key(30, add(torso(50), head(-26), r_arm(66, 0, 4, grip=45), l_arm(66, 0, 4), squat(37)))
slam.key(33, add(torso(46), head(-20, 4), r_arm(63, 0, 7, grip=40), l_arm(63, 0, 7), squat(34)))
slam.key(40, add(torso(48), head(-22), r_arm(64, 0, 5, grip=30), l_arm(64, 0, 5), squat(36)))
slam.key(48, add(torso(24), head(-10), r_arm(28, 3, 18, grip=10), l_arm(28, 3, 18), squat(20)))
slam.key(56, STANCE)
clips.append((slam, {"events": [{"name": "Hit", "time": 0.536}]}))

# ── Grab (50 f): winds the claw back, punches it out, clamps (f27 = 0.9 s) and drags the catch in ──
grab = Clip(arm, "Grab", 50, ground=FEET, root="Hips")
grab.key(0, STANCE)
grab.key(10, add(torso(4, -32), head(-4, 28), r_arm(-38, 10, 62, grip=-28), l_arm(34, 6, 30), squat(16)))
grab.key(19, add(torso(6, -36), head(-6, 32), r_arm(-42, 10, 66, grip=-34), l_arm(36, 6, 30), squat(18)))
grab.key(24, add(torso(30, 34), head(-20, -26), r_arm(74, -4, 2, grip=-34), l_arm(-24, 8, 26), squat(24)))
grab.key(27, add(torso(33, 37), head(-22, -28), r_arm(76, -5, 0, grip=52), l_arm(-26, 8, 26), squat(26)))
grab.key(31, add(torso(26, 28), head(-16, -20), r_arm(70, -4, 14, grip=55), l_arm(-18, 8, 24), squat(22)))
grab.key(38, add(torso(-6, -18), head(-4, 12), r_arm(34, 4, 72, grip=55), l_arm(10, 6, 20), squat(12)))
grab.key(50, STANCE)
clips.append((grab, {"events": [{"name": "Hit", "time": 0.54}]}))

# ── Hit (14 f): knocked half a step ──
hit = Clip(arm, "Hit", 14, ground=FEET, root="Hips")
hit.key(0, STANCE)
hit.key(3, add(torso(-9, 10, -5), head(-14, -16, 8), r_arm(12, 8, 18), l_arm(-6, 8, 14), squat(9)))
hit.key(8, add(torso(6, -3, 2), head(4, 5), r_arm(2, 2, 8), l_arm(6, 2, 8), squat(9)))
hit.key(14, STANCE)
clips.append((hit, {}))

# ── Groan (66 f): rears up, arms wide, head shaking with it ──
groan = Clip(arm, "Groan", 66, ground=FEET, root="Hips")
groan.key(0, STANCE)
groan.key(10, add(torso(26), head(24), r_arm(16, 4, 36, grip=40), l_arm(16, 4, 36), squat(26)))
groan.key(20, add(torso(-17), head(-22), r_arm(-14, 42, 38, grip=-30), l_arm(-14, 42, 38), squat(6)))
for i, f in enumerate(range(24, 53, 4)):
    s = 1 if i % 2 == 0 else -1
    groan.key(f, add(torso(-17 + s, 3 * s, 2 * s), head(-24 + 2 * s, 12 * s, 5 * s), r_arm(-14 + 3 * s, 44, 40 + 4 * s, grip=-30 + 14 * s),
                     l_arm(-14 - 3 * s, 44, 40 - 4 * s), squat(7 + s)))
groan.key(66, STANCE)
clips.append((groan, {"events": [{"name": "Roar", "time": 0.3}]}))

# ── Wake (96 f): a heap of scrap in the pit; it twitches, plants a fist, and stands up ──
heap = add(torso(66, 8, 6), head(30, 10, 10), r_arm(38, 8, 4, grip=30), l_arm(34, 12, 2), squat(52))
wake = Clip(arm, "Wake", 96, ground=FEET, root="Hips")
wake.key(0, heap)
wake.key(14, heap)
wake.key(17, add(heap, head(-12, -26, -8), torso(-3, 4)))
wake.key(20, add(heap, head(4, 6), torso(0, 0)))
wake.key(28, heap)
wake.key(31, add(heap, head(-22, 18, -10), torso(-8, -6, -4), r_arm(8, 0, 6)))
wake.key(36, add(heap, head(-16, 8), torso(-5, -2)))
wake.key(48, add(torso(52, -10, -6), head(-8, 0), r_arm(56, 4, 2, grip=30), l_arm(20, 14, 30), squat(44)))
wake.key(62, add(torso(30, 8, 3), head(-20, 0), r_arm(30, 4, 14), l_arm(40, 6, 14), squat(28)))
wake.key(74, add(torso(-12), head(-20), r_arm(-10, 26, 26, grip=-24), l_arm(-10, 26, 26), squat(4)))
wake.key(80, add(torso(-13, 4), head(-22, 14, 5), r_arm(-10, 28, 28, grip=-10), l_arm(-10, 28, 28), squat(5)))
wake.key(85, add(torso(-11, -4), head(-20, -12, -5), r_arm(-8, 25, 26, grip=-24), l_arm(-8, 25, 26), squat(5)))
wake.key(96, STANCE)
clips.append((wake, {}))

# ── Death (96 f): jolts, drops to his knees, slumps, and an arm falls off ──
death = Clip(arm, "Death", 96, ground=["R_Foot", "L_Foot", "R_Shin", "L_Shin"], root="Hips")
kneel = lambda k: add(leg("R", 14 * k, 92 * k, foot=20 * k, out=5 * k), leg("L", 14 * k, 92 * k, foot=20 * k, out=5 * k))
death.key(0, STANCE)
death.key(5, add(torso(-16, 14, 6), head(-26, -20, 10), r_arm(20, 26, 40, grip=-30), l_arm(-8, 30, 36), squat(8)))
death.key(10, add(torso(8, -12, -6), head(10, 24, -8), r_arm(-6, 14, 20), l_arm(24, 16, 44), squat(14)))
death.key(15, add(torso(-12, 8, 4), head(-22, -14, 6), r_arm(14, 24, 36, grip=-30), l_arm(0, 26, 30), squat(12)))
death.key(24, add(torso(14), head(8, 6), r_arm(4, 6, 10), l_arm(4, 6, 10), squat(30)))
death.key(32, add(torso(20, 0, -2), head(16, 4), r_arm(16, 8, 4), l_arm(16, 8, 4), kneel(1.0)))
death.key(36, add(torso(14, 0, -1), head(8, 2), r_arm(12, 10, 10), l_arm(12, 10, 10), kneel(0.97)))
death.key(48, add(torso(30, -5, -6), head(26, 8, 6), r_arm(24, 4, 0), l_arm(24, 4, 0), kneel(1.0)))
death.key(60, add(torso(44, -8, -9), head(38, 12, 10), r_arm(36, 2, 0), l_arm(30, 2, 0), kneel(1.0)))
death.key(66, add(torso(40, -7, -8), head(32, 10, 8), r_arm(33, 2, 2), l_arm(30, 2, 0), kneel(1.0)))
death.key(96, add(torso(46, -8, -10), head(44, 14, 12), r_arm(38, 2, 0), l_arm(30, 2, 0), kneel(1.0)))
clips.append((death, {"events": [{"name": "Dead", "time": 1.0}]}))

actions = {c.name: c.build() for c, _ in clips}

# the left arm lets go at f52, drops, bounces and lies still (keyed in armature space, whatever his body does)
def set_action(a):
    arm.animation_data.action = a
    if getattr(a, "slots", None) and len(a.slots): arm.animation_data.action_slot = a.slots[0]
sc = bpy.context.scene; set_action(actions["Death"]); pb = arm.pose.bones["L_Arm"]
sc.frame_set(50); bpy.context.view_layer.update(); start = pb.matrix.copy()
p0, q0 = start.to_translation(), start.to_quaternion()
rest_q = Quaternion((0, 1, 0), math.radians(-52)) @ pb.bone.matrix_local.to_quaternion()     # lying out flat on his left
rest_q = Quaternion((0, 0, 1), math.radians(24)) @ rest_q
p1 = Vector((p0.x + 0.75, p0.y - 0.25, 0.62))
for f in list(range(50, 97, 2)):
    t = (f - 50) / 30.0
    fall = 0.62; drop = p0.z - p1.z
    if t < fall: k = t / fall; z = p0.z - drop * k * k; turn = k
    else:
        u = min(1.0, (t - fall) / 0.34); z = p1.z + 0.16 * 4 * u * (1 - u); turn = 1.0
    h = min(1.0, t / (fall + 0.34)); xy = p0.lerp(p1, h)
    M = Matrix.Translation((xy.x, xy.y, z)) @ q0.slerp(rest_q, turn).to_matrix().to_4x4()
    sc.frame_set(f); pb.matrix = M; bpy.context.view_layer.update()
    pb.keyframe_insert("location", frame=f); pb.keyframe_insert("rotation_quaternion", frame=f)
    fb = arm.pose.bones["L_Fore"]; fb.rotation_quaternion = Quaternion(); fb.keyframe_insert("rotation_quaternion", frame=f)

os.makedirs(out, exist_ok=True)
if sheet:
    import cv2, numpy as np
    rows = []
    for name, frames in (("Idle", [0, 24, 52, 72]), ("Walk", [0, 6, 12, 18, 24, 30, 36]), ("Slam", [0, 8, 18, 25, 28, 30, 48]),
                         ("Grab", [0, 10, 19, 24, 27, 38]), ("Hit", [0, 3, 8]), ("Groan", [10, 20, 24, 28]),
                         ("Wake", [0, 31, 48, 62, 74, 96]), ("Death", [5, 24, 32, 48, 58, 66, 96])):
        files = pose_sheet(arm, actions[name], frames, None, (7.5, -11.5, 5.2), (0, -0.4, 2.2), res=(300, 280), lens=34)
        ims = [cv2.imread(p) for _, p in files]
        for (f, _), im in zip(files, ims): cv2.putText(im, f"{name} {f}", (4, 16), 0, 0.5, (255, 255, 255), 1)
        while len(ims) < 7: ims.append(np.zeros_like(ims[0]))
        rows.append(np.concatenate(ims, 1))
    cv2.imwrite(os.path.join(out, "groan_poses.png"), np.concatenate(rows, 0)); sys.exit(0)

export_fbx(os.path.join(out, "Groan.fbx"), [arm, mesh])
for c, meta in clips:
    export_fbx(os.path.join(out, f"Groan@{c.name}.fbx"), [arm], actions[c.name])
json.dump({"clips": [{"name": c.name, "frames": c.frames, "fps": 30, "loop": bool(meta.get("loop")), "rootMotion": False,
                      "events": meta.get("events", [])} for c, meta in clips]}, open(os.path.join(out, "groan_clips.json"), "w"), indent=1)
print("exported", [c.name for c, _ in clips])
