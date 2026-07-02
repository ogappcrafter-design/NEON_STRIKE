// Assets/Tests/EditMode/DamageCalculatorTests.cs
// Neon Strike — EditMode tests for the core damage math (pure, no scene needed).
using NUnit.Framework;
using UnityEngine;

public class DamageCalculatorTests
{
    [Test]
    public void True_damage_ignores_resist()
    {
        Assert.AreEqual(100f, DamageCalculator.CalculateTrue(100f));
        Assert.AreEqual(100f, DamageCalculator.Mitigate(100f, DamageType.True, 999f, 999f), 0.001f);
    }

    [Test]
    public void Physical_100_armor_halves_damage()
    {
        // 100 raw vs 100 armor => 100 * 100/(100+100) = 50
        Assert.AreEqual(50f, DamageCalculator.CalculatePhysical(100f, 100f), 0.001f);
    }

    [Test]
    public void Magic_uses_magic_resist_not_armor()
    {
        float dmg = DamageCalculator.Mitigate(100f, DamageType.Magic, armor: 999f, magicResist: 0f);
        Assert.AreEqual(100f, dmg, 0.001f, "Magic damage should ignore armor");
    }

    [Test]
    public void Armor_penetration_reduces_effective_resist()
    {
        // 50% pen against 100 armor => effective 50 => 100 * 100/150 ≈ 66.67
        float dmg = DamageCalculator.CalculatePhysical(100f, 100f, armorPenPct: 0.5f);
        Assert.AreEqual(66.6667f, dmg, 0.01f);
    }

    [Test]
    public void Zero_or_negative_resist_never_amplifies()
    {
        Assert.AreEqual(100f, DamageCalculator.CalculatePhysical(100f, 0f), 0.001f);
        Assert.AreEqual(100f, DamageCalculator.CalculatePhysical(100f, -50f), 0.001f,
            "Negative resist should clamp, not amplify");
    }

    [Test]
    public void Heal_scales_with_power_and_reduction()
    {
        Assert.AreEqual(120f, DamageCalculator.CalculateHeal(100f, healingPower: 0.2f), 0.001f);
        Assert.AreEqual(60f, DamageCalculator.CalculateHeal(100f, 0.2f, healReductionPct: 0.5f), 0.001f);
    }
}
