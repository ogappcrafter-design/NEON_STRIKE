// Assets/Scripts/Heroes/Corrupted/SirenAbilityData.cs
// Neon Strike — SIREN | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > SirenAbilityData
// 3. Assign to SirenHero.data in the Inspector
//
// BALANCE NOTE: Siren is uniquely dangerous in close quarters.
// Her passive pull and channeled R make her a nightmare in tight spaces.
// Her weakness is burst damage while singing — she can't dodge, only tank.
// The clinic synergy bonus with Sunday/Mercy should feel meaningful
// without being mandatory. Keep it as a reward, not a requirement.
using UnityEngine;
[CreateAssetMenu(
    fileName = "SirenAbilityData",
    menuName  = "NeonStrike/Heroes/SirenAbilityData")]
public class SirenAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    [Tooltip("Siren is deliberately slower — Stage 4 fluid lower body.")]
    public float baseHP        = 1100f;
    public float baseMP        = 490f;
    public float baseMoveSpeed = 4.8f;
    // ───  Passive — SHE SANG FIRST ────────────────────────────────────────────
    [Header("Passive — SHE SANG FIRST")]
    [Tooltip("How often the passive pull ticks while singing (seconds).")]
    public float passivePullInterval = 0.5f;
    [Tooltip("Radius of the passive pull aura while singing.")]
    public float passivePullRadius   = 6f;
    [Tooltip("Distance pulled per tick (scales with resonance stacks).")]
    public float passivePullStrength = 0.3f;
    [Tooltip("Radius to check for Sunday/Mercy clinic synergy.")]
    public float clinicSynergyRadius = 10f;
    [Tooltip("Healing multiplier when Sunday or Mercy is nearby.")]
    public float clinicSynergyHealBonus = 1.25f;
    // ───  Q — SING / RELEASE ──────────────────────────────────────────────────
    [Header("Q — SING / RELEASE")]
    [Tooltip("Cooldown starts on RELEASE, not on activation.")]
    public float singCooldown         = 6f;
    public float singReleaseMPCost    = 0f;
    [Tooltip("Move speed penalty while singing.")]
    [Range(0f, 0.5f)]
    public float singingSpeedPenalty  = 0.2f;
    [Tooltip("How many seconds between resonance stack builds while singing.")]
    public float resonanceBuildTime   = 1.5f;
    [Tooltip("Max resonance stacks.")]
    public int   maxResonance         = 6;
    public float singReleaseDamage    = 40f;
    public float singReleaseRadius    = 6f;
    [Tooltip("Damage multiplier per resonance stack on release.")]
    public float singReleaseStackMult = 0.3f;
    public float singMidStunDur       = 0.8f;
    public float singMaxStunDur       = 1.5f;
    // ───  W — THE VOICE ───────────────────────────────────────────────────────
    [Header("W — THE VOICE")]
    public float voiceCooldown      = 14f;
    public float voiceMPCost        = 60f;
    public float voiceDamage        = 95f;
    public float voiceRadius        = 9f;
    [Tooltip("Damage scale per resonance stack.")]
    public float voiceResScale      = 0.08f;
    public float voiceSilenceDur    = 2f;
    public float voiceMidStunDur    = 0.8f;
    public float voiceMaxStunDur    = 1f;
    // ───  E — PULL THEM ───────────────────────────────────────────────────────
    [Header("E — PULL THEM")]
    public float pullCooldown  = 20f;
    public float pullMPCost    = 65f;
    public float pullDamage    = 75f;
    public float pullRadius    = 7f;
    public float pullDistance  = 2f;
    // ───  R — SHE'S STILL THERE ───────────────────────────────────────────────
    [Header("R — SHE'S STILL THERE")]
    public float channelCooldown  = 140f;
    public float channelMPCost    = 130f;
    public float channelDuration  = 5f;
    public float channelRadius    = 10f;
    public float channelAllyHPS   = 55f;
    public float channelEnemyDPS  = 55f;
    [Tooltip("Damage per resonance stack on final pulse.")]
    public float finalPulseDamagePerStack = 45f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        maxResonance = Mathf.Clamp(maxResonance, 3, 10);
        singCooldown     = Mathf.Max(1f, singCooldown);
        voiceCooldown    = Mathf.Max(1f, voiceCooldown);
        pullCooldown     = Mathf.Max(1f, pullCooldown);
        channelCooldown  = Mathf.Max(30f, channelCooldown);
        channelDuration = Mathf.Clamp(channelDuration, 2f, 10f);
        resonanceBuildTime = Mathf.Max(0.5f, resonanceBuildTime);
        if (clinicSynergyHealBonus < 1f)
        {
            Debug.LogWarning("[SIREN] clinicSynergyHealBonus should be >= 1 " +
                             "(it's a multiplier, not a reduction).");
            clinicSynergyHealBonus = 1.25f;
        }
    }
}
