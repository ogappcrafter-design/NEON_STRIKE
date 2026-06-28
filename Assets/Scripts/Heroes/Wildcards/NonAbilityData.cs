// Assets/Scripts/Heroes/Wildcards/NonAbilityData.cs
// Neon Strike — NON | ScriptableObject Data Container
//
// HOW TO USE:
// 1. Right-click in Project window
// 2. Create > NeonStrike > Heroes > NonAbilityData
// 3. Assign to NonHero.data in the Inspector
//
// BALANCE NOTE: NON is six characters in one.
// Each configuration should be tuned independently.
// The goal is not to make NON equally strong in every config —
// it's to make each config feel distinct and viable.
// Some configs are hard counters to specific team compositions.
// That's intentional. NON is a wild card. Not every match is the same.
using UnityEngine;
[CreateAssetMenu(
    fileName = "NonAbilityData",
    menuName  = "NeonStrike/Heroes/NonAbilityData")]
public class NonAbilityData : ScriptableObject
{
    // ───  Configuration Base Stats ─────────────────────────────────────────────
    [Header("WATCHER Stats")]
    public float watcherHP    = 1050f;
    public float watcherMP    = 540f;
    public float watcherSpeed = 5.6f;
    [Header("GHOST Stats")]
    public float ghostHP    = 980f;
    public float ghostMP    = 500f;
    public float ghostSpeed = 6.4f;
    [Header("ANCHOR Stats")]
    public float anchorHP    = 1250f;
    public float anchorMP    = 480f;
    public float anchorSpeed = 5.0f;
    [Header("ARCHITECT Stats")]
    public float architectHP    = 1100f;
    public float architectMP    = 510f;
    public float architectSpeed = 5.5f;
    [Header("SIGNAL Stats")]
    public float signalHP    = 960f;
    public float signalMP    = 530f;
    public float signalSpeed = 5.7f;
    [Header("FRAGMENT Stats")]
    public float fragmentHP    = 970f;
    public float fragmentMP    = 490f;
    public float fragmentSpeed = 6.2f;
    // ───  Passive — PRESENT ───────────────────────────────────────────────────
    [Header("Passive — PRESENT")]
    [Tooltip("Cooldown on BLIP (position return).")]
    public float blipCooldown = 30f;
    [Tooltip("Max presence stacks.")]
    public int   maxPresenceStacks = 3;
    [Tooltip("Radius within which enemies build NON's presence stacks.")]
    public float presenceBuildRadius = 4f;
    [Tooltip("Damage bonus per presence stack.")]
    public float presenceStackDamageBonus = 0.08f;
    // ───  Q — PRESENCE (Universal) ────────────────────────────────────────────
    [Header("Q — PRESENCE")]
    public float presenceCooldown  = 30f;
    public float presenceMPCost    = 60f;
    public float presenceDuration  = 3f;
    public float presenceRadius    = 4f;
    // ───  W — Config Abilities ────────────────────────────────────────────────
    [Header("W Config Abilities (shared CD/MP)")]
    public float configWCooldown = 18f;
    public float configWMPCost   = 60f;
    [Header("WATCHER W — Observe")]
    public float watcherObserveRadius   = 10f;
    public float watcherMarkDuration    = 5f;
    [Header("GHOST W — Phase")]
    public float ghostPhaseDuration = 2.5f;
    public float ghostPhaseDamage   = 80f;
    [Header("ANCHOR W — Hold")]
    public float anchorHoldDuration = 4f;
    public float anchorHoldRadius   = 4f;
    [Header("ARCHITECT W — Construct")]
    public float architectWallDuration = 6f;
    [Header("SIGNAL W — Broadcast")]
    public float signalBroadcastDamage = 90f;
    public float signalBroadcastRange  = 10f;
    [Header("FRAGMENT W — Splinter")]
    public float fragmentSplinterDamage = 70f;
    // ───  E — Config Abilities ────────────────────────────────────────────────
    [Header("E Config Abilities (shared CD/MP)")]
    public float configECooldown = 16f;
    public float configEMPCost   = 55f;
    [Header("WATCHER E — Archive")]
    public float watcherArchiveDuration = 6f;
    [Header("GHOST E — Echo")]
    public float ghostEchoSpeed    = 0.4f;
    public float ghostEchoDuration = 3f;
    [Header("ANCHOR E — Weight")]
    public float anchorWeightDuration = 3f;
    [Header("SIGNAL E — Amplify")]
    public float signalAmplifyDuration = 4f;
    public float signalAmplifyRadius   = 6f;
    [Range(0f, 0.5f)]
    public float signalAmplifyBonus    = 0.25f;
    [Header("FRAGMENT E — Reconstitute")]
    public float fragmentReconstDur  = 0.8f;
    public float fragmentReconstHeal = 100f;
    // ───  R — WHAT I KNOW ─────────────────────────────────────────────────────
    [Header("R — WHAT I KNOW")]
    [Tooltip("Long cooldown. NON doesn't share this often.")]
    public float whatIKnowCooldown    = 200f;
    public float whatIKnowMPCost      = 150f;
    public float whatIKnowDuration    = 8f;
    public float whatIKnowDetonDamage = 150f;
    // ───  Validation ──────────────────────────────────────────────────────────
    private void OnValidate()
    {
        watcherHP = Mathf.Max(1f, watcherHP);
        ghostHP   = Mathf.Max(1f, ghostHP);
        anchorHP  = Mathf.Max(1f, anchorHP);
        presenceCooldown  = Mathf.Max(1f, presenceCooldown);
        configWCooldown   = Mathf.Max(1f, configWCooldown);
        configECooldown   = Mathf.Max(1f, configECooldown);
        whatIKnowCooldown = Mathf.Max(60f, whatIKnowCooldown);
        maxPresenceStacks = Mathf.Clamp(maxPresenceStacks, 1, 5);
    }
}
