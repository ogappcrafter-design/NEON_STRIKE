// Assets/Scripts/Core/TeamManager.cs
// Neon Strike — TEAM MANAGER
// Server-side singleton mapping connected clients to their NeonTeam,
// plus a live registry of spawned heroes for team-wide effects.
//
// Hero kits use:
//   TeamManager.Instance.GetTeamMembers(team)  → NetworkClients on that team
//                                                 (each exposes .PlayerObject)
//   TeamManager.Instance.GetHeroes(team)       → spawned BaseHero list
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class TeamManager : NetworkBehaviour
{
    public static TeamManager Instance { get; private set; }

    private readonly Dictionary<ulong, NeonTeam> clientTeams = new Dictionary<ulong, NeonTeam>();
    private readonly List<BaseHero> heroes = new List<BaseHero>();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    // ── Registration ─────────────────────────────────────────────────────────
    public void AssignTeam(ulong clientId, NeonTeam team) => clientTeams[clientId] = team;

    public NeonTeam GetTeam(ulong clientId)
        => clientTeams.TryGetValue(clientId, out var t) ? t : NeonTeam.None;

    public void RegisterHero(BaseHero hero)
    {
        if (hero != null && !heroes.Contains(hero)) heroes.Add(hero);
    }

    public void UnregisterHero(BaseHero hero) => heroes.Remove(hero);

    // ── Queries ──────────────────────────────────────────────────────────────
    /// <summary>Connected clients on a team. Each NetworkClient exposes .PlayerObject.</summary>
    public List<NetworkClient> GetTeamMembers(NeonTeam team)
    {
        var result = new List<NetworkClient>();
        if (NetworkManager.Singleton == null) return result;
        foreach (var kvp in clientTeams)
        {
            if (kvp.Value != team) continue;
            if (NetworkManager.Singleton.ConnectedClients.TryGetValue(kvp.Key, out var client))
                result.Add(client);
        }
        return result;
    }

    /// <summary>Live spawned heroes on a team.</summary>
    public List<BaseHero> GetHeroes(NeonTeam team)
    {
        var result = new List<BaseHero>();
        foreach (var h in heroes)
            if (h != null && h.Team == team) result.Add(h);
        return result;
    }

    public List<BaseHero> AllHeroes() => new List<BaseHero>(heroes);
}
