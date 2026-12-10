using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sits on each ability button: rank pips along the bottom (5 for Q/W/E, 3 for R),
/// a glowing + badge when you have a skill point to spend there, and a dimmed,
/// locked look until the ability is learned.
/// </summary>
public class AbilityRankUI : MonoBehaviour
{
    AbilityButton button;
    Image[] pips;
    RectTransform plus;
    Image lockShade;
    int shownRank = -1;
    bool shownPlus;

    public static void AttachAll(Transform hud)
    {
        foreach (var b in hud.GetComponentsInChildren<AbilityButton>(true))
            if (b.GetComponent<AbilityRankUI>() == null) b.gameObject.AddComponent<AbilityRankUI>().Build(b);
    }

    void Build(AbilityButton b)
    {
        button = b;
        var rt = (RectTransform)transform;
        float size = Mathf.Max(rt.sizeDelta.x, 100f);
        Color accent = b.slot == 3 ? new Color(1f, 0.84f, 0f) : NeonStyle.Cyan;

        // Locked shade over the orb
        var shade = Child("Locked", rt, Vector2.zero, new Vector2(size, size));
        lockShade = shade.gameObject.AddComponent<Image>();
        lockShade.sprite = NeonStyle.Circle; lockShade.color = new Color(0f, 0f, 0.02f, 0.62f); lockShade.raycastTarget = false;

        // Rank pips on an arc under the button
        int cap = BaseHero.RankCap(b.slot);
        pips = new Image[cap];
        for (int i = 0; i < cap; i++)
        {
            float t = cap == 1 ? 0.5f : i / (float)(cap - 1);
            float ang = Mathf.Lerp(-118f, -62f, t) * Mathf.Deg2Rad;
            var p = Child("Pip" + i, rt, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (size * 0.5f + 12f), new Vector2(15, 15));
            pips[i] = p.gameObject.AddComponent<Image>();
            pips[i].sprite = NeonStyle.Circle; pips[i].raycastTarget = false;
        }

        // + badge (spend a skill point)
        plus = Child("RankUp", rt, new Vector2(size * 0.36f, size * 0.46f), new Vector2(64, 64));
        var bg = plus.gameObject.AddComponent<Image>();
        bg.sprite = NeonStyle.Orb; bg.color = new Color(0.05f, 0.35f, 0.08f, 0.97f);
        var ring = Child("Ring", plus, Vector2.zero, new Vector2(78, 78)).gameObject.AddComponent<Image>();
        ring.sprite = NeonStyle.OrbRim; ring.color = new Color(0.4f, 1f, 0.3f); ring.raycastTarget = false;
        var gloss = Child("Gloss", plus, Vector2.zero, new Vector2(64, 64)).gameObject.AddComponent<Image>();
        gloss.sprite = NeonStyle.OrbSheen; gloss.raycastTarget = false;
        var t2 = Child("Text", plus, Vector2.zero, new Vector2(64, 64)).gameObject.AddComponent<TextMeshProUGUI>();
        t2.text = "+"; t2.fontSize = 52; t2.alignment = TextAlignmentOptions.Center; t2.color = Color.white; t2.raycastTarget = false;
        t2.fontStyle = FontStyles.Bold;
        NeonStyle.StyleText(t2, false);
        var btn = plus.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        int slot = b.slot;
        btn.onClick.AddListener(() =>
        {
            var h = Me();
            if (h == null) return;
            h.RequestRankUp(slot);
            NeonZap.Fire((RectTransform)transform, accent, 1f);
        });
        plus.gameObject.AddComponent<PressScale>();
        plus.gameObject.SetActive(false);
    }

    static RectTransform Child(string name, RectTransform parent, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static BaseHero Me()
    {
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        return po != null ? po.GetComponent<BaseHero>() : null;
    }

    void Update()
    {
        var h = Me();
        if (h == null || button == null) return;
        int rank = h.AbilityRank(button.slot);
        bool canPlus = h.CanRankUp(button.slot) && !h.IsDead;

        if (rank != shownRank)
        {
            for (int i = 0; i < pips.Length; i++)
                pips[i].color = i < rank ? (button.slot == 3 ? new Color(1f, 0.84f, 0f) : new Color(0.3f, 1f, 1f)) : new Color(1f, 1f, 1f, 0.22f);
            lockShade.enabled = rank == 0;
            if (shownRank >= 0 && rank > shownRank) StartCoroutine(Pop());
            shownRank = rank;
        }
        if (canPlus != shownPlus) { plus.gameObject.SetActive(canPlus); shownPlus = canPlus; }
        if (canPlus) plus.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 7f));
        plus.SetAsLastSibling();
    }

    System.Collections.IEnumerator Pop()
    {
        var rt = (RectTransform)transform;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.25f)
        {
            rt.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        rt.localScale = Vector3.one;
    }
}
