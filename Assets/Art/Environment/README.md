# Environment / Map Art

Terrain, buildings, alley props, neon signage, skybox for **THE CHANNEL** (the
three-lane map). Drop meshes here (subfolder per set), textures in `Textures/`.

- Format: `.fbx` / `.glb` (LFS-tracked). PBR metallic-roughness textures.
- World scale in meters; the map logic lives in `Assets/Scripts/Map/TheChannel.cs`
  and lane/objective spawn points are defined there — match your art to those.
- Keep collision meshes simple; author a separate `_Collision` mesh if needed.
