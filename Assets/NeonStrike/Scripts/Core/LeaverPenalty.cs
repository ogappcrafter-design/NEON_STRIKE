// Assets/NeonStrike/Scripts/Core/LeaverPenalty.cs
// We Who Remain — leaving a match early locks you out of matchmaking (Kayla's rule):
//   1st leave = 5 minutes, 2nd = 10 minutes, 3rd and every one after = 20 minutes.
//
// Counts as leaving: QUIT MATCH, being removed for AFK, or closing the app mid-match
// (caught on the next launch). Never counts: TRAINING, the TUTORIAL, a code / LAN match the
// friend never joined, or being dropped because the host left / the connection died.
// Saved on the phone per player AND in the account's cloud profile, so reinstalling doesn't wipe it.
// TRAINING and the TUTORIAL still work while locked (nobody else is in those).

using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Services.Authentication;

public static class LeaverPenalty
{
    /// <summary>Set by the launcher: this match counts (a real match, not training or the tutorial).</summary>
    public static bool ModeCounts;
    /// <summary>Set by the launcher: code / LAN host, only counts once someone has actually joined.</summary>
    public static bool NeedsSecondPlayer;
    /// <summary>Shown on the menu after you leave.</summary>
    public static string PendingNotice;

    const string InMatchKey = "ns_in_match";       // holds the player id while a counted match is running

    public static int MinutesFor(int leaveNumber) => leaveNumber <= 1 ? 5 : leaveNumber == 2 ? 10 : 20;

    static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    static string Pid
    {
        get
        {
            try { var id = AuthenticationService.Instance.PlayerId; return string.IsNullOrEmpty(id) ? "local" : id; }
            catch { return "local"; }
        }
    }

    static string LeavesKey(string pid) => "ns_leaves_" + pid;
    static string LockKey(string pid)   => "ns_lockuntil_" + pid;
    static int  LocalLeaves(string pid) => PlayerPrefs.GetInt(LeavesKey(pid), 0);
    static long LocalLock(string pid)   { long v; return long.TryParse(PlayerPrefs.GetString(LockKey(pid), "0"), out v) ? v : 0L; }

    /// <summary>Leaves on record for whoever is signed in.</summary>
    public static int Leaves
    {
        get
        {
            int n = LocalLeaves(Pid);
            var p = NeonAccount.Current;
            return p != null ? Mathf.Max(n, p.leaves) : n;
        }
    }

    public static long LockedUntil
    {
        get
        {
            long t = LocalLock(Pid);
            var p = NeonAccount.Current;
            return p != null ? Math.Max(t, p.lockedUntil) : t;
        }
    }

    public static int  SecondsLeft     => (int)Math.Max(0L, LockedUntil - Now);
    public static bool Locked          => SecondsLeft > 0;
    public static int  NextLockMinutes => MinutesFor(Leaves + 1);
    public static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    // ── Match bookkeeping ───────────────────────────────────────────────────

    /// <summary>A counted match is really underway: if the app dies before it ends, the next launch counts a leave.</summary>
    public static void MarkInMatch() { PlayerPrefs.SetString(InMatchKey, Pid); PlayerPrefs.Save(); }

    /// <summary>The match ended properly (win, loss, surrender, host gone). Nothing to punish.</summary>
    public static void ClearInMatch()
    {
        if (!PlayerPrefs.HasKey(InMatchKey)) return;
        PlayerPrefs.DeleteKey(InMatchKey); PlayerPrefs.Save();
    }

    /// <summary>Count a leave and start the lockout. Returns the lockout length in minutes.</summary>
    public static int RecordLeave(string why) => RecordLeaveFor(Pid, why);

    static int RecordLeaveFor(string pid, string why)
    {
        ClearInMatch();
        bool signedInPlayer = pid == Pid;
        int n = LocalLeaves(pid);
        if (signedInPlayer && NeonAccount.Current != null) n = Mathf.Max(n, NeonAccount.Current.leaves);
        n++;
        int minutes = MinutesFor(n);
        long until = Now + minutes * 60L;
        PlayerPrefs.SetInt(LeavesKey(pid), n);
        PlayerPrefs.SetString(LockKey(pid), until.ToString());
        PlayerPrefs.Save();
        if (signedInPlayer) NeonAccount.SaveConduct(n, until);
        PendingNotice = $"{why}\n\nThat's leave #{n}, so matchmaking is locked for <b>{minutes} minutes</b>.\n" +
                        "<size=80%>1st leave: 5 min  ·  2nd: 10 min  ·  3rd and after: 20 min. TRAINING still works.</size>";
        Debug.Log($"[Conduct] leave #{n} ({why}) -> locked {minutes} min");
        return minutes;
    }

