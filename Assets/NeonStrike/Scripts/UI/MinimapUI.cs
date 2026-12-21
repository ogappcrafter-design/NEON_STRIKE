using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// League-style minimap, top-right of the HUD. The map painting itself is the
/// background; on top: towers, nexuses, jungle camps, minions, champion portraits
/// (allies cyan, enemies red, you gold) and the box your camera is looking at.
/// Hold and drag a finger on it to peek the camera anywhere; let go to snap back.
/// </summary>
public class MinimapUI : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    const float WorldHalf = 60f;        // the painted map covers x,z in [-60, 60]
    const float Size = 340f;

    static readonly Color Ally   = new Color(0.1f, 0.85f, 1f);
    static readonly Color Enemy  = new Color(1f, 0.22f, 0.3f);
    static readonly Color You    = new Color(1f, 0.85f, 0.25f);
    static readonly Color Camp   = new Color(1f, 0.78f, 0.2f);

    RectTransform map, icons;
    readonly Dictionary<Object, RectTransform> iconFor = new Dictionary<Object, RectTransform>();
    readonly List<Minion> minions = new List<Minion>();
    StructuralNode[] towers = new StructuralNode[0];
    NexusCore[] nexuses = new NexusCore[0];
    JungleCamp[] camps = new JungleCamp[0];
    readonly Image[] viewBox = new Image[4];
    float scanTimer;
    readonly HashSet<Object> seen = new HashSet<Object>();
    CameraFollow cam;

    public static MinimapUI Create(RectTransform hud)
    {
        var rt = new GameObject("Minimap", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(hud, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
        rt.anchoredPosition = new Vector2(-28 - Size / 2, -28 - Size / 2);
        rt.sizeDelta = new Vector2(Size, Size);
        var ui = rt.gameObject.AddComponent<MinimapUI>();
        ui.Build(rt);
        return ui;
    }

    void Build(RectTransform rt)
    {
        var bg = rt.gameObject.AddComponent<Image>();
        bg.color = new Color(0.02f, 0.03f, 0.07f, 0.92f);
        bg.raycastTarget = true;
        NeonStyle.Glassify(bg, Ally);

        map = Child("Map", rt, new Vector2(-14, -14));
        map.gameObject.AddComponent<RectMask2D>();
        var raw = map.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        var painting = GameObject.Find("Map Painting");
        var tex = painting != null ? painting.GetComponent<Renderer>().Real()?.sharedMaterial?.mainTexture : null;
        if (tex != null) { raw.texture = tex; raw.color = new Color(0.9f, 0.9f, 0.95f, 1f); }
        else raw.color = new Color(0.08f, 0.08f, 0.12f, 1f);
        mapRaw = raw; sharpTex = tex;

        icons = Child("Icons", map, Vector2.zero);
        iconFade = icons.gameObject.AddComponent<CanvasGroup>();
        iconFade.blocksRaycasts = false; iconFade.interactable = false;
        for (int i = 0; i < 4; i++)
        {
            var e = Child("View" + i, map, Vector2.zero);
            e.anchorMin = e.anchorMax = new Vector2(0.5f, 0.5f);
            viewBox[i] = e.gameObject.AddComponent<Image>();
            viewBox[i].color = new Color(1, 1, 1, 0.75f); viewBox[i].raycastTarget = false;
        }

        NeonStyle.AddRim(rt, new Color(Ally.r, Ally.g, Ally.b, 0.9f), 2f);
        cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        ShopManager.LocalPurchased += OnLocalPurchase;
        Rescan();
    }

    void OnDestroy()
    {
        ShopManager.LocalPurchased -= OnLocalPurchase;
        if (blurTex != null) { blurTex.Release(); Destroy(blurTex); }
    }

    // ── STRIKE Echo Chamber: the minimap stays out of focus until you die ───
    static readonly Color StrikeViolet = new Color(0.86f, 0.12f, 0.62f);
    RawImage mapRaw, noise;
    Texture sharpTex;
    RenderTexture blurTex;
    CanvasGroup iconFade;
    TextMeshProUGUI noiseLabel;
    bool strikeBlur, blurShown;

    void OnLocalPurchase(string itemId)
    {
        var item = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItem(itemId) : null;
        if (item != null && item.dose != null && item.dose.blurMinimap) strikeBlur = true;
    }

    /// <summary>The painting shrunk to a few pixels (box-filtered by halving), shown stretched: a soft smear.</summary>
    void MakeBlurTexture()
    {
        if (sharpTex == null) return;
        if (blurTex == null)
        {
            blurTex = new RenderTexture(22, 22, 0) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            blurTex.Create();
        }
        Texture src = sharpTex;
        RenderTexture tmp = null;
        int w = Mathf.Max(sharpTex.width, sharpTex.height) / 2;
        while (w >= 44)
        {
            var next = RenderTexture.GetTemporary(w, w, 0);
            next.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, next);
            if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
            tmp = next; src = next; w /= 2;
        }
        Graphics.Blit(src, blurTex);
        if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
    }

    void ShowBlur(bool on)
    {
        if (on && blurTex != null && !blurTex.IsCreated()) { blurShown = false; }   // the phone dropped the texture: rebuild
        if (on == blurShown) return;
        blurShown = on;
        if (on)
        {
            MakeBlurTexture();
            if (blurTex != null) mapRaw.texture = blurTex;
            if (noise == null) BuildNoise();
            noise.gameObject.SetActive(true);
            noiseLabel.gameObject.SetActive(true);
            iconFade.alpha = 0.55f;
        }
        else
        {
            mapRaw.texture = sharpTex;
            if (noise != null) { noise.gameObject.SetActive(false); noiseLabel.gameObject.SetActive(false); }
            iconFade.alpha = 1f;
        }
    }

    void BuildNoise()
    {
        const int N = 96;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color32[N * N];
        var rng = new System.Random(7);
        for (int i = 0; i < px.Length; i++)
        {
            int v = rng.Next(256);
            byte a = (byte)(v > 150 ? (v - 150) * 2 : 0);          // sparse bright static
            px[i] = new Color32(255, (byte)(150 + v / 4), 255, a);
        }
        tex.SetPixels32(px); tex.Apply();
        var rt = Child("STRIKE Static", map, Vector2.zero);
        noise = rt.gameObject.AddComponent<RawImage>();
        noise.texture = tex; noise.raycastTarget = false;
        noise.color = new Color(StrikeViolet.r, StrikeViolet.g, StrikeViolet.b, 0.35f);

        var lrt = Child("STRIKE Static Label", map, Vector2.zero);
        lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 0); lrt.pivot = new Vector2(0.5f, 0);
        lrt.sizeDelta = new Vector2(0, 30); lrt.anchoredPosition = new Vector2(0, 6);
        noiseLabel = lrt.gameObject.AddComponent<TextMeshProUGUI>();
        noiseLabel.text = "ECHO CHAMBER · UNTIL YOU DIE";
        noiseLabel.fontSize = 17; noiseLabel.characterSpacing = 6f; noiseLabel.fontStyle = FontStyles.Bold;
        noiseLabel.alignment = TextAlignmentOptions.Center; noiseLabel.raycastTarget = false;
        noiseLabel.color = new Color(1f, 0.55f, 0.85f, 0.8f);
        rt.SetAsLastSibling(); lrt.SetAsLastSibling();
    }

    /// <summary>While blurred: the static crawls and every icon wavers around where it really is.</summary>
    void TickBlur()
    {
        float t = Time.unscaledTime;
        noise.uvRect = new Rect(Mathf.Floor(t * 24f) * 0.37f % 1f, Mathf.Floor(t * 24f) * 0.61f % 1f, 1.6f, 1.6f);
        noise.color = new Color(StrikeViolet.r, StrikeViolet.g, StrikeViolet.b, 0.22f + 0.14f * Mathf.Abs(Mathf.Sin(t * 1.7f)));
        foreach (var kv in iconFor)
        {
            if (kv.Key == null || kv.Value == null || !kv.Value.gameObject.activeSelf) continue;
            float k = (kv.Key.GetInstanceID() & 1023) * 0.37f;
            kv.Value.anchoredPosition += new Vector2(Mathf.PerlinNoise(t * 0.9f, k) - 0.5f, Mathf.PerlinNoise(k, t * 0.9f) - 0.5f) * 18f;
        }
    }

    static RectTransform Child(string name, RectTransform parent, Vector2 sizeDelta)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = sizeDelta;
        return rt;
    }

    // ── World ↔ minimap ─────────────────────────────────────────────────────
    Vector2 ToMap(Vector3 w)
    {
        var r = map.rect;
        return new Vector2(w.x / (WorldHalf * 2f) * r.width, w.z / (WorldHalf * 2f) * r.height);
    }

    Vector3 ToWorld(Vector2 local)
    {
        var r = map.rect;
        return new Vector3(Mathf.Clamp(local.x / r.width, -0.5f, 0.5f) * WorldHalf * 2f, 0f,
                           Mathf.Clamp(local.y / r.height, -0.5f, 0.5f) * WorldHalf * 2f);
    }

    // ── Icons ───────────────────────────────────────────────────────────────
    RectTransform Dot(Object key, float size, Color c, bool diamond = false)
    {
        if (iconFor.TryGetValue(key, out var rt) && rt != null) return rt;
        rt = new GameObject("Icon", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(icons, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = diamond ? NeonStyle.GlassBody : NeonStyle.Circle;
        img.type = diamond ? Image.Type.Sliced : Image.Type.Simple;
        img.pixelsPerUnitMultiplier = 6f;
        img.color = c; img.raycastTarget = false;
        if (diamond) rt.localRotation = Quaternion.Euler(0, 0, 45);
        iconFor[key] = rt;
        return rt;
    }

    RectTransform HeroIcon(BaseHero h)
    {
        if (iconFor.TryGetValue(h, out var rt) && rt != null) return rt;
        rt = new GameObject("Hero", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(icons, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(36, 36);

        var ring = rt.gameObject.AddComponent<Image>();
        ring.sprite = NeonStyle.Circle; ring.raycastTarget = false;

        var maskRt = Child("Mask", rt, new Vector2(-6, -6));
        var maskImg = maskRt.gameObject.AddComponent<Image>();
        maskImg.sprite = NeonStyle.Circle; maskImg.raycastTarget = false;
        maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        maskImg.color = new Color(0.05f, 0.05f, 0.1f, 1f);
        var face = Child("Face", maskRt, Vector2.zero).gameObject.AddComponent<Image>();
        face.raycastTarget = false;
        var portrait = Portrait(h.heroDisplayName);
        if (portrait != null) face.sprite = portrait;
        else
        {
            face.enabled = false;
            var t = Child("Letter", maskRt, Vector2.zero).gameObject.AddComponent<TextMeshProUGUI>();
            t.text = string.IsNullOrEmpty(h.heroDisplayName) ? "?" : h.heroDisplayName.Substring(0, 1);
            t.fontSize = 22; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.fontStyle = FontStyles.Bold;
        }
        iconFor[h] = rt;
        return rt;
    }

    static readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
    /// <summary>A hero's portrait cropped square around the face (the HUD's profile frame uses it too).</summary>
    public static Sprite HeroPortrait(string heroName) => Portrait(heroName);
    static Sprite Portrait(string heroName)
    {
        string key = Norm(heroName);
        if (portraits.TryGetValue(key, out var s)) return s;
        var tex = Resources.Load<Texture2D>("Portraits/" + key);
        if (tex != null)
        {
            // Square crop that keeps the face (upper part of tall portraits)
            float side = Mathf.Min(tex.width, tex.height);
            float y = tex.height > tex.width ? (tex.height - side) * 0.85f : 0f;
            s = Sprite.Create(tex, new Rect((tex.width - side) * 0.5f, y, side, side), new Vector2(0.5f, 0.5f), 100f);
        }
        portraits[key] = s;
        return s;
    }

    static string Norm(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.ToUpperInvariant();
        int paren = s.IndexOf('('); if (paren > 0) s = s.Substring(0, paren);
        if (s.StartsWith("THE ")) s = s.Substring(4);
        var sb = new System.Text.StringBuilder();
        foreach (char c in s) if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString().ToLowerInvariant();
    }

    void Rescan()
    {
        towers = FindObjectsOfType<StructuralNode>();
        nexuses = FindObjectsOfType<NexusCore>();
        camps = FindObjectsOfType<JungleCamp>();
        minions.Clear();
        minions.AddRange(FindObjectsOfType<Minion>());

        // Forget icons for things that no longer exist (dead minions)
        var gone = new List<Object>();
        foreach (var kv in iconFor) if (kv.Key == null) { if (kv.Value != null) Destroy(kv.Value.gameObject); gone.Add(kv.Key); }
        foreach (var k in gone) iconFor.Remove(k);
    }

    void LateUpdate()
    {
        if ((scanTimer -= Time.unscaledDeltaTime) <= 0f) { scanTimer = 0.5f; Rescan(); }
        if (cam == null && Camera.main != null) cam = Camera.main.GetComponent<CameraFollow>();

        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        var me = po != null ? po.GetComponent<BaseHero>() : null;
        NeonTeam myTeam = me != null ? me.Team : NeonTeam.TheStrip;
        System.Func<NeonTeam, Color> Side = t => t == myTeam ? Ally : Enemy;

        seen.Clear();

        foreach (var t in towers)
        {
            if (t == null) continue;
            var rt = Dot(t, 13f, Side(t.owningTeam), true);
            bool up = !t.isDestroyed.Value;
            rt.gameObject.SetActive(up);
            rt.anchoredPosition = ToMap(t.transform.position);
            seen.Add(t);
        }
        foreach (var n in nexuses)
        {
            if (n == null) continue;
            var rt = Dot(n, 22f, Side(n.owningTeam), true);
            rt.gameObject.SetActive(!n.isDestroyed.Value);
            rt.anchoredPosition = ToMap(n.transform.position);
            seen.Add(n);
        }
        foreach (var c in camps)
        {
            if (c == null) continue;
            var rt = Dot(c, c.teamWideBuff ? 16f : 11f, Camp);
            rt.GetComponent<Image>().color = c.isAlive.Value ? Camp : new Color(0.4f, 0.4f, 0.45f, 0.6f);
            rt.anchoredPosition = ToMap(c.transform.position);
            seen.Add(c);
        }
        foreach (var m in minions)
        {
            if (m == null || !m.IsSpawned || !m.IsTargetAlive) continue;
            var rt = Dot(m, 6f, Side(m.TargetTeam));
            rt.GetComponent<Image>().color = Side(m.TargetTeam);
            rt.anchoredPosition = ToMap(m.transform.position);
            seen.Add(m);
        }
        foreach (var h in BaseHero.All)
        {
            if (h == null || !h.IsSpawned || h.IsDead) continue;
            var rt = HeroIcon(h);
            bool mine = h == me;
            rt.GetComponent<Image>().color = mine ? You : Side(h.Team);
            rt.sizeDelta = mine ? new Vector2(42, 42) : new Vector2(34, 34);
            rt.anchoredPosition = ToMap(h.transform.position);
            rt.SetAsLastSibling();
            if (mine) rt.SetAsLastSibling();
            seen.Add(h);
        }

        // STRIKE Echo Chamber: blurred until death
        if (strikeBlur && me != null && me.IsDead) strikeBlur = false;
        ShowBlur(strikeBlur);

        // Hide icons whose owner is gone, dead or filtered out this frame
        foreach (var kv in iconFor)
            if (kv.Value != null && !seen.Contains(kv.Key) && kv.Value.gameObject.activeSelf && !(kv.Key is StructuralNode) && !(kv.Key is NexusCore))
                kv.Value.gameObject.SetActive(false);
            else if (kv.Value != null && seen.Contains(kv.Key) && !(kv.Key is StructuralNode) && !(kv.Key is NexusCore) && !kv.Value.gameObject.activeSelf)
                kv.Value.gameObject.SetActive(true);
        if (blurShown) TickBlur();

        DrawViewBox();
    }

    void DrawViewBox()
    {
        var c = Camera.main;
        if (c == null) { foreach (var e in viewBox) e.enabled = false; return; }
        var plane = new Plane(Vector3.up, Vector3.zero);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        bool ok = true;
        foreach (var vp in new[] { new Vector3(0, 0), new Vector3(1, 0), new Vector3(0, 1), new Vector3(1, 1) })
        {
            var ray = c.ViewportPointToRay(vp);
            if (!plane.Raycast(ray, out float d) || d > 400f) { ok = false; break; }
            var p = ToMap(ray.GetPoint(d));
            min = Vector2.Min(min, p); max = Vector2.Max(max, p);
        }
        foreach (var e in viewBox) e.enabled = ok;
        if (!ok) return;
        float w = 2f;
        Set(viewBox[0], new Vector2((min.x + max.x) / 2, max.y), new Vector2(max.x - min.x, w));
        Set(viewBox[1], new Vector2((min.x + max.x) / 2, min.y), new Vector2(max.x - min.x, w));
        Set(viewBox[2], new Vector2(min.x, (min.y + max.y) / 2), new Vector2(w, max.y - min.y));
        Set(viewBox[3], new Vector2(max.x, (min.y + max.y) / 2), new Vector2(w, max.y - min.y));
    }

    static void Set(Image img, Vector2 pos, Vector2 size)
    {
        var rt = img.rectTransform;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    // ── Peek the camera by dragging on the minimap ─────────────────────────
    public void OnPointerDown(PointerEventData e) => Peek(e);
    public void OnDrag(PointerEventData e) => Peek(e);
    public void OnPointerUp(PointerEventData e) { if (cam != null) cam.SetPeek(null); }

    void Peek(PointerEventData e)
    {
        if (cam == null || map == null) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(map, e.position, e.pressEventCamera, out var local))
            cam.SetPeek(ToWorld(local - map.rect.center));
    }
}
