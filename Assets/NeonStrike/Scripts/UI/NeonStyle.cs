using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The WE WHO REMAIN look in one place: glass panels, glowing rims, glass orbs,
/// and word-art text (chunky display font, dark outline, drop shadow, neon glow).
/// Panels follow Kayla's sci-fi UI kit (Ultra-Knight): sharp cut corners (top-left small, bottom-right big),
/// a hairline light across the top and bright corner brackets. Those shapes are generated here at full
/// resolution so body, gloss and rim line up exactly at any size; the kit's own art (slanted buttons, round
/// buttons, icons, profile frame, ribbons) loads from Resources/UI/Kit and is tinted per accent.
/// Health bars are glass tubes: dark glass track, liquid fill with a specular band, a damage trail, segment
/// ticks, gloss on top and a neon rim.
/// </summary>
public static class NeonStyle
{
    public static readonly Color Cyan = new Color(0f, 0.94f, 1f);

    // ── Sprites ─────────────────────────────────────────────────────────────
    static Sprite glassBody, glassSheen, rim, orb, orbSheen, orbRim, circle, barFill, softDot;

    /// <summary>Rounded glass slab, tinted by Image.color (sliced).</summary>
    public static Sprite GlassBody => glassBody != null ? glassBody : (glassBody = ChamferSprite(64, 22, Body));
    /// <summary>White gloss: hairline light across the top + soft reflection band (sliced, draw on top).</summary>
    public static Sprite GlassSheen => glassSheen != null ? glassSheen : (glassSheen = ChamferSprite(64, 22, Sheen));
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

    // Kit panel cut corners, in sprite pixels (the 9-slice keeps them this size at multiplier 1)
    const float CutTL = 9f, CutBR = 18f;

    static Color Body(float u, float v, float d)
    {
        float b = Mathf.Lerp(0.66f, 1f, v);                     // lit from above
        float inside = -d;
        b *= 1f + 0.16f * Mathf.Clamp01(1f - inside / 3f);      // glass edge catches the light
        if (v < 0.5f) b *= 1f - 0.12f * Mathf.Clamp01(1f - inside / 5f);   // shadowed lower lip
        return new Color(Mathf.Min(1f, b), Mathf.Min(1f, b), Mathf.Min(1f, b), Edge(d));
    }

