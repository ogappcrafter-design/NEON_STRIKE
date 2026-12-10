using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The NEON STRIKE look in one place: glass panels, glowing rims, glass orbs,
/// and word-art text (chunky display font, dark outline, drop shadow, neon glow).
/// Every sprite is generated once at runtime at full resolution, so nothing is a
/// pixelated texture and nothing needs an artist to export it.
/// </summary>
public static class NeonStyle
{
    public static readonly Color Cyan = new Color(0f, 0.94f, 1f);

    // ── Sprites ─────────────────────────────────────────────────────────────
    static Sprite glassBody, glassSheen, rim, orb, orbSheen, orbRim, circle, barFill, softDot;

    /// <summary>Rounded glass slab, tinted by Image.color (sliced).</summary>
    public static Sprite GlassBody => glassBody != null ? glassBody : (glassBody = RoundRectSprite(64, 20, 22, Body));
    /// <summary>White gloss: bright top lip + soft reflection band (sliced, draw on top).</summary>
    public static Sprite GlassSheen => glassSheen != null ? glassSheen : (glassSheen = RoundRectSprite(64, 20, 22, Sheen));
    /// <summary>Crisp neon edge with outer bloom; its rect sits RimPad px outside the panel.</summary>
    public static Sprite Rim => rim != null ? rim : (rim = RimSprite());
    public const int RimPad = 16;
    public static Sprite Orb => orb != null ? orb : (orb = CircleSprite(256, OrbBody));
    public static Sprite OrbSheen => orbSheen != null ? orbSheen : (orbSheen = CircleSprite(256, OrbGloss));
    public static Sprite OrbRim => orbRim != null ? orbRim : (orbRim = CircleSprite(256, OrbRing, 24));
    public static Sprite Circle => circle != null ? circle : (circle = CircleSprite(256, (x, y, d) => new Color(1, 1, 1, Edge(d))));
    public static Sprite BarFill => barFill != null ? barFill : (barFill = BarSprite());
    public static Sprite SoftDot => softDot != null ? softDot : (softDot = CircleSprite(64, (x, y, d) => { float a = Mathf.Clamp01(1 - (d + 32f) / 32f); return new Color(1, 1, 1, a * a); }));

    delegate Color Shade(float u, float v, float d);   // u,v in 0..1 (v up), d = signed distance px (<0 inside)

    static float Edge(float d) => Mathf.Clamp01(0.5f - d);   // 1px anti-aliased edge

    static Color Body(float u, float v, float d)
    {
        float b = Mathf.Lerp(0.70f, 1f, v);                     // lit from above
        return new Color(b, b, b, Edge(d));
    }

    static Color Sheen(float u, float v, float d)
    {
        if (d > 0.5f) return Color.clear;
        float a = 0f;
        float inside = -d;
        if (v > 0.5f) a = Mathf.Max(a, 0.7f * Mathf.Clamp01(1.6f - Mathf.Abs(inside - 2f)) * Mathf.SmoothStep(0.5f, 0.9f, v));   // top lip
        if (v < 0.5f) a = Mathf.Max(a, 0.14f * Mathf.Clamp01(1.4f - Mathf.Abs(inside - 1.5f)));                                 // faint bottom lip
        if (v > 0.62f) a = Mathf.Max(a, 0.2f * Mathf.SmoothStep(0.62f, 0.97f, v));                                            // reflection band
        a = Mathf.Max(a, 0.06f * Mathf.Clamp01(1.5f - Mathf.Abs(inside - 1f)));                                                  // all-round inner edge
        return new Color(1, 1, 1, a * Edge(d));
    }

    static Color OrbBody(float u, float v, float d)
    {
        float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
        float b = Mathf.Lerp(1f, 0.55f, r * r) * Mathf.Lerp(0.75f, 1f, v);
        return new Color(b, b, b, Edge(d));
    }

    static Color OrbGloss(float u, float v, float d)
    {
        // Elliptical highlight across the upper third + a rim-light crescent at the bottom
        float ex = (u - 0.5f) / 0.36f, ey = (v - 0.76f) / 0.17f;
        float top = Mathf.Clamp01(1f - (ex * ex + ey * ey));
        top = 0.42f * Mathf.SmoothStep(0f, 1f, top) * Mathf.SmoothStep(0.55f, 0.85f, v);
        float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
        float bottom = 0.22f * Mathf.SmoothStep(0.78f, 0.97f, r) * Mathf.SmoothStep(0.45f, 0.1f, v);
        return new Color(1, 1, 1, Mathf.Max(top, bottom) * Edge(d));
    }

