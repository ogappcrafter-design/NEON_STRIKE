// Assets/Scripts/Core/IDamageable.cs
// Neon Strike — DAMAGEABLE INTERFACE
// Common contract so auto-attackers (towers, minions, heroes) can target any
// hostile entity uniformly without caring whether it's a hero, minion, or structure.
using UnityEngine;

public interface IDamageable
{
    NeonTeam Team { get; }
    bool IsAlive { get; }
    Transform Transform { get; }

    /// <summary>Server-side damage application. sourceClientId attributes kills.</summary>
    void ApplyDamage(float amount, DamageType type, ulong sourceClientId);
}
