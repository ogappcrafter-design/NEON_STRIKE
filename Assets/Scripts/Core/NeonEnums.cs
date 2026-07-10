// Assets/Scripts/Core/NeonEnums.cs
// Neon Strike — SHARED ENUMS
// Global-namespace enums referenced across every hero script and system.
// Kept deliberately flat (no namespace) so hero kits can write
// DamageType.Magic, StatusEffectType.Stun, etc. without using directives.

/// <summary>How a damage instance interacts with defensive stats.</summary>
public enum DamageType
{
    Physical,   // mitigated by armor
    Magic,      // mitigated by magic resist
    True        // ignores all mitigation
}

/// <summary>Hard crowd-control / debuff states applied by StatusEffectSystem.</summary>
public enum StatusEffectType
{
    Stun,       // cannot move, act, or cast
    Root,       // cannot move, can still cast
    Silence,    // cannot cast, can still move
    Slow,       // movement speed reduced by magnitude (0-1)
    Blind,      // auto-attacks miss
    Burn,       // damage-over-time (magnitude = DPS) — also models Bleed/Poison
    Charm       // forced movement toward a source (see ApplyCharmWithSource)
}

/// <summary>Stat channels a buff/debuff entry can modify in BuffManager.</summary>
public enum BuffType
{
    DamageBonus,        // +/- % outgoing damage
    HealingBonus,       // +/- % healing dealt/received
    MoveSpeedBonus,     // +/- % movement speed
    ArmorBonus,         // +/- fractional damage reduction (0.25 = take 25% less);
                        //   negative = armor shred; 0-magnitude = presence flag
                        //   (consumed via BuffManager.GetDamageReduction in BaseHero)
    CooldownReduction,  // +/- % ability cooldown
    NeonGenerationBonus // +/- % in-match Neon (gold) income
}

/// <summary>The two competing sides on THE STRIP.</summary>
public enum NeonTeam
{
    None = -1,
    Architecture = 0,   // top-right spawn — defends The Signal Tower
    Strip = 1           // bottom-left spawn — defends The Mainframe
}
