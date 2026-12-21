"""Small keyframe kit for authoring creature clips in Blender from a script.

Poses are written in ARMATURE space, which is easy to think in for a model lying in Blender's usual frame
(+Z up, -Y forward): a pose is {bone: [(axis, degrees), ...]} and each bone turns about that armature axis,
around its own head, on top of whatever its parents do (plain FK). Locations are armature-space metres.
"""
import math
import bpy
from mathutils import Quaternion, Vector, Matrix

AX = {"x": Vector((1, 0, 0)), "y": Vector((0, 1, 0)), "z": Vector((0, 0, 1))}


def arm_q(turns):
    q = Quaternion()
    for axis, deg in turns:
        q = Quaternion(AX[axis], math.radians(deg)) @ q
    return q


def local_q(bone, q_arm):
    rb = bone.matrix_local.to_quaternion()
    return rb.inverted() @ q_arm @ rb


def local_loc(bone, d_arm):
    rb = bone.matrix_local.to_3x3()
    return rb.inverted() @ Vector(d_arm)


class Clip:
    def __init__(self, arm, name, frames, loop=False, ground=None, root=None):
        self.arm, self.name, self.frames, self.loop = arm, name, frames, loop
        self.keys = {}          # frame -> (pose, locs)
        # ground: bone names whose lowest point must stay where it is at rest (the root bone moves up/down for it)
        self.ground, self.root = ground, root

    def key(self, frame, pose=None, loc=None):
        self.keys[frame] = (pose or {}, loc or {})
        return self

    def build(self):
        arm = self.arm
        act = bpy.data.actions.new(self.name)
        act.use_fake_user = True
        if arm.animation_data is None:
            arm.animation_data_create()
        arm.animation_data.action = act
        used = set()
        for pose, locs in self.keys.values():
            used |= set(pose) | set(locs)
        missing = [b for b in used if b not in arm.pose.bones]
        used = {pb.name for pb in arm.pose.bones}   # key every bone: unkeyed bones would keep another clip's pose
        if missing:
            raise KeyError(f"{self.name}: unknown bones {missing}")
        for pb in arm.pose.bones:
            pb.rotation_mode = "QUATERNION"
        def lowest():
            bpy.context.view_layer.update()
            return min(min(arm.pose.bones[g].head.z, arm.pose.bones[g].tail.z) for g in self.ground)
        rest_low = None
        if self.ground:
            for pb in arm.pose.bones:
                pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0)
            rest_low = lowest()
        for frame in sorted(self.keys):
            pose, locs = self.keys[frame]
            for bn in used:
                pb = arm.pose.bones[bn]
                pb.rotation_quaternion = local_q(pb.bone, arm_q(pose.get(bn, [])))
                pb.location = local_loc(pb.bone, locs.get(bn, (0, 0, 0)))
            if self.ground and self.root not in locs:
                dz = rest_low - lowest()
                rb = arm.pose.bones[self.root]
                rb.location = local_loc(rb.bone, (0, 0, dz))
            for bn in used:
                pb = arm.pose.bones[bn]
                pb.keyframe_insert("rotation_quaternion", frame=frame)
                pb.keyframe_insert("location", frame=frame)
        act.frame_range = (0, self.frames)
        return act


def blend(a, b, t):
    """Mix two poses (dicts of turn lists) — each bone's turns are scaled, which is fine for small angles."""
    out = {}
    for bn in set(a) | set(b):
        out[bn] = [(ax, d * (1 - t)) for ax, d in a.get(bn, [])] + [(ax, d * t) for ax, d in b.get(bn, [])]
    return out


def scale(pose, k):
    return {bn: [(ax, d * k) for ax, d in turns] for bn, turns in pose.items()}


def add(*poses):
    out = {}
    for p in poses:
        for bn, turns in p.items():
            out.setdefault(bn, []).extend(turns)
    return out


def export_fbx(path, objs, action=None):
    """FBX for Unity: -Z forward / Y up, no leaf bones, baked animation (only `action` if given)."""
    bpy.ops.object.mode_set(mode="OBJECT") if bpy.context.object and bpy.context.object.mode != "OBJECT" else None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    arm = next(o for o in objs if o.type == "ARMATURE")
    sc = bpy.context.scene
    sc.render.fps = 30; sc.render.fps_base = 1.0
    if action is not None:
        arm.animation_data.action = action
        sc.frame_start = int(action.frame_range[0]); sc.frame_end = int(action.frame_range[1])
    else:
        if arm.animation_data:
            arm.animation_data.action = None
        for pb in arm.pose.bones:          # the model file carries the true rest pose, not the last clip's
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
        bpy.context.view_layer.update()
    kinds = {o.type for o in objs}
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types=kinds,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=False,
        axis_forward="-Z", axis_up="Y", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
        armature_nodetype="NULL", use_armature_deform_only=False,
        bake_anim=action is not None, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.5,
        mesh_smooth_type="FACE", use_mesh_modifiers=True, path_mode="STRIP", embed_textures=False)


def pose_sheet(arm, action, frames, out_png, cam_loc, cam_target, res=(300, 240), lens=35):
    """Render a row of frames of `action` (for checking poses by eye)."""
    import os, tempfile
    sc = bpy.context.scene
    arm.animation_data.action = action
    if getattr(action, "slots", None) and len(action.slots):
        arm.animation_data.action_slot = action.slots[0]
    cam = sc.camera
    if cam is None:
        cd = bpy.data.cameras.new("SheetCam"); cam = bpy.data.objects.new("SheetCam", cd); sc.collection.objects.link(cam); sc.camera = cam
        for rot, e in (((50, 0, 30), 3.0), ((60, 0, 210), 1.2)):
            ld = bpy.data.lights.new("Sun", "SUN"); ld.energy = e
            lo = bpy.data.objects.new("Sun", ld); lo.rotation_euler = [math.radians(x) for x in rot]; sc.collection.objects.link(lo)
        if sc.world is None:
            sc.world = bpy.data.worlds.new("W")
        sc.world.use_nodes = True
        bg = sc.world.node_tree.nodes.get("Background")
        if bg: bg.inputs[0].default_value = (0.2, 0.2, 0.22, 1); bg.inputs[1].default_value = 0.7
        # a floor so ground contact is readable
        bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, 0))
    cam.data.lens = lens
    cam.location = Vector(cam_loc)
    cam.rotation_euler = (Vector(cam_target) - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 6; sc.cycles.use_denoising = False
    sc.render.resolution_x, sc.render.resolution_y = res; sc.render.resolution_percentage = 100
    tmp = tempfile.mkdtemp()
    files = []
    for f in frames:
        sc.frame_set(f)
        sc.render.filepath = os.path.join(tmp, f"f{f:03d}.png")
        bpy.ops.render.render(write_still=True)
        files.append((f, sc.render.filepath))
    return files
