# VFX Assets

Ability / hit / death / ward visual effects. The hero kits fire `ClientRpc`
stubs (e.g. `SuppressingFireClientRpc`) where these VFX should be spawned.

- Prefabs (particle systems / VFX Graph) under `Assets/Prefabs/VFX/`, source
  textures/meshes here (LFS for anything large).
- Name by ability: `<Hero>_<Ability>_<event>` (e.g. `Colt_DeadReckoning_Mark`).
