// Assets/NeonStrike/Scripts/Combat/Targeting.cs
// We Who Remain — one targeting language for everything that can be hit.
//
// Heroes, minions, Structural Nodes, the Nexus, jungle camps and the Cathedral
// Signal all implement ITargetable, so basic attacks, tower shots, minion AI and
// projectiles can hit any of them without knowing what they are.

using System.Collections.Generic;
using UnityEngine;

public enum TargetKind { Hero, Minion, Structure, Nexus, Monster, Objective }

public interface ITargetable
{
    NeonTeam   TargetTeam      { get; }   // None = neutral (camps, Cathedral Signal)
    bool       IsTargetAlive   { get; }
    Transform  TargetTransform { get; }
    TargetKind Kind            { get; }
    /// <summary>Server only. sourceHero may be null (minion, tower, environment).</summary>
    void ReceiveHit(float amount, BaseHero sourceHero, DamageType type);
    /// <summary>Current health, used to show how much a hit really did.</summary>
    float TargetHealth { get; }
}

public static class Targeting
{
    private static readonly Collider[] buffer = new Collider[64];

    /// <summary>Neutral targets are hostile to both teams; teammates never are.</summary>
    public static bool IsHostile(NeonTeam mine, NeonTeam theirs)
        => theirs == NeonTeam.None || mine == NeonTeam.None || mine != theirs;

    /// <summary>
    /// Nearest living hostile target in range, following a kind priority list.
    /// Example: towers use { Minion, Hero }, minions use { Minion, Hero, Structure, Nexus }.
    /// </summary>
    public static ITargetable FindTarget(Vector3 origin, float radius, NeonTeam myTeam, Object self, params TargetKind[] priority)
    {
        int count = Physics.OverlapSphereNonAlloc(origin, radius, buffer);
        ITargetable best = null;
        int bestRank = int.MaxValue;
        float bestDist = float.MaxValue;

        var seen = new HashSet<ITargetable>();
        for (int i = 0; i < count; i++)
        {
            var t = buffer[i].GetComponentInParent<ITargetable>();
            if (t == null || !seen.Add(t)) continue;
            if (self != null && ReferenceEquals(t, self)) continue;
            if (!t.IsTargetAlive || !IsHostile(myTeam, t.TargetTeam)) continue;

            int rank = System.Array.IndexOf(priority, t.Kind);
            if (rank < 0) continue;
            float d = (t.TargetTransform.position - origin).sqrMagnitude;
            if (rank < bestRank || (rank == bestRank && d < bestDist))
            {
                best = t; bestRank = rank; bestDist = d;
            }
        }
        return best;
    }

    /// <summary>Applies a hit to any target. Server only.</summary>
    public static void Hit(ITargetable target, float amount, BaseHero sourceHero, DamageType type = DamageType.Physical)
    {
        if (target == null || !target.IsTargetAlive || amount <= 0f) return;
        if (target is BaseHero || sourceHero == null)
        {
            target.ReceiveHit(amount, sourceHero, type);      // heroes show their own numbers
            return;
        }
        float before = target.TargetHealth;
        Vector3 pos = target.TargetTransform.position;
        target.ReceiveHit(amount, sourceHero, type);
        bool alive = target.IsTargetAlive;
        float dealt = alive ? before - target.TargetHealth : amount;   // a kill shows the full hit
        DamageNumbers.Report(target as Unity.Netcode.NetworkBehaviour, pos, dealt, sourceHero, type);
        StrikeDose.Dealt(sourceHero, alive ? dealt : Mathf.Min(amount, before), type);   // STRIKE lifesteal
    }
}
