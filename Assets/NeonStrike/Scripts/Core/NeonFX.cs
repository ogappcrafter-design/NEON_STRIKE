// Assets/NeonStrike/Scripts/Core/NeonFX.cs
// ─────────────────────────────────────────────────────────────────────────────
//  NeonFX — plays Kayla's effects anywhere in the world, on every client.
//
//  Each effect lives in Resources/FX/<Name>/: sheet.png (premultiplied sprite
//  sheet), def.json (grid, fps, loop, default size) and mat.mat (built by
//  FXImporter at build time, so the shader ships with the game).
//
//    NeonFX.Play("BigHit", pos);                                   // one-shot
//    NeonFX.Play("Burn", hero.transform, size: 1.6f, life: -1);    // follows, loops until Stop()
//    NeonFX.Play("SummonCircle", pos, ground: true, life: 8f, spin: 40f);
//
//  Two kinds:
//    flip  — an animated sheet; the GPU picks the frame (Flipbook.shader).
//    burst — a single sprite; it pops in, swells and fades in code here.
//  Instances are pooled per effect, so spamming hits doesn't allocate.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;

public static class NeonFX
{
    [System.Serializable]
    public class Def
    {
        public string name, kind, blend, anchor, notes;
        public int cols = 1, rows = 1, frames = 1;
        public float fps = 24f, size = 1.5f, aspect = 1f;
        public bool loop;
        public bool beam;          // stretched between two points (NeonFX.PlayBeam) instead of a camera-facing card
        [System.NonSerialized] public Material mat;
        public float Duration => kind == "flip" && fps > 0 ? frames / fps : 0.45f;
    }

    public static readonly string[] Names =
    {
        "Burn", "WhiteImpact", "PurpleWave", "Vortex", "ElectricDrain", "Cloud", "WispySmoke", "Charged", "Drain",
        "HealBuff", "BigHit", "BloodImpact", "Heart", "StarLight", "ShotDrop", "ShotHit", "StarHit", "SparkCloud",
        "SummonCircle", "Lightning", "SmokeCloud", "Shine", "WhipHit", "Muzzle", "Scratch",
        // Dec 20 batch (Kayla's green-screen clips)
        "SmokePuff", "Portal", "NovaBurst", "FireLaser", "Flare", "CartoonBolt", "ElectricArc",
    };

    static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();
    static readonly Dictionary<string, Stack<NeonFXInstance>> pool = new Dictionary<string, Stack<NeonFXInstance>>();
    static Mesh quadCenter, quadBottom;
    static Transform root;
    public static int Spawned { get; private set; }

    /// <summary>Global switch (settings / low-end phones).</summary>
    public static bool Enabled = true;

    public static Def Get(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (defs.TryGetValue(name, out var d)) return d;
        var json = Resources.Load<TextAsset>($"FX/{name}/def");
        var mat = Resources.Load<Material>($"FX/{name}/mat");
        if (json != null && mat != null)
        {
            d = JsonUtility.FromJson<Def>(json.text);
            d.mat = mat;
        }
        else d = null;
        defs[name] = d;                         // cache misses too
        return d;
    }

    public static int LoadedCount()
    {
        int n = 0;
        foreach (var name in Names) if (Get(name) != null) n++;
        return n;
    }

    /// <summary>Play at a world position.</summary>
    public static NeonFXInstance Play(string name, Vector3 pos, float size = 0f, Color? tint = null, float life = 0f,
                                      bool ground = false, float spin = 0f, float delay = 0f, float height = 0f)
        => Spawn(name, pos, null, Vector3.zero, size, tint, life, ground, spin, delay, height);

    /// <summary>Play attached to something (follows it). life &lt; 0 = until Stop().</summary>
    public static NeonFXInstance Play(string name, Transform follow, Vector3 offset = default, float size = 0f, Color? tint = null,
                                      float life = 0f, bool ground = false, float spin = 0f, float delay = 0f)
        => follow == null ? null : Spawn(name, follow.position + offset, follow, offset, size, tint, life, ground, spin, delay, 0f);

    /// <summary>Play stretched from one point to another: a laser, a tether, arcs along the river.
    /// thickness = how wide the strip is (0 = the effect's default size); flat = lie on the ground.</summary>
    public static NeonFXInstance PlayBeam(string name, Vector3 from, Vector3 to, float thickness = 0f, Color? tint = null,
                                          float life = 0f, bool flat = false, float delay = 0f)
    {
        var fx = Spawn(name, (from + to) * 0.5f, null, Vector3.zero, thickness, tint, life, false, 0f, delay, 0f);
        if (fx != null) fx.SetBeam(from, to, flat);
        return fx;
    }

