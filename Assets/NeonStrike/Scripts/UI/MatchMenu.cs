// Assets/NeonStrike/Scripts/UI/MatchMenu.cs
// We Who Remain — in-match menu (the small ≡ button right of the clock).
//   RESUME · SURRENDER (team vote, from 5:00) · and, tucked in the bottom corner, "leave match".
//   Leaving takes two deliberate steps: tap "leave match", read the lockout warning, then HOLD to leave.
// Also shows the surrender vote card to everyone on your team while a vote is running.

using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class MatchMenu : MonoBehaviour
{
    RectTransform gear, overlay, mainPage, surrenderPage, quitPage, voteCard;
    FrontEnd frontEnd;
    bool lookedForFrontEnd;
    TMP_Text clockText, surrenderHint, quitBody, voteTally, voteTimer;
    Image voteFill;
    GameObject voteButtons, votedTag;
    Image surrenderBody;

    public static MatchMenu Create()
    {
        var root = NeonUi.Canvas("Match Menu", 120);
        var m = root.gameObject.AddComponent<MatchMenu>();
        m.Build(root);
        return m;
    }

    void Build(RectTransform root)
    {
        // ── The menu button: small, next to the clock, out of the way of fingers ──
        gear = NeonUi.Rect("MenuButton", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(178, -48), new Vector2(76, 76));
        if (NeonStyle.Kit("Round") != null && NeonStyle.Kit("Icon_list") != null)
        {
            gear.sizeDelta = new Vector2(92, 92);                         // the kit art carries its glow inside the square
            NeonStyle.RoundIconButton(gear, "list", NeonUi.Cyan, 0.4f);
        }
        else
        {
            NeonUi.Glass(gear, NeonUi.Cyan, 0.85f, 1.5f);
            for (int i = -1; i <= 1; i++)
                NeonUi.Img(NeonUi.Rect("Bar", gear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, i * 12), new Vector2(34, 5)), NeonUi.Cyan, false);
        }
        var gb = gear.gameObject.AddComponent<Button>();
        gear.gameObject.AddComponent<PressScale>();
        gb.onClick.AddListener(() => { NeonZap.Fire(gear, NeonUi.Cyan, 0.5f); Open(); });

        // ── Full-screen menu ──
        overlay = NeonUi.Fill("Overlay", root);
        NeonUi.Img(overlay, new Color(0.01f, 0.01f, 0.03f, 0.78f));       // blocks taps to the game behind
        var card = NeonUi.Rect("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 680));
        NeonUi.Glass(card, NeonUi.Cyan, 0.95f, 3f);

        mainPage = NeonUi.Fill("Main", card);
        NeonUi.Label(NeonUi.Rect("Title", mainPage, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -78), new Vector2(-60, 110)), "MATCH MENU", 84, NeonUi.Cyan).characterSpacing = 10;
        clockText = NeonUi.Label(NeonUi.Rect("Clock", mainPage, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -150), new Vector2(-60, 40)), "", 28, new Color(1, 1, 1, 0.7f));
        NeonUi.Button(NeonUi.Rect("Resume", mainPage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(580, 104)),
                      "RESUME", 48, NeonUi.Cyan, Close, solid: true);
        var surr = NeonUi.Rect("Surrender", mainPage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(580, 104));
        NeonUi.Button(surr, "SURRENDER", 48, NeonUi.Pink, OnSurrenderTapped);
        surrenderBody = surr.GetComponent<Image>();
        surrenderHint = NeonUi.Label(NeonUi.Rect("Hint", mainPage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(700, 40)), "", 26, new Color(1, 1, 1, 0.6f));

        // Way down in the corner, deliberately quiet
        var leave = NeonUi.Rect("LeaveMatch", mainPage, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-118, 34), new Vector2(200, 46));
        NeonUi.Img(leave, new Color(0, 0, 0, 0.001f));
        NeonUi.Label(leave, "leave match", 24, new Color(1, 1, 1, 0.38f));
        leave.gameObject.AddComponent<Button>().onClick.AddListener(() => ShowPage(quitPage));

        // ── Surrender: confirm ──
        surrenderPage = NeonUi.Fill("SurrenderConfirm", card);
        NeonUi.Label(NeonUi.Rect("Title", surrenderPage, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -80), new Vector2(-60, 110)), "SURRENDER?", 84, NeonUi.Pink).characterSpacing = 10;
        var sb = NeonUi.Label(NeonUi.Rect("Body", surrenderPage, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 50), new Vector2(-120, 230)),
            "This starts a team vote. It passes at <b>70% YES</b> (4 of 5, 3 of 3) and stays open 60 seconds.\n" +
            "Calling it counts as your YES. If you're the only player on your team, the match ends right now as a <color=#FF2E78><b>DEFEAT</b></color>.",
            32, new Color(1, 1, 1, 0.9f));
        sb.enableWordWrapping = true;
        NeonUi.Button(NeonUi.Rect("Back", surrenderPage, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-200, 110), new Vector2(340, 100)),
                      "BACK", 44, NeonUi.Cyan, () => ShowPage(mainPage));
        NeonUi.Button(NeonUi.Rect("Call", surrenderPage, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(200, 110), new Vector2(380, 100)),
                      "CALL THE VOTE", 40, NeonUi.Pink, () => { CallVote(); Close(); }, solid: true);

        // ── Leave: warning + hold to confirm ──
        quitPage = NeonUi.Fill("LeaveConfirm", card);
        NeonUi.Label(NeonUi.Rect("Title", quitPage, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -80), new Vector2(-60, 110)), "LEAVE MATCH?", 84, NeonUi.Amber).characterSpacing = 10;
        quitBody = NeonUi.Label(NeonUi.Rect("Body", quitPage, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 45), new Vector2(-110, 280)), "", 31, new Color(1, 1, 1, 0.92f));
        quitBody.enableWordWrapping = true;
        NeonUi.Button(NeonUi.Rect("Stay", quitPage, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(200, 110), new Vector2(380, 104)),
                      "STAY", 50, NeonUi.Cyan, () => ShowPage(mainPage), solid: true);
        var hold = NeonUi.Rect("HoldToLeave", quitPage, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-200, 110), new Vector2(380, 104));
        NeonUi.Glass(hold, NeonUi.Pink, 0.94f, 2f);
        var fillRt = NeonUi.Fill("Fill", hold);
        var fill = NeonUi.Img(fillRt, new Color(1f, 0.18f, 0.47f, 0.55f), false);
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0f;
        NeonUi.Label(hold, "HOLD TO LEAVE", 34, Color.Lerp(NeonUi.Pink, Color.white, 0.55f)).characterSpacing = 4;
        hold.gameObject.AddComponent<PressScale>();
        var htc = hold.gameObject.AddComponent<HoldToConfirm>();
        htc.seconds = 2f; htc.fill = fill;
        htc.onConfirmed = () => { if (MatchConduct.Instance != null) MatchConduct.Instance.Leave(afk: false); else StartCoroutine(EndScreen.ReturnToMenu()); };
        NeonUi.Label(NeonUi.Rect("HoldHint", quitPage, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-200, 40), new Vector2(380, 30)), "press and hold 2 seconds", 22, new Color(1, 1, 1, 0.45f));

        // ── Live surrender vote (your team only) ──
        voteCard = NeonUi.Rect("SurrenderVote", root, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(300, 120), new Vector2(540, 260));
        NeonUi.Glass(voteCard, NeonUi.Pink, 0.94f, 2.5f);
        NeonUi.Label(NeonUi.Rect("Title", voteCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -42), new Vector2(-40, 60)), "SURRENDER VOTE", 46, NeonUi.Pink).characterSpacing = 6;
        voteTally = NeonUi.Label(NeonUi.Rect("Tally", voteCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -98), new Vector2(-40, 40)), "", 28, Color.white);
        var bar = NeonUi.Rect("TimeBar", voteCard, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(-50, 8));
        NeonUi.Img(bar, new Color(1, 1, 1, 0.12f), false);
        voteFill = NeonUi.Img(NeonUi.Fill("Fill", bar), NeonUi.Pink, false);
        voteFill.type = Image.Type.Filled; voteFill.fillMethod = Image.FillMethod.Horizontal;
        voteTimer = NeonUi.Label(NeonUi.Rect("Timer", voteCard, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-50, -98), new Vector2(80, 36)), "", 26, new Color(1, 1, 1, 0.6f));
        voteButtons = NeonUi.Rect("Buttons", voteCard, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 74), new Vector2(0, 80)).gameObject;
        var vb = (RectTransform)voteButtons.transform;
        NeonUi.Button(NeonUi.Rect("Yes", vb, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-122, 0), new Vector2(220, 76)), "YES", 40, NeonUi.Pink, () => Ballot(true), solid: true);
        NeonUi.Button(NeonUi.Rect("No", vb, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(122, 0), new Vector2(220, 76)), "NO", 40, NeonUi.Cyan, () => Ballot(false));
        var tag = NeonUi.Rect("Voted", voteCard, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 74), new Vector2(0, 60));
        NeonUi.Label(tag, "VOTE CAST — WAITING ON YOUR TEAM", 26, new Color(1, 1, 1, 0.65f));
        votedTag = tag.gameObject;

        SurrenderVote.LocalChanged += OnVoteChanged;
        overlay.gameObject.SetActive(false);
        voteCard.gameObject.SetActive(false);
    }

    void OnDestroy() { SurrenderVote.LocalChanged -= OnVoteChanged; }

    void OnVoteChanged(string result)
    {
        if (SurrenderVote.LocalOpen && !SurrenderVote.LocalVoted) Sfx.UI("status_stun", 0.7f);
    }

    // ── Actions ─────────────────────────────────────────────────────────────

    void Open()
    {
        ShowPage(mainPage);
        overlay.gameObject.SetActive(true);
    }

    void Close() => overlay.gameObject.SetActive(false);

    void ShowPage(RectTransform page)
    {
        mainPage.gameObject.SetActive(page == mainPage);
        surrenderPage.gameObject.SetActive(page == surrenderPage);
        quitPage.gameObject.SetActive(page == quitPage);
        if (page == quitPage) quitBody.text = LeaveWarning();
    }

    void OnSurrenderTapped()
    {
        if (!SurrenderVote.Unlocked)
        {
            HUDManager.PostToast($"Surrender unlocks at 5:00 ({LeaverPenalty.Clock(Mathf.CeilToInt(SurrenderVote.UnlockSeconds - SurrenderVote.GameTime))} to go)", 2.5f);
            return;
        }
        if (SurrenderVote.LocalOpen) { if (!SurrenderVote.LocalVoted) Ballot(true); Close(); return; }
        ShowPage(surrenderPage);
    }

    static void CallVote()
    {
        if (SurrenderVote.Instance == null) { HUDManager.PostToast("Surrender isn't available in this match."); return; }
        SurrenderVote.Instance.RequestSurrender();
    }

    static void Ballot(bool yes)
    {
        if (SurrenderVote.Instance != null) SurrenderVote.Instance.RequestBallot(yes);
        SurrenderVote.LocalVoted = true;                  // hide the buttons right away; the server confirms
    }

    static string LeaveWarning()
    {
        var conduct = MatchConduct.Instance;
        if (conduct == null || !conduct.Armed)
            return "This match doesn't count against you (training, the tutorial, or nobody has joined yet).\n\n<b>No penalty.</b> You'll go back to the menu.";
        int n = LeaverPenalty.Leaves + 1;
        var nm = NetworkManager.Singleton;
        string what = nm != null && nm.IsServer && nm.ConnectedClientsIds.Count > 1
            ? "You're hosting: leaving ends the match for everyone."
            : nm != null && !nm.IsServer ? "A bot will take over your hero." : "Leaving ends this match.";
        return "Leaving a match, or going AFK, <b>locks you out of matchmaking</b>:\n" +
               "1st time 5 min  ·  2nd time 10 min  ·  3rd and after 20 min\n\n" +
               $"This would be leave <b>#{n}</b>: <color=#FFB833><b>{LeaverPenalty.MinutesFor(n)} MINUTES</b></color> before you can FIND MATCH again.\n" +
               $"<size=85%>{what} TRAINING still works while locked.</size>";
    }

    // ── Per frame ───────────────────────────────────────────────────────────

    void Update()
    {
        // Only during a match: the HUD (and this menu) is built with the scene, so on the main menu the button
        // sat on top of the EVENTS tab
        var nm = NetworkManager.Singleton;
        if (!lookedForFrontEnd) { frontEnd = FindObjectOfType<FrontEnd>(true); lookedForFrontEnd = true; }
        bool inMatch = nm != null && nm.IsListening && (frontEnd == null || !frontEnd.gameObject.activeInHierarchy);
        bool hide = !inMatch || EndScreen.IsShowing || MatchConduct.Leaving;
        if (gear.gameObject.activeSelf == hide) gear.gameObject.SetActive(!hide);
        if (hide) { overlay.gameObject.SetActive(false); voteCard.gameObject.SetActive(false); return; }

        if (overlay.gameObject.activeSelf && mainPage.gameObject.activeSelf)
        {
            var gm = GameManager.Instance;
            clockText.text = gm != null ? "GAME TIME  " + gm.GetFormattedGameTime() : "";
            bool open = SurrenderVote.Unlocked;
            surrenderHint.text = SurrenderVote.LocalOpen ? "a vote is running: check the left of your screen"
                               : open ? "team vote · 70% YES needed"
                               : $"unlocks at 5:00  ({LeaverPenalty.Clock(Mathf.CeilToInt(SurrenderVote.UnlockSeconds - SurrenderVote.GameTime))} to go)";
            if (surrenderBody != null) surrenderBody.color = new Color(surrenderBody.color.r, surrenderBody.color.g, surrenderBody.color.b, open ? 0.94f : 0.45f);
        }

        bool voting = SurrenderVote.LocalOpen;
        if (voteCard.gameObject.activeSelf != voting) voteCard.gameObject.SetActive(voting);
        if (voting)
        {
            float left = Mathf.Max(0f, SurrenderVote.LocalEndsAt - Time.unscaledTime);
            voteTally.text = $"<color=#FF2E78>YES {SurrenderVote.LocalYes}</color>   ·   <color=#00F0FF>NO {SurrenderVote.LocalNo}</color>   ·   NEED {SurrenderVote.LocalNeeded} OF {SurrenderVote.LocalVoters}";
            voteTimer.text = Mathf.CeilToInt(left) + "s";
            voteFill.fillAmount = left / SurrenderVote.VoteSeconds;
            voteButtons.SetActive(!SurrenderVote.LocalVoted);
            votedTag.SetActive(SurrenderVote.LocalVoted);
        }
    }
}
