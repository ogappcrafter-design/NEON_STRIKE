// Assets/NeonStrike/Scripts/UI/HeroGridLayout.cs
// We Who Remain — lays out the hero select cards as an even, centred grid.
//
// Picks the column count that makes the cards as big as possible while every hero still fits on
// screen (no scrolling), keeps each portrait at its 3:4 shape, centres a short last row, and never
// lets cards grow past maxArtHeight. With so many heroes that cards would get smaller than
// minArtHeight, it switches to a scrolling grid instead. Re-runs whenever the screen size changes.

using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class HeroGridLayout : MonoBehaviour
{
    public float artAspect    = 0.75f;   // portrait width / height
    public float nameHeight   = 40f;     // name strip under each portrait
    public float spacing      = 14f;
    public float padding      = 16f;
    public float minArtHeight = 200f;
    public float maxArtHeight = 260f;   // about 5 across on a phone: big enough to read the details, no bigger
    public ScrollRect scroll;

    RectTransform content, viewport;
    Vector2 lastSize;
    int lastCount = -1;

    void Awake()
    {
        content  = (RectTransform)transform;
        viewport = content.parent as RectTransform;
    }

    void LateUpdate()
    {
        if (viewport == null) return;
        Vector2 size = viewport.rect.size;
        int count = ActiveChildren();
        if (size.x < 1f || size.y < 1f) return;
        if (count == lastCount && (size - lastSize).sqrMagnitude < 0.25f) return;
        lastSize = size; lastCount = count;
        Layout(size, count);
    }

    /// <summary>Lay out again on the next frame (call after adding or removing cards).</summary>
    public void Refresh() { lastCount = -1; }

    int ActiveChildren()
    {
        int n = 0;
        for (int i = 0; i < content.childCount; i++) if (content.GetChild(i).gameObject.activeSelf) n++;
        return n;
    }

    void Layout(Vector2 view, int n)
    {
        if (n == 0) return;
        float W = view.x, H = view.y;

        // Biggest art height that fits all n cards without scrolling
        int cols = 1; float artH = 0f;
        for (int c = 1; c <= n; c++)
        {
            int r = Mathf.CeilToInt(n / (float)c);
            float byWidth  = (W - 2f * padding - (c - 1) * spacing) / c / artAspect;
            float byHeight = (H - 2f * padding - (r - 1) * spacing) / r - nameHeight;
            float h = Mathf.Min(byWidth, byHeight, maxArtHeight);
            if (h > artH + 0.5f) { artH = h; cols = c; }
        }

        // Too many heroes to fit at a readable size: fixed-size cards and scroll
        bool scrolling = artH < minArtHeight;
        if (scrolling)
        {
            float cardW0 = minArtHeight * artAspect;
            cols = Mathf.Max(1, Mathf.FloorToInt((W - 2f * padding + spacing) / (cardW0 + spacing)));
            float w = (W - 2f * padding - (cols - 1) * spacing) / cols;
            artH = Mathf.Min(w / artAspect, maxArtHeight);
        }

        int rows = Mathf.CeilToInt(n / (float)cols);
        float cardW = artH * artAspect, cardH = artH + nameHeight;
        float gridH = rows * cardH + (rows - 1) * spacing + 2f * padding;
        float top = scrolling ? padding : Mathf.Max(padding, (H - gridH) / 2f + padding);

        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = new Vector2(0, Mathf.Max(H, gridH));
        content.anchoredPosition = new Vector2(0, scrolling ? content.anchoredPosition.y : 0);
        if (scroll != null) scroll.vertical = scrolling;

        int i = 0;
        for (int k = 0; k < content.childCount; k++)
        {
            var child = content.GetChild(k) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;
            int row = i / cols, col = i % cols;
            int inRow = Mathf.Min(cols, n - row * cols);                       // short last row is centred
            float rowW = inRow * cardW + (inRow - 1) * spacing;
            float x = (W - rowW) / 2f + col * (cardW + spacing);
            float y = top + row * (cardH + spacing);

            child.anchorMin = child.anchorMax = new Vector2(0, 1);
            child.pivot = new Vector2(0, 1);
            child.sizeDelta = new Vector2(cardW, cardH);
            child.anchoredPosition = new Vector2(x, -y);
            i++;
        }
    }
}
