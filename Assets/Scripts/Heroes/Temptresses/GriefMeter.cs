// Assets/Scripts/Heroes/Temptresses/GriefMeter.cs
// Neon Strike — GRIEF METER
// Baddie Bratty's central mechanic. Standalone component per tech architecture spec.
//
// Grief builds when Bratty:
//   - Takes damage (1 grief per 10 damage taken)
//   - An ally dies nearby (+ 20 grief)
//   - Executes an enemy (kills last hit) (+ 25 grief)
//   - W (Brat Stomp) casts (+ 15 grief, handled in hero script)
//   - R casts (+ 30 grief, handled in hero script)
//
// Grief drains:
//   - 5 per second after 3s out of combat
//
// Thresholds:
//   - 50+ grief: all abilities deal 20% bonus damage
//   - 100 grief = BREAKING POINT: next ability auto-crits, resets to 40 after
//
// HUD reads GriefMeter directly via NetworkVariable.
// Danny's name is etched into the UI frame. This is intentional.
using UnityEngine;
using Unity.Netcode;
using System;
public class GriefMeter : NetworkBehaviour
{
    // ──  Networked state — HUD reads this ─────────────────────────────────────
    public NetworkVariable<float> grief = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<bool> isBreakingPoint = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // ──  Constants ─────────────────────────────────────────────────────────────
    public const float GRIEF_MAX           = 100f;
    public const float BREAKING_POINT      = 100f;
    public const float GRIEF_AFTER_BREAK   = 40f;
    public const float DRAIN_RATE          = 5f;     // per second out of combat
    public const float OUT_OF_COMBAT_DELAY = 3f;     // seconds before drain starts
    public const float BONUS_DAMAGE_THRESH = 50f;
    public const float BONUS_DAMAGE_MULT   = 0.20f;  // +20% at 50+ grief
    public const float CRIT_DAMAGE_MULT    = 2.00f;  // Breaking Point crit multiplier
    // ──  Combat tracking ───────────────────────────────────────────────────────
    private float lastCombatTime;
    private bool  breakingPointConsumed = false;
    // ──  Events — BaddieBrattyHero subscribes ─────────────────────────────────
    public event Action OnBreakingPoint;
    public event Action OnGriefChanged;
    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>Add grief. Call from hero script on damage taken, kills, etc.</summary>
    public void AddGrief(float amount)
    {
        if (!IsServer) return;
        float prev = grief.Value;
        grief.Value = Mathf.Min(grief.Value + amount, GRIEF_MAX);
        lastCombatTime = Time.time;
        if (grief.Value >= BREAKING_POINT && prev < BREAKING_POINT)
        {
            isBreakingPoint.Value = true;
            breakingPointConsumed = false;
            OnBreakingPoint?.Invoke();
            BreakingPointClientRpc();
        }
        if (!Mathf.Approximately(prev, grief.Value))
            OnGriefChanged?.Invoke();
    }
    public void AddGriefFromDamage(float damageAmount)
        => AddGrief(damageAmount / 10f);
    public void OnAllyDied()  => AddGrief(20f);
    public void OnKillSecured()=> AddGrief(25f);
    /// <summary>
    /// Call this BEFORE applying ability damage to get the final multiplier.
    /// If at Breaking Point: returns crit multiplier and consumes the crit.
    /// If at 50+ grief: returns 1.20f.
    /// Otherwise: 1.0f.
    /// </summary>
    public float ConsumeAbilityMultiplier()
    {
        if (!IsServer) return 1f;
        if (isBreakingPoint.Value && !breakingPointConsumed)
        {
            breakingPointConsumed  = true;
            isBreakingPoint.Value  = false;
            grief.Value            = GRIEF_AFTER_BREAK;
            BreakingPointConsumedClientRpc();
            return CRIT_DAMAGE_MULT;
        }
        return grief.Value >= BONUS_DAMAGE_THRESH
            ? 1f + BONUS_DAMAGE_MULT
            : 1f;
    }
    /// <summary>Is the next ability a guaranteed crit?</summary>
    public bool IsAtBreakingPoint() => isBreakingPoint.Value && !breakingPointConsumed;
    /// <summary>Is the 50+ grief bonus active?</summary>
    public bool IsGriefBonusActive() => grief.Value >= BONUS_DAMAGE_THRESH;
    // ─────────────────────────────────────────────────────────────────────────
    //  DRAIN TICK
    // ─────────────────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        if (grief.Value <= 0f) return;
        if (Time.time - lastCombatTime < OUT_OF_COMBAT_DELAY) return;
        // Below 20% HP grief doesn't drain — she's in survival mode
        BaseHero hero = GetComponent<BaseHero>();
        if (hero != null && hero.currentHP.Value < hero.maxHP.Value * 0.20f) return;
        float prev = grief.Value;
        grief.Value = Mathf.Max(0f, grief.Value - DRAIN_RATE * Time.deltaTime);
        // If Breaking Point drained away, clear it
        if (isBreakingPoint.Value && grief.Value < BREAKING_POINT)
            isBreakingPoint.Value = false;
        if (!Mathf.Approximately(prev, grief.Value))
            OnGriefChanged?.Invoke();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT VFX TRIGGERS
    // ─────────────────────────────────────────────────────────────────────────
    [ClientRpc]
    private void BreakingPointClientRpc()
    {
        // Heart emblem blazes. Neon bleeds off her in waves.
        // Mascara runs fully. Voice drops quiet and dangerous.
        // HUDManager reads isBreakingPoint NetworkVariable and pulses grief bar.
        // VFX system hooks in here when built.
        Debug.Log("[Bratty] BREAKING POINT — Danny.");
    }
    [ClientRpc]
    private void BreakingPointConsumedClientRpc()
    {
        // Heart dims back to base glow. Grief bar snaps to 40.
        // Short exhale animation if animator supports it.
    }
}
