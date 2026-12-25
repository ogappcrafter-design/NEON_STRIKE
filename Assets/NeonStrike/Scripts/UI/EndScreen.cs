// Assets/NeonStrike/Scripts/UI/EndScreen.cs
// We Who Remain — VICTORY / DEFEAT when a nexus falls, with a button back to the main menu.
// GameManager.EndGameClientRpc calls Show() on every player.

using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class EndScreen : MonoBehaviour
{
    static EndScreen current;

    public static bool IsShowing => current != null;

    public static void Show(NeonTeam winner, string message)
    {
        if (current != null) return;
        LeaverPenalty.ClearInMatch();                                // finished properly: no leave penalty
        var go = new GameObject("End Screen", typeof(RectTransform));
        current = go.AddComponent<EndScreen>();
        current.Build(winner, message);
    }

    /// <summary>Match ended without a winner for you (host left, connection lost). Same look, your words.</summary>
    public static void ShowNotice(string title, string message)
    {
        if (current != null) return;
        var go = new GameObject("End Screen", typeof(RectTransform));
        current = go.AddComponent<EndScreen>();
        current.BuildCore(title, message, new Color(0f, 0.94f, 1f), "status_stun");
    }

    void Build(NeonTeam winner, string message)
    {
        NeonTeam mine = LocalTeam();
        bool won = mine != NeonTeam.None && mine == winner;
        bool spectator = mine == NeonTeam.None;
        Color accent = spectator ? new Color(0f, 0.94f, 1f) : won ? new Color(0.22f, 1f, 0.08f) : new Color(1f, 0.18f, 0.47f);
        string title = spectator ? (winner == NeonTeam.Architecture ? "ARCHITECTURE WINS" : "THE STRIP WINS") : won ? "VICTORY" : "DEFEAT";
        BuildCore(title, message, accent, spectator || won ? "match_victory" : "match_defeat");
    }

    void BuildCore(string title, string message, Color accent, string sfx)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;                                   // above the HUD and health bars
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var root = GetComponent<RectTransform>();

        var dim = Rect("Dim", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Img(dim, new Color(0.01f, 0.01f, 0.03f, 0.84f));

        var band = Rect("Band", root, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 60), new Vector2(0, 260));
        NeonStyle.Glassify(Img(band, new Color(accent.r * 0.12f, accent.g * 0.12f, accent.b * 0.12f, 0.92f)), accent);
        Img(Rect("Top", band, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 3)), accent);
        Img(Rect("Bottom", band, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 3)), accent);

        var t = Label(Rect("Title", band, Vector2.zero, Vector2.one, new Vector2(0, 30), new Vector2(0, -60)), title, 150, accent);
        t.characterSpacing = 18;
        Label(Rect("Message", band, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 40), new Vector2(0, 50)), message, 30, new Color(1, 1, 1, 0.85f)).fontStyle = FontStyles.Italic;

        var btn = Rect("MainMenu", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(420, 96));
        NeonStyle.Glassify(Img(btn, accent), accent);
        NeonStyle.AddRim(btn, Color.Lerp(accent, Color.white, 0.4f), 3);
        var label = Label(btn, "MAIN MENU", 44, new Color(0.02f, 0.03f, 0.05f, 1f));
        label.characterSpacing = 8;
        var b = btn.gameObject.AddComponent<Button>();
        btn.gameObject.AddComponent<PressScale>();
        b.onClick.AddListener(() => StartCoroutine(BackToMenu()));

        Sfx.UI(sfx);
        StartCoroutine(FadeIn(gameObject.AddComponent<CanvasGroup>()));
    }

    IEnumerator FadeIn(CanvasGroup g)
    {
        g.alpha = 0f;
        for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime) { g.alpha = t / 0.6f; yield return null; }
        g.alpha = 1f;
    }

    IEnumerator BackToMenu() => ReturnToMenu();

    /// <summary>Shut the match down and reload the scene (back to the menu). Used by the end screen,
    /// QUIT MATCH and the AFK kick. Run it with StartCoroutine on any live component.</summary>
    public static IEnumerator ReturnToMenu()
    {
        MatchConduct.Leaving = true;                   // our own shutdown is not "the host left"
        var nm = NetworkManager.Singleton;
        if (nm != null)
        {
            nm.Shutdown();
            yield return null;
            yield return null;
            if (nm != null) Destroy(nm.gameObject);    // the reloaded scene brings a fresh one
        }
        if (current != null) Destroy(current.gameObject);
        current = null;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    static NeonTeam LocalTeam()
    {
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        var h = po != null ? po.GetComponent<BaseHero>() : null;
        return h != null ? h.Team : NeonTeam.None;
    }

    static RectTransform Rect(string name, RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static Image Img(RectTransform rt, Color c)
    {
        var i = rt.gameObject.AddComponent<Image>();
        i.sprite = WorldBars.WhiteSprite(); i.color = c;
        return i;
    }

    static TMP_Text Label(RectTransform parent, string s, float size, Color c)
    {
        var rt = Rect("Text", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = s; t.fontSize = size; t.color = c; t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMin = size * 0.4f; t.fontSizeMax = size;
        NeonStyle.StyleText(t);
        return t;
    }
}
