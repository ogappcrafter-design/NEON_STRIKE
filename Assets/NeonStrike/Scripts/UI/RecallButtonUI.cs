using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// RECALL button (League's B) next to the abilities, plus the channel bar.
/// Tap to start an 8-second recall home; tap again, move, attack, cast or get hit to cancel.
/// </summary>
public class RecallButtonUI : MonoBehaviour
{
    Image fill, barFill;
    TMP_Text barText;
    GameObject bar;
    bool wasRecalling;

    public static RecallButtonUI Create(RectTransform hud)
    {
        var rt = new GameObject("Recall", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(hud, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1, 0);
        rt.anchoredPosition = new Vector2(-650, 92);
        rt.sizeDelta = new Vector2(112, 112);
        var ui = rt.gameObject.AddComponent<RecallButtonUI>();
        ui.Build(rt, hud);
        return ui;
    }

    void Build(RectTransform rt, RectTransform hud)
    {
        var orb = rt.gameObject.AddComponent<Image>();
        orb.sprite = NeonStyle.Orb; orb.color = new Color(0.08f, 0.06f, 0.18f, 0.92f);

        fill = Layer(rt, "Fill", NeonStyle.Circle, new Color(0.75f, 0.35f, 1f, 0.55f), -10f);
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Top; fill.fillClockwise = true; fill.fillAmount = 0f;
        Layer(rt, "Gloss", NeonStyle.OrbSheen, Color.white, 0f);
        Layer(rt, "Ring", NeonStyle.OrbRim, new Color(0.75f, 0.4f, 1f), 26f);

        var label = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
        label.SetParent(rt, false); label.anchorMin = Vector2.zero; label.anchorMax = Vector2.one; label.sizeDelta = new Vector2(-14, 0);
        var t = label.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = "B"; t.fontSize = 50; t.color = Color.white; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        NeonStyle.StyleText(t, false);
        var sub = new GameObject("Sub", typeof(RectTransform)).GetComponent<RectTransform>();
        sub.SetParent(rt, false); sub.anchorMin = new Vector2(0, 0); sub.anchorMax = new Vector2(1, 0);
        sub.anchoredPosition = new Vector2(0, -16); sub.sizeDelta = new Vector2(40, 30);
        var st = sub.gameObject.AddComponent<TextMeshProUGUI>();
        st.text = "RECALL"; st.fontSize = 20; st.color = new Color(0.85f, 0.7f, 1f); st.alignment = TextAlignmentOptions.Center;
        st.raycastTarget = false; st.characterSpacing = 4;
        NeonStyle.StyleText(st, false);

        var b = rt.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => LocalHero.Controller?.OnRecallButton());
        rt.gameObject.AddComponent<PressScale>();

        // Channel bar (center, above the action buttons)
        var br = new GameObject("RecallBar", typeof(RectTransform)).GetComponent<RectTransform>();
        br.SetParent(hud, false);
        br.anchorMin = br.anchorMax = new Vector2(0.5f, 0); br.anchoredPosition = new Vector2(0, 250); br.sizeDelta = new Vector2(560, 54);
        var bg = br.gameObject.AddComponent<Image>(); bg.color = new Color(0.03f, 0.02f, 0.08f, 0.88f); bg.raycastTarget = false;
        NeonStyle.Glassify(bg, new Color(0.75f, 0.35f, 1f));
        var fr = new GameObject("Fill", typeof(RectTransform)).GetComponent<RectTransform>();
        fr.SetParent(br, false); fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.sizeDelta = new Vector2(-10, -10);
        barFill = fr.gameObject.AddComponent<Image>();
        barFill.sprite = NeonStyle.BarFill; barFill.type = Image.Type.Filled; barFill.fillMethod = Image.FillMethod.Horizontal;
        barFill.color = new Color(0.75f, 0.35f, 1f, 0.9f); barFill.raycastTarget = false;
        NeonStyle.AddRim(br, new Color(0.8f, 0.5f, 1f), 2f);
        var tr = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        tr.SetParent(br, false); tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.sizeDelta = Vector2.zero;
        barText = tr.gameObject.AddComponent<TextMeshProUGUI>();
        barText.fontSize = 30; barText.color = Color.white; barText.alignment = TextAlignmentOptions.Center; barText.raycastTarget = false;
        barText.characterSpacing = 6;
        NeonStyle.StyleText(barText, false);
        bar = br.gameObject;
        bar.SetActive(false);
    }

    static Image Layer(RectTransform parent, string name, Sprite s, Color c, float grow)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = new Vector2(grow, grow);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = s; img.color = c; img.raycastTarget = false;
        return img;
    }

    void Update()
    {
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        var me = po != null ? po.GetComponent<BaseHero>() : null;
        bool on = me != null && me.recalling.Value && !me.IsDead;
        float p = on ? me.RecallProgress : 0f;

        fill.fillAmount = p;
        if (on != wasRecalling)
        {
            bar.SetActive(on);
            if (on) NeonZap.Fire((RectTransform)transform, new Color(0.75f, 0.4f, 1f), 0.6f);
            wasRecalling = on;
        }
        if (!on) return;
        barFill.fillAmount = p;
        float left = Mathf.Max(0f, BaseHero.RecallTime * (1f - p));
        barText.text = $"RECALLING  {left:0.0}";
    }
}
