// Assets/Scripts/Heroes/DarkMysteries/NaughtAbilityData.cs
// Neon Strike — NAUGHT | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > NaughtAbilityData
// 3. Assign the created asset to NaughtHero.data in the Inspector
using UnityEngine;
[CreateAssetMenu(
    fileName = "NaughtAbilityData",
    menuName  = "NeonStrike/Heroes/NaughtAbilityData")]
public class NaughtAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    public float baseHP        = 1010f;
    public float baseMP        = 475f;
    public float baseMoveSpeed = 5.9f;
    // ───  Passive — MICRO-STUTTER ─────────────────────────────────────────────
    [Header("Passive — MICRO-STUTTER")]
    [Tooltip("Seconds between stutter charge builds.")]
    public float chargeBuiltTime = 8f;
    [Tooltip("Maximum stutter charges held.")]
    public int maxStutterCharges = 2;
    [Tooltip("Seconds between temporal flickers.")]
    public float flickerInterval = 12f;
    [Tooltip("How long each flicker lasts (dodge window).")]
    public float flickerDuration = 0.4f;
    [Tooltip("Chance to dodge an attack during flicker (0-1).")]
    [Range(0f, 1f)]
    public float flickerDodgeChance = 0.3f;
    // ───  Q — STUTTER ─────────────────────────────────────────────────────────
    [Header("Q — STUTTER")]
    public float stutterDamage        = 75f;
    public float stutterCooldown      = 8f;
    public float stutterMPCost        = 45f;
    public float stutterStunDuration  = 0.6f;
    public float blinkDuration        = 0.15f;
    [Tooltip("Damage multiplier when Stutter Charges are loaded.")]
    public float stutterChargeMult = 1.35f;
    [Tooltip("CD reduction per charge loaded (seconds).")]
    public float stutterChargeCD = 1.5f;
    [Tooltip("Double stutter second hit damage as % of first.")]
    [Range(0f, 1f)]
    public float doubleStutterSecondHitPct = 0.8f;
    [Tooltip("Search radius for double stutter second target.")]
    public float doubleStutterSearchRadius = 6f;
    // ───  W — REWIND ──────────────────────────────────────────────────────────
    [Header("W — REWIND")]
    public float rewindCooldown     = 20f;
    public float rewindMPCost       = 60f;
    public float rewindImpactDamage = 60f;
    public float rewindImpactRadius = 2.5f;
    [Tooltip("HP healed on arrival when below 30% HP (as % of max HP).")]
    [Range(0f, 0.5f)]
    public float rewindLowHPHealPct = 0.15f;
    // ───  E — FRAGMENT ZONE ───────────────────────────────────────────────────
    [Header("E — FRAGMENT ZONE")]
    public float fragmentCooldown  = 16f;
    public float fragmentMPCost    = 55f;
    public float fragmentDPS       = 55f;
    public float fragmentLifetime  = 3f;
    public float fragmentRadius    = 3.5f;
    [Range(0f, 0.6f)]
    public float fragmentSlowAmt   = 0.35f;
    [Tooltip("Max Fragment Zones active simultaneously.")]
    public int maxFragmentZones    = 3;
    // ───  R — THE SPACE BETWEEN SECONDS ───────────────────────────────────────
    [Header("R — THE SPACE BETWEEN SECONDS")]
    public float spaceCooldown         = 130f;
    public float spaceMPCost           = 120f;
    public float spaceFreezeDuration   = 3f;
    public float spaceBaseDamage       = 360f;
    [Tooltip("Bonus damage per unit of captured velocity × freeze duration.")]
    public float spaceVelocityScale    = 12f;
    [Tooltip("Target search radius for the ult cast.")]
    public float spaceTargetRadius     = 1.5f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        maxStutterCharges  = Mathf.Clamp(maxStutterCharges, 1, 5);
        maxFragmentZones   = Mathf.Clamp(maxFragmentZones, 1, 5);
        stutterCooldown  = Mathf.Max(1f, stutterCooldown);
        rewindCooldown   = Mathf.Max(1f, rewindCooldown);
        fragmentCooldown = Mathf.Max(1f, fragmentCooldown);
        spaceCooldown    = Mathf.Max(1f, spaceCooldown);
        spaceFreezeDuration = Mathf.Max(0.5f, spaceFreezeDuration);
    }
}
