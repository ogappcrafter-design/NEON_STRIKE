// Assets/Scripts/Heroes/Temptresses/OracleAbilityData.cs
// Neon Strike — ORACLE | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > OracleAbilityData
// 3. Assign to OracleHero.data in the Inspector
//
// BALANCE NOTE: Oracle's power comes entirely from her prediction system.
// Her raw numbers are moderate. Her prediction accuracy is everything.
// Do not buff her raw damage — tune her prediction window and accuracy threshold.
// A shorter prediction window = harder to use but more rewarding when correct.
// A wider accuracy threshold = more forgiving but less skill expression.
using UnityEngine;
[CreateAssetMenu(
    fileName = "OracleAbilityData",
    menuName  = "NeonStrike/Heroes/OracleAbilityData")]
public class OracleAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    public float baseHP        = 960f;
    public float baseMP        = 520f;
    public float baseMoveSpeed = 5.4f;
    // ───  Passive — GHOST PROJECTION SYSTEM ───────────────────────────────────
    [Header("Passive — GHOST PROJECTION SYSTEM")]
    [Tooltip("How far Oracle can see to build enemy velocity data.")]
    public float visionRadius              = 12f;
    [Tooltip("How far into the future Oracle predicts (seconds).")]
    public float standardPredictTime       = 1.5f;
    [Tooltip("Prediction window during THE KNOWING (seconds).")]
    public float knowingPredictTime        = 3f;
    [Tooltip("Max distance from predicted position for 'accurate' prediction.")]
    public float predictionAccuracyThreshold = 2f;
    [Tooltip("Damage multiplier when prediction is inaccurate.")]
    [Range(0f, 1f)]
    public float inaccuratePredictionMult  = 0.75f;
    // ───  Filing System ───────────────────────────────────────────────────────
    [Header("Filing System")]
    [Tooltip("Cumulative seconds in vision before an enemy is 'filed'.")]
    public float filingThreshold           = 30f;
    [Tooltip("Damage vulnerability applied to filed enemies (Oracle only).")]
    [Range(0f, 0.3f)]
    public float filingVulnerability       = 0.1f;
    // ───  Q — SILVER GAZE ─────────────────────────────────────────────────────
    [Header("Q — SILVER GAZE")]
    public float gazeCooldown     = 8f;
    public float gazeMPCost       = 50f;
    public float gazeDamage       = 50f;
    public float gazeTravelTime   = 0.3f;
    public float gazeSlowDur      = 2f;
    [Range(0f, 1f)]
    public float gazeSlowAmt      = 0.45f;
    // ───  W — ANCESTRAL CALL ──────────────────────────────────────────────────
    [Header("W — ANCESTRAL CALL")]
    public float ancestralCooldown      = 18f;
    public float ancestralMPCost        = 65f;
    public float ancestralDamage        = 70f;
    public float ancestralRootDur       = 1.5f;
    public float ancestralTrapLifetime  = 3f;
    public float ancestralTriggerRadius = 1.5f;
    // ───  E — ALREADY WRITTEN ─────────────────────────────────────────────────
    [Header("E — ALREADY WRITTEN")]
    public float writtenCooldown     = 20f;
    public float writtenMPCost       = 60f;
    public float writtenDamage       = 80f;
    public float writtenSilenceDur   = 1.2f;
    [Tooltip("Damage multiplier for perfect prediction on E.")]
    public float writtenPerfectMult  = 1.25f;
    [Tooltip("Search radius for finding enemy to reposition to.")]
    public float writtenSearchRadius = 8f;
    // ───  R — THE KNOWING ─────────────────────────────────────────────────────
    [Header("R — THE KNOWING")]
    public float knowingCooldown    = 140f;
    public float knowingMPCost      = 120f;
    public float knowingDuration    = 5f;
    public float knowingDetonDamage = 200f;
    public float knowingDetonRadius = 15f;
    [Tooltip("Damage bonus during Knowing duration.")]
    public float knowingDamageBonus = 0.2f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        standardPredictTime  = Mathf.Clamp(standardPredictTime,  0.5f, 3f);
        knowingPredictTime   = Mathf.Clamp(knowingPredictTime,   1f,   5f);
        predictionAccuracyThreshold = Mathf.Max(0.5f, predictionAccuracyThreshold);
        gazeCooldown      = Mathf.Max(1f, gazeCooldown);
        ancestralCooldown = Mathf.Max(1f, ancestralCooldown);
        writtenCooldown   = Mathf.Max(1f, writtenCooldown);
        knowingCooldown   = Mathf.Max(30f, knowingCooldown);
        if (knowingPredictTime <= standardPredictTime)
        {
            Debug.LogWarning("[ORACLE] knowingPredictTime should be greater than " +
                             "standardPredictTime. THE KNOWING should be a meaningful upgrade.");
            knowingPredictTime = standardPredictTime + 1f;
        }
    }
}
