// Assets/Scripts/Heroes/CutieMenaces/ChompyAbilityData.cs
// Neon Strike — CHOMPY | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > ChompyAbilityData
// 3. Assign the created asset to ChompyHero.data in the Inspector
// 4. All values tunable without touching code.
using UnityEngine;
[CreateAssetMenu(
    fileName = "ChompyAbilityData",
    menuName  = "NeonStrike/Heroes/ChompyAbilityData")]
public class ChompyAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    public float baseHP        = 1100f;
    public float baseMP        = 420f;
    public float baseMoveSpeed = 5.5f;
    // ───  Passive — THIS IS MY BLOCK ──────────────────────────────────────────
    [Header("Passive — THIS IS MY BLOCK")]
    [Tooltip("Bonus HP per Territorial Pride stack at spawn.")]
    public float prideHPPerStack = 8f;
    [Tooltip("Damage bonus per pride stack while in territory (additive).")]
    public float prideDamagePerStack = 0.02f;
    [Tooltip("Flat damage bonus while inside any owned zone.")]
    public float territoryDamageBonus = 0.12f;
    [Tooltip("Armor bonus while inside owned territory.")]
    [Range(0f, 0.5f)]
    public float territoryArmorBonus = 0.1f;
    [Tooltip("Max pride stacks.")]
    public int maxPrideStacks = 15;
    // ───  Q — CHOMP ───────────────────────────────────────────────────────────
    [Header("Q — CHOMP")]
    public float chompDamage        = 80f;
    public float chompRadius        = 1.75f;
    public float chompCooldown      = 8f;
    public float chompMPCost        = 35f;
    public float chompBleedDPS      = 18f;
    public float chompBleedDuration = 3f;
    [Tooltip("HP healed when Chomp kills a target below 25% HP.")]
    public float chompFinisherHeal  = 60f;
    [Tooltip("CD multiplier inside territory (0.7 = 30% faster).")]
    [Range(0.3f, 1f)]
    public float chompTerritoryCD   = 0.7f;
    // ───  W — THIS IS MINE ────────────────────────────────────────────────────
    [Header("W — THIS IS MINE")]
    public float thisIsMineCooldown    = 20f;
    public float thisIsMineMP          = 55f;
    public float thisIsMineBurstRadius = 3f;
    public float thisIsMineBurstDamage = 40f;
    public float zoneRadius            = 4f;
    public float zoneLifetime          = 12f;
    [Range(0f, 0.6f)]
    public float zoneSlowAmount = 0.25f;
    [Tooltip("Max simultaneously active territory zones.")]
    public int maxZones = 2;
    // ───  E — CRUNCH ──────────────────────────────────────────────────────────
    [Header("E — CRUNCH")]
    public float crunchCooldown          = 18f;
    public float crunchMPCost            = 55f;
    public float crunchDamage            = 90f;
    public float crunchChargeSpeed       = 9f;
    public float crunchDuration          = 0.25f;
    public float crunchKnockbackDist     = 3f;
    public float crunchWallBonusDamage   = 50f;
    public float crunchWallStunDuration  = 1f;
    [Tooltip("Duration multiplier when charging inside territory.")]
    [Range(1f, 2f)]
    public float crunchTerritoryDurMult  = 1.4f;
    // ───  R — FEEDING FRENZY ──────────────────────────────────────────────────
    [Header("R — FEEDING FRENZY")]
    public float frenzyCooldown          = 115f;
    public float frenzyMPCost            = 100f;
    public float frenzyBaseDuration      = 6f;
    public float frenzyMaxDuration       = 10f;
    public float frenzyTickDamage        = 60f;
    public float frenzyRadius            = 5f;
    public float frenzyKillExtension     = 1.5f;
    public float frenzyFinalSlamDamage   = 260f;
    [Tooltip("Minimum pride stacks forced at frenzy start.")]
    public int frenzyMinPrideStacks = 8;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        maxPrideStacks = Mathf.Clamp(maxPrideStacks, 1, 30);
        maxZones = Mathf.Clamp(maxZones, 1, 4);
        chompCooldown       = Mathf.Max(1f, chompCooldown);
        thisIsMineCooldown  = Mathf.Max(1f, thisIsMineCooldown);
        crunchCooldown      = Mathf.Max(1f, crunchCooldown);
        frenzyCooldown      = Mathf.Max(1f, frenzyCooldown);
        frenzyBaseDuration = Mathf.Min(frenzyBaseDuration, frenzyMaxDuration);
    }
}
