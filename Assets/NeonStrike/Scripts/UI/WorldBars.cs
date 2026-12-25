// Assets/NeonStrike/Scripts/UI/WorldBars.cs
// We Who Remain — health bars over every hero, minion, tower, nexus and jungle camp.
//
// One screen-space canvas draws them all (cheap on phones). Each unit registers itself when it spawns
// (BaseHero, Minion, StructuralNode, NexusCore, JungleCamp). Colours read at a glance:
//   you = neon green · your team = cyan · enemies = red · jungle monsters = gold
//   a tower or nexus that can't be damaged yet = grey.
// Heroes also show their level. Bars hide for the dead and anything off screen.

using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public static class WorldBars
{
    public enum Style { Hero, Minion, Structure, Nexus, Monster, Boss }

    class Entry
    {
        public Transform anchor;
        public Style style;
        public Func<float> hp, max;
        public Func<NeonTeam> team;
        public Func<bool> visible, isProtected, isLocal;
        public Func<int> level;
        public Func<float> mp, mpMax;
        public float height = -1f;
        public RectTransform root;
        public Image fill, back, manaFill;
        public GlassBarParts parts;
        public Image badgeRim;
        public TMP_Text levelText;
        public Color lastColor = Color.clear;
    }

    static readonly List<Entry> entries = new List<Entry>();
    static Runner runner;
    static Sprite white;

    // ─────────────────────────────────────────────────────────────────────────
    //  REGISTRATION
    // ─────────────────────────────────────────────────────────────────────────

    public static void TrackHero(BaseHero h)
    {
        if (h == null) return;
        Track(h.transform, Style.Hero, () => h.currentHP.Value, () => h.maxHP.Value, () => h.Team,
              () => h.IsSpawned && !h.IsDead, null, () => h.level.Value, () => h.IsOwner && !h.isBot);
        foreach (var e in entries)
            if (e.anchor == h.transform) { e.mp = () => h.currentMP.Value; e.mpMax = () => h.maxMP.Value; }
    }

    public static void Track(Transform anchor, Style style, Func<float> hp, Func<float> max, Func<NeonTeam> team,
                             Func<bool> visible, Func<bool> isProtected = null, Func<int> level = null, Func<bool> isLocal = null)
    {
        if (anchor == null) return;
        foreach (var e in entries) if (e.anchor == anchor) return;          // already tracked
        entries.Add(new Entry { anchor = anchor, style = style, hp = hp, max = max, team = team,
                                visible = visible, isProtected = isProtected, level = level, isLocal = isLocal });
        EnsureRunner();
    }

    static void EnsureRunner()
    {
        if (runner != null) return;
        var go = new GameObject("World Health Bars", typeof(RectTransform));
        UnityEngine.Object.DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;                                  // under the HUD
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        runner = go.AddComponent<Runner>();
        runner.canvasRt = go.GetComponent<RectTransform>();
    }

    public static Sprite WhiteSprite()
    {
        if (white != null) return white;
        var t = new Texture2D(4, 4); var px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        t.SetPixels(px); t.Apply();
        white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        return white;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DRAWING
    // ─────────────────────────────────────────────────────────────────────────

    static readonly Color You     = new Color(0.22f, 1f, 0.08f);
    static readonly Color Ally    = new Color(0f, 0.78f, 1f);
    static readonly Color Enemy   = new Color(1f, 0.2f, 0.22f);
    static readonly Color Neutral = new Color(1f, 0.78f, 0.1f);
    static readonly Color Shield  = new Color(0.55f, 0.58f, 0.66f);

    static Vector2 Size(Style s)
    {
        switch (s)
        {
            case Style.Hero:      return new Vector2(150, 19);
            case Style.Minion:    return new Vector2(66, 10);
            case Style.Structure: return new Vector2(172, 16);
            case Style.Nexus:     return new Vector2(264, 21);
            case Style.Boss:      return new Vector2(230, 20);
            default:              return new Vector2(120, 14);
        }
    }

    /// <summary>
    /// A glass tube (NeonStyle.DressBar): dark glass track, liquid fill with a specular band, a pale damage trail
    /// that holds then drains, segment ticks every 250 HP on heroes and bosses, gloss, and a rim in the bar's colour.
    /// Heroes also get a level badge on the left and a thin mana tube underneath.
    /// </summary>
    static void Build(Entry e, RectTransform parent)
    {
        var size = Size(e.style);
        var go = new GameObject("Bar " + e.anchor.name, typeof(RectTransform));
        e.root = go.GetComponent<RectTransform>();
        e.root.SetParent(parent, false);
        e.root.sizeDelta = size;

        bool small = e.style == Style.Minion;
        bool ticks = e.style == Style.Hero || e.style == Style.Boss || e.style == Style.Nexus;
        e.back = go.AddComponent<Image>(); e.back.raycastTarget = false;
        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.GetComponent<RectTransform>().SetParent(e.root, false);
        e.fill = fillGo.AddComponent<Image>(); e.fill.raycastTarget = false;
        var max = e.max;
        e.parts = NeonStyle.DressBar(e.fill, Ally, !small, ticks ? (Func<float>)(() => SafeMax(max)) : null,
                                     e.style == Style.Nexus ? 1000f : 0f, small ? 0.55f : 1f, small ? 1.5f : 2f);

        if (e.style == Style.Hero && e.mp == null && e.anchor != null)
        {
            var h = e.anchor.GetComponent<BaseHero>();
            if (h != null) { e.mp = () => h.currentMP.Value; e.mpMax = () => h.maxMP.Value; }
        }
        if (e.style == Style.Hero)
        {
            // Mana: a thin blue tube tucked under the health bar
            var mt = new GameObject("Mana", typeof(RectTransform)).GetComponent<RectTransform>();
            mt.SetParent(e.root, false);
            mt.anchorMin = new Vector2(0, 0); mt.anchorMax = new Vector2(1, 0); mt.pivot = new Vector2(0.5f, 1f);
            mt.anchoredPosition = new Vector2(0, -2); mt.sizeDelta = new Vector2(0, 8);
            var mtrack = mt.gameObject.AddComponent<Image>(); mtrack.raycastTarget = false;
            var mf = new GameObject("Fill", typeof(RectTransform));
            mf.GetComponent<RectTransform>().SetParent(mt, false);
            e.manaFill = mf.AddComponent<Image>(); e.manaFill.raycastTarget = false;
            var mparts = NeonStyle.DressBar(e.manaFill, new Color(0.35f, 0.65f, 1f), false, null, 250f, 0.45f, 1.5f);
            if (mparts.rim != null) mparts.rim.color = new Color(0.4f, 0.7f, 1f, 0.55f);
        }

        if (e.style == Style.Hero && e.level != null)
        {
            // Level: a small glass plate with the kit's cut corners, rimmed in the bar's colour
            var lvGo = new GameObject("Level", typeof(RectTransform));
            var lrt = lvGo.GetComponent<RectTransform>();
            lrt.SetParent(e.root, false);
            lrt.anchorMin = lrt.anchorMax = new Vector2(0, 0.5f);
            lrt.pivot = new Vector2(1, 0.5f);
            lrt.sizeDelta = new Vector2(30, 30); lrt.anchoredPosition = new Vector2(-4, -3);
            var lbg = lvGo.AddComponent<Image>(); lbg.color = new Color(0.02f, 0.03f, 0.08f, 0.95f); lbg.raycastTarget = false;
            NeonStyle.Glassify(lbg, Ally);
            e.badgeRim = NeonStyle.AddRim(lrt, Ally, 1.5f);
            NeonStyle.MatchCorners(lbg, e.badgeRim.pixelsPerUnitMultiplier);
            var tGo = new GameObject("Text", typeof(RectTransform));
            var trt = tGo.GetComponent<RectTransform>();
            trt.SetParent(lrt, false); trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            e.levelText = tGo.AddComponent<TextMeshProUGUI>();
            e.levelText.fontSize = 17; e.levelText.fontStyle = FontStyles.Bold; e.levelText.alignment = TextAlignmentOptions.Center;
            e.levelText.color = Color.white; e.levelText.raycastTarget = false; e.levelText.enableWordWrapping = false;
            e.levelText.outlineWidth = 0.22f; e.levelText.outlineColor = new Color32(0, 0, 0, 255);
        }
    }

    static float SafeMax(Func<float> f) { try { return f != null ? f() : 1f; } catch { return 1f; } }

    /// <summary>Height above the unit's pivot: just over the top of its model.</summary>
    static float MeasureHeight(Entry e)
    {
        float top = float.MinValue;
        foreach (var r in e.anchor.GetComponentsInChildren<Renderer>())
            if (r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)) top = Mathf.Max(top, r.bounds.max.y);
        float fallback = e.style == Style.Hero ? 2.2f : e.style == Style.Minion ? 0.9f : e.style == Style.Nexus ? 4f : e.style == Style.Structure ? 3f : 1.6f;
        if (top == float.MinValue) return fallback;
        // Capped: a hero's wings, a skinned mesh's loose bounds or an aim indicator can make the model measure far taller
        // than it looks, which floated Cathedral's bar a third of the screen above her
        float cap = e.style == Style.Hero ? 3.0f : e.style == Style.Minion ? 1.6f : e.style == Style.Monster ? 3.5f
                  : e.style == Style.Boss ? 6f : e.style == Style.Nexus ? 7f : 5f;
        return Mathf.Min(cap, Mathf.Max(0.6f, top - e.anchor.position.y)) + (e.style == Style.Minion ? 0.25f : 0.45f);
    }

    static NeonTeam LocalTeam()
    {
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        var h = po != null ? po.GetComponent<BaseHero>() : null;
        return h != null ? h.Team : NeonTeam.None;
    }

    class Runner : MonoBehaviour
    {
        public RectTransform canvasRt;
        Canvas canvas;

        void LateUpdate()
        {
            Camera cam = Camera.main;
            NeonTeam mine = LocalTeam();
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.anchor == null)
                {
                    if (e.root != null) Destroy(e.root.gameObject);
                    entries.RemoveAt(i);
                    continue;
                }
                if (e.root == null) Build(e, canvasRt);

                bool show = cam != null && SafeBool(e.visible, false);
                Vector3 screen = Vector3.zero;
                if (show)
                {
                    if (e.height < 0f) e.height = MeasureHeight(e);
                    screen = cam.WorldToScreenPoint(e.anchor.position + Vector3.up * e.height);
                    show = screen.z > 0f && screen.x > -200f && screen.x < cam.pixelWidth + 200f && screen.y > -100f && screen.y < cam.pixelHeight + 100f;
                }
                if (e.root.gameObject.activeSelf != show) e.root.gameObject.SetActive(show);
                if (!show) continue;

                if (canvas == null) canvas = canvasRt.GetComponent<Canvas>();
                var uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, uiCam, out Vector2 local);
                e.root.anchoredPosition = local;

                float max = Mathf.Max(1f, SafeFloat(e.max, 1f));
                e.fill.fillAmount = Mathf.Clamp01(SafeFloat(e.hp, 0f) / max);
                if (e.manaFill != null) e.manaFill.fillAmount = Mathf.Clamp01(SafeFloat(e.mp, 0f) / Mathf.Max(1f, SafeFloat(e.mpMax, 1f)));

                NeonTeam team = SafeTeam(e.team);
                bool prot = SafeBool(e.isProtected, false);
                Color c = prot ? Shield
                        : SafeBool(e.isLocal, false) ? You
                        : team == NeonTeam.None ? Neutral
                        : (mine != NeonTeam.None && team == mine) ? Ally : Enemy;
                if (c != e.lastColor)
                {
                    e.lastColor = c;
                    e.fill.color = c;
                    if (e.parts != null && e.parts.rim != null) e.parts.rim.color = new Color(c.r * 0.9f + 0.1f, c.g * 0.9f + 0.1f, c.b * 0.9f + 0.1f, 0.9f);
                    if (e.badgeRim != null) e.badgeRim.color = c;
                }
                if (e.levelText != null && e.level != null) e.levelText.text = SafeInt(e.level).ToString();
            }
        }

        // A unit can be mid-despawn for a frame; never let one bar break the rest
        static bool SafeBool(Func<bool> f, bool d) { try { return f != null ? f() : d; } catch { return d; } }
        static float SafeFloat(Func<float> f, float d) { try { return f != null ? f() : d; } catch { return d; } }
        static int SafeInt(Func<int> f) { try { return f != null ? f() : 0; } catch { return 0; } }
        static NeonTeam SafeTeam(Func<NeonTeam> f) { try { return f != null ? f() : NeonTeam.None; } catch { return NeonTeam.None; } }
    }
}
