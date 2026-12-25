// Assets/NeonStrike/Scripts/Editor/MapDecor.cs
// We Who Remain — map dressing (Dec 20, from Kayla's asset drop)
//
//   • Street lamps on the outer side of the two outer lanes (cyan where the painting is blue, violet where it's
//     pink), beacons at the base entrances and the NW corner
//   • Maintenance Level: a containment console by the Emerald Blade's den, a glowing deployment pad
//     under the SHOGUN, leaking STRIKE canisters by the Plague Rat, an access vault door in the north wall
//   • Supply crates by the Supply Drop, an access terminal on the Mainframe plateau
//   • Dead Zone: cyan crystals below the painted crystal cave, along the east edge and round the Warg's den
//   • Outside the border: a city skyline (Kayla's low-poly city), lights cyan on the Architecture side, pink on the
//     Strip side, dark blocks by the Dead Zone, standing on a dark street plane. Nothing south: that's behind the
//     camera and would only get in the way.
//
// Every in-map spot is checked before anything is placed: off the lanes, off the river, clear of camps, zones and
// bases, and not touching any wall or block. A blocked spot is nudged up to 3 m; if nothing fits it's skipped.
// The build log lists what was placed, moved or skipped ("[WE WHO REMAIN] Decor").

#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class NeonStrikeSetup
{
    enum Kind { Lamp, Prop, Floor }

    struct LaneBand { public Vector3[] path; public float half; public LaneBand(Vector3[] p, float h) { path = p; half = h; } }

    struct Decor
    {
        public string slot; public float x, z, yaw, scale; public Kind kind;
        public Decor(string slot, float x, float z, float yaw, float scale, Kind kind)
        { this.slot = slot; this.x = x; this.z = z; this.yaw = yaw; this.scale = scale; this.kind = kind; }
    }

    static readonly Decor[] DecorSpots =
    {
        new Decor("GlyphLampViolet", -52.5f, -26f, 90f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampViolet", -52.5f, -10f, 90f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", -52.5f, 6f, 90f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", -52.5f, 22f, 90f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", -52.5f, 38f, 90f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", -36f, 52.5f, 180f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", -20f, 52.5f, 180f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", -4f, 52.5f, 180f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", 12f, 52.5f, 180f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", 28f, 52.5f, 180f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampViolet", -26f, -52.5f, 0f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampViolet", -10f, -52.5f, 0f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampViolet", 4f, -52.5f, 0f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", 52.5f, 18f, -90f, 1.0f, Kind.Lamp),
        new Decor("GlyphLampCyan", 52.5f, 30f, -90f, 1.0f, Kind.Lamp),
        new Decor("GlyphBeaconCyan", -54.5f, 54.5f, 135f, 1.0f, Kind.Lamp),
        new Decor("GlyphBeaconCyan", 42.3f, 58.3f, 180f, 1.0f, Kind.Lamp),
        new Decor("GlyphBeaconCyan", 58.3f, 42.3f, -90f, 1.0f, Kind.Lamp),
        new Decor("GlyphBeaconViolet", -58.0f, -41.5f, 90f, 1.0f, Kind.Lamp),
        new Decor("GlyphBeaconViolet", -41.5f, -58.0f, 0f, 1.0f, Kind.Lamp),
        new Decor("AccessTerminal", 46.5f, 58.8f, 180f, 1.0f, Kind.Prop),
        new Decor("VaultDoor", -28.0f, 59.35f, 180f, 1.0f, Kind.Prop),
        new Decor("ControlTerminal", -34.4f, 36.4f, 135f, 1.0f, Kind.Prop),
        new Decor("GlyphFloor", -12.0f, 36.0f, 45f, 1.0f, Kind.Floor),
        new Decor("CrateStack", -5.8f, 34.0f, 20f, 1.0f, Kind.Prop),
        new Decor("StrikeCanister", -33.8f, 17.6f, 15f, 1.0f, Kind.Prop),
        new Decor("StrikeCanister", -32.2f, 16.8f, -40f, 0.85f, Kind.Prop),
        new Decor("SupplyCrate", 8.0f, -13.2f, 35f, 1.0f, Kind.Prop),
        new Decor("SupplyCrate", 0.0f, -13.8f, -20f, 1.0f, Kind.Prop),
        new Decor("CrystalSmall", 20.5f, -54.5f, 10f, 1.0f, Kind.Prop),
        new Decor("CrystalLarge", 27.5f, -55.0f, 40f, 1.0f, Kind.Prop),
        new Decor("CrystalShard", 32.5f, -54.0f, 0f, 1.0f, Kind.Prop),
        new Decor("CrystalSmall", 43.5f, -55.5f, 70f, 1.2f, Kind.Prop),
        new Decor("CrystalLarge", 55.0f, -54.5f, 200f, 1.15f, Kind.Prop),
        new Decor("CrystalShard", 55.5f, -38.0f, 0f, 0.9f, Kind.Prop),
        new Decor("CrystalLarge", 55.0f, -22.0f, 120f, 0.9f, Kind.Prop),
        new Decor("CrystalSmall", 55.5f, -7.0f, 300f, 1.0f, Kind.Prop),
        new Decor("CrystalLarge", 35.0f, -28.5f, 250f, 0.85f, Kind.Prop),
        new Decor("CrystalSmall", 21.5f, -30.5f, 30f, 1.0f, Kind.Prop),
    };

    // (slot, x, z, yaw): yaw turns each building's lit front toward the arena
    static readonly (string slot, float x, float z, float yaw)[] SkylineSpots =
    {
        ("CityB032", -92.99f, 75.95f, 180f),
        ("CityB013", -74.21f, 76.83f, 180f),
        ("CityB005", -44.12f, 79.03f, 180f),
        ("CityB019", 7.08f, 79.14f, 180f),
        ("CityB031", 50.0f, 87.23f, 180f),
        ("CityB028", 74.59f, 76.59f, 180f),
        ("CityB002", 94.56f, 72.88f, 180f),
        ("CityB021", -74.12f, 51.75f, 90f),
        ("CityB003", -71.7f, 21.97f, 90f),
        ("CityB022", -72.4f, -11.39f, 90f),
        ("CityB044P", -76.53f, -48.89f, 90f),
        ("CityB041", 82.06f, 36.72f, -90f),
        ("CityB063", 79.97f, -7.81f, -90f),
        ("CityB027", 89.86f, -33.83f, -90f),
    };

    static void MapDecor(Transform world, Transform objectives, Vector3[] top, Vector3[] mid, Vector3[] bot, Vector3[] channel)
    {
        var root = new GameObject("DECOR").transform; root.SetParent(world);
        Physics.SyncTransforms();
        var lanes = new[] { new LaneBand(top, 4.5f), new LaneBand(mid, 3.5f), new LaneBand(bot, 5f) };
        // Things to keep clear of: camps (+5 m fighting room), zones and landmarks (their own radius), bases
        var keep = new List<(Vector3 p, float r, bool camp)>();
        foreach (Transform t in objectives)
        {
            bool camp = t.GetComponent<JungleCamp>() != null;
            float r = camp ? 5f : Mathf.Max(t.lossyScale.x, t.lossyScale.z) * 0.5f + 1f;
            keep.Add((t.position, r, camp));
        }
        keep.Add((StripNexus, 7f, false));
        keep.Add((ArchNexus, 7f, false));

        int placed = 0, moved = 0, skipped = 0;
        var log = new System.Text.StringBuilder();
        foreach (var d in DecorSpots)
        {
            var mesh = PropMesh(d.slot, out float fix);
            if (mesh == null) { log.Append($" {d.slot}:no-art"); skipped++; continue; }
            Vector3 b = mesh.bounds.size * fix * d.scale;
            float r = Mathf.Max(b.x, b.z) * 0.5f;
            Vector3 want = new Vector3(d.x, 0f, d.z);
            Vector3 spot = want; string why = null; bool ok = false;
            // the spot itself, then rings at 1, 2, 3 m
            for (int ring = 0; ring <= 3 && !ok; ring++)
                for (int k = 0; k < (ring == 0 ? 1 : 8) && !ok; k++)
                {
                    float a = k * Mathf.PI / 4f + ring * 0.4f;
                    Vector3 p = want + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring;
                    why = DecorBlocked(p, r, b.y, d, lanes, channel, keep);
                    if (why == null) { spot = p; ok = true; }
                }
            if (!ok) { log.Append($" {d.slot}@({d.x:0},{d.z:0}):SKIP[{why}]"); skipped++; continue; }

            float heightScale = d.kind == Kind.Floor ? 0.25f : 1f;
            var go = PlaceProp(d.slot, root, spot, d.yaw, d.scale, staticBatch: true, heightScale: heightScale);
            if (go == null) { skipped++; continue; }
            placed++;
            if ((spot - want).sqrMagnitude > 0.01f) { moved++; log.Append($" {d.slot}:moved{(spot - want).magnitude:0.0}m"); }
            if (d.kind != Kind.Floor && r > 0.25f)
            {
                // Solid, so heroes walk round it and minions path round it; the box itself is hidden after the bake
                var solid = Block(d.slot + " (solid)", root, new Vector3(spot.x, GroundAt(spot) + b.y * 0.5f, spot.z),
                                  new Vector3(Mathf.Max(0.5f, b.x * 0.9f), b.y, Mathf.Max(0.5f, b.z * 0.9f)), null,
                                  rotY: d.yaw, navStatic: true, carve: true);
                hideAfterBake.Add(solid.GetComponent<Renderer>());
            }
        }
        Debug.Log($"[WE WHO REMAIN] Decor: placed {placed}/{DecorSpots.Length} (moved {moved}, skipped {skipped}){log}");
    }

    static Vector3 PropSize(Decor d)
    {
        var mesh = PropMesh(d.slot, out float fix);
        return mesh == null ? Vector3.one : mesh.bounds.size * fix * d.scale;
    }

    /// <summary>Why a decor piece of radius r can't stand at p (null = it can).</summary>
    static string DecorBlocked(Vector3 p, float r, float height, Decor d, LaneBand[] lanes,
                               Vector3[] channel, List<(Vector3 p, float r, bool camp)> keep)
    {
        // footprint turned by the yaw (a 4.5 m door is only 1.2 m deep)
        float c = Mathf.Abs(Mathf.Cos(d.yaw * Mathf.Deg2Rad)), sn = Mathf.Abs(Mathf.Sin(d.yaw * Mathf.Deg2Rad));
        Vector3 size = PropSize(d);
        float ex = c * size.x * 0.5f + sn * size.z * 0.5f, ez = sn * size.x * 0.5f + c * size.z * 0.5f;
        if (Mathf.Abs(p.x) > 60.2f - ex || Mathf.Abs(p.z) > 60.2f - ez) return "edge";
        foreach (var ln in lanes)
            if (DistanceToPath(p, ln.path) < ln.half + r + 0.6f) return "lane";
        if (DistanceToPath(p, channel) < 5f + r) return "river";
        foreach (var k in keep)
        {
            if (d.kind == Kind.Floor && k.camp) continue;   // the deployment pad sits under its camp on purpose
            if (new Vector2(p.x - k.p.x, p.z - k.p.z).magnitude < k.r + r) return k.camp ? "camp" : "zone";
        }
        if (d.kind == Kind.Floor) return null;
        float y = GroundAt(p);
        var hits = Physics.OverlapBox(new Vector3(p.x, y + 0.25f + Mathf.Min(height, 3f) * 0.5f, p.z),
                                      new Vector3(size.x * 0.5f + 0.05f, Mathf.Min(height, 3f) * 0.5f, size.z * 0.5f + 0.05f),
                                      Quaternion.Euler(0f, d.yaw, 0f), ~(1 << 2), QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h == null || h.name == "Ground") continue;
            return "touches " + h.name;
        }
        return null;
    }

    /// <summary>Kayla's low-poly city round the outside of the border, and a dark street plane for it to stand on.</summary>
    static void Skyline(Transform world)
    {
        var root = new GameObject("SKYLINE").transform; root.SetParent(world);
        var street = GameObject.CreatePrimitive(PrimitiveType.Quad);
        street.name = "Outskirts street";
        Object.DestroyImmediate(street.GetComponent<Collider>());
        street.transform.SetParent(root);
        street.transform.position = new Vector3(0f, -0.05f, 0f);   // under the painting and the ground block
        street.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        street.transform.localScale = new Vector3(320f, 320f, 1f);
        var sm = new Material(Shader.Find("Unlit/Color")) { name = "OutskirtsStreet", color = new Color(0.045f, 0.05f, 0.068f) };
        SaveAsset(sm, $"{MatDir}/OutskirtsStreet.mat");
        var sr = street.GetComponent<MeshRenderer>();
        sr.sharedMaterial = sm;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;

        int n = 0;
        foreach (var sp in SkylineSpots)
        {
            var go = PlaceProp(sp.slot, root, new Vector3(sp.x, 0f, sp.z), sp.yaw, 1f, staticBatch: true, onSidewalks: false);
            if (go == null) continue;
            n++;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }
        Debug.Log($"[WE WHO REMAIN] Skyline: {n}/{SkylineSpots.Length} buildings");
    }
}
#endif
