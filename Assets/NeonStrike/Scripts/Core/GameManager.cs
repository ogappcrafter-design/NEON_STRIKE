// Assets/Scripts/Core/GameManager_Updated.cs
// Neon Strike — Game Manager (Updated)
// Handles: win conditions, game timer, Strike Surge events, spawn logic.
// Replace original GameManager.cs with this file.

using Unity.Netcode;
using UnityEngine;
using System.Collections;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance;

    [Header("Spawn Points")]
    public Transform[] redSpawnPoints;
    public Transform[] blueSpawnPoints;

    [Header("Game Clock")]
    public NetworkVariable<float> gameTime = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> gameActive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Header("Strike Surge Event")]
    public float surgeCycleInterval = 420f;   // every 7 minutes
    public TheChannel[] channelZones;

    // ── Internal ─────────────────────────────────────────────────────────────

    private float surgeTimer;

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
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            StartCoroutine(StartGameWhenReady());
        }
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
    }

    void Update()
    {
        if (!IsServer || !gameActive.Value) return;

        gameTime.Value += Time.deltaTime;
        HandleStrikeSurge();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  GAME START
    // ─────────────────────────────────────────────────────────────────────────

    private IEnumerator StartGameWhenReady()
    {
        yield return new WaitForSeconds(3f);
        gameActive.Value = true;
        GameStartClientRpc();
    }

    [ClientRpc]
    private void GameStartClientRpc()
    {
        Debug.Log("Welcome to The Strip. Choose carefully.");
    }

    private void OnClientConnected(ulong clientId)
    {
        Debug.Log($"Client {clientId} connected.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  WIN CONDITION
    // ─────────────────────────────────────────────────────────────────────────

    public void OnNexusDestroyed(NeonTeam destroyedTeam, NeonTeam winningTeam, ulong killerClientId)
    {
        if (!IsServer) return;
        gameActive.Value = false;

        string message = winningTeam == NeonTeam.Architecture
            ? "ARCHITECTURE VICTORY — Full Product Realization."
            : "THE STRIP VICTORY — The Signal Endures.";

        EndGameClientRpc(message, (int)winningTeam);
    }

    /// <summary>A team's surrender vote passed (SurrenderVote): the other team wins.</summary>
    public void ServerSurrender(NeonTeam surrendering)
    {
        if (!IsServer || !gameActive.Value) return;
        gameActive.Value = false;
        NeonTeam winner = surrendering == NeonTeam.Architecture ? NeonTeam.TheStrip : NeonTeam.Architecture;
        string message = surrendering == NeonTeam.Architecture
            ? "The Architecture surrendered. The Signal Endures."
            : "The Strip surrendered. Full Product Realization.";
        EndGameClientRpc(message, (int)winner);
    }

    [ClientRpc]
    private void EndGameClientRpc(string message, int winningTeamIndex)
    {
        Debug.Log($"GAME OVER — {message}");
        EndScreen.Show((NeonTeam)winningTeamIndex, message);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  STRIKE SURGE EVENT
    // ─────────────────────────────────────────────────────────────────────────

    private void HandleStrikeSurge()
    {
        surgeTimer += Time.deltaTime;
        if (surgeTimer < surgeCycleInterval) return;
        surgeTimer = 0f;

        foreach (var channel in channelZones)
        {
            if (channel != null) channel.ActivateSurge();
        }

        StrikeSurgeClientRpc();
    }

    [ClientRpc]
    private void StrikeSurgeClientRpc()
    {
        Debug.Log("STRIKE SURGE — The Channel overflows. Stay out of the river.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────

    public string GetFormattedGameTime()
    {
        int minutes = Mathf.FloorToInt(gameTime.Value / 60f);
        int seconds = Mathf.FloorToInt(gameTime.Value % 60f);
        return $"{minutes:00}:{seconds:00}";
    }
}
