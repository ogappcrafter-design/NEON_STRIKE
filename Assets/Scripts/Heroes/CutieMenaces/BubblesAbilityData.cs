// Assets/Scripts/Heroes/CutieMenaces/BubblesAbilityData.cs
// Neon Strike — BUBBLES | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > BubblesAbilityData
// 3. Assign the created asset to BubblesHero.data in the Inspector
// 4. All ability values are now tunable without touching code.
using UnityEngine;
[CreateAssetMenu(
    fileName = "BubblesAbilityData",
    menuName  = "NeonStrike/Heroes/BubblesAbilityData")]
public class BubblesAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    [Tooltip("Starting and max HP.")]
    public float baseHP        = 980f;
    [Tooltip("Starting and max Mana (Neon).")]
    public float baseMP        = 470f;
    [Tooltip("Base movement speed units/s.")]
    public float baseMoveSpeed = 6.2f;
    // ───  Passive — CARBONATED ────────────────────────────────────────────────
    [Header("Passive — CARBONATED")]
    [Tooltip("Seconds of continuous movement needed to gain one stack.")]
    public float stackBuildTime = 0.35f;
    [Tooltip("Maximum carbonated stacks.")]
    public int maxStacks = 8;
    [Tooltip("Stack bonus to damage per stack (additive).")]
    public float stackDamageBonus = 0.012f;
    // ───  Q — KICKFLIP ────────────────────────────────────────────────────────
    [Header("Q — KICKFLIP")]
    public float kickflipDamage   = 60f;
    public float kickflipRange    = 5f;
    public float kickflipCooldown = 6f;
    public float kickflipMPCost   = 40f;
    [Tooltip("Damage multiplier at max Carbonated stacks.")]
    public float kickflipMaxStackDamageBonus = 1.3f;
    [Tooltip("Range multiplier at max Carbonated stacks.")]
    public float kickflipMaxStackRangeMultiplier = 2f;
    [Tooltip("Shockwave damage as % of base kickflip damage.")]
    [Range(0f, 1f)]
    public float kickflipShockwavePercent = 0.5f;
    [Tooltip("Shockwave radius when max stacks.")]
    public float kickflipShockwaveRadius = 4f;
    // ───  W — GRIND ───────────────────────────────────────────────────────────
    [Header("W — GRIND")]
    public float grindSpeed    = 14f;
    public float grindDuration = 2f;
    public float grindCooldown = 18f;
    public float grindMPCost   = 55f;
    [Tooltip("How long the trail slow lasts on the ground.")]
    public float trailDuration = 3f;
    [Tooltip("Base trail width radius. Carbonated stacks add 0.1 per stack.")]
    public float trailBaseRadius = 1.2f;
    [Tooltip("Slow amount applied to enemies in the trail.")]
    [Range(0f, 1f)]
    public float trailSlowAmount = 0.4f;
    // ───  E — FOOTAGE ─────────────────────────────────────────────────────────
    [Header("E — FOOTAGE")]
    public float footageCooldown       = 22f;
    public float footageMPCost         = 60f;
    [Tooltip("Radius of each camera node's detection cone.")]
    public float footageConeRadius     = 6f;
    [Tooltip("How long enemies stay marked after leaving the camera cone.")]
    public float footageMarkDuration   = 6f;
    [Tooltip("How long each camera node stays active before expiring.")]
    public float footageLifetime       = 90f;
    [Tooltip("Damage dealt to all marked enemies when PUBLISH is triggered.")]
    public float footagePublishDamage  = 120f;
    [Tooltip("Damage reduction applied to marked enemies.")]
    [Range(0f, 0.5f)]
    public float footageMarkDamageReduction = 0.15f;
    // ───  R — VIRAL ───────────────────────────────────────────────────────────
    [Header("R — VIRAL")]
    public float viralCooldown              = 130f;
    public float viralMPCost                = 120f;
    public float viralDuration              = 6f;
    [Tooltip("Move speed bonus during Viral (0.8 = +80%).")]
    public float viralSpeedBonus            = 0.8f;
    [Tooltip("Damage dealt to each enemy Bubbles passes through.")]
    public float viralPassDamage            = 40f;
    [Tooltip("Radius of the explosion when Viral expires.")]
    public float viralExplosionRadius       = 20f;
    [Tooltip("Base explosion damage before distance scaling.")]
    public float viralExplosionBaseDamage   = 150f;
    [Tooltip("Bonus explosion damage per unit traveled (scales with how far she went).")]
    public float viralExplosionDistanceScale = 5f;
    // ───  Editor Validation ───────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        maxStacks     = Mathf.Clamp(maxStacks, 1, 20);
        kickflipCooldown = Mathf.Max(1f, kickflipCooldown);
        grindCooldown    = Mathf.Max(1f, grindCooldown);
        footageCooldown  = Mathf.Max(1f, footageCooldown);
        viralCooldown    = Mathf.Max(1f, viralCooldown);
    }
}