    static NeonFXInstance Spawn(string name, Vector3 pos, Transform follow, Vector3 offset, float size, Color? tint, float life,
                               bool ground, float spin, float delay, float height)
    {
        if (!Enabled || !Application.isPlaying) return null;
        var d = Get(name);
        if (d == null) return null;
        if (root == null) { var go = new GameObject("NeonFX"); Object.DontDestroyOnLoad(go); root = go.transform; }

        NeonFXInstance fx = null;
        if (pool.TryGetValue(name, out var st)) while (st.Count > 0 && fx == null) fx = st.Pop();
        if (fx == null)
        {
            var go = new GameObject("FX_" + name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterial = d.mat;
            fx = go.AddComponent<NeonFXInstance>();
        }
        bool bottom = d.anchor == "bottom" && !ground;
        fx.GetComponent<MeshFilter>().sharedMesh = bottom ? QuadBottom() : QuadCenter();
        float w = size > 0f ? size : d.size;
        float lifeTime = life != 0f ? life : (d.kind == "flip" && !d.loop ? d.Duration : d.kind == "flip" ? 1.5f : 0.45f);
        fx.Begin(d, pos, follow, offset, w, w / Mathf.Max(0.05f, d.aspect), tint ?? Color.white, lifeTime, ground, spin, delay, height);
        Spawned++;
        return fx;
    }

    /// <summary>How many of this effect are on screen right now (tests).</summary>
    public static int ActiveCount(string name)
    {
        if (root == null) return 0;
        int n = 0;
        foreach (Transform c in root) if (c.gameObject.activeSelf && c.name == "FX_" + name) n++;
        return n;
    }

    internal static void Return(NeonFXInstance fx)
    {
        fx.gameObject.SetActive(false);
        if (!pool.TryGetValue(fx.def.name, out var st)) pool[fx.def.name] = st = new Stack<NeonFXInstance>();
        if (st.Count < 24) st.Push(fx); else Object.Destroy(fx.gameObject);
    }

    static Mesh QuadCenter() => quadCenter != null ? quadCenter : (quadCenter = Quad(0.5f));
    static Mesh QuadBottom() => quadBottom != null ? quadBottom : (quadBottom = Quad(0f));

    static Mesh Quad(float pivotY)
    {
        var m = new Mesh { name = pivotY > 0 ? "FXQuadCenter" : "FXQuadBottom" };
        float y0 = -pivotY, y1 = 1f - pivotY;
        m.vertices = new[] { new Vector3(-0.5f, y0, 0), new Vector3(0.5f, y0, 0), new Vector3(0.5f, y1, 0), new Vector3(-0.5f, y1, 0) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        return m;
    }
}

/// <summary>One live effect. Faces the camera (or lies on the ground), follows its target, fades, then returns to the pool.</summary>
public class NeonFXInstance : MonoBehaviour
{
    internal NeonFX.Def def;
    Transform follow;
    Vector3 offset, basePos;
    float width, heightQ, life, age, spin, angle, delay, lift;
    bool ground, forever, hadFollow;
    bool beam, beamFlat;
    Vector3 beamFrom, beamTo;
    Color tint;
    MeshRenderer mr;
    MaterialPropertyBlock mpb;
    static Camera cam;
    static readonly int TintId = Shader.PropertyToID("_Tint"), StartId = Shader.PropertyToID("_Start"), LoopId = Shader.PropertyToID("_Loop");

    internal void Begin(NeonFX.Def d, Vector3 pos, Transform f, Vector3 off, float w, float h, Color c, float lifeTime,
                        bool onGround, float spinDeg, float wait, float rise)
    {
        def = d; follow = f; hadFollow = f != null; offset = off; basePos = pos; width = w; heightQ = h; tint = c;
        forever = lifeTime < 0f; life = Mathf.Max(0.05f, Mathf.Abs(lifeTime)); age = 0f; delay = Mathf.Max(0f, wait);
        ground = onGround; spin = spinDeg; angle = Random.Range(0f, 360f); lift = rise;
        beam = false;
        if (mr == null) mr = GetComponent<MeshRenderer>();
        if (mpb == null) mpb = new MaterialPropertyBlock();
        gameObject.SetActive(true);
        mr.enabled = delay <= 0f;
        mpb.SetFloat(StartId, Time.timeSinceLevelLoad + delay);
        // A one-shot sheet asked to last longer than itself (a 5 s toxic cloud) loops instead of freezing
        mpb.SetFloat(LoopId, d.loop || forever || life > d.Duration + 0.1f ? 1f : 0f);
        Apply(0f);
    }

    internal void SetBeam(Vector3 from, Vector3 to, bool flat)
    {
        beam = true; beamFlat = flat; beamFrom = from; beamTo = to;
        Apply(0f);
    }

    /// <summary>Move a live beam's ends (a tether following two heroes).</summary>
    public void SetEnds(Vector3 from, Vector3 to) { beamFrom = from; beamTo = to; }

    /// <summary>Fade out over 0.25 s and finish (for looping effects).</summary>
    public void Stop()
    {
        if (!gameObject.activeSelf) return;
        forever = false;
        life = Mathf.Min(life, age + 0.25f);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (delay > 0f) { delay -= dt; if (delay > 0f) return; mr.enabled = true; }
        age += dt;
        if (hadFollow && follow == null) { NeonFX.Return(this); return; }   // what it was stuck to is gone (back to menu)
        if (!forever && age >= life) { NeonFX.Return(this); return; }
        if (follow != null && !follow.gameObject.activeInHierarchy && !forever) { NeonFX.Return(this); return; }
        Apply(age);
    }

    void Apply(float t)
    {
        Vector3 p = follow != null ? follow.position + offset : basePos;
        float k = forever ? 0f : Mathf.Clamp01(t / life);
        float scale = 1f, alpha = 1f;
        if (def.kind == "burst" && forever)
        {
            scale = 0.92f + 0.08f * Mathf.Sin(t * 6f);               // status markers breathe
            alpha = Mathf.Clamp01(t / 0.12f);
        }
        else if (def.kind == "burst" && !def.loop)
        {
            float e = 1f - (1f - k) * (1f - k);                     // ease out
            scale = Mathf.Lerp(0.55f, 1.15f, e);
            alpha = 1f - k * k;
        }
        else
        {
            float fadeIn = Mathf.Clamp01(t / 0.12f);
            float fadeOut = forever ? 1f : Mathf.Clamp01((life - t) / 0.25f);
            alpha = fadeIn * fadeOut;
        }
        p.y += lift * k;
        angle += spin * Time.deltaTime;

        if (cam == null) cam = Camera.main;
        if (beam)
        {
            // Long axis runs from one end to the other; the face turns toward the camera around that axis
            // (or lies flat on the floor). The sheet's left edge is the "from" end.
            Vector3 dir = beamTo - beamFrom;
            float len = dir.magnitude;
            Vector3 x = len > 0.01f ? dir / len : Vector3.right;
            Vector3 z;
            if (beamFlat) z = Vector3.up;
            else
            {
                Vector3 cf = cam != null ? cam.transform.forward : Vector3.forward;
                z = cf - Vector3.Dot(cf, x) * x;
                if (z.sqrMagnitude < 1e-4f) z = Vector3.up;
                z.Normalize();
            }
            transform.position = (beamFrom + beamTo) * 0.5f + (beamFlat ? Vector3.up * 0.07f : Vector3.zero);
            transform.rotation = Quaternion.LookRotation(z, Vector3.Cross(z, x));
            transform.localScale = new Vector3(Mathf.Max(0.01f, len), width, 1f);
            var bc = tint; bc.a *= alpha;
            mpb.SetColor(TintId, bc);
            mr.SetPropertyBlock(mpb);
            return;
        }
        if (ground)
        {
            transform.position = p + Vector3.up * 0.06f;
            transform.rotation = Quaternion.Euler(90f, angle, 0f);
        }
        else
        {
            transform.position = p;
            transform.rotation = cam != null ? cam.transform.rotation * Quaternion.Euler(0, 0, spin != 0f ? angle : 0f) : Quaternion.identity;
        }
        transform.localScale = new Vector3(width * scale, heightQ * scale, 1f);
        var c = tint; c.a *= alpha;
        mpb.SetColor(TintId, c);
        mr.SetPropertyBlock(mpb);
    }
}
