# Hero 3D Models

Drop each hero's 3D asset in its **own subfolder named exactly after the hero
class** (without the `Hero` suffix), matching the splash names:

```
Assets/Art/Heroes/Models/
  Lumen/
    Lumen.fbx            ← rigged mesh (or .glb)
    Textures/
      Lumen_Albedo.png
      Lumen_Normal.png
      Lumen_MRA.png       (metallic / roughness / AO packed)
    Materials/            (Unity generates these on import; can be left empty)
  Prism/
    Prism.fbx
    ...
```

## Conventions

- **Folder name = hero class name** minus `Hero` (e.g. `Lumen`, `NanaBlessed`,
  `BaddieBratty`, `ColtRaines`). This lets tooling match a model to its kit.
- **Format:** `.fbx` (preferred for rigged/animated characters) or `.glb`.
  Both are routed to **Git LFS** automatically by the repo `.gitattributes`.
- **Scale:** export in meters, ~1.8 units tall for a human-sized hero, facing
  +Z, feet at the origin (Y=0). Keeps every hero consistent on the map.
- **Rig:** Humanoid where possible so animations can be shared/retargeted.
- **Textures:** put in a `Textures/` subfolder; PBR metallic-roughness.
- **Prefab:** after importing, build a prefab under
  `Assets/Prefabs/Heroes/<Hero>.prefab` with the model + the hero kit script
  (`<Hero>Hero`) + `NetworkObject` + the required components (see
  `docs/UNITY_SETUP.md`), then register it in
  `NeonNetworkManager.heroPrefabs` (name = hero name).

## ⚠️ Large files → Git LFS

These files are big. **Do not** try to attach them in chat. Commit them with
Git LFS from your machine (GitHub Desktop handles this automatically):

```bash
git lfs install            # once per machine
git add Assets/Art/Heroes/Models/Lumen/Lumen.fbx
git commit -m "Add Lumen model"
git push
```

The `.gitattributes` at the repo root already sends `*.fbx/*.glb/*.blend/*.psd`
etc. to LFS, so a normal `git add` just works.