    /// <summary>Menu: push this phone's record up to the account if the account is behind (e.g. a leave
    /// counted at launch, before sign-in finished).</summary>
    public static void SyncToAccount()
    {
        var p = NeonAccount.Current;
        if (p == null) return;
        string pid = Pid;
        int n = LocalLeaves(pid); long t = LocalLock(pid);
        if (n > p.leaves || t > p.lockedUntil) NeonAccount.SaveConduct(Mathf.Max(n, p.leaves), Math.Max(t, p.lockedUntil));
    }

    // ── Launch: catch a match that was abandoned by closing the app ────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string pid = PlayerPrefs.GetString(InMatchKey, "");
        if (!string.IsNullOrEmpty(pid))
            RecordLeaveFor(pid, "You closed the game in the middle of a match.");
        SceneManager.sceneLoaded += (s, m) => LeaverNotice.ShowIfPending();
        LeaverNotice.ShowIfPending();
    }
}

/// <summary>The "MATCHMAKING LOCKED" card shown on the menu after a leave.</summary>
public class LeaverNotice : MonoBehaviour
{
    public static void ShowIfPending()
    {
        if (string.IsNullOrEmpty(LeaverPenalty.PendingNotice)) return;
        string msg = LeaverPenalty.PendingNotice;
        LeaverPenalty.PendingNotice = null;
        var root = NeonUi.Canvas("Leaver Notice", 300);
        root.gameObject.AddComponent<LeaverNotice>();

        NeonUi.Img(NeonUi.Fill("Dim", root), new Color(0.01f, 0.01f, 0.03f, 0.82f));
        var card = NeonUi.Rect("Card", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(980, 560));
        NeonUi.Glass(card, NeonUi.Pink, 0.95f, 3f);
        var title = NeonUi.Label(NeonUi.Rect("Title", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -80), new Vector2(-60, 110)), "MATCHMAKING LOCKED", 78, NeonUi.Pink);
        title.characterSpacing = 8;
        var body = NeonUi.Label(NeonUi.Rect("Body", card, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-110, -300)), msg, 34, new Color(1, 1, 1, 0.92f));
        body.enableWordWrapping = true;
        var timer = NeonUi.Label(NeonUi.Rect("Timer", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 175), new Vector2(600, 60)), "", 40, NeonUi.Amber);
        root.gameObject.GetComponent<LeaverNotice>().timer = timer;
        var ok = NeonUi.Rect("OK", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(380, 92));
        NeonUi.Button(ok, "GOT IT", 44, NeonUi.Cyan, () => Destroy(root.gameObject), solid: true);
        Sfx.UI("status_stun", 0.6f);
    }

    TMP_Text timer;
    void Update()
    {
        if (timer == null) return;
        int s = LeaverPenalty.SecondsLeft;
        timer.text = s > 0 ? $"UNLOCKS IN {LeaverPenalty.Clock(s)}" : "UNLOCKED";
    }
}

/// <summary>FIND MATCH shows the countdown while locked.</summary>
public class LockoutLabel : MonoBehaviour
{
    TMP_Text label;
    string normal;
    Color normalColor;

    public void Init(TMP_Text t)
    {
        label = t; normal = t != null ? t.text : ""; normalColor = t != null ? t.color : Color.white;
    }

    void OnEnable() => LeaverPenalty.SyncToAccount();

    void Update()
    {
        if (label == null) return;
        int s = LeaverPenalty.SecondsLeft;
        string want = s > 0 ? $"LOCKED {LeaverPenalty.Clock(s)}" : normal;
        if (label.text != want) { label.text = want; label.color = s > 0 ? NeonUi.Amber : normalColor; }
    }
}
