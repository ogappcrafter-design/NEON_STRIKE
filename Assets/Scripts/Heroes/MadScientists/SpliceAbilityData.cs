// Assets/Scripts/Heroes/MadScientists/SpliceAbilityData.cs
// Neon Strike — SPLICE | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > SpliceAbilityData
// 3. Assign to SpliceHero.data in the Inspector
//
// BALANCE NOTE: Splice rewards preparation heavily.
// A Splice with 5 stacks and a loaded mine is a different character
// than a Splice with no stacks. Design tuning should preserve that gap.
using UnityEngine;
[CreateAssetMenu(
    fileName = "SpliceAbilityData",
    menuName  = "NeonStrike/Heroes/SpliceAbilityData")]
public class SpliceAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    public float baseHP        = 1030f;
    public float baseMP        = 470f;
    public float baseMoveSpeed = 5.9f;
    // ───  Passive — OPTIMIZED SYSTEMS ─────────────────────────────────────────
    [Header("Passive — OPTIMIZED SYSTEMS")]
    [Tooltip("Max Optimization stacks held at once.")]
    public int   maxOptimizationStacks   = 5;
    [Tooltip("Seconds without hitting before stacks begin decaying.")]
    public float stackDecayTime          = 6f;
    [Tooltip("Flat damage bonus per optimization stack (additive).")]
    public float passiveStackDamageBonus = 0.05f;
    [Tooltip("Duration of vulnerability mark from Q dash-through.")]
    public float vulnerabilityDuration   = 4f;
    [Tooltip("Damage vulnerability applied to marked enemies (all sources).")]
    [Range(0f, 0.5f)]
    public float vulnerabilityBonus      = 0.2f;
    [Tooltip("Duration of Ghost Protocol minimap deception.")]
    public float ghostProtocolDuration   = 4f;
    // ───  Q — PRECISION STRIKE ────────────────────────────────────────────────
    [Header("Q — PRECISION STRIKE")]
    public float precisionCooldown       = 8f;
    public float precisionMPCost         = 45f;
    public float precisionDamage         = 95f;
    public float precisionDashDur        = 0.15f;
    [Tooltip("Damage multiplier bonus per stack consumed.")]
    public float precisionStackBonus     = 0.2f;
    [Tooltip("CD reduced per stack consumed (seconds).")]
    public float precisionCDPerStack     = 0.5f;
    [Tooltip("Silence duration at max stacks.")]
    public float precisionMaxStackSilence = 0.8f;
    // ───  W — CYBER MINE ──────────────────────────────────────────────────────
    [Header("W — CYBER MINE")]
    public float mineCooldown        = 20f;
    public float mineMPCost          = 60f;
    public float mineDamage          = 110f;
    public float mineArmTime         = 1f;
    public float mineDetonationDelay = 1.5f;
    public float mineLifetime        = 60f;
    public float mineTriggerRadius   = 1f;
    public float mineBlastRadius     = 3.5f;
    [Tooltip("Blast radius multiplier for upgraded mines.")]
    public float mineUpgradeRadiusMult  = 1.4f;
    [Tooltip("Damage multiplier for upgraded mines.")]
    public float mineUpgradeDamageMult  = 1.3f;
    [Tooltip("Root duration on upgraded mine detonation.")]
    public float mineUpgradeRootDur     = 1f;
    [Tooltip("Max active mines simultaneously.")]
    public int   maxMines               = 3;
    // ───  E — SELF-MODIFICATION ───────────────────────────────────────────────
    [Header("E — SELF-MODIFICATION")]
    public float selfModCooldown        = 25f;
    public float selfModMPCost          = 70f;
    public float selfModHeal            = 110f;
    [Tooltip("Bonus heal multiplier per optimization stack.")]
    public float selfModStackHealBonus  = 0.3f;
    [Tooltip("Next ability damage bonus after self-mod (8s window).")]
    public float selfModNextAbilityBonus = 0.4f;
    // ───  R — WEAPONIZED ──────────────────────────────────────────────────────
    [Header("R — WEAPONIZED")]
    public float weaponizedCooldown      = 120f;
    public float weaponizedMPCost        = 120f;
    public float weaponizedDuration      = 7f;
    public float weaponizedSpeedBonus    = 0.25f;
    public float weaponizedDamageBonus   = 0.3f;
    public float weaponizedDetonRadius   = 5f;
    public float weaponizedBaseDetonDmg  = 260f;
    [Tooltip("Bonus detonation damage per optimization stack at expiry.")]
    public float weaponizedStackScale    = 30f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        maxOptimizationStacks = Mathf.Clamp(maxOptimizationStacks, 1, 10);
        maxMines              = Mathf.Clamp(maxMines, 1, 5);
        precisionCooldown  = Mathf.Max(1f, precisionCooldown);
        mineCooldown       = Mathf.Max(1f, mineCooldown);
        selfModCooldown    = Mathf.Max(1f, selfModCooldown);
        weaponizedCooldown = Mathf.Max(30f, weaponizedCooldown);
        mineArmTime = Mathf.Max(0.1f, mineArmTime);
        mineDetonationDelay = Mathf.Max(0.1f, mineDetonationDelay);
    }
}
