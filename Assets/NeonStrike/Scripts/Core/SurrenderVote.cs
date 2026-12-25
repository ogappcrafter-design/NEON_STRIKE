// Assets/NeonStrike/Scripts/Core/SurrenderVote.cs
// We Who Remain — League-style team surrender vote. Lives on the GameManager object.
//
// Rules:
//   • Can't be called before 5:00 of game time (Kayla's rule).
//   • Calling the vote counts as your YES. The vote stays open 60 seconds.
//   • Passes at 70% YES of the team's players: 4 of 5, 3 of 3, 2 of 2, 1 of 1.
//   • Fails early once enough NO votes make 70% impossible, or when time runs out.
//   • After a failed vote the team waits 3 minutes before calling another.
//   • Only people vote. Bots, and anyone who left (a bot has their hero now), don't count.
//   • Passing ends the match: the other team wins, normal VICTORY / DEFEAT screen, no leave penalty.

using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class SurrenderVote : NetworkBehaviour
{
    public static SurrenderVote Instance { get; private set; }

    public const float UnlockSeconds = 300f;   // 5:00
    public const float VoteSeconds   = 60f;
    public const float RetrySeconds  = 180f;
    public const float PassShare     = 0.7f;

    public static int Needed(int voters) => Mathf.Max(1, Mathf.CeilToInt(voters * PassShare - 0.0001f));

    class Vote
    {
        public NeonTeam team;
        public float endsAt;
        public string lastSent = "";
        public readonly List<ulong> voters = new List<ulong>();
        public readonly Dictionary<ulong, bool> ballots = new Dictionary<ulong, bool>();
    }

    readonly Dictionary<NeonTeam, Vote>  active      = new Dictionary<NeonTeam, Vote>();
    readonly Dictionary<NeonTeam, float> nextAllowed = new Dictionary<NeonTeam, float>();
    float tick;

    // ── What this phone shows (its own team's vote only) ───────────────────
    public static bool  LocalOpen;
    public static int   LocalYes, LocalNo, LocalVoters, LocalNeeded;
    public static float LocalEndsAt;          // Time.unscaledTime
    public static bool  LocalVoted;
    /// <summary>Fires on every update of my team's vote. Argument: "", "passed" or "failed".</summary>
    public static event Action<string> LocalChanged;

    public static float GameTime => GameManager.Instance != null ? GameManager.Instance.gameTime.Value : 0f;
    public static bool  Unlocked => GameTime >= UnlockSeconds;

    void Awake() { Instance = this; LocalOpen = false; }

    public override void OnNetworkDespawn() { LocalOpen = false; }

    // ── Client → server ─────────────────────────────────────────────────────

    /// <summary>Start a vote for my team (or add my YES if one is already running).</summary>
    public void RequestSurrender() => CallVoteServerRpc();
    public void RequestBallot(bool yes) => CastServerRpc(yes);

    [ServerRpc(RequireOwnership = false)]
    void CallVoteServerRpc(ServerRpcParams rpc = default) => ServerCall(rpc.Receive.SenderClientId);

    [ServerRpc(RequireOwnership = false)]
    void CastServerRpc(bool yes, ServerRpcParams rpc = default) => ServerCast(rpc.Receive.SenderClientId, yes);

    // ── Server ──────────────────────────────────────────────────────────────

    public void ServerCall(ulong clientId)
    {
        if (!IsServer) return;
        var gm = GameManager.Instance;
        if (gm == null || !gm.gameActive.Value) return;
        NeonTeam team = TeamOf(clientId);
        if (team == NeonTeam.None) return;

        if (GameTime < UnlockSeconds)
        {
            Tell(clientId, $"Surrender unlocks at 5:00 ({LeaverPenalty.Clock(Mathf.CeilToInt(UnlockSeconds - GameTime))} to go).");
            return;
        }
        if (active.ContainsKey(team)) { ServerCast(clientId, true); return; }
        float wait;
        if (nextAllowed.TryGetValue(team, out wait) && Time.time < wait)
        {
            Tell(clientId, $"Your team can call another surrender vote in {LeaverPenalty.Clock(Mathf.CeilToInt(wait - Time.time))}.");
            return;
        }

        var v = new Vote { team = team, endsAt = Time.time + VoteSeconds };
        v.voters.AddRange(HumansOn(team));
        if (!v.voters.Contains(clientId)) v.voters.Add(clientId);
        v.ballots[clientId] = true;                       // calling it is a YES, like League
        active[team] = v;
        Evaluate(v);
    }

    public void ServerCast(ulong clientId, bool yes)
    {
        if (!IsServer) return;
        Vote v;
        if (!active.TryGetValue(TeamOf(clientId), out v) || !v.voters.Contains(clientId) || v.ballots.ContainsKey(clientId)) return;
        v.ballots[clientId] = yes;
        Evaluate(v);
    }

    void Update()
    {
        if (!IsServer || active.Count == 0) return;
        tick -= Time.deltaTime;
        if (tick > 0f) return;
        tick = 0.5f;
        foreach (var v in new List<Vote>(active.Values)) Evaluate(v);   // timeouts + people leaving
    }

    void Evaluate(Vote v)
    {
        v.voters.RemoveAll(id => !IsHuman(id, v.team));
        int total = Mathf.Max(1, v.voters.Count);
        int yes = 0, no = 0;
        foreach (var id in v.voters)
        {
            bool b;
            if (v.ballots.TryGetValue(id, out b)) { if (b) yes++; else no++; }
        }
        int need = Needed(total);
        bool passed = yes >= need;
        bool failed = !passed && (total - no < need || Time.time >= v.endsAt);

        if (passed || failed)
        {
            active.Remove(v.team);
            Send(v, yes, no, total, need, false, passed ? "passed" : "failed");
            if (passed) { if (GameManager.Instance != null) GameManager.Instance.ServerSurrender(v.team); }
            else nextAllowed[v.team] = Time.time + RetrySeconds;
            return;
        }
        string sig = $"{yes}/{no}/{total}/{v.ballots.Count}";
        if (sig != v.lastSent) { v.lastSent = sig; Send(v, yes, no, total, need, true, ""); }
    }

    void Send(Vote v, int yes, int no, int total, int need, bool open, string result)
    {
        if (v.voters.Count == 0) return;
        var voted = new List<ulong>(v.ballots.Keys).ToArray();
        var p = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = v.voters.ToArray() } };
        StateClientRpc(yes, no, total, need, open, Mathf.Max(0f, v.endsAt - Time.time), voted, result, p);
    }

    void Tell(ulong clientId, string msg)
    {
        var p = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } } };
        TellClientRpc(msg, p);
    }

    static BaseHero HeroOf(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        NetworkClient c;
        if (nm == null || !nm.ConnectedClients.TryGetValue(clientId, out c) || c.PlayerObject == null) return null;
        return c.PlayerObject.GetComponent<BaseHero>();
    }

    static NeonTeam TeamOf(ulong clientId)
    {
        var h = HeroOf(clientId);
        return h != null ? h.Team : NeonTeam.None;
    }

    static bool IsHuman(ulong clientId, NeonTeam team)
    {
        var h = HeroOf(clientId);
        return h != null && !h.isBot && h.Team == team;
    }

    static List<ulong> HumansOn(NeonTeam team)
    {
        var list = new List<ulong>();
        foreach (var id in NetworkManager.Singleton.ConnectedClientsIds)
            if (IsHuman(id, team)) list.Add(id);
        return list;
    }

    // ── Server → this team's phones ─────────────────────────────────────────

    [ClientRpc]
    void StateClientRpc(int yes, int no, int total, int need, bool open, float secondsLeft, ulong[] voted, string result, ClientRpcParams p = default)
    {
        LocalOpen = open;
        LocalYes = yes; LocalNo = no; LocalVoters = total; LocalNeeded = need;
        LocalEndsAt = Time.unscaledTime + secondsLeft;
        LocalVoted = voted != null && Array.IndexOf(voted, NetworkManager.Singleton.LocalClientId) >= 0;
        if (result == "failed") HUDManager.PostToast($"SURRENDER FAILED  ({yes} YES, {no} NO)", 3.5f);
        try { LocalChanged?.Invoke(result); } catch (Exception e) { Debug.LogException(e); }
    }

    [ClientRpc]
    void TellClientRpc(string msg, ClientRpcParams p = default) => HUDManager.PostToast(msg, 3f);
}
