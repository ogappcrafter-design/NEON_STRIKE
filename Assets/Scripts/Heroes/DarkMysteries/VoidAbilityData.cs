// Assets/Scripts/Heroes/DarkMysteries/VoidAbilityData.cs
// Neon Strike — VOID | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > VoidAbilityData
// 3. Assign to VoidHero.data in the Inspector
//
// BALANCE NOTE: Void has three different power profiles.
// Contract 0 is a burst assassin. Contract 1 is an elusive skirmisher.
// Contract 2 is an ambiguous disruptor that nobody can fully read.
// All three should be viable. None should feel like a mistake.
// The physics uncertainty dodge is a passive survival tool —
// do not remove it. It defines the character.
using UnityEngine;
[CreateAssetMenu(
    fileName = "VoidAbilityData",
    menuName  = "NeonStrike/Heroes/VoidAbilityData")]
public class VoidAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    public float baseHP        = 1060f;
    public float baseMP        = 460f;
    public float baseMoveSpeed = 6.0f;
    // ───  Passive — UNKNOWN PHYSICS ───────────────────────────────────────────
    [Header("Passive — UNKNOWN PHYSICS")]
    [Tooltip("Chance per physics check that incoming damage phases through.")]
    [Range(0f, 0.3f)]
    public float physicsUncertaintyChance = 0.15f;
    [Tooltip("Move speed bonus while in stealth.")]
    [Range(0f, 0.5f)]
    public float stealthSpeedBonus        = 0.2f;
    // ───  Contract Passive Bonuses ─────────────────────────────────────────────
    [Header("Contract 0 — Architecture Passive")]
    [Range(0f, 0.4f)]
    public float archDamageBonus = 0.15f;
    [Header("Contract 1 — Syndicate Passive")]
    [Range(0f, 0.3f)]
    public float syndNeonBonus   = 0.10f;
    [Header("Contract 2 — Remnants Passive")]
    [Range(0f, 0.3f)]
    public float remnArmorBonus  = 0.08f;
    // ───  Q — VOID STEP ───────────────────────────────────────────────────────
    [Header("Q — VOID STEP")]
    public float voidStepCooldown  = 10f;
    public float voidStepMPCost    = 50f;
    public float voidStepStealthDur = 2.5f;
    // ───  W — CONTRACT MARK ───────────────────────────────────────────────────
    [Header("W — CONTRACT MARK")]
    public float markCooldown    = 18f;
    public float markMPCost      = 60f;
    public float markDuration    = 6f;
    public float markRadius      = 8f;
    [Header("Contract 0 Mark — Architecture")]
    [Range(0f, 0.5f)]
    public float archMarkArmorReduction = 0.2f;
    [Header("Contract 1 Mark — Syndicate")]
    [Range(0f, 0.6f)]
    public float syndMarkSlow    = 0.25f;
    public float syndMarkNeonDPS = 8f;
    [Header("Contract 2 Mark — Remnants")]
    [Range(0f, 0.4f)]
    public float remnMarkShield  = 0.15f;
    // ───  E — SILENT APPROACH ─────────────────────────────────────────────────
    [Header("E — SILENT APPROACH")]
    public float approachCooldown      = 14f;
    public float approachMPCost        = 45f;
    public float approachDamage        = 95f;
    public float approachDashDur       = 0.15f;
    public float approachDashSpd       = 6f;
    public float approachStealthSilence = 0.8f;
    [Header("Contract 0 Approach — Architecture")]
    public float archApproachTrueDmg   = 50f;
    [Header("Contract 2 Approach — Remnants")]
    [Range(0f, 0.5f)]
    public float remnApproachLifesteal = 0.3f;
    // ───  R — WHICH SIDE ──────────────────────────────────────────────────────
    [Header("R — WHICH SIDE")]
    public float whichSideCooldown = 130f;
    public float whichSideMPCost   = 130f;
    [Header("Contract 0 Ultimate — Extraction")]
    [Range(0f, 1f)]
    public float archExecThreshold = 0.4f;
    public float archExecDamage    = 360f;
    public float archNormalDamage  = 220f;
    [Header("Contract 1 Ultimate — Vanishing Act")]
    public float syndVanishDur    = 5f;
    public float syndVanishDmg    = 200f;
    public float syndVanishRadius = 7f;
    [Header("Contract 2 Ultimate — Which Side")]
    public float remnWhichDmg    = 180f;
    [Range(0f, 0.5f)]
    public float remnWhichShield = 0.25f;
    public float remnWhichRadius = 6f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        voidStepCooldown  = Mathf.Max(1f, voidStepCooldown);
        markCooldown      = Mathf.Max(1f, markCooldown);
        approachCooldown  = Mathf.Max(1f, approachCooldown);
        whichSideCooldown = Mathf.Max(30f, whichSideCooldown);
        // Physics uncertainty should stay meaningful but not oppressive
        if (physicsUncertaintyChance > 0.25f)
            Debug.LogWarning("[VOID] physicsUncertaintyChance above 0.25 — " +
                             "may feel unfair to play against. Consider keeping at 0.15.");
        // Execution threshold — keep it fair
        archExecThreshold = Mathf.Clamp(archExecThreshold, 0.2f, 0.6f);
    }
}
