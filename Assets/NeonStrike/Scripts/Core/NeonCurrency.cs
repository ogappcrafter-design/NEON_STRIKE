// Assets/Scripts/Core/NeonCurrency.cs
// We Who Remain — Neon Currency System
// "Neon" replaces gold. Every Neon acquisition is lore-significant STRIKE energy.
// Handles passive income, surge bonus for losing teams, and spending.

using UnityEngine;
using Unity.Netcode;
using System.Collections;

[RequireComponent(typeof(BaseHero))]
public class NeonCurrency : NetworkBehaviour
{
    // ── Networked State ──────────────────────────────────────────────────────

    public NetworkVariable<float> neon = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Passive Income Settings ──────────────────────────────────────────────

    [Header("Passive Income (Corruption Spikes)")]
    public float passiveIncomePerSecond    = 2.5f;
    public float zoneControlIncomeBonus    = 0.5f;   // when controlling Data Nodes etc.

    [Header("Match Start")]
    [Tooltip("Neon every hero starts the match with (enough for a couple of consumables)")]
    public float startingNeon = 500f;

    [Header("Kill Rewards")]
    public float minionKillReward          = 20f;
    public float lastHitBonusReward        = 8f;
    public float playerKillReward          = 150f;
    public float playerAssistReward        = 50f;

    [Header("Objective Rewards")]
    public float towerKillReward           = 200f;
    public float nexusKillReward           = 500f;
    public float cathedralSignalReward     = 300f;

    [Header("The Surge — Comeback Mechanic")]
    [Tooltip("Multiplier applied to ALL Neon income when team is significantly behind")]
    public float surgeIncomeMultiplier     = 1.5f;
    [HideInInspector] public bool isSurging = false;   // set by TeamManager

    // ── Private ──────────────────────────────────────────────────────────────

    private float passiveTimer;
    private bool  zoneControlActive;

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    public override void OnNetworkSpawn()
    {
        if (IsServer && neon.Value <= 0f) neon.Value = startingNeon;
    }

    void Update()
    {
        if (!IsServer) return;
        HandlePassiveIncome();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Award Neon — applies surge multiplier if active.</summary>
    public void AwardNeon(float amount)
    {
        if (!IsServer) return;
        if (isSurging) amount *= surgeIncomeMultiplier;
        neon.Value += amount;
    }

    [ServerRpc] public void AwardNeonServerRpc(float amount) => AwardNeon(amount);

    /// <summary>Attempt to spend Neon. Returns true if successful.</summary>
    public bool SpendNeon(float amount)
    {
        if (!IsServer) return false;
        if (neon.Value < amount) return false;
        neon.Value -= amount;
        return true;
    }

    [ServerRpc]
    public void SpendNeonServerRpc(float amount, ServerRpcParams rpcParams = default)
    {
        SpendNeon(amount);
    }

    /// <summary>Server: fired for every last-hit / takedown (the tutorial listens).</summary>
    public static event System.Action<NeonCurrency> MinionLastHit, HeroTakedown;

    public void OnMinionKill(bool isLastHit)
    {
        try { MinionLastHit?.Invoke(this); } catch (System.Exception e) { Debug.LogException(e); }
        float reward = minionKillReward + (isLastHit ? lastHitBonusReward : 0f);
        AwardNeon(reward);
        // Also award corruption points
        GetComponent<CorruptionSystem>().Real()?.AddCorruptionPoints(15f);
    }

    public void OnPlayerKill()
    {
        try { HeroTakedown?.Invoke(this); } catch (System.Exception e) { Debug.LogException(e); }
        AwardNeon(playerKillReward);
        GetComponent<CorruptionSystem>().Real()?.AddCorruptionPoints(60f);
    }

    public void OnPlayerAssist()
    {
        try { HeroTakedown?.Invoke(this); } catch (System.Exception e) { Debug.LogException(e); }
        AwardNeon(playerAssistReward);
        GetComponent<CorruptionSystem>().Real()?.AddCorruptionPoints(25f);
    }

    public void OnTowerDestroyed()
    {
        AwardNeon(towerKillReward);
        GetComponent<CorruptionSystem>().Real()?.AddCorruptionPoints(80f);
    }

    public void OnCathedralSignalKill()
    {
        AwardNeon(cathedralSignalReward);
        GetComponent<CorruptionSystem>().Real()?.AddCorruptionPoints(120f);
    }

    public void SetZoneControl(bool active) => zoneControlActive = active;

    // ─────────────────────────────────────────────────────────────────────────
    //  INTERNAL
    // ─────────────────────────────────────────────────────────────────────────

    private void HandlePassiveIncome()
    {
        passiveTimer += Time.deltaTime;
        if (passiveTimer >= 1f)
        {
            passiveTimer = 0f;
            float income = passiveIncomePerSecond;
            if (zoneControlActive) income += zoneControlIncomeBonus;
            AwardNeon(income);
        }
    }
}
