using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Beta-tester aid: when the game throws an error, a red strip at the bottom of
/// the screen shows it for a few seconds so it can be screenshotted.
/// Turn off before store release by setting Enabled to false.
/// </summary>
public class ErrorOverlay : MonoBehaviour
{
    public const bool Enabled = true;

    static ErrorOverlay instance;
    TextMeshProUGUI label;
    CanvasGroup group;
    float hideAt;
    string pending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!Enabled || instance != null) return;
        var go = new GameObject("ErrorOverlay");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ErrorOverlay>();
    }

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false; group.interactable = false; group.alpha = 0f;

        var strip = new GameObject("Strip", typeof(RectTransform)).GetComponent<RectTransform>();
        strip.SetParent(transform, false);
        strip.anchorMin = new Vector2(0, 0); strip.anchorMax = new Vector2(1, 0);
        strip.pivot = new Vector2(0.5f, 0); strip.sizeDelta = new Vector2(0, 90);
        var bg = strip.gameObject.AddComponent<Image>();
        bg.color = new Color(0.35f, 0f, 0.06f, 0.92f); bg.raycastTarget = false;

        var t = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        t.SetParent(strip, false);
        t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.offsetMin = new Vector2(24, 6); t.offsetMax = new Vector2(-24, -6);
        label = t.gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = 24; label.color = Color.white; label.raycastTarget = false;
        label.enableAutoSizing = true; label.fontSizeMin = 14; label.fontSizeMax = 24;
        label.alignment = TextAlignmentOptions.MidlineLeft;

        Application.logMessageReceivedThreaded += OnLog;
    }

    void OnDestroy() => Application.logMessageReceivedThreaded -= OnLog;

    void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error) return;
        string where = "";
        if (!string.IsNullOrEmpty(stack))
        {
            var first = stack.Split('\n')[0].Trim();
            if (first.Length > 0) where = "  ▸ " + first;
        }
        pending = "ERROR: " + msg.Split('\n')[0] + where;   // picked up on the main thread
    }

    void Update()
    {
        if (pending != null)
        {
            label.text = pending; pending = null;
            group.alpha = 1f; hideAt = Time.unscaledTime + 8f;
        }
        else if (group.alpha > 0f && Time.unscaledTime > hideAt)
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 2f);
    }
}