    static Color OrbRing(float u, float v, float d)
    {
        // d is measured to the inner circle (radius shrunk by the bloom pad)
        float line = Mathf.Clamp01(1.5f - Mathf.Abs(d + 2.5f) * 0.6f);
        float bloom = d > 0 ? 0.6f * Mathf.Exp(-d / 6f) : 0.28f * Mathf.Exp(d / 4f);
        return new Color(1, 1, 1, Mathf.Clamp01(Mathf.Max(line, bloom)));
    }

    static Sprite RoundRectSprite(int size, float radius, int border, Shade shade)
    {
        var tex = NewTex(size, size);
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = RoundRectDist(x + 0.5f - half, y + 0.5f - half, half, half, radius);
                px[y * size + x] = shade((x + 0.5f) / size, (y + 0.5f) / size, d);
            }
        return Finish(tex, px, new Vector4(border, border, border, border));
    }

    static Sprite RimSprite()
    {
        const int inner = 64, pad = RimPad, size = inner + pad * 2;
        var tex = NewTex(size, size);
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = RoundRectDist(x + 0.5f - half, y + 0.5f - half, inner * 0.5f, inner * 0.5f, 20);
                float line = Mathf.Clamp01(1.4f - Mathf.Abs(d + 1.2f) * 0.75f);
                float bloom = d > 0 ? 0.62f * Mathf.Exp(-d / 5f) : 0.3f * Mathf.Exp(d / 3.2f);
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(Mathf.Max(line, bloom)));
            }
        int b = pad + 22;
        return Finish(tex, px, new Vector4(b, b, b, b));
    }

    static Sprite CircleSprite(int size, Shade shade, int pad = 0)
    {
        var tex = NewTex(size, size);
        var px = new Color[size * size];
        float half = size * 0.5f, radius = half - 1 - pad;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half, dy = y + 0.5f - half;
                float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                px[y * size + x] = shade((x + 0.5f) / size, (y + 0.5f) / size, d);
            }
        return Finish(tex, px, Vector4.zero);
    }

    static Sprite BarSprite()
    {
        const int w = 4, h = 64;
        var tex = NewTex(w, h);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float b = Mathf.Lerp(0.62f, 1f, v) + 0.35f * Mathf.Exp(-Mathf.Pow((v - 0.78f) / 0.07f, 2));   // glossy stripe
            for (int x = 0; x < w; x++) px[y * w + x] = new Color(Mathf.Min(1, b), Mathf.Min(1, b), Mathf.Min(1, b), 1);
        }
        return Finish(tex, px, Vector4.zero);
    }

    static float RoundRectDist(float x, float y, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x) - (hw - r), qy = Mathf.Abs(y) - (hh - r);
        float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
    }

    static Texture2D NewTex(int w, int h) =>
        new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "NeonStyle" };

    static Sprite Finish(Texture2D tex, Color[] px, Vector4 border)
    {
        tex.SetPixels(px);
        tex.Apply(false, true);
        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;          // statics outlive scene loads
        var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return sp;
    }

    // ── Glass panels ────────────────────────────────────────────────────────

    /// <summary>Turns a flat Image into a rounded glass slab with gloss. Safe to call twice.</summary>
    public static void Glassify(Image img, Color accent)
    {
        if (img == null || img.GetComponent<GlassMark>() != null) return;
        img.gameObject.AddComponent<GlassMark>();
        var c = img.color;
        if (c.a > 0.02f)
        {
            // Pull the fill toward a deep tint of the accent so each card reads as coloured glass
            var deep = new Color(accent.r * 0.16f + 0.015f, accent.g * 0.16f + 0.015f, accent.b * 0.2f + 0.03f, 1f);
            var mixed = Color.Lerp(c, deep, c.maxColorComponent < 0.3f ? 0.45f : 0.15f);
            mixed.a = Mathf.Max(c.a, 0.78f);
            img.color = mixed;
        }
        img.sprite = GlassBody; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f;

        var sheen = NewChild("Sheen", img.rectTransform, Vector2.zero);
        sheen.SetAsFirstSibling();
        var s = sheen.gameObject.AddComponent<Image>();
        s.sprite = GlassSheen; s.type = Image.Type.Sliced; s.raycastTarget = false;
        s.color = new Color(1, 1, 1, c.a > 0.02f ? 1f : 0.6f);
    }

    /// <summary>A neon edge with bloom around a panel. Thickness 1..4 maps to subtle..bold.</summary>
    public static Image AddRim(RectTransform parent, Color c, float thickness)
    {
        float mult = Mathf.Clamp(2.6f / Mathf.Max(0.5f, thickness), 0.65f, 2.6f);
        float pad = RimPad / mult;
        var rt = NewChild("Rim", parent, new Vector2(pad * 2, pad * 2));
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = Rim; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = mult;
        img.color = thickness <= 1.5f ? new Color(c.r, c.g, c.b, c.a * 0.8f) : c;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Rounds a glass body's corners to match a rim of the given multiplier.</summary>
    public static void MatchCorners(Image body, float mult)
    {
        if (body == null || body.sprite != GlassBody) return;
        body.pixelsPerUnitMultiplier = mult;
        var sheen = body.transform.Find("Sheen");
        var si = sheen != null ? sheen.GetComponent<Image>() : null;
        if (si != null) si.pixelsPerUnitMultiplier = mult;
    }

    /// <summary>Glass gloss laid over whatever is already inside (portraits, art).</summary>
    public static Image AddGloss(RectTransform parent)
    {
        var rt = NewChild("Gloss", parent, Vector2.zero);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = GlassSheen; img.type = Image.Type.Sliced; img.raycastTarget = false;
        img.color = new Color(1, 1, 1, 0.85f);
        return img;
    }

    static RectTransform NewChild(string name, RectTransform parent, Vector2 grow)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = grow;
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        return rt;
    }

    // ── Word-art text ───────────────────────────────────────────────────────
    static bool fontsLoaded;
    static TMP_FontAsset titleFont, bodyFont, bodyBoldFont;
    static Material titleMat, bodyMat, bodyBoldMat;
    static readonly Dictionary<int, Material> glowCache = new Dictionary<int, Material>();

    static void LoadFonts()
    {
        if (fontsLoaded) return;
        fontsLoaded = true;
        titleFont    = Resources.Load<TMP_FontAsset>("UIFonts/Title");
        bodyFont     = Resources.Load<TMP_FontAsset>("UIFonts/Body");
        bodyBoldFont = Resources.Load<TMP_FontAsset>("UIFonts/BodyBold");
        titleMat     = Resources.Load<Material>("UIFonts/Title_Glow");
        bodyMat      = Resources.Load<Material>("UIFonts/Body_Edge");
        bodyBoldMat  = Resources.Load<Material>("UIFonts/BodyBold_Edge");
        var fallback = TMP_Settings.defaultFontAsset;
        foreach (var f in new[] { titleFont, bodyFont, bodyBoldFont })
        {
            if (f == null || fallback == null || f == fallback) continue;
            if (f.fallbackFontAssetTable == null) f.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!f.fallbackFontAssetTable.Contains(fallback)) f.fallbackFontAssetTable.Add(fallback);
        }
    }

    public static Material GlowFor(Color c)
    {
        int key = ((int)(c.r * 31) << 10) | ((int)(c.g * 31) << 5) | (int)(c.b * 31);
        if (glowCache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(titleMat) { name = "Title_Glow_" + key };
        m.SetColor("_GlowColor", new Color(c.r, c.g, c.b, 0.6f));
        glowCache[key] = m;
        return m;
    }

    /// <summary>
    /// Word-art styling. Big/bold text gets the chunky display face with a glow in its
    /// own colour; everything else gets a crisp tech face with an edge and drop shadow.
    /// </summary>
    public static void StyleText(TMP_Text t, bool autoSize = true)
    {
        if (t == null) return;
        LoadFonts();
        float size = t.fontSize;
        bool title = size >= 42f;
        bool bold = (t.fontStyle & FontStyles.Bold) != 0;

        if (title && titleFont != null && titleMat != null)
        {
            t.font = titleFont;
            t.fontSharedMaterial = GlowFor(t.color);
            if (t.GetComponent<GlowSync>() == null) t.gameObject.AddComponent<GlowSync>();   // glow follows later recolours
            t.fontStyle &= ~FontStyles.Bold;                         // the face is already Black weight
            if (autoSize && !t.enableAutoSizing)
            {
                t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(14f, size * 0.5f);
            }
            t.enableVertexGradient = true;                            // lit-from-above sheen
            t.colorGradient = new VertexGradient(Color.white, Color.white, new Color(0.72f, 0.76f, 0.9f), new Color(0.72f, 0.76f, 0.9f));
        }
        else if (bodyFont != null && bodyMat != null)
        {
            var f = bold && bodyBoldFont != null ? bodyBoldFont : bodyFont;
            t.font = f;
            t.fontSharedMaterial = f == bodyBoldFont && bodyBoldMat != null ? bodyBoldMat : bodyMat;
            t.fontStyle &= ~FontStyles.Bold;
            t.fontSize = size * 1.12f;                                // Rajdhani runs small
            if (t.enableAutoSizing) { t.fontSizeMax *= 1.12f; t.fontSizeMin *= 1.12f; }
        }
        else
        {
            // Font assets missing: at least give the default face an edge
            t.outlineWidth = title ? 0.2f : 0.12f;
            t.outlineColor = new Color32(4, 4, 14, 255);
        }
    }

    // ── In-game HUD ─────────────────────────────────────────────────────────

    /// <summary>Restyles the editor-built HUD: glass orbs, glass bars, word-art labels.</summary>
    public static void PolishHud(Transform root)
    {
        if (root == null || root.GetComponent<GlassMark>() != null) return;
        root.gameObject.AddComponent<GlassMark>();

        foreach (var ab in root.GetComponentsInChildren<AbilityButton>(true))
            OrbButton((RectTransform)ab.transform, ab.slot == 3 ? new Color(1f, 0.84f, 0f) : Cyan, true);
        foreach (var at in root.GetComponentsInChildren<AttackButton>(true))
            OrbButton((RectTransform)at.transform, new Color(1f, 0.18f, 0.47f), false);
        foreach (var joy in root.GetComponentsInChildren<VirtualJoystick>(true))
        {
            var bg = joy.GetComponent<Image>();
            if (bg != null) { bg.sprite = Orb; bg.color = new Color(0.05f, 0.08f, 0.16f, 0.45f); }
            AddOrbLayer((RectTransform)joy.transform, OrbRim, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f), 1.18f);
            if (joy.joystickHandle != null)
            {
                var h = joy.joystickHandle.GetComponent<Image>();
                if (h != null) { h.sprite = Orb; h.color = new Color(0.1f, 0.75f, 0.9f, 0.85f); }
                AddOrbLayer(joy.joystickHandle, OrbSheen, Color.white, 1f);
            }
        }

        foreach (var img in root.GetComponentsInChildren<Image>(true))
        {
            if (img.type != Image.Type.Filled || img.fillMethod != Image.FillMethod.Horizontal) continue;
            img.sprite = BarFill;                                     // glossy bar fill
            var track = img.transform.parent != null ? img.transform.parent.GetComponent<Image>() : null;
            if (track != null && track.GetComponent<GlassMark>() == null)
            {
                track.color = new Color(0.02f, 0.02f, 0.06f, 0.75f);
                Glassify(track, img.color);
                AddRim(track.rectTransform, new Color(img.color.r, img.color.g, img.color.b, 0.7f), 1.5f);
            }
        }

        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) StyleText(t, false);
    }

    static void OrbButton(RectTransform rt, Color accent, bool ability)
    {
        var bg = rt.GetComponent<Image>();
        if (bg != null) { bg.sprite = Orb; bg.color = ability ? new Color(0.06f, 0.07f, 0.14f, 0.92f) : new Color(accent.r * 0.55f, accent.g * 0.55f, accent.b * 0.6f, 0.95f); }
        AddOrbLayer(rt, OrbSheen, Color.white, 1f);
        AddOrbLayer(rt, OrbRim, accent, 1.2f);
    }

    static void AddOrbLayer(RectTransform parent, Sprite s, Color c, float scale)
    {
        var rt = NewChild(s == OrbSheen ? "Gloss" : "Ring", parent, Vector2.zero);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        var r = parent.rect;
        float d = Mathf.Max(Mathf.Max(r.width, r.height), Mathf.Max(parent.sizeDelta.x, parent.sizeDelta.y));
        rt.sizeDelta = new Vector2(d, d) * scale;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = s; img.color = c; img.raycastTarget = false;
        // Gloss sits just above the fill but under the label; ring on top
        if (s == OrbSheen) rt.SetSiblingIndex(Mathf.Min(1, parent.childCount - 1));
    }
}

/// <summary>Keeps a title's neon glow the same colour as its text when code recolours it.</summary>
public class GlowSync : MonoBehaviour
{
    TMP_Text t; Color last;
    void Awake() { t = GetComponent<TMP_Text>(); if (t != null) last = t.color; }
    void LateUpdate()
    {
        if (t == null || t.color == last) return;
        last = t.color;
        t.fontSharedMaterial = NeonStyle.GlowFor(last);
    }
}

/// <summary>Marks an object NeonStyle has already dressed, so it never doubles up.</summary>
public class GlassMark : MonoBehaviour { }
