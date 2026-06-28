// Assets/Scripts/Heroes/Angels/LumenAbilityData.cs
// Neon Strike — LUMEN | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > LumenAbilityData
// 3. Assign to LumenHero.data in the Inspector
//
// BALANCE NOTE: Lumen is the hardest support to kill and the hardest
// to use well. His I DECIDED cooldown is intentionally long.
// The decision has weight because it costs something.
using UnityEngine;
[CreateAssetMenu(
    fileName = "LumenAbilityData",
    menuName  = "NeonStrike/Heroes/LumenAbilityData")]
public class LumenAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    public float baseHP        = 1350f;
    public float baseMP        = 460f;
    [Tooltip("Lumen is deliberately slow. He plants his feet.")]
    public float baseMoveSpeed = 4.8f;
    // ───  Passive — AMBER WARMTH ──────────────────────────────────────────────
    [Header("Passive — AMBER WARMTH")]
    public float passiveAuraRadius    = 5f;
    [Range(0f, 0.2f)]
    public float passiveAuraHealBonus = 0.05f;
    public int   maxWarmthStacks      = 8;
    [Tooltip("Seconds without healing before stacks begin decaying.")]
    public float warmthDecayTime      = 8f;
    [Range(0f, 0.1f)]
    public float warmthArmorPerStack  = 0.03f;
    [Range(0f, 0.1f)]
    public float warmthHealPerStack   = 0.02f;
    [Tooltip("Total heals to trigger amber glow intensify milestone.")]
    public int   amberMilestone       = 50;
    // ───  Q — WARMTH ──────────────────────────────────────────────────────────
    [Header("Q — WARMTH")]
    public float warmthCooldown  = 8f;
    public float warmthMPCost    = 50f;
    public float warmthHeal      = 130f;
    public float warmthRadius    = 7f;
    [Tooltip("Heal multiplier when target is below 30% HP.")]
    public float warmthCriticalMult = 2f;
    [Tooltip("HP threshold for critical heal (as % of max HP).")]
    [Range(0f, 0.5f)]
    public float warmthCriticalThreshold = 0.3f;
    // ───  W — GOLDEN WALL ─────────────────────────────────────────────────────
    [Header("W — GOLDEN WALL")]
    public float wallCooldown  = 20f;
    public float wallMPCost    = 60f;
    public float wallDuration  = 3f;
    public float wallRadius    = 3.5f;
    public float wallAllyHPS   = 40f;
    public float wallEnemyDPS  = 20f;
    [Range(0f, 0.3f)]
    public float wallAllyArmorBonus = 0.1f;
    [Range(0f, 0.6f)]
    public float wallEnemySlowAmt   = 0.3f;
    // ───  E — ANCHOR ──────────────────────────────────────────────────────────
    [Header("E — ANCHOR")]
    public float anchorCooldown  = 16f;
    public float anchorMPCost    = 65f;
    public float anchorDuration  = 2f;
    public float anchorRadius    = 4f;
    public float anchorAllyHPS   = 35f;
    public float anchorEnemyDPS  = 50f;
    [Range(0f, 0.5f)]
    public float anchorDamageReduction = 0.3f;
    [Range(0f, 0.6f)]
    public float anchorEnemySlowAmt    = 0.45f;
    // ───  R — I DECIDED ───────────────────────────────────────────────────────
    [Header("R — I DECIDED")]
    [Tooltip("Long cooldown is intentional. The decision has weight.")]
    public float iDecidedCooldown      = 150f;
    public float iDecidedMPCost        = 130f;
    [Tooltip("Heal as % of each ally's max HP.")]
    [Range(0f, 1f)]
    public float iDecidedAllyHealPct   = 0.45f;
    public float iDecidedEnemyDamage   = 150f;
    [Tooltip("Bonus damage as % of enemy's current HP.")]
    [Range(0f, 0.5f)]
    public float iDecidedEnemyHPDmgPct = 0.3f;
    public float iDecidedRadius        = 10f;
    public float iDecidedRegenDuration = 4f;
    [Tooltip("HP regen target as % of max HP.")]
    [Range(0f, 1f)]
    public float iDecidedRegenPct      = 0.4f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        maxWarmthStacks = Mathf.Clamp(maxWarmthStacks, 1, 20);
        amberMilestone  = Mathf.Max(1, amberMilestone);
        warmthCooldown   = Mathf.Max(1f, warmthCooldown);
        wallCooldown     = Mathf.Max(1f, wallCooldown);
        anchorCooldown   = Mathf.Max(1f, anchorCooldown);
        iDecidedCooldown = Mathf.Max(30f, iDecidedCooldown);
        anchorDuration      = Mathf.Min(anchorDuration, anchorCooldown);
        iDecidedRegenPct    = Mathf.Clamp01(iDecidedRegenPct);
        iDecidedAllyHealPct = Mathf.Clamp01(iDecidedAllyHealPct);
    }
}
