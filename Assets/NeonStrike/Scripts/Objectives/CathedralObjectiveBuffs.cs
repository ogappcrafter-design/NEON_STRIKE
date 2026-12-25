// Assets/Scripts/Map/CathedralSignalObjective_BuffFix.cs
// We Who Remain — Cathedral Signal Objective (Buff Fix)
// CHANGE: Grant methods now call BuffManager so the buff actually applies.
//
// INSTRUCTIONS: Find GrantCathedralEmpowerment() in your existing
// CathedralSignalObjective.cs and replace it with the version below.
// Do the same for GrantFullCathedralBuff().

using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public static class CathedralObjectiveBuffs
{
    // ── Standard Cathedral Signal kill ──────────────────────────────────────
    // +20% damage, +15% move speed, 3 minutes (180s), stacks +30s per re-kill
    public static void GrantCathedralEmpowerment(List<BaseHero> team, float durationSeconds)
    {
        foreach (BaseHero hero in team)
        {
            BuffManager bm = hero.GetComponent<BuffManager>();
            if (bm == null) continue;

            bm.AddBuff("CathedralEmpowerment_Damage", BuffType.DamageBonus,    0.20f, durationSeconds);
            bm.AddBuff("CathedralEmpowerment_Speed",  BuffType.MoveSpeedBonus, 0.15f, durationSeconds);
        }

        Debug.Log($"[Cathedral Signal] Empowerment granted — {durationSeconds}s duration.");
    }

    // ── Full Cathedral kill (20min+) ─────────────────────────────────────────
    // +35% damage, +20% speed, towers indestructible for 150s
    // Also enhances corruption stage abilities (+15% damage bonus on top)
    public static void GrantFullCathedralBuff(List<BaseHero> team)
    {
        foreach (BaseHero hero in team)
        {
            BuffManager bm = hero.GetComponent<BuffManager>();
            if (bm == null) continue;

            bm.AddBuff("FullCathedral_Damage",      BuffType.DamageBonus,    0.35f, 150f);
            bm.AddBuff("FullCathedral_Speed",        BuffType.MoveSpeedBonus, 0.20f, 150f);
            bm.AddBuff("FullCathedral_Corruption",   BuffType.DamageBonus,    0.15f, 150f);
        }

        Debug.Log("[Full Cathedral] Full buff granted — 150s.");
    }

    // ── Jungle camp buffs ────────────────────────────────────────────────────
    // Architecture side: +15% damage reduction (armor/MR) for 90s
    // Strip side: +15% ability power, +10% healing for 90s

    public static void GrantArchitectureBuff(BaseHero hero)
    {
        BuffManager bm = hero.GetComponent<BuffManager>();
        if (bm == null) return;
        bm.AddBuff("JungleBuff_Architecture_Armor", BuffType.ArmorBonus,       0.15f, 90f);
        bm.AddBuff("JungleBuff_Architecture_MR",    BuffType.MagicResistBonus, 0.15f, 90f);
    }

    public static void GrantStripBuff(BaseHero hero)
    {
        BuffManager bm = hero.GetComponent<BuffManager>();
        if (bm == null) return;
        bm.AddBuff("JungleBuff_Strip_AP",      BuffType.AbilityPowerBonus, 0.15f, 90f);
        bm.AddBuff("JungleBuff_Strip_Healing", BuffType.HealingBonus,      0.10f, 90f);
    }

    // ── The Jackpot (Grand Casino) ───────────────────────────────────────────
    // +20% Neon generation for duration, slight damage bonus

    public static void GrantJackpot(List<BaseHero> team, float duration)
    {
        foreach (BaseHero hero in team)
        {
            BuffManager bm = hero.GetComponent<BuffManager>();
            if (bm == null) continue;
            bm.AddBuff("Jackpot_Neon",   BuffType.NeonGenerationBonus, 0.20f, duration);
            bm.AddBuff("Jackpot_Damage", BuffType.DamageBonus,          0.10f, duration);
        }
    }

    // ── Extraction Charge (top-side objective) ───────────────────────────────
    // Speed burst for the player who picks it up

    public static void GrantExtractionCharge(BaseHero hero)
    {
        BuffManager bm = hero.GetComponent<BuffManager>();
        bm?.AddBuff("ExtractionCharge_Speed", BuffType.MoveSpeedBonus, 0.20f, 60f);
    }
}
