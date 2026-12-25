// Assets/Scripts/Hero/CorruptionUpgrade.cs
// We Who Remain — ScriptableObject defining per-stage ability upgrades
// Attach arrays of these to each hero to drive Corruption Upgrade system

using UnityEngine;

[CreateAssetMenu(fileName = "NewCorruptionUpgrade", menuName = "WE WHO REMAIN/Corruption Upgrade")]
public class CorruptionUpgrade : ScriptableObject
{
    [Header("Identity")]
    public string upgradeName;
    public CorruptionStage requiredStage;
    public float neonCost = 50f;

    [Header("Ability Index — which slot does this upgrade modify?")]
    [Tooltip("0=Q, 1=W, 2=E, 3=R, -1=Passive")]
    public int abilityIndex = 0;

    [Header("Stat Deltas (added on purchase)")]
    public float bonusDamage       = 0f;
    public float cooldownReduction = 0f;  // seconds removed from cooldown
    public float bonusRange        = 0f;
    public float bonusManaCost     = 0f;  // negative = cheaper

    [Header("New Secondary Effect")]
    [TextArea] public string secondaryEffectDescription;

    [Header("Visual")]
    public Sprite upgradeIcon;
    [TextArea] public string flavourText;
}
