// Assets/Scripts/Objectives/NexusCore.cs
// We Who Remain — Nexus Core
// Team A: THE MAINFRAME (cold blue server core)
// Team B: THE SIGNAL TOWER (neon graffiti broadcast antenna)
// Win condition: destroy the enemy Nexus Core via Full Product Realization.
// Also implements the Purge Protocol last-ditch defensive mechanic.

using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class NexusCore : NetworkBehaviour, ITargetable
{
    [Header("Identity")]
    public NeonTeam owningTeam;
    public string   displayName;   // "The Mainframe" or "The Signal Tower"

    [Header("Stats")]
    public NetworkVariable<float> currentHP = new NetworkVariable<float>(
        5000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> maxHP = new NetworkVariable<float>(
        5000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isVulnerable = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isDestroyed = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Purge Protocol ───────────────────────────────────────────────────────

    [Header("Purge Protocol (Last-Ditch Defense)")]
    public float purgeHPRestorePercent  = 0.5f;    // restores 50% HP to all nodes
    public float purgeNexusBuffDuration = 20f;
    public float purgeNexusBuffHP       = 1500f;   // bonus HP during buff
    public float purgeNeonCost          = 500f;    // team must spend this
    private bool purgePending;
    private bool purgeUsed;

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    public override void OnNetworkSpawn()
    {
        isDestroyed.OnValueChanged += OnNexusDestroyedChanged;
        WorldBars.Track(transform, WorldBars.Style.Nexus, () => currentHP.Value, () => maxHP.Value, () => owningTeam,
                        () => IsSpawned && !isDestroyed.Value, () => !isVulnerable.Value);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DAMAGE
    // ─────────────────────────────────────────────────────────────────────────

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float amount, ulong attackerClientId) => ServerTakeDamage(amount, attackerClientId);

    /// <summary>Server-side damage entry point.</summary>
    public void ServerTakeDamage(float amount, ulong attackerClientId)
    {
        if (!IsServer || isDestroyed.Value || !isVulnerable.Value) return;

        currentHP.Value = Mathf.Max(0f, currentHP.Value - amount);
        DamageFlashClientRpc();

        if (currentHP.Value <= 0f) TriggerDestruction(attackerClientId);
    }

    public void SetVulnerable(bool vulnerable)
    {
        if (!IsServer) return;
        isVulnerable.Value = vulnerable;
        Debug.Log($"{displayName} is now {(vulnerable ? "VULNERABLE" : "protected")}.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PURGE PROTOCOL
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Activate Purge Protocol — costs Neon, heals all nodes, buffs Nexus temporarily.
    /// One use per game. Team must spend the Neon before this activates.
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    public void RequestPurgeProtocolServerRpc(ulong requestingClientId)
    {
        if (!IsServer || purgeUsed || isDestroyed.Value) return;

        // Check if requester is on the owning team
        if (TeamManager.Instance == null) return;
        if (TeamManager.Instance.GetTeamForClient(requestingClientId) != owningTeam) return;

        // Spend Neon from requester
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(requestingClientId, out var client))
        {
            NeonCurrency nc = client.PlayerObject?.GetComponent<NeonCurrency>();
            if (nc == null || !nc.SpendNeon(purgeNeonCost)) return;
        }

        purgeUsed = true;
        StartCoroutine(ActivatePurge());
    }

    private IEnumerator ActivatePurge()
    {
        // Heal all allied structural nodes
        StructuralNode[] allNodes = FindObjectsOfType<StructuralNode>();
        foreach (var node in allNodes)
        {
            if (node.owningTeam == owningTeam)
                node.HealPercent(purgeHPRestorePercent);
        }

        // Buff the nexus
        float originalMax = maxHP.Value;
        maxHP.Value     += purgeNexusBuffHP;
        currentHP.Value += purgeNexusBuffHP;

        PurgeActivatedClientRpc();
        Debug.Log($"{displayName} Purge Protocol activated!");

        yield return new WaitForSeconds(purgeNexusBuffDuration);

        maxHP.Value     = originalMax;
        currentHP.Value = Mathf.Min(currentHP.Value, maxHP.Value);
        PurgeExpiredClientRpc();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DESTRUCTION / WIN CONDITION
    // ─────────────────────────────────────────────────────────────────────────

    private void TriggerDestruction(ulong killerClientId)
    {
        isDestroyed.Value = true;

        // Notify GameManager — this ends the game
        if (GameManager.Instance != null)
        {
            NeonTeam winningTeam = owningTeam == NeonTeam.Architecture
                ? NeonTeam.TheStrip
                : NeonTeam.Architecture;
            GameManager.Instance.OnNexusDestroyed(owningTeam, winningTeam, killerClientId);
        }

        DestructionSequenceClientRpc();
    }

    private void OnNexusDestroyedChanged(bool prev, bool next)
    {
        if (next)
        {
            Sfx.AtFirst("nexus_destroyed|gen_death_boss", transform.position);
            Debug.Log($"{displayName} has been destroyed!");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT RPCS (visuals/audio)
    // ─────────────────────────────────────────────────────────────────────────

    [ClientRpc] private void DamageFlashClientRpc() { /* Trigger damage flash shader/animation */ }
    [ClientRpc] private void PurgeActivatedClientRpc() { Debug.Log($"PURGE PROTOCOL ACTIVE: {displayName}"); }
    [ClientRpc] private void PurgeExpiredClientRpc()   { Debug.Log($"Purge Protocol expired: {displayName}"); }
    [ClientRpc]
    private void DestructionSequenceClientRpc()
    {
        // Play destruction animation, audio, particle effects
        Debug.Log($"FULL PRODUCT REALIZATION — {displayName} consumed.");
    }

    // ── ITargetable ──────────────────────────────────────────────────────────
    public NeonTeam   TargetTeam      => owningTeam;
    public bool       IsTargetAlive   => IsSpawned && !isDestroyed.Value && isVulnerable.Value;
    public Transform  TargetTransform => transform;
    public TargetKind Kind            => TargetKind.Nexus;
    public float      TargetHealth    => currentHP.Value;
    public void ReceiveHit(float amount, BaseHero sourceHero, DamageType type)
        => ServerTakeDamage(amount, sourceHero != null ? sourceHero.OwnerClientId : ulong.MaxValue);
}
