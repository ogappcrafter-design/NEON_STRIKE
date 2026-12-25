// Assets/Scripts/Heroes/Corrupted/CathedralAbilityData.cs
// We Who Remain — CATHEDRAL | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > WE WHO REMAIN > Heroes > CathedralAbilityData
// 3. Assign the created asset to CathedralHero.data in the Inspector
//
// BALANCE NOTE: Cathedral is intentionally the most powerful character
// in the game. They are Stage 5. Adjust with extreme care.
// Their weakness is speed and cooldown length — not raw stats.
using UnityEngine;
[CreateAssetMenu(
fileName = "CathedralAbilityData",
menuName = "WE WHO REMAIN/Heroes/CathedralAbilityData")]
public class CathedralAbilityData : ScriptableObject
{
// ─── Base Stats ──────────────────────────────────────────────────────────
[Header("Base Stats")]
[Tooltip("Cathedral has 5x the HP of a standard hero. Adjust carefully.")]
public float baseHP = 5000f;
public float baseMP = 1000f;
[Tooltip("Cathedral is deliberately slow. This is intentional.")]
public float baseMoveSpeed = 4.0f;
[Tooltip("Permanent damage reduction from Stage 5 architecture.")]
[Range(0f, 0.8f)]
public float permanentDamageReduction = 0.4f;
// ─── Passive — ARCHITECTURAL PRESENCE ───────────────────────────────────
[Header("Passive — ARCHITECTURAL PRESENCE")]
public float presenceSlowRadius = 6f;
[Range(0f, 0.5f)]
public float presenceSlowAmount = 0.15f;
public float resonanceBuildRadius = 12f;
public float resonanceBuildTime = 5f;
[Tooltip("Max Signal Resonance stacks.")]
public int maxResonance = 10;
[Tooltip("Damage bonus per resonance stack.")]
public float resonanceDamagePerStack = 0.05f;
[Tooltip("Radius of electrical interference.")]
public float electricalRadius = 8f;
[Tooltip("Chance per 2s pulse to briefly silence an enemy.")]
[Range(0f, 0.3f)]
public float electricalChance = 0.08f;
// ─── Q — THE SIGNAL ──────────────────────────────────────────────────────
[Header("Q — THE SIGNAL")]

public float signalCooldown = 15f;
public float signalMPCost = 80f;
public float signalBaseDamage = 120f;
public float signalBaseRadius = 8f;
public float signalPullDist = 3f;
public float signalMaxStunDur = 1.5f;
[Tooltip("Resonance consumed per Q cast.")]
public int signalResonanceCost = 3;
// ─── W — ARCHITECTURE ────────────────────────────────────────────────────
[Header("W — ARCHITECTURE")]
public float architectureCooldown = 20f;
public float architectureMPCost = 100f;
public float architectureDamage = 80f;
public float architectureRadius = 2f;
public float architectureStunBase = 1.5f;
[Tooltip("Stun duration multiplier per resonance stack.")]
public float architectureResonanceStunScale = 0.1f;
[Tooltip("Damage multiplier if target was recently pulled by Q.")]
public float architecturePullBonus = 1.4f;
// ─── E — SOMETHING TRYING ────────────────────────────────────────────────
[Header("E — SOMETHING TRYING")]
[Tooltip("Long cooldown is intentional. It costs Cathedral something.")]
public float somethingTryingCooldown = 45f;
public float somethingTryingMPCost = 120f;
public float somethingTryingHeal = 350f;
public float somethingTryingRadius = 4f;
[Tooltip("Heal % when no ally is in range (Cathedral heals self).")]
[Range(0f, 1f)]
public float somethingTryingSelfHealPct = 0.5f;
// ─── R — FULL CATHEDRAL ──────────────────────────────────────────────────
[Header("R — FULL CATHEDRAL (Once Per Match)")]
[Tooltip("Once per match. Cannot be tuned down — this is the moment.")]
public float fullCathedralMPCost = 500f;
public float surgeDuration = 6f;
public float surgeRadius = 20f;
public float surgeAfterDuration = 8f;
[Tooltip("Damage bonus granted to allies during surge.")]
public float surgeAllyDamageBonus = 1.0f;
[Tooltip("Move speed bonus granted to allies during surge.")]
public float surgeAllySpeedBonus = 0.5f;
[Tooltip("Cathedral damage reduction during exhaustion.")]
[Range(0f, 1f)]
public float exhaustDamageReduction = 0.8f;
[Tooltip("Damage vulnerability during exhaustion.")]
[Range(0f, 1f)]
public float exhaustVulnerability = 0.5f;
// ─── Validation ──────────────────────────────────────────────────────────

private void OnValidate()
{
baseHP = Mathf.Max(1000f, baseHP);
baseMP = Mathf.Max(100f, baseMP);
baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
maxResonance = Mathf.Clamp(maxResonance, 5, 20);
signalCooldown = Mathf.Max(5f, signalCooldown);
architectureCooldown = Mathf.Max(5f, architectureCooldown);
somethingTryingCooldown = Mathf.Max(20f, somethingTryingCooldown);
surgeDuration = Mathf.Clamp(surgeDuration, 3f, 15f);
surgeAfterDuration = Mathf.Clamp(surgeAfterDuration, 3f, 20f);
}
}