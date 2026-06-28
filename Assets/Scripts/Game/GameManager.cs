// Assets/Scripts/Game/GameManager.cs
// Neon Strike — GAME MANAGER
// Server-authoritative match orchestrator and singleton. Owns the match state
// machine, the game clock, team scores, and the reward routing for minion/hero
// kills and structure destruction. Ends the match when a Nexus falls.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public enum GameState { Loading, ChampionSelect, PreGame, InGame, PostGame }

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    // ── Networked match state ────────────────────────────────────────────────
    public NetworkVariable<int> stateValue = new NetworkVariable<int>(
        (int)GameState.Loading, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> gameTime = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // index 0 = Architecture, 1 = Strip
    public NetworkVariable<int> killsArchitecture = new NetworkVariable<int>(0);
    public NetworkVariable<int> killsStrip = new NetworkVariable<int>(0);
    public NetworkVariable<int> winningTeam = new NetworkVariable<int>((int)NeonTeam.None);

    public GameState State => (GameState)stateValue.Value;

    [Header("XP Sharing")]
    public float minionXPShareRadius = 14f;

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

    // ─────────────────────────────────────────────────────────────────────────
    // MATCH FLOW
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        if (IsServer) SetState(GameState.PreGame);
    }

    public void SetState(GameState s)
    {
        if (!IsServer) return;
        stateValue.Value = (int)s;
        if (s == GameState.InGame) MapEventManager.Instance?.BeginEventLoop();
    }

    /// <summary>Called by the spawn/loading flow once all players are in.</summary>
    public void StartMatch()
    {
        if (!IsServer) return;
        gameTime.Value = 0f;
        SetState(GameState.InGame);
    }

    void Update()
    {
        if (!IsServer || State != GameState.InGame) return;
        gameTime.Value += Time.deltaTime;
    }

    public void EndMatch(NeonTeam winner)
    {
        if (!IsServer || State == GameState.PostGame) return;
        winningTeam.Value = (int)winner;
        SetState(GameState.PostGame);
        EndMatchClientRpc((int)winner);
        // Backend reconciliation (match history, MMR) is triggered by the server host
        // emitting a "match_end" socket event — see server/src/game/GameSession.js.
    }

    [ClientRpc] private void EndMatchClientRpc(int winner) { /* show end-game screen */ }

    // ─────────────────────────────────────────────────────────────────────────
    // REWARD ROUTING
    // ─────────────────────────────────────────────────────────────────────────
    public void OnMinionKilled(Minion minion, ulong killerClientId)
    {
        if (!IsServer) return;
        // Last-hit Neon to the killer.
        var killer = FindHero(killerClientId);
        killer?.neonCurrency?.AwardNeon(minion.neonReward);

        // Shared XP to nearby allied heroes.
        var allies = TeamManager.Instance?.GetHeroes(killer != null ? killer.Team : NeonTeam.None);
        if (allies != null)
            foreach (var h in allies)
                if (Vector3.Distance(h.transform.position, minion.transform.position) <= minionXPShareRadius)
                    h.GrantXP(minion.xpReward);
    }

    public void OnHeroKilled(BaseHero victim, ulong killerClientId)
    {
        if (!IsServer) return;
        var killer = FindHero(killerClientId);
        if (killer != null)
        {
            killer.neonCurrency?.OnHeroKill();
            killer.GrantXP(120);
            corruptionReward(killer);
            if (killer.Team == NeonTeam.Architecture) killsArchitecture.Value++;
            else if (killer.Team == NeonTeam.Strip)    killsStrip.Value++;
        }
    }

    private void corruptionReward(BaseHero hero)
    {
        // Performance feeds the live STRIKE corruption climb.
        hero.GetComponent<CorruptionSystem>()?.AddCorruption(25f);
    }

    public void OnStructureDestroyed(Structure s, ulong destroyerClientId)
    {
        if (!IsServer) return;
        // Team gold bounty for objectives.
        NeonTeam destroyer = s.team == NeonTeam.Strip ? NeonTeam.Architecture : NeonTeam.Strip;
        var team = TeamManager.Instance?.GetHeroes(destroyer);
        if (team != null) foreach (var h in team) h.neonCurrency?.AwardNeon(s is Tower ? 250 : 100);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private BaseHero FindHero(ulong clientId)
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var c))
            return c.PlayerObject != null ? c.PlayerObject.GetComponent<BaseHero>() : null;
        return null;
    }

    public string Clock()
    {
        int t = Mathf.FloorToInt(gameTime.Value);
        return $"{t / 60:00}:{t % 60:00}";
    }
}
