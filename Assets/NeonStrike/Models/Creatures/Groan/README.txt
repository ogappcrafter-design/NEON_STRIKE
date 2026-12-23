GROAN: the late boss (Kayla, Dec 23). Her rusty scrap-robot model (1000019605.glb), wakes at 12:00.

Groan.fbx             60k tris (her original is 188k), 18 bones, metres, 4.8 m tall, faces -Y in Blender (+Z in Unity)
Groan@<Clip>.fbx      30 fps, in place, feet on the floor: Idle + Walk (loops), Slam (lands at 1.0 s), Grab (claw shuts at
                      0.9 s), Hit, Groan (his roar), Wake (a heap of scrap standing up), Death (his left arm comes off)
T_Groan.png           2048 colour, alpha = smoothness; T_Groan_Normal.png and T_Groan_Emit.png (furnace, back vent, eye)
                      all baked from the full-detail original
Rebuild: tools/creatures/groan_prep.py then groan_anim.py (Blender 5 via bpy).
