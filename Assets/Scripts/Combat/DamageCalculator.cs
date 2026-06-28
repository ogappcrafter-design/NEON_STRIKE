// Assets/Scripts/Combat/DamageCalculator.cs
// Neon Strike — DAMAGE CALCULATOR
// Static, server-side damage math. Single source of truth for the mitigation
// curves so heroes, towers, minions, and items all resolve damage identically.
//
// Mitigation model (League-style):
//   effective = raw * 100 / (100 + effectiveResist)
//   effectiveResist = max(0, resist * (1 - %pen) - flatPen)
using UnityEngine;

public static class DamageCalculator
{
    public static float CalculatePhysical(float raw, float targetArmor, float armorPenPct = 0f, float flatArmorPen = 0f)
    {
        float resist = Mathf.Max(0f, targetArmor * (1f - Mathf.Clamp01(armorPenPct)) - flatArmorPen);
        return raw * (100f / (100f + resist));
    }

    public static float CalculateMagic(float raw, float targetMR, float magicPenPct = 0f, float flatMagicPen = 0f)
    {
        float resist = Mathf.Max(0f, targetMR * (1f - Mathf.Clamp01(magicPenPct)) - flatMagicPen);
        return raw * (100f / (100f + resist));
    }

    public static float CalculateTrue(float raw) => raw;

    /// <summary>Dispatch by damage type using a target's defensive stats.</summary>
    public static float Mitigate(float raw, DamageType type, float armor, float magicResist,
                                 float armorPenPct = 0f, float magicPenPct = 0f)
    {
        switch (type)
        {
            case DamageType.Physical: return CalculatePhysical(raw, armor, armorPenPct);
            case DamageType.Magic:    return CalculateMagic(raw, magicResist, magicPenPct);
            default:                  return CalculateTrue(raw);
        }
    }

    /// <summary>Heal after healing-power amp and grievous-wounds style reduction.</summary>
    public static float CalculateHeal(float rawHeal, float healingPower = 0f, float healReductionPct = 0f)
        => rawHeal * (1f + healingPower) * (1f - Mathf.Clamp01(healReductionPct));
}
