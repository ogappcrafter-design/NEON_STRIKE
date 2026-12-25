// Assets/Scripts/Systems/BuffManager.cs
// We Who Remain — Buff Manager
// Makes every buff in the game actually apply to character stats.
// All objectives (Cathedral Signal, Lullaby, Kuro, Jungle camps, etc.)
// call AddBuff() on this component. HeroController + ability damage
// queries GetDamageMultiplier() and GetMoveSpeedMultiplier().

using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public enum BuffType
{
    DamageBonus,        // +% to all damage dealt
    MoveSpeedBonus,     // +% to movement speed
    AbilityPowerBonus,  // +flat AP
    ArmorBonus,
    MagicResistBonus,
    HealingBonus,       // +% to all healing received
    NeonGenerationBonus, // +% to Neon income
    CooldownReduction    // 0.1 = 10% faster cooldowns (capped at 40% in BaseHero)
}

[System.Serializable]
public class ActiveBuff
{
    public string   buffId;       // unique name e.g. "CathedralEmpowerment"
    public BuffType type;
    public float    magnitude;    // 0.2 = 20% bonus
    public float    duration;     // seconds remaining
    public bool     isPermanent;  // true = never expires (e.g. corruption bonuses)
}

[RequireComponent(typeof(BaseHero))]
public class BuffManager : NetworkBehaviour
{
    // All active buffs — server authoritative, clients read via NetworkVariables
    private List<ActiveBuff> activeBuffs = new List<ActiveBuff>();

    // Exposed aggregates — synced so HUD can display them
    public NetworkVariable<float> totalDamageBonus = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> totalMoveSpeedBonus = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> totalHealingBonus = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> totalNeonBonus = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Add a timed buff. Safe to call from any ServerRpc.
    /// </summary>
    public void AddBuff(string buffId, BuffType type, float magnitude, float duration)
    {
        if (!IsServer) return;

        // Remove existing buff of same ID so it refreshes rather than stacks
        activeBuffs.RemoveAll(b => b.buffId == buffId);

        activeBuffs.Add(new ActiveBuff
        {
            buffId      = buffId,
            type        = type,
            magnitude   = magnitude,
            duration    = duration,
            isPermanent = false
        });

        RecalculateTotals();
        NotifyBuffAppliedClientRpc(buffId, type, magnitude, duration);
    }

    /// <summary>
    /// Add a permanent buff (corruption stage bonuses, passive traits).
    /// </summary>
    public void AddPermanentBuff(string buffId, BuffType type, float magnitude)
    {
        if (!IsServer) return;
        activeBuffs.RemoveAll(b => b.buffId == buffId);
        activeBuffs.Add(new ActiveBuff
        {
            buffId      = buffId,
            type        = type,
            magnitude   = magnitude,
            duration    = 0f,
            isPermanent = true
        });
        RecalculateTotals();
    }

    public void RemoveBuff(string buffId)
    {
        if (!IsServer) return;
        activeBuffs.RemoveAll(b => b.buffId == buffId);
        RecalculateTotals();
    }

    /// <summary>Server-side sum of every active buff of a type (armor, resist, CDR, AP...).</summary>
    public float GetTotal(BuffType type)
    {
        float t = 0f;
        foreach (var b in activeBuffs) if (b.type == type) t += b.magnitude;
        return t;
    }

    public bool HasBuff(string buffId)
        => activeBuffs.Exists(b => b.buffId == buffId);

    // ─────────────────────────────────────────────────────────────────────────
    //  QUERY METHODS — called every frame by damage calc + movement
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Multiply outgoing damage by this value.</summary>
    public float GetDamageMultiplier()    => 1f + totalDamageBonus.Value;

    /// <summary>Multiply base move speed by this value.</summary>
    public float GetMoveSpeedMultiplier() => 1f + totalMoveSpeedBonus.Value;

    /// <summary>Multiply incoming healing by this value.</summary>
    public float GetHealingMultiplier()   => Mathf.Max(0.1f, 1f + totalHealingBonus.Value);   // STRIKE can push it below 1

    /// <summary>Multiply Neon income by this value.</summary>
    public float GetNeonMultiplier()      => 1f + totalNeonBonus.Value;

    // ─────────────────────────────────────────────────────────────────────────
    //  TICK
    // ─────────────────────────────────────────────────────────────────────────

    void Update()
    {
        if (!IsServer) return;

        bool changed = false;
        for (int i = activeBuffs.Count - 1; i >= 0; i--)
        {
            if (activeBuffs[i].isPermanent) continue;
            activeBuffs[i].duration -= Time.deltaTime;
            if (activeBuffs[i].duration <= 0f)
            {
                activeBuffs.RemoveAt(i);
                changed = true;
            }
        }
        if (changed) RecalculateTotals();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  INTERNAL
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Speed rule (Kayla, Dec 20): only boots make a champion faster, and only one pair counts (the best,
    /// like League). Ability, passive and objective speed-ups no longer add speed; slows (negative values) still apply.
    /// Shop items put their speed in as "Item_&lt;id&gt;_Speed", and only the Speed-category boots carry any.</summary>
    static bool IsBootsSpeed(ActiveBuff b) => b.buffId != null && b.buffId.StartsWith("Item_") && b.buffId.EndsWith("_Speed");

    /// <summary>The one exception: a STRIKE dose (Ozone Choke) burns speed into you on top of boots.</summary>
    static bool IsStrikeSpeed(ActiveBuff b) => b.buffId != null && b.buffId.StartsWith("Strike_") && b.buffId.EndsWith("_Speed");

    private void RecalculateTotals()
    {
        float dmg = 0f, spd = 0f, heal = 0f, neon = 0f, boots = 0f, strike = 0f;
        foreach (var b in activeBuffs)
        {
            switch (b.type)
            {
                case BuffType.DamageBonus:        dmg  += b.magnitude; break;
                case BuffType.MoveSpeedBonus:
                    if (b.magnitude < 0f) spd += b.magnitude;                                  // slows still slow
                    else if (IsBootsSpeed(b)) boots = Mathf.Max(boots, b.magnitude);           // best boots only
                    else if (IsStrikeSpeed(b)) strike = Mathf.Max(strike, b.magnitude);        // STRIKE dose
                    break;
                case BuffType.HealingBonus:       heal += b.magnitude; break;
                case BuffType.NeonGenerationBonus:neon += b.magnitude; break;
            }
        }
        spd += boots + strike;
        totalDamageBonus.Value    = dmg;
        totalMoveSpeedBonus.Value = spd;
        totalHealingBonus.Value   = heal;
        totalNeonBonus.Value      = neon;
    }

    [ClientRpc]
    private void NotifyBuffAppliedClientRpc(string buffId, BuffType type,
                                            float magnitude, float duration)
    {
        // Hook into HUD buff tray here — buffId maps to icon in UI/UX doc
        Debug.Log($"[BuffManager] {buffId} applied: +{magnitude * 100:F0}% {type} for {duration}s");
    }
}
