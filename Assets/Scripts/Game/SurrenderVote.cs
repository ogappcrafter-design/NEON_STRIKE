// Assets/Scripts/Game/SurrenderVote.cs
// Neon Strike — SURRENDER VOTE
//
// Every MOBA needs a way out of a decided match, and on mobile it matters more:
// sessions are short, players are on the move, and a hopeless 25-minute game is
// how you lose a player permanently.
//
// Rules (genre-standard, all tunable):
//   • Cannot be called before `earliestCallTime` (default 15 min).
//   • A cooldown blocks spam after a failed vote.
//   • Passing needs `requiredRatio` of the *connected* team (default 4/5).
//     Disconnected teammates count as YES — being down a player is precisely
//     when a team wants out, so an AFK shouldn't veto the vote.
//   • The caller auto-votes yes; the vote resolves early once the outcome is
//     mathematically decided rather than always burning the full window.
//
// Server-authoritative: clients only send intent; the server tallies and ends
// the match. Attach to the same object as GameManager.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class SurrenderVote : NetworkBehaviour
{
    [Header("Rules")]
    [Tooltip("Seconds into the match before a surrender may be called.")]
    public float earliestCallTime = 900f;         // 15 minutes
    [Tooltip("Seconds a vote stays open.")]
    public float voteDuration = 30f;
    [Tooltip("Cooldown after a failed vote before the same team may call again.")]
    public float failedCooldown = 180f;
    [Tooltip("Fraction of the team that must agree (0.8 = 4 of 5).")]
    [Range(0.5f, 1f)] public float requiredRatio = 0.8f;

    // ── Networked vote state (so every client can render the vote panel) ─────
    public NetworkVariable<int> activeTeam = new NetworkVariable<int>((int)NeonTeam.None);
    public NetworkVariable<float> timeRemaining = new NetworkVariable<float>(0f);
    public NetworkVariable<int> yesVotes = new NetworkVariable<int>(0);
    public NetworkVariable<int> noVotes = new NetworkVariable<int>(0);
    public NetworkVariable<int> votesNeeded = new NetworkVariable<int>(0);

    public bool VoteInProgress => (NeonTeam)activeTeam.Value != NeonTeam.None;

    private readonly Dictionary<ulong, bool> ballots = new Dictionary<ulong, bool>();
    private readonly Dictionary<NeonTeam, float> nextAllowedTime = new Dictionary<NeonTeam, float>();
    private int eligibleVoters;

    void Update()
    {
        if (!IsServer || !VoteInProgress) return;
        timeRemaining.Value -= Time.deltaTime;
        if (timeRemaining.Value <= 0f) Resolve();
    }

    // ── Calling a vote ──────────────────────────────────────────────────────
    [ServerRpc(RequireOwnership = false)]
    public void CallSurrenderServerRpc(ServerRpcParams p = default)
    {
        if (!IsServer) return;
        ulong caller = p.Receive.SenderClientId;
        NeonTeam team = TeamOf(caller);
        if (team == NeonTeam.None) return;

        if (!CanCall(team, out string reason))
        {
            SurrenderRejectedClientRpc(reason, Target(caller));
            return;
        }

        var voters = ConnectedVoters(team);
        eligibleVoters = voters.Count;
        if (eligibleVoters == 0) return;

        ballots.Clear();
        activeTeam.Value = (int)team;
        timeRemaining.Value = voteDuration;
        // Disconnected teammates are treated as yes — see header.
        int away = Mathf.Max(0, TeamSize(team) - eligibleVoters);
        votesNeeded.Value = Mathf.CeilToInt(TeamSize(team) * requiredRatio);
        yesVotes.Value = away;
        noVotes.Value = 0;

        CastVote(caller, true);                    // caller auto-votes yes
        SurrenderStartedClientRpc((int)team, voteDuration);
    }

    /// <summary>Team members answer the prompt.</summary>
    [ServerRpc(RequireOwnership = false)]
    public void CastVoteServerRpc(bool agree, ServerRpcParams p = default)
    {
        if (!IsServer || !VoteInProgress) return;
        ulong voter = p.Receive.SenderClientId;
        if (TeamOf(voter) != (NeonTeam)activeTeam.Value) return;   // not their vote
        CastVote(voter, agree);
    }

    private void CastVote(ulong clientId, bool agree)
    {
        if (ballots.ContainsKey(clientId)) return;   // one ballot each
        ballots[clientId] = agree;
        if (agree) yesVotes.Value++; else noVotes.Value++;

        // Resolve as soon as the outcome can't change, instead of idling.
        int team = TeamSize((NeonTeam)activeTeam.Value);
        if (yesVotes.Value >= votesNeeded.Value) Resolve();
        else if (noVotes.Value > team - votesNeeded.Value) Resolve();
        else if (ballots.Count >= eligibleVoters) Resolve();
    }

    private void Resolve()
    {
        if (!IsServer || !VoteInProgress) return;
        NeonTeam team = (NeonTeam)activeTeam.Value;
        bool passed = yesVotes.Value >= votesNeeded.Value;

        activeTeam.Value = (int)NeonTeam.None;
        timeRemaining.Value = 0f;
        ballots.Clear();

        if (passed)
        {
            SurrenderResultClientRpc(true, (int)team);
            // The surrendering team loses: the *other* side wins.
            GameManager.Instance?.EndMatch(Opposite(team));
        }
        else
        {
            nextAllowedTime[team] = Time.time + failedCooldown;
            SurrenderResultClientRpc(false, (int)team);
        }
    }

    // ── Eligibility ─────────────────────────────────────────────────────────
    private bool CanCall(NeonTeam team, out string reason)
    {
        reason = null;
        if (VoteInProgress) { reason = "A surrender vote is already running."; return false; }
        if (GameManager.Instance != null && GameManager.Instance.gameTime.Value < earliestCallTime)
        {
            int mins = Mathf.CeilToInt((earliestCallTime - GameManager.Instance.gameTime.Value) / 60f);
            reason = $"Surrender unlocks in {mins} min.";
            return false;
        }
        if (nextAllowedTime.TryGetValue(team, out float t) && Time.time < t)
        {
            reason = $"Wait {Mathf.CeilToInt(t - Time.time)}s before calling again.";
            return false;
        }
        return true;
    }

    private static NeonTeam Opposite(NeonTeam t)
        => t == NeonTeam.Architecture ? NeonTeam.Strip : NeonTeam.Architecture;

    private NeonTeam TeamOf(ulong clientId)
        => TeamManager.Instance != null ? TeamManager.Instance.GetTeam(clientId) : NeonTeam.None;

    private int TeamSize(NeonTeam team)
    {
        var heroes = TeamManager.Instance?.GetHeroes(team);
        return heroes != null && heroes.Count > 0 ? heroes.Count : 5;
    }

    /// <summary>Team members with a live connection (they can actually answer).</summary>
    private List<ulong> ConnectedVoters(NeonTeam team)
    {
        var list = new List<ulong>();
        var nm = NetworkManager.Singleton;
        if (nm == null) return list;
        foreach (var kv in nm.ConnectedClients)
            if (TeamOf(kv.Key) == team) list.Add(kv.Key);
        return list;
    }

    private static ClientRpcParams Target(ulong clientId) => new ClientRpcParams
    {
        Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
    };

    [ClientRpc] private void SurrenderStartedClientRpc(int team, float duration) { /* show vote panel */ }
    [ClientRpc] private void SurrenderResultClientRpc(bool passed, int team) { /* show outcome toast */ }
    [ClientRpc] private void SurrenderRejectedClientRpc(string reason, ClientRpcParams p = default) { /* toast to caller */ }
}
