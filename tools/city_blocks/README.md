# City blocks (raised sidewalks)

Traces the paved city blocks off the map painting and turns them into 0.35 m sidewalks.

Run these from this folder:

1. `python3 flood.py` floods each block from the hand-placed `seeds.json`. It uses `clips.json` to cut the
   river-side blocks and `barriers.json` to keep the floods from leaking. It writes `masks.npz`.
2. `python3 polys2.py` turns the masks into outlines with straight edges and rounded corners (`blocks.json`).
3. `python3 city_blocks.py blocks.json ../../Assets/NeonStrike/Art/Map/CityBlocks.json` builds the meshes.
   - The `look` mesh holds the tops, the curb faces and the curb shadows.
   - The `walk` mesh is a smooth ramp over every curb.
   - `areaXZ` holds the outlines.

   You need `pip install shapely mapbox_earcut triangle numpy`.

`NeonStrikeSetup.CityBlocks()` loads the JSON when the scene is built.