    static Color Sheen(float u, float v, float d)
    {
        if (d > 0.5f) return Color.clear;
        float a = 0f;
        float inside = -d;
        if (v > 0.5f) a = Mathf.Max(a, 0.62f * Mathf.Clamp01(1.4f - Mathf.Abs(inside - 1.6f)) * Mathf.SmoothStep(0.5f, 0.9f, v));  // top lip
        float py = (1f - v) * 64f;                                                                                           // px down from the top
        if (py > 4.2f && py < 6.2f && inside > 5f) a = Mathf.Max(a, 0.38f * Mathf.Clamp01((inside - 5f) / 6f));            // kit hairline
        if (v < 0.5f) a = Mathf.Max(a, 0.14f * Mathf.Clamp01(1.4f - Mathf.Abs(inside - 1.5f)));                               // faint bottom lip
        if (v > 0.6f) a = Mathf.Max(a, 0.16f * Mathf.SmoothStep(0.6f, 0.98f, v));                                           // reflection band
        a = Mathf.Max(a, 0.07f * Mathf.Clamp01(1.5f - Mathf.Abs(inside - 1f)));                                                // all-round inner edge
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
        // Kit edge: a crisp neon line with bloom, brighter and thicker as brackets at the two square corners
        // and along both cut corners
        const int inner = 64, pad = RimPad, size = inner + pad * 2;
        var tex = NewTex(size, size);
        var px = new Color[size * size];
        float half = size * 0.5f, h = inner * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f - half, fy = y + 0.5f - half;
                float d = ChamferDist(fx, fy, h, h, CutTL, CutBR);
                bool bracket = (fx > h - 15 && fy > h - 15) || (fx < -h + 15 && fy < -h + 15)
                            || (-fx + fy > 2 * h - CutTL - 11) || (fx - fy > 2 * h - CutBR - 13);
                float w = bracket ? 1.15f : 0.62f;                          // line half-width
                float line = Mathf.Clamp01(1.2f - Mathf.Max(0f, Mathf.Abs(d + 1.3f) - w) * 1.1f) * (bracket ? 1f : 0.82f);
                float bloom = d > 0 ? (bracket ? 0.7f : 0.55f) * Mathf.Exp(-d / 5f) : 0.26f * Mathf.Exp(d / 3f);
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(Mathf.Max(line, bloom)));
            }
        int b = pad + 22;
        return Finish(tex, px, new Vector4(b, b, b, b));
    }

    /// <summary>Kit panel shape: square sprite with the two cut corners, sliced with the given border.</summary>
    static Sprite ChamferSprite(int size, int border, Shade shade)
    {
        var tex = NewTex(size, size);
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = ChamferDist(x + 0.5f - half, y + 0.5f - half, half, half, CutTL, CutBR);
                px[y * size + x] = shade((x + 0.5f) / size, (y + 0.5f) / size, d);
            }
        return Finish(tex, px, new Vector4(border, border, border, border));
    }

    /// <summary>Signed distance to a box with its top-left and bottom-right corners cut at 45° (y up).</summary>
    static float ChamferDist(float x, float y, float hw, float hh, float cutTL, float cutBR)
    {
        float qx = Mathf.Abs(x) - hw, qy = Mathf.Abs(y) - hh;
        float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
        float box = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0);
        const float k = 0.70710678f;
        float tl = (-x + y - (hw + hh - cutTL)) * k;
        float br = (x - y - (hw + hh - cutBR)) * k;
        return Mathf.Max(box, Mathf.Max(tl, br));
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
        // A lit liquid tube seen from the side: deep at the bottom, full colour in the middle, a hot specular
        // band near the top, a thin refraction line along the bottom and a slightly darker top lip
        const int w = 4, h = 64;
        var tex = NewTex(w, h);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float b = Mathf.Lerp(0.42f, 0.95f, Mathf.SmoothStep(0f, 0.72f, v));
            b += 0.6f * Mathf.Exp(-Mathf.Pow((v - 0.8f) / 0.055f, 2));      // specular band
            b += 0.2f * Mathf.Exp(-Mathf.Pow((v - 0.1f) / 0.045f, 2));      // refraction along the bottom
            if (v > 0.93f) b *= 0.82f;                                        // top lip
            float white = Mathf.Clamp01((b - 1f) * 1.6f);                    // past full colour the band goes white
            b = Mathf.Min(1f, b);
            for (int x = 0; x < w; x++) px[y * w + x] = new Color(b, b, b, 1) * (1f - white) + new Color(1, 1, 1, 1) * white;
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

    // ── Glass health bars ───────────────────────────────────────────────────
    static Sprite barTrack, barGloss, barRim;
    static Texture2D tickTex;
    const float BarCut = 5f;
    public const int BarRimPad = 6;

    /// <summary>Dark glass tube the fill sits in (sliced): inner shadow under the top edge, lighter bottom.</summary>
    public static Sprite BarTrack => barTrack != null ? barTrack : (barTrack = BarShape(48, 24, 0, (v, d) =>
    {
        float inside = -d;
        float b = Mathf.Lerp(0.55f, 1f, 1f - v);                                        // darker toward the top
        b *= 1f - 0.45f * Mathf.Clamp01(1f - inside / 4f) * (v > 0.5f ? 1f : 0.2f);      // inner shadow under the lip
        b += 0.5f * Mathf.Clamp01(1.4f - Mathf.Abs(inside - 1.2f)) * (v < 0.5f ? 1f : 0f); // lit bottom bevel
        return new Color(b, b, b, Edge(d));
    }));

    /// <summary>White gloss over a bar (sliced): highlight on the upper half, hairline under the top edge.</summary>
    public static Sprite BarGloss => barGloss != null ? barGloss : (barGloss = BarShape(48, 24, 0, (v, d) =>
    {
        if (d > 0.5f) return Color.clear;
        float inside = -d;
        float a = v > 0.5f ? Mathf.Lerp(0.04f, 0.3f, Mathf.SmoothStep(0.5f, 0.95f, v)) : 0f;
        a = Mathf.Max(a, 0.55f * Mathf.Clamp01(1.3f - Mathf.Abs(inside - 2.2f)) * (v > 0.5f ? 1f : 0.25f));
        return new Color(1, 1, 1, a * Edge(d));
    }));

    /// <summary>Neon outline around a bar (sliced; its rect sits BarRimPad px outside the bar).</summary>
    public static Sprite BarRim => barRim != null ? barRim : (barRim = BarShape(48, 24, BarRimPad, (v, d) =>
    {
        float line = Mathf.Clamp01(1.25f - Mathf.Abs(d + 0.8f) * 0.9f);
        float bloom = d > 0 ? 0.45f * Mathf.Exp(-d / 2.2f) : 0f;
        return new Color(1, 1, 1, Mathf.Clamp01(Mathf.Max(line, bloom)));
    }));

    /// <summary>Segment ticks: a dark line at the left of each tile (repeat it with RawImage.uvRect).</summary>
    public static Texture2D TickTexture
    {
        get
        {
            if (tickTex != null) return tickTex;
            tickTex = new Texture2D(8, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, name = "BarTicks" };
            var px = new Color[16];
            for (int y = 0; y < 2; y++) for (int x = 0; x < 8; x++) px[y * 8 + x] = x == 0 ? new Color(0.01f, 0.02f, 0.05f, 0.8f) : Color.clear;
            tickTex.SetPixels(px); tickTex.Apply(false, true);
            tickTex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return tickTex;
        }
    }

    delegate Color BarShade(float v, float d);

    static Sprite BarShape(int w, int h, int pad, BarShade shade)
    {
        int W = w + pad * 2, H = h + pad * 2;
        var tex = NewTex(W, H);
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float d = ChamferDist(x + 0.5f - W * 0.5f, y + 0.5f - H * 0.5f, w * 0.5f, h * 0.5f, BarCut, BarCut);
                px[y * W + x] = shade(Mathf.Clamp01((y + 0.5f - pad) / h), d);
            }
        int b = pad + 9;
        return Finish(tex, px, new Vector4(b, b, b, b));
    }

    /// <summary>
    /// Turns a horizontal fill Image (child of its track) into a glass tube: track sprite, liquid fill, optional
    /// damage trail and segment ticks, gloss on top, neon rim around. <paramref name="cornerScale"/> shrinks the
    /// cut corners for tiny bars (minions). Returns the dressing so callers can recolour the rim.
    /// </summary>
    public static GlassBarParts DressBar(Image fill, Color accent, bool trail, System.Func<float> tickMax = null, float tickEvery = 250f, float cornerScale = 1f, float inset = 2f)
    {
        var parts = new GlassBarParts { fill = fill };
        if (fill == null) return parts;
        var track = fill.transform.parent != null ? fill.transform.parent.GetComponent<Image>() : null;
        var trackRt = (RectTransform)fill.transform.parent;
        float mult = 1f / Mathf.Max(0.2f, cornerScale);

        if (track != null)
        {
            track.sprite = BarTrack; track.type = Image.Type.Sliced; track.pixelsPerUnitMultiplier = mult;
            track.color = new Color(0.015f, 0.025f, 0.06f, 0.92f);
            parts.track = track;
        }
        var frt = fill.rectTransform;
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(inset, inset); frt.offsetMax = new Vector2(-inset, -inset);
        fill.sprite = BarFill; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;

        if (trail && trackRt != null)
        {
            var tr = Layer("Trail", trackRt, Vector2.zero);
            tr.offsetMin = frt.offsetMin; tr.offsetMax = frt.offsetMax;
            tr.SetSiblingIndex(fill.transform.GetSiblingIndex());           // just under the fill
            var ti = tr.gameObject.AddComponent<Image>();
            ti.sprite = BarFill; ti.type = Image.Type.Filled; ti.fillMethod = Image.FillMethod.Horizontal;
            ti.fillOrigin = (int)Image.OriginHorizontal.Left; ti.raycastTarget = false;
            ti.color = new Color(1f, 0.93f, 0.72f, 0.95f);
            var bt = tr.gameObject.AddComponent<BarTrail>(); bt.main = fill; bt.trail = ti;
            parts.trail = ti;
        }
        if (tickMax != null && trackRt != null)
        {
            var tk = Layer("Ticks", trackRt, Vector2.zero);
            tk.offsetMin = frt.offsetMin; tk.offsetMax = frt.offsetMax;
            var ri = tk.gameObject.AddComponent<RawImage>();
            ri.texture = TickTexture; ri.raycastTarget = false;
            var tc = tk.gameObject.AddComponent<BarTicks>(); tc.image = ri; tc.max = tickMax; tc.every = tickEvery;
            parts.ticks = ri;
        }
        if (trackRt != null)
        {
            var gl = Layer("Gloss", trackRt, Vector2.zero);
            var gi = gl.gameObject.AddComponent<Image>();
            gi.sprite = BarGloss; gi.type = Image.Type.Sliced; gi.pixelsPerUnitMultiplier = mult; gi.raycastTarget = false;
            gi.color = Color.white;
            var rim = Layer("Rim", trackRt, new Vector2(BarRimPad * 2 / mult, BarRimPad * 2 / mult));
            var ri = rim.gameObject.AddComponent<Image>();
            ri.sprite = BarRim; ri.type = Image.Type.Sliced; ri.pixelsPerUnitMultiplier = mult; ri.raycastTarget = false;
            ri.color = new Color(accent.r, accent.g, accent.b, 0.85f);
            parts.gloss = gi; parts.rim = ri;
        }
        fill.color = accent;
        if (trackRt != null)                                                 // labels stay readable above the gloss
            foreach (var t in trackRt.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.transform.parent == trackRt) t.transform.SetAsLastSibling();
                else if (t.transform.parent != null && t.transform.parent.parent == trackRt) t.transform.parent.SetAsLastSibling();
            }
        return parts;
    }

    static RectTransform Layer(string name, RectTransform parent, Vector2 grow) => NewChild(name, parent, grow);

    // ── Kayla's UI kit (Resources/UI/Kit, imported as sprites by the setup) ──
    static readonly Dictionary<string, Sprite> kit = new Dictionary<string, Sprite>();

    /// <summary>A kit sprite by name (Slant, Round, RoundRing, ProfileFrame, Ribbon, Danger, Icon_cart ...). Null if missing.</summary>
    public static Sprite Kit(string name)
    {
        if (kit.TryGetValue(name, out var s) && s != null) return s;
        s = Resources.Load<Sprite>("UI/Kit/" + name);
        if (s == null)
        {
            var t = Resources.Load<Texture2D>("UI/Kit/" + name);
            if (t != null) s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }
        kit[name] = s;
        return s;
    }

    /// <summary>
    /// The kit's slanted button (cut top-left, raked right end, bright left fading right), tinted.
    /// Keeps the rake angle at any height. Returns the body Image (the Button's target graphic).
    /// </summary>
    public static Image SlantButton(RectTransform rt, Color accent, bool strong = false)
    {
        var s = Kit("Slant");
        var img = rt.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        if (s == null) { Glassify(img, accent); return img; }
        foreach (Transform ch in rt)                                       // drop an earlier glass/rim dressing
            if (ch.name == "Sheen" || ch.name == "Rim") ch.gameObject.SetActive(false);
        var gm = img.GetComponent<GlassMark>(); if (gm != null) Object.Destroy(gm);
        img.sprite = s; img.type = Image.Type.Sliced;
        float h = rt.rect.height > 1f ? rt.rect.height : rt.sizeDelta.y;
        img.pixelsPerUnitMultiplier = s.rect.height / Mathf.Max(20f, h);      // left/right ends scale with the height
        var c = strong ? Color.Lerp(accent, Color.white, 0.12f) : accent;
        img.color = new Color(c.r, c.g, c.b, 1f);
        // a little extra in the same colour so it reads as lit glass
        var sheen = NewChild("SlantSheen", rt, Vector2.zero);
        sheen.SetSiblingIndex(0);
        var si = sheen.gameObject.AddComponent<Image>();
        si.sprite = s; si.type = Image.Type.Sliced; si.pixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier;
        si.color = new Color(1, 1, 1, strong ? 0.10f : 0.05f); si.raycastTarget = false;
        return img;
    }

    /// <summary>The kit's round glow button with a white icon: deep fill, bright ring, tinted.</summary>
    public static Image RoundIconButton(RectTransform rt, string icon, Color accent, float iconScale = 0.46f)
    {
        var fill = Kit("Round"); var ring = Kit("RoundRing"); var ic = Kit("Icon_" + icon);
        var img = rt.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        if (fill == null) { img.sprite = Orb; img.color = new Color(accent.r * 0.3f, accent.g * 0.3f, accent.b * 0.35f, 0.95f); }
        else { img.sprite = fill; img.color = new Color(accent.r * 0.42f + 0.02f, accent.g * 0.42f + 0.02f, accent.b * 0.48f + 0.04f, 1f); }
        img.preserveAspect = true;
        if (ring != null)
        {
            var r = NewChild("Ring", rt, Vector2.zero);
            var ri = r.gameObject.AddComponent<Image>(); ri.sprite = ring; ri.color = accent; ri.raycastTarget = false; ri.preserveAspect = true;
        }
        var g = NewChild("Gloss", rt, Vector2.zero);
        g.anchorMin = new Vector2(0.18f, 0.18f); g.anchorMax = new Vector2(0.82f, 0.82f);
        var gi = g.gameObject.AddComponent<Image>(); gi.sprite = OrbSheen; gi.color = new Color(1, 1, 1, 0.75f); gi.raycastTarget = false;
        if (ic != null)
        {
            var i = NewChild("Icon", rt, Vector2.zero);
            float m = (1f - iconScale) * 0.5f;
            i.anchorMin = new Vector2(m, m); i.anchorMax = new Vector2(1f - m, 1f - m);
            var ii = i.gameObject.AddComponent<Image>(); ii.sprite = ic; ii.preserveAspect = true; ii.raycastTarget = false;
            ii.color = Color.white;
        }
        return img;
    }

    /// <summary>The kit's glowing ribbon (toasts, banners) behind a label: fades out at both ends.</summary>
    public static Image Ribbon(RectTransform behind, Color accent, float alpha = 0.92f)
    {
        var s = Kit("Ribbon");
        if (s == null || behind == null) return null;
        var rt = NewChild("Ribbon", behind, new Vector2(80, 34));
        rt.SetAsFirstSibling();
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = s; img.type = Image.Type.Sliced; img.raycastTarget = false;
        img.pixelsPerUnitMultiplier = s.rect.height / Mathf.Max(30f, (behind.rect.height > 1f ? behind.rect.height : behind.sizeDelta.y) + 34f);
        img.color = new Color(accent.r, accent.g, accent.b, alpha);
        return img;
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
            if (img.GetComponent<GlassMark>() != null) continue;
            img.gameObject.AddComponent<GlassMark>();
            var track = img.transform.parent != null ? img.transform.parent.GetComponent<Image>() : null;
            if (track == null || track.GetComponent<GlassMark>() != null) { img.sprite = BarFill; continue; }
            track.gameObject.AddComponent<GlassMark>();
            DressBar(img, img.color, true);                           // glass tube with a damage trail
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

/// <summary>What DressBar built, so callers can recolour or hide parts.</summary>
public class GlassBarParts
{
    public Image track, fill, trail, gloss, rim;
    public RawImage ticks;
}

/// <summary>The pale "damage taken" sliver behind a bar's fill: holds for a beat, then drains to the new value.</summary>
public class BarTrail : MonoBehaviour
{
    public Image main, trail;
    float shown = -1f, lastMain = -1f, holdUntil;

    void LateUpdate()
    {
        if (main == null || trail == null) return;
        float m = main.fillAmount;
        if (shown < 0f) { shown = lastMain = m; }
        if (m < lastMain - 0.0005f) holdUntil = Time.unscaledTime + 0.4f;     // just got hit: hold the old value
        lastMain = m;
        if (m >= shown) shown = m;                                             // heals jump straight up
        else if (Time.unscaledTime > holdUntil) shown = Mathf.MoveTowards(shown, m, Time.unscaledDeltaTime * Mathf.Max(0.35f, (shown - m) * 3f));
        trail.fillAmount = shown;
        trail.enabled = shown > m + 0.001f;
    }
}

/// <summary>Segment lines every <see cref="every"/> max HP, like the bars in other MOBAs: you can read 250s at a glance.</summary>
public class BarTicks : MonoBehaviour
{
    public RawImage image;
    public System.Func<float> max;
    public float every = 250f;
    float lastMax = -1f;

    void LateUpdate()
    {
        if (image == null || max == null) return;
        float m;
        try { m = max(); } catch { return; }
        if (Mathf.Approximately(m, lastMax)) return;
        lastMax = m;
        // every <= 0: pick a step that gives 4-12 segments (250 / 500 / 1000 HP), like other MOBAs scale their ticks
        float step = every > 0f ? every : (m <= 2500f ? 250f : m <= 6000f ? 500f : 1000f);
        float n = m / Mathf.Max(1f, step);
        image.enabled = n > 1.05f && n < 60f;
        image.uvRect = new Rect(0f, 0f, n, 1f);
    }
}

