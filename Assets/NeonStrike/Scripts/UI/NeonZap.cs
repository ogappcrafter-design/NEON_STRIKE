using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The tap reaction: a white-hot flash across the control, a neon shock ring
/// punching outward, and forked lightning crawling around the edges and arcing
/// off it. Lives about a third of a second, then cleans itself up.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class NeonZap : MaskableGraphic
{
    const float Life = 0.42f;
    const float Reshape = 0.04f;     // lightning re-forks this often, which is what makes it crackle

    Color accent;
    float strength, born, nextShape;
    Image flash, ring;
    GameObject root;
    RectTransform ringRt;
    Vector2 ringBase;
    readonly System.Collections.Generic.List<Vector2> pts = new System.Collections.Generic.List<Vector2>(32);

    /// <summary>Zap a control. Strength 0..1 scales bolt count and flash.</summary>
    public static void Fire(RectTransform target, Color accent, float strength = 1f)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return;
        var old = target.Find("Zap");
        if (old != null) Destroy(old.gameObject);

        var go = new GameObject("Zap", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(target, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
        go.AddComponent<LayoutElement>().ignoreLayout = true;

        // Flash: the control's own shape, blown out to white for a blink
        var f = new GameObject("Flash", typeof(RectTransform));
        var frt = (RectTransform)f.transform;
        frt.SetParent(rt, false); frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.sizeDelta = Vector2.zero;
        var flash = f.AddComponent<Image>();
        bool round = target.GetComponent<AbilityButton>() != null || target.GetComponent<AttackButton>() != null;
        flash.sprite = round ? NeonStyle.Circle : NeonStyle.GlassBody;
        flash.type = round ? Image.Type.Simple : Image.Type.Sliced;
        flash.raycastTarget = false;

        // Shock ring
        var r = new GameObject("Ring", typeof(RectTransform));
        var rrt = (RectTransform)r.transform;
        rrt.SetParent(rt, false); rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one;
        var ring = r.AddComponent<Image>();
        ring.raycastTarget = false;
        if (round) { ring.sprite = NeonStyle.OrbRim; rrt.sizeDelta = Vector2.zero; }
        else { ring.sprite = NeonStyle.Rim; ring.type = Image.Type.Sliced; rrt.sizeDelta = new Vector2(NeonStyle.RimPad * 2, NeonStyle.RimPad * 2); }

        // Bolts last so they draw over the flash
        var bgo = new GameObject("Bolts", typeof(RectTransform));
        var brt = (RectTransform)bgo.transform;
        brt.SetParent(rt, false); brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.sizeDelta = Vector2.zero;
        var zap = bgo.AddComponent<NeonZap>();
        zap.root = go;
        zap.raycastTarget = false;
        zap.accent = accent; zap.strength = Mathf.Clamp01(strength);
        zap.flash = flash; zap.ring = ring; zap.ringRt = rrt; zap.ringBase = rrt.sizeDelta;
        zap.born = Time.unscaledTime;
        zap.Tick();
    }

    void Update() => Tick();

    void Tick()
    {
        float t = (Time.unscaledTime - born) / Life;
        if (t >= 1f) { Destroy(root != null ? root : gameObject); return; }

        float blink = Mathf.Clamp01(1f - t / 0.5f);
        if (flash != null) flash.color = new Color(Mathf.Lerp(1f, accent.r, t * 2f), Mathf.Lerp(1f, accent.g, t * 2f), Mathf.Lerp(1f, accent.b, t * 2f), 0.55f * blink * blink * (0.6f + 0.4f * strength));

        if (ring != null)
        {
            var parent = (RectTransform)transform;
            float grow = Mathf.Lerp(0f, 0.22f, 1f - (1f - t) * (1f - t));
            var size = parent.rect.size;
            ringRt.sizeDelta = ringBase + size * grow;
            ring.color = new Color(accent.r, accent.g, accent.b, (1f - t) * 0.95f);
        }

        if (Time.unscaledTime >= nextShape)
        {
            nextShape = Time.unscaledTime + Reshape;
            SetVerticesDirty();
        }
        else
        {
            // Fade between reshapes without rebuilding the mesh
            canvasRenderer.SetAlpha(1f - t * t);
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = rectTransform.rect;
        if (r.width < 1f || r.height < 1f) return;
        float t = Mathf.Clamp01((Time.unscaledTime - born) / Life);
        float alpha = (1f - t * t) * Random.Range(0.65f, 1f);
        canvasRenderer.SetAlpha(1f);

        int bolts = Mathf.RoundToInt(Mathf.Lerp(4, 8, strength));
        float scale = Mathf.Clamp(Mathf.Min(r.width, r.height) / 120f, 0.6f, 1.6f);
        Color glow = new Color(accent.r, accent.g, accent.b, 0.55f * alpha);
        Color haze = new Color(accent.r, accent.g, accent.b, 0.16f * alpha);
        Color core = new Color(Mathf.Lerp(accent.r, 1f, 0.8f), Mathf.Lerp(accent.g, 1f, 0.8f), Mathf.Lerp(accent.b, 1f, 0.8f), 0.95f * alpha);

        for (int b = 0; b < bolts; b++)
        {
            Vector2 a = Perimeter(r, Random.value);
            Vector2 z;
            if (b % 2 == 0)
            {
                // Crawl along the edge
                z = Perimeter(r, Mathf.Repeat(PerimeterT(r, a) + Random.Range(0.06f, 0.16f), 1f));
            }
            else
            {
                // Arc outward away from the centre
                Vector2 outDir = (a - r.center).normalized;
                outDir = Quaternion.Euler(0, 0, Random.Range(-35f, 35f)) * outDir;
                z = a + outDir * Random.Range(34f, 80f) * scale;
            }
            Bolt(vh, a, z, 13f * scale, glow, core, 3.4f * scale, 3, 30f * scale, haze);
        }
    }

    void Bolt(VertexHelper vh, Vector2 a, Vector2 z, float glowW, Color glow, Color core, float coreW, int depth, float hazeW = 0f, Color haze = default(Color))
    {
        pts.Clear();
        pts.Add(a); pts.Add(z);
        float jag = Vector2.Distance(a, z) * 0.22f;
        for (int pass = 0; pass < depth; pass++)
        {
            for (int i = pts.Count - 1; i > 0; i--)
            {
                Vector2 p = pts[i - 1], q = pts[i];
                Vector2 mid = (p + q) * 0.5f;
                Vector2 n = new Vector2(-(q - p).y, (q - p).x).normalized;
                pts.Insert(i, mid + n * Random.Range(-jag, jag));
            }
            jag *= 0.5f;
        }
        var copy = pts.ToArray();
        if (hazeW > 0f) for (int i = 1; i < copy.Length; i++) Segment(vh, copy[i - 1], copy[i], hazeW, haze);   // wide soft bloom
        for (int i = 1; i < copy.Length; i++) Segment(vh, copy[i - 1], copy[i], glowW, glow);
        for (int i = 1; i < copy.Length; i++) Segment(vh, copy[i - 1], copy[i], coreW, core);

        // One little fork off the middle
        if (depth > 1 && copy.Length > 4)
        {
            Vector2 from = copy[copy.Length / 2];
            Vector2 dir = Quaternion.Euler(0, 0, Random.Range(-60f, 60f)) * (z - a).normalized;
            Vector2 to = from + dir * Vector2.Distance(a, z) * 0.4f;
            Bolt(vh, from, to, glowW * 0.6f, glow, core, coreW * 0.6f, 1);
        }
    }

    static void Segment(VertexHelper vh, Vector2 p, Vector2 q, float w, Color c)
    {
        Vector2 d = q - p;
        if (d.sqrMagnitude < 0.01f) return;
        Vector2 n = new Vector2(-d.y, d.x).normalized * (w * 0.5f);
        Vector2 ext = d.normalized * (w * 0.35f);        // overlap the joints
        int i = vh.currentVertCount;
        Color32 c32 = c;
        vh.AddVert(p - ext - n, c32, Vector4.zero);
        vh.AddVert(p - ext + n, c32, Vector4.zero);
        vh.AddVert(q + ext + n, c32, Vector4.zero);
        vh.AddVert(q + ext - n, c32, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    static Vector2 Perimeter(Rect r, float t)
    {
        float per = 2f * (r.width + r.height), s = t * per;
        if (s < r.width) return new Vector2(r.xMin + s, r.yMax);
        s -= r.width;
        if (s < r.height) return new Vector2(r.xMax, r.yMax - s);
        s -= r.height;
        if (s < r.width) return new Vector2(r.xMax - s, r.yMin);
        s -= r.width;
        return new Vector2(r.xMin, r.yMin + s);
    }

    static float PerimeterT(Rect r, Vector2 p)
    {
        float per = 2f * (r.width + r.height);
        if (Mathf.Approximately(p.y, r.yMax)) return (p.x - r.xMin) / per;
        if (Mathf.Approximately(p.x, r.xMax)) return (r.width + r.yMax - p.y) / per;
        if (Mathf.Approximately(p.y, r.yMin)) return (r.width + r.height + r.xMax - p.x) / per;
        return (2f * r.width + r.height + p.y - r.yMin) / per;
    }
}
