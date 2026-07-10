// Assets/Scripts/Core/BuffManager.cs
// Neon Strike — BUFF MANAGER
// Per-hero stacking buff/debuff container. Server-authoritative.
//
// Hero kits drive this with AddBuff(id, type, magnitude, duration):
//   - Re-adding the same id REFRESHES that entry (used for tick-refreshed auras).
//   - magnitude is additive within a BuffType channel, then read as a multiplier.
//   - A magnitude of 0 is legal — used as a presence flag (e.g. STRIKE immunity).
//
// Channels (BuffType):
//   DamageBonus / HealingBonus / MoveSpeedBonus  → returned as (1 + sum)
//   ArmorBonus                                   → clamped fractional damage
//                                                  reduction (see GetDamageReduction);
//                                                  0-magnitude entries act as flags
//   CooldownReduction                            → returned as clamped sum
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class BuffManager : NetworkBehaviour
{
    private class BuffEntry
    {
        public BuffType type;
        public float magnitude;
        public float remaining;     // seconds; <0 == permanent
        public bool permanent;
    }

    // id → entry. id keeps auras idempotent across per-tick refreshes.
    private readonly Dictionary<string, BuffEntry> entries = new Dictionary<string, BuffEntry>();

    void Update()
    {
        if (!IsServer || entries.Count == 0) return;

        // Tick down and collect expired
        List<string> expired = null;
        foreach (var kvp in entries)
        {
            var e = kvp.Value;
            if (e.permanent) continue;
            e.remaining -= Time.deltaTime;
            if (e.remaining <= 0f)
                (expired ??= new List<string>()).Add(kvp.Key);
        }
        if (expired != null)
            foreach (var id in expired) entries.Remove(id);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUBLIC API
    // ─────────────────────────────────────────────────────────────────────────
    public void AddBuff(string id, BuffType type, float magnitude, float duration)
    {
        if (!IsServer) return;
        if (entries.TryGetValue(id, out var e))
        {
            // Refresh in place
            e.type = type;
            e.magnitude = magnitude;
            e.remaining = duration;
            e.permanent = false;
        }
        else
        {
            entries[id] = new BuffEntry
            {
                type = type, magnitude = magnitude, remaining = duration, permanent = false
            };
        }
    }

    public void AddPermanentBuff(string id, BuffType type, float magnitude)
    {
        if (!IsServer) return;
        entries[id] = new BuffEntry
        {
            type = type, magnitude = magnitude, remaining = -1f, permanent = true
        };
    }

    public void RemoveBuff(string id)
    {
        if (!IsServer) return;
        entries.Remove(id);
    }

    public bool HasBuff(string id) => entries.ContainsKey(id);

    // ─────────────────────────────────────────────────────────────────────────
    // CHANNEL AGGREGATION
    // ─────────────────────────────────────────────────────────────────────────
    private float SumChannel(BuffType type)
    {
        float sum = 0f;
        foreach (var e in entries.Values)
            if (e.type == type) sum += e.magnitude;
        return sum;
    }

    /// <summary>Outgoing damage multiplier. 1.0 baseline.</summary>
    public float GetDamageMultiplier()  => Mathf.Max(0f, 1f + SumChannel(BuffType.DamageBonus));

    /// <summary>Healing dealt/received multiplier. 1.0 baseline.</summary>
    public float GetHealingMultiplier() => Mathf.Max(0f, 1f + SumChannel(BuffType.HealingBonus));

    /// <summary>Movement speed multiplier. 1.0 baseline.</summary>
    public float GetMoveSpeedMultiplier() => Mathf.Max(0.1f, 1f + SumChannel(BuffType.MoveSpeedBonus));

    /// <summary>Raw sum of the ArmorBonus channel (also used as flag channel via HasBuff).</summary>
    public float GetArmorBonus() => SumChannel(BuffType.ArmorBonus);

    /// <summary>
    /// Incoming-damage reduction fraction from the ArmorBonus channel, applied by
    /// BaseHero after armor/MR mitigation. The roster uses this channel as a flat
    /// % reduction on all damage (0.25 == take 25% less), negative values as
    /// armor-shred (target takes more), and large sentinel values (e.g. 999) for
    /// phase/invuln — all handled by the clamp. 0 == no change.
    /// </summary>
    public float GetDamageReduction() => Mathf.Clamp(SumChannel(BuffType.ArmorBonus), -0.75f, 0.9f);

    /// <summary>Cooldown reduction fraction, clamped to a sane 0-0.6 window.</summary>
    public float GetCooldownReduction() => Mathf.Clamp(SumChannel(BuffType.CooldownReduction), -1f, 0.6f);

    /// <summary>In-match Neon (gold) income multiplier. 1.0 baseline.</summary>
    public float GetNeonGenerationMultiplier() => Mathf.Max(0f, 1f + SumChannel(BuffType.NeonGenerationBonus));
}
