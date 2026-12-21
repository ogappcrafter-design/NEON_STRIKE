"""Industrial Control Terminal: paint the (amber, Locked) display artwork into the atlas where the screen's
AtlasUV faces sit, and build an emission map (EmissiveMask x amber + the screen)."""
import bpy, sys
import numpy as np, cv2
D = "/home/claude/pack4/x_GI_IndustrialControlTerminal_01_Free_v1.0"
OUT = "/home/claude/props/src"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=f"{D}/FBX/SM_IndustrialControlTerminal_01.fbx")
o = bpy.data.objects["SM_IndustrialControlTerminal_01"]
me = o.data
names = [s.material.name for s in o.material_slots]
disp = names.index("M_Terminal_Display")
atlas = cv2.imread(f"{D}/Textures/T_IndustrialControlTerminal_01_v005_BaseColor.png")
screen = cv2.imread(f"{D}/Textures/T_IndustrialTerminal_Display_Locked.png")
S = atlas.shape[0]
emit_screen = np.zeros_like(atlas)
a_uv = me.uv_layers["AtlasUV"].data; s_uv = me.uv_layers["ScreenUV"].data
me.calc_loop_triangles()
sh, sw = screen.shape[:2]
for tri in me.loop_triangles:
    if tri.material_index != disp: continue
    src = np.float32([[s_uv[l].uv[0] * sw, (1 - s_uv[l].uv[1]) * sh] for l in tri.loops])
    dst = np.float32([[a_uv[l].uv[0] * S, (1 - a_uv[l].uv[1]) * S] for l in tri.loops])
    M = cv2.getAffineTransform(src, dst)
    warped = cv2.warpAffine(screen, M, (S, S), flags=cv2.INTER_LINEAR)
    mask = np.zeros((S, S), np.uint8); cv2.fillConvexPoly(mask, np.int32(np.round(dst)), 255)
    mask = cv2.dilate(mask, np.ones((5, 5), np.uint8))
    atlas[mask > 0] = warped[mask > 0]; emit_screen[mask > 0] = warped[mask > 0]
mask = cv2.imread(f"{D}/Textures/T_IndustrialControlTerminal_01_v005_EmissiveMask.png", cv2.IMREAD_GRAYSCALE).astype(np.float32) / 255
amber = np.array([0x1B, 0xB7, 0xFF], np.float32)   # BGR of #FFB71B
emit = np.clip(mask[..., None] * amber * 1.0 + emit_screen.astype(np.float32) * 0.9, 0, 255).astype(np.uint8)
cv2.imwrite(f"{OUT}/term_albedo.png", atlas)
cv2.imwrite(f"{OUT}/term_emit.png", emit)
print("screen faces painted; emit coverage", (emit.max(2) > 30).mean())
