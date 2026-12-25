// Assets/NeonStrike/Scripts/UI/JoinCodeBanner.cs
// We Who Remain — the host's join code, shown on top of the match until the friend arrives.
// Tap it to copy the code. Built in code, like the rest of the UI.

using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class JoinCodeBanner : MonoBehaviour
{
    static readonly Color Cyan = new Color(0f, 0.94f, 1f);
    static readonly Color Pink = new Color(1f, 0.18f, 0.47f);

    string code;
    TMP_Text label;
    float hideAt = -1f;

    public static void Show(string code)
    {
        var go = new GameObject("Join Code Banner");
        go.AddComponent<JoinCodeBanner>().Build(code);
    }

    void Build(string joinCode)
    {
        code = joinCode;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();

        var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
        panel.SetParent(transform, false);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0, -24);
        panel.sizeDelta = new Vector2(760, 190);
        panel.GetComponent<Image>().color = new Color(0.03f, 0.03f, 0.07f, 0.9f);
        panel.GetComponent<Button>().onClick.AddListener(Copy);
        panel.gameObject.AddComponent<PressScale>();
        NeonStyle.Glassify(panel.GetComponent<Image>(), Cyan);
        NeonStyle.AddRim(panel, Cyan, 3);

        var edge = new GameObject("Edge", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        edge.SetParent(panel, false);
        edge.anchorMin = new Vector2(0, 0); edge.anchorMax = new Vector2(1, 0);
        edge.sizeDelta = new Vector2(0, 5); edge.anchoredPosition = new Vector2(0, 2);
        var edgeImg = edge.GetComponent<Image>(); edgeImg.color = Cyan; edgeImg.raycastTarget = false;
        edge.gameObject.SetActive(false);                       // the neon rim replaces the flat underline

        label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        var lrt = label.rectTransform;
        lrt.SetParent(panel, false);
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.sizeDelta = new Vector2(-40, -20);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 28;
        label.color = Color.white;
        label.raycastTarget = false;
        NeonStyle.StyleText(label, false);
        SetWaiting("TAP TO COPY");
    }

    void SetWaiting(string hint)
    {
        label.text = $"<color=#FFFFFFAA>SEND YOUR FRIEND THIS CODE</color>\n" +
                     $"<size=78><color=#00F0FF><cspace=0.3em>{code}</cspace></color></size>\n" +
                     $"<color=#FFFFFF88>{hint} · waiting for them to join…</color>";
    }

    void Copy()
    {
        GUIUtility.systemCopyBuffer = code;
        SetWaiting("COPIED!");
    }

    void Update()
    {
        if (hideAt > 0f)
        {
            if (Time.unscaledTime >= hideAt) Destroy(gameObject);
            return;
        }
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening) { Destroy(gameObject); return; }
        if (nm.IsServer && nm.ConnectedClientsIds.Count >= 2)
        {
            label.text = $"<size=54><color=#FF2D78>YOUR FRIEND IS IN</color></size>\n<color=#FFFFFFAA>Bots are filling both teams. Fight!</color>";
            hideAt = Time.unscaledTime + 3f;
        }
    }
}
