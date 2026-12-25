// Assets/Scripts/Core/TeamManager.cs
// We Who Remain — Team Manager
// Handles Architecture (Team A) vs The Strip (Team B) assignment,
// spawn points, and team-wide buffs / surge mechanics.

using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public enum NeonTeam
{
    None         = 0,
    Architecture = 1,   // Team A — corporate megastructure side
    TheStrip     = 2    // Team B — street-level strip side
}

public class TeamManager : NetworkBehaviour
{
    public static TeamManager Instance;

    // ── Team Neon Totals (for Surge calculation) ─────────────────────────────

    public NetworkVariable<float> architectureNeonTotal = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> stripNeonTotal = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> architectureSurging = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> stripSurging = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Spawn Points ─────────────────────────────────────────────────────────

    [Header("Spawn Points")]
    public Transform[] architectureSpawnPoints;
    public Transform[] stripSpawnPoints;

    // ── Surge Threshold ──────────────────────────────────────────────────────

    [Header("Surge Settings")]
    [Tooltip("Neon gap at which the losing team's Surge activates")]
    public float surgeNeonGapThreshold = 800f;

    // ── Internal ─────────────────────────────────────────────────────────────

    private Dictionary<ulong, NeonTeam> clientTeamMap = new Dictionary<ulong, NeonTeam>();
    private int nextTeamAssignment = 0;   // alternates to balance teams

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            NetworkManager.Singleton.OnClientConnectedCallback    += AssignTeamOnConnect;
            NetworkManager.Singleton.OnClientDisconnectCallback   += RemoveClientFromTeam;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback    -= AssignTeamOnConnect;
            NetworkManager.Singleton.OnClientDisconnectCallback   -= RemoveClientFromTeam;
        }
    }

    void Update()
    {
        if (!IsServer) return;
        EvaluateSurge();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Server: register a team for a client id without the connect callback (MatchSpawner, bots).</summary>
    public void ServerAssignTeam(ulong clientId, NeonTeam team)
    {
        if (!IsServer) return;
        clientTeamMap[clientId] = team;
    }

    /// <summary>Server: pick the team with fewer players (used by MatchSpawner).</summary>
    public NeonTeam NextBalancedTeam()
    {
        int a = 0, b = 0;
        foreach (var h in FindObjectsOfType<BaseHero>()) { if (h.Team == NeonTeam.Architecture) a++; else if (h.Team == NeonTeam.TheStrip) b++; }
        return a <= b ? NeonTeam.Architecture : NeonTeam.TheStrip;
    }

    public NeonTeam GetTeamForClient(ulong clientId)
    {
        return clientTeamMap.TryGetValue(clientId, out NeonTeam t) ? t : NeonTeam.None;
    }

    public bool AreEnemies(ulong clientA, ulong clientB)
    {
        NeonTeam a = GetTeamForClient(clientA);
        NeonTeam b = GetTeamForClient(clientB);
        return a != NeonTeam.None && b != NeonTeam.None && a != b;
    }

    public bool AreAllies(ulong clientA, ulong clientB)
    {
        NeonTeam a = GetTeamForClient(clientA);
        NeonTeam b = GetTeamForClient(clientB);
        return a != NeonTeam.None && a == b;
    }

    /// <summary>Every spawned hero on a team (server and clients).</summary>
    public System.Collections.Generic.List<BaseHero> GetTeamMembers(NeonTeam team)
    {
        var list = new System.Collections.Generic.List<BaseHero>();
        foreach (var h in FindObjectsOfType<BaseHero>())
            if (h != null && h.Team == team) list.Add(h);
        return list;
    }

    public Transform GetSpawnPoint(NeonTeam team, int index = 0)
    {
        if (team == NeonTeam.Architecture && architectureSpawnPoints != null && architectureSpawnPoints.Length > 0)
            return architectureSpawnPoints[index % architectureSpawnPoints.Length];
        if (team == NeonTeam.TheStrip && stripSpawnPoints != null && stripSpawnPoints.Length > 0)
            return stripSpawnPoints[index % stripSpawnPoints.Length];
        return null;
    }

    /// <summary>Call after a hero earns Neon to keep team totals updated for Surge.</summary>
    public void ReportNeonEarned(ulong clientId, float amount)
    {
        if (!IsServer) return;
        NeonTeam team = GetTeamForClient(clientId);
        if (team == NeonTeam.Architecture) architectureNeonTotal.Value += amount;
        else if (team == NeonTeam.TheStrip) stripNeonTotal.Value += amount;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  INTERNAL
    // ─────────────────────────────────────────────────────────────────────────

    private void AssignTeamOnConnect(ulong clientId)
    {
        NeonTeam assigned = (nextTeamAssignment % 2 == 0) ? NeonTeam.Architecture : NeonTeam.TheStrip;
        clientTeamMap[clientId] = assigned;
        nextTeamAssignment++;

        Debug.Log($"Client {clientId} assigned to team: {assigned}");

        // The player object may already exist — tag it so IsEnemy/IsAlly work immediately
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var c) && c.PlayerObject != null)
            c.PlayerObject.GetComponent<BaseHero>().Real()?.ServerSetTeam(assigned);

        // Inform the client of their team assignment
        NotifyClientOfTeamClientRpc(clientId, (int)assigned);
    }

    [ClientRpc]
    private void NotifyClientOfTeamClientRpc(ulong clientId, int teamIndex)
    {
        if (NetworkManager.Singleton.LocalClientId != clientId) return;
        Debug.Log($"You are on team: {(NeonTeam)teamIndex}");
        // Hook into local UI here to display team identity
    }

    private void RemoveClientFromTeam(ulong clientId)
    {
        clientTeamMap.Remove(clientId);
    }

    private void EvaluateSurge()
    {
        float gap = architectureNeonTotal.Value - stripNeonTotal.Value;

        // Architecture is behind
        architectureSurging.Value = gap < -surgeNeonGapThreshold;
        // Strip is behind
        stripSurging.Value        = gap > surgeNeonGapThreshold;

        // Push surge flag to each hero's NeonCurrency component
        foreach (var kvp in clientTeamMap)
        {
            ulong clientId = kvp.Key;
            NeonTeam team  = kvp.Value;

            if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
            {
                if (client.PlayerObject == null) continue;
                NeonCurrency nc = client.PlayerObject.GetComponent<NeonCurrency>();
                if (nc == null) continue;

                nc.isSurging = team == NeonTeam.Architecture
                    ? architectureSurging.Value
                    : stripSurging.Value;
            }
        }
    }
}
