SIGNAL STAG: Maintenance Level jungle camp (Kayla, Dec 21). "Mech Deer" by AstroCom (astrocom.itch.io), lite model.
License: OK in games, commercial included; the source files must not go into a PUBLIC repo or be resold as assets
(this repo is private; keep it that way or remove this folder before making it public).

Deer.fbx            20k tris (decimated from 37k), 34 bones, metres, faces -Y in Blender (+Z in Unity)
Deer@<Clip>.fbx     30 fps (pack clips were 24 fps): Idle (loop), Ram (antler thrust, the attack), Prance (spawn),
                    Slam (rear up and stamp, after hopping home), Hit and Death (authored; the pack has none)
T_Deer.png          1024 colour baked from the pack's vertex colours + metal/ceramic maps, alpha = smoothness
T_Deer_Emit.png     the blue optics, joint rings and antler rings
Rebuild: tools/creatures/deer_prep.py then deer_anim.py (Blender 5 via bpy).
