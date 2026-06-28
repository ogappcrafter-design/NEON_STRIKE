// Assets/Scripts/Heroes/Babies/NineAbilityData.cs
// Neon Strike — NINE | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > NineAbilityData
// 3. Assign to NineHero.data in the Inspector
//
// BALANCE NOTE: Nine's power floor is low and his power ceiling is high.
// At 0 stacks he's slippery but unreliable.
// At 3 stacks he's terrifying.
// The gap between those two states is the design.
// Do not close the gap.
using UnityEngine;
[CreateAssetMenu(
    fileName = "NineAbilityData",
    menuName  = "NeonStrike/Heroes/NineAbilityData")]
public class NineAbilityData : ScriptableObject
{
    // ───  Base Stats ──────────────────────────────────────────────────────────
    [Header("Base Stats")]
    public float baseHP        = 990f;
    public float baseMP        = 450f;
    public float baseMoveSpeed = 6.0f;
    // ───  Passive — PROBABILITY FIELD ─────────────────────────────────────────
    [Header("Passive — PROBABILITY FIELD")]
    [Tooltip("Max Lucky stacks held at once.")]
    public int   maxLuckyStacks          = 3;
    [Tooltip("Base interval in seconds for passive stack generation. " +
             "Actual interval is randomized ±40% around this value.")]
    public float passiveStackInterval    = 6f;
    [Tooltip("Damage bonus per Lucky stack (additive multiplier).")]
    public float stackDamageBonus        = 0.1f;
    // ───  Q — LUCKY SHOT ──────────────────────────────────────────────────────
    [Header("Q — LUCKY SHOT")]
    public float luckyShotCooldown      = 7f;
    public float luckyShotMPCost        = 38f;
    public float luckyShotDamage        = 65f;
    [Tooltip("Chain hit damage as % of primary.")]
    [Range(0f, 1f)]
    public float luckyShotChainPct      = 0.5f;
    [Tooltip("Search radius for chain targets.")]
    public float luckyShotChainRadius   = 7f;
    [Tooltip("Damage multiplier per stack on Q.")]
    public float luckyShotStackMult     = 0.15f;
    [Tooltip("Stun duration at max stacks.")]
    public float luckyShotMaxStackStun  = 0.7f;
    // ───  W — ROLL THE DICE ───────────────────────────────────────────────────
    [Header("W — ROLL THE DICE")]
    public float diceCooldown      = 18f;
    public float diceMPCost        = 45f;
    public float diceDamage        = 50f;
    public float diceStunDuration  = 0.8f;
    public float diceRootDuration  = 1f;
    public float diceSlowDuration  = 2f;
    [Range(0f, 0.8f)]
    public float diceSlowAmount    = 0.4f;
    // ───  E — SCATTER DASH ────────────────────────────────────────────────────
    [Header("E — SCATTER DASH")]
    public float scatterCooldown      = 14f;
    public float scatterMPCost        = 45f;
    public float scatterDamage        = 75f;
    public float scatterSpeed         = 4.5f;
    public float scatterDuration      = 0.2f;
    public float scatterBoostDuration = 1.5f;
    [Range(0f, 0.5f)]
    public float scatterBoostAmount   = 0.25f;
    [Tooltip("Max directional variance at 0 stacks (0 = no variance, 1 = fully random).")]
    [Range(0f, 1f)]
    public float scatterMaxVariance   = 0.3f;
    // ───  R — ELEVEN YEARS ────────────────────────────────────────────────────
    [Header("R — ELEVEN YEARS")]
    public float elevenYearsCooldown = 120f;
    public float elevenYearsMPCost   = 100f;
    public float elevenYearsDamage   = 260f;
    public float elevenYearsHeal     = 160f;
    public float elevenYearsRadius   = 6f;
    [Tooltip("Duration of the probability field. Do not change from 11.")]
    public float elevenYearsDuration = 11f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        baseHP        = Mathf.Max(1f, baseHP);
        baseMP        = Mathf.Max(1f, baseMP);
        baseMoveSpeed = Mathf.Max(1f, baseMoveSpeed);
        maxLuckyStacks = Mathf.Clamp(maxLuckyStacks, 1, 5);
        luckyShotCooldown    = Mathf.Max(1f, luckyShotCooldown);
        diceCooldown         = Mathf.Max(1f, diceCooldown);
        scatterCooldown      = Mathf.Max(1f, scatterCooldown);
        elevenYearsCooldown  = Mathf.Max(30f, elevenYearsCooldown);
        // Protect the 11 seconds — it means something
        if (elevenYearsDuration != 11f)
        {
            Debug.LogWarning("[NINE] elevenYearsDuration should be 11. " +
                             "That number means something. Resetting.");
            elevenYearsDuration = 11f;
        }
    }
}
