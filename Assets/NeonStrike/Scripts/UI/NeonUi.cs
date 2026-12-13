// Assets/NeonStrike/Scripts/UI/NeonUi.cs
// Neon Strike — tiny builder for code-made panels (match menu, votes, warnings), so they all
// look like the rest of the game: glass slabs, neon rims, word-art titles, press bounce and zaps.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class NeonUi
{
    public static readonly Color Cyan  = new Color(0f, 0.94f, 1f);
    public static readonly Color Pink  = new Color(1f, 0.18f, 0.47f);
    public static readonly Color Acid  = new Color(0.45f, 1f, 0.25f);
    public static readonly Color Amber = new Color(1f, 0.72f, 0.2f);
    public static readonly Color Ink   = new Color(0.02f, 0.03f, 0.05f, 1f);

    /// <summary>A screen-space canvas of its own, scaled like the HUD (1920x1080 reference).</summary>
    public static RectTransform Canvas(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var canvas = go.AddComponent<UnityEngine.Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return go.GetComponent<RectTransform>();
    }

    public static RectTransform Rect(string name, RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Fill(string name, RectTransform parent) => Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

    public static Image Img(RectTransform rt, Color c, bool raycast = true)
    {
        var i = rt.gameObject.AddComponent<Image>();
        i.sprite = WorldBars.WhiteSprite(); i.color = c; i.raycastTarget = raycast;
        return i;
    }

    /// <summary>Coloured glass slab with a neon rim.</summary>
    public static Image Glass(RectTransform rt, Color accent, float alpha = 0.92f, float rim = 2f)
    {
        var i = Img(rt, new Color(accent.r * 0.12f, accent.g * 0.12f, accent.b * 0.14f, alpha));
        NeonStyle.Glassify(i, accent);
        if (rim > 0f) NeonStyle.AddRim(rt, accent, rim);
        return i;
    }

    /// <summary>Text. 42+ becomes glowing word art (title face); smaller is the crisp tech face.</summary>
    public static TMP_Text Label(RectTransform parent, string s, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var rt = Fill("Text", parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = s; t.fontSize = size; t.color = c; t.fontStyle = FontStyles.Bold;
        t.alignment = align; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMin = size * 0.45f; t.fontSizeMax = size;
        NeonStyle.StyleText(t);
        return t;
    }

    /// <summary>Glass button: label, press bounce, neon zap and a click.</summary>
    public static UnityEngine.UI.Button Button(RectTransform rt, string text, float size, Color accent, Action onClick, bool solid = false)
    {
        Image body = solid ? Img(rt, accent) : Img(rt, new Color(accent.r * 0.14f, accent.g * 0.14f, accent.b * 0.16f, 0.94f));
        NeonStyle.Glassify(body, accent);
        NeonStyle.AddRim(rt, Color.Lerp(accent, Color.white, 0.35f), solid ? 3f : 2f);
        var label = Label(rt, text, size, solid ? Ink : Color.Lerp(accent, Color.white, 0.55f));
        label.characterSpacing = 6;
        var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = body;
        rt.gameObject.AddComponent<PressScale>();
        b.onClick.AddListener(() =>
        {
            NeonZap.Fire(rt, accent, 0.7f);
            Sfx.UI("shield_up", 0.35f, 1.3f);
            onClick?.Invoke();
        });
        return b;
    }

    public static void SetLabel(Component button, string text)
    {
        var t = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        if (t != null) t.text = text;
    }
}

/// <summary>Press and hold to confirm: a bar fills over <see cref="seconds"/>; let go early and it drains.</summary>
public class HoldToConfirm : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float seconds = 2f;
    public Image fill;
    public Action onConfirmed;
    float progress;
    bool held, done;

    public void OnPointerDown(PointerEventData e) { if (!done) held = true; }
    public void OnPointerUp(PointerEventData e) => held = false;
    public void OnPointerExit(PointerEventData e) => held = false;

    void OnDisable() { held = false; progress = 0f; done = false; if (fill != null) fill.fillAmount = 0f; }

    void Update()
    {
        if (done) return;
        progress = Mathf.Clamp01(progress + (held ? 1f : -2f) * Time.unscaledDeltaTime / Mathf.Max(0.1f, seconds));
        if (fill != null) fill.fillAmount = progress;
        if (progress >= 1f)
        {
            done = true; held = false;
            NeonZap.Fire((RectTransform)transform, NeonUi.Pink, 1f);
            onConfirmed?.Invoke();
        }
    }
}
