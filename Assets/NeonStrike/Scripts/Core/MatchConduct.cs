// Assets/NeonStrike/Scripts/Core/MatchConduct.cs
// We Who Remain — this phone's side of match conduct. Added to the HUD when a match starts.
//   • Arms the leave penalty once a counted match is really underway (see LeaverPenalty).
//   • AFK: no touch for 2:00 → "ARE YOU STILL THERE?"; 3:00 → removed from the match + lockout.
//     Only counts while the game is on screen: switching apps (a call, a text) resets the timer.
//     Never in TRAINING or the TUTORIAL.
//   • Leave(): QUIT MATCH and the AFK kick both go through here.
//   • If the host leaves or the connection drops, you get MATCH OVER with no penalty.

using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class MatchConduct : MonoBehaviour
{
    public const float AfkWarnSeconds = 120f;
    public const float AfkKickSeconds = 180f;

    public static MatchConduct Instance { get; private set; }
    /// <summary>We chose to go back to the menu: a disconnect now is not "the host left".</summary>
    public static bool Leaving;

    /// <summary>True once leaving now would count against you.</summary>
    public bool Armed { get; private set; }

    float lastInput;
    bool wasConnected, ended;
    RectTransform afkCard;
    TMP_Text afkBody;

    void Awake()
    {
        Instance = this;
        Leaving = false;
        lastInput = Time.unscaledTime;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void OnApplicationPause(bool paused)
    {
        if (!paused) lastInput = Time.unscaledTime;       // back from another app: fresh start
    }

    void Update()
    {
        var nm = NetworkManager.Singleton;
        bool connected = nm != null && (nm.IsServer || nm.IsConnectedClient);
        if (connected) wasConnected = true;

        if (ended || Leaving) { ShowAfk(false, 0f); return; }
        if (EndScreen.IsShowing) { ended = true; ShowAfk(false, 0f); return; }

        // Host left / connection died (we're a guest and didn't choose to leave): no penalty
        if (wasConnected && !connected)
        {
            ended = true;
            ShowAfk(false, 0f);
            LeaverPenalty.ClearInMatch();
            EndScreen.ShowNotice("MATCH OVER", "The host left, or the connection dropped. This one doesn't count against you.");
            return;
        }
        if (!connected) return;

        var gm = GameManager.Instance;
        bool live = gm != null && gm.gameActive.Value;

        if (!Armed && live && LeaverPenalty.ModeCounts && (!LeaverPenalty.NeedsSecondPlayer || Players(nm) >= 2))
        {
            Armed = true;
            LeaverPenalty.MarkInMatch();
        }

        if (Input.touchCount > 0 || Input.anyKey || Input.mouseScrollDelta.sqrMagnitude > 0f) lastInput = Time.unscaledTime;
        if (!Armed || !live) { ShowAfk(false, 0f); return; }

        float idle = Time.unscaledTime - lastInput;
        if (idle >= AfkKickSeconds) { Leave(afk: true); return; }
        ShowAfk(idle >= AfkWarnSeconds, AfkKickSeconds - idle);
    }

    static int Players(NetworkManager nm) => nm.IsServer ? nm.ConnectedClientsIds.Count : 2;

    /// <summary>Back to the menu. Counts as a leave (and starts the lockout) if the match was armed.</summary>
    public void Leave(bool afk)
    {
        if (Leaving) return;
        Leaving = true;
        if (Armed) LeaverPenalty.RecordLeave(afk ? "You were removed from the match for being AFK." : "You left a match early.");
        else LeaverPenalty.ClearInMatch();
        StartCoroutine(EndScreen.ReturnToMenu());
    }

    // ── "ARE YOU STILL THERE?" ──────────────────────────────────────────────

    void ShowAfk(bool on, float secondsLeft)
    {
        if (!on) { if (afkCard != null) afkCard.gameObject.SetActive(false); return; }
        if (afkCard == null) BuildAfk();
        afkCard.gameObject.SetActive(true);
        afkBody.text = $"Tap anywhere, or you'll be removed in <color=#FF2E78><b>{LeaverPenalty.Clock(Mathf.CeilToInt(secondsLeft))}</b></color>\n" +
                       $"and locked out of matchmaking for {LeaverPenalty.NextLockMinutes} minutes.";
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f);
        afkCard.localScale = Vector3.one * (0.98f + 0.02f * pulse);
    }

    void BuildAfk()
    {
        var root = NeonUi.Canvas("AFK Warning", 180);
        afkCard = NeonUi.Rect("Card", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(980, 300));
        NeonUi.Glass(afkCard, NeonUi.Amber, 0.94f, 3f).raycastTarget = false;   // taps pass through to the game
        NeonUi.Label(NeonUi.Rect("Title", afkCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(-60, 100)), "ARE YOU STILL THERE?", 72, NeonUi.Amber).characterSpacing = 6;
        afkBody = NeonUi.Label(NeonUi.Rect("Body", afkCard, Vector2.zero, new Vector2(1, 1), new Vector2(0, -50), new Vector2(-80, -150)), "", 34, Color.white);
        afkBody.enableWordWrapping = true;
        foreach (var g in afkCard.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) g.raycastTarget = false;
        Sfx.UI("status_stun", 0.8f);
    }
}
