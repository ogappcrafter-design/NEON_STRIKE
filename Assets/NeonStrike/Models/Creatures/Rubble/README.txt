RUBBLE: mid-game jungle boss (Kayla, Dec 21). Armored cyber-rat, "Rubble 3D Model Game Ready" by JoeyCan2 Studios
(joeycan2.itch.io), Meshy rig.

Rubble.fbx            24k tris (decimated from 355k), 24 bones, metres, faces -Y in Blender (+Z in Unity)
Rubble@<Clip>.fbx     30 fps, in place, turned to face forward, feet on the floor:
                      Idle (Idle_8, loop), Spin (Spin_attack: hits everyone within 4.2 m), Hit (Block3),
                      Death (Dead), Leap (Basic_Jump: his entrance at 8:00), Guard (Block1: after leaping home)
T_Rubble.png          2048 colour, alpha = smoothness (fur matte, armour semi-gloss, gold trim shinier)
T_Rubble_Emit.png     the chest/arm lights and eyes
Rebuild: tools/creatures/rubble_prep.py then rubble_clips.py (Blender 5 via bpy).
