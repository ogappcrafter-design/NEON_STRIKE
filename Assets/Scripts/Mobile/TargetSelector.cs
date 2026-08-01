// Assets/Scripts/Mobile/TargetSelector.cs
// Neon Strike — AUTO-TARGET SELECTOR
//
// Thumbs can't click a 40-pixel minion, so mobile MOBAs auto-pick the attack
// target and expose a small set of priority overrides. This mirrors that:
// the attack button asks for a target, an optional filter biases what counts,
// and the player can cycle/lock a specific unit.
//
// Priority (matching genre convention):
//   Heroes    — the lowest-HP enemy hero in range (secure the kill)
//   Minions   — the lowest-HP enemy minion (last-hitting)
//   Auto      — hero if one is in range, else minion, else structure
//
// Server-authoritative note: this only *chooses* a target on the local client.
// The choice is sent to AutoAttackController via a ServerRpc, and the server
// re-validates hostility/range before ever dealing damage.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public enum TargetPriority { Auto, Heroes, Minions, Structures }

public static class TargetSelector
{
    // Reused across queries so target selection doesn't allocate every frame.
    private static readonly Collider[] Hits = new Collider[128];

    /// <summary>
    /// Pick the best hostile target around <paramref name="origin"/>.
    /// Returns null when nothing valid is in range.
    /// </summary>
    public static IDamageable Find(
        Vector3 origin, float range, NeonTeam myTeam,
        TargetPriority priority = TargetPriority.Auto, LayerMask? mask = null)
    {
        int count = mask.HasValue
            ? Physics.OverlapSphereNonAlloc(origin, range, Hits, mask.Value)
            : Physics.OverlapSphereNonAlloc(origin, range, Hits);

        IDamageable bestHero = null, bestMinion = null, bestStructure = null;
        float heroScore = float.MaxValue, minionScore = float.MaxValue, structScore = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            var d = Hits[i].GetComponentInParent<IDamageable>();
            if (!IsHostile(d, myTeam)) continue;

            float dist = Vector3.Distance(origin, d.Transform.position);
            if (dist > range) continue;   // OverlapSphere uses bounds; re-check centre

            if (d is BaseHero h)
            {
                // Lowest current HP wins; distance breaks ties.
                float s = h.currentHP.Value + dist * 0.01f;
                if (s < heroScore) { heroScore = s; bestHero = d; }
            }
            else if (d is Minion m)
            {
                float s = m.currentHealth.Value + dist * 0.01f;
                if (s < minionScore) { minionScore = s; bestMinion = d; }
            }
            else
            {
                if (dist < structScore) { structScore = dist; bestStructure = d; }
            }
        }

        switch (priority)
        {
            case TargetPriority.Heroes:     return bestHero ?? bestMinion ?? bestStructure;
            case TargetPriority.Minions:    return bestMinion ?? bestHero ?? bestStructure;
            case TargetPriority.Structures: return bestStructure ?? bestMinion ?? bestHero;
            default:                        return bestHero ?? bestMinion ?? bestStructure;
        }
    }

    /// <summary>All valid hostile targets in range (for cycling through with a tap).</summary>
    public static List<IDamageable> FindAll(Vector3 origin, float range, NeonTeam myTeam)
    {
        var list = new List<IDamageable>();
        int count = Physics.OverlapSphereNonAlloc(origin, range, Hits);
        for (int i = 0; i < count; i++)
        {
            var d = Hits[i].GetComponentInParent<IDamageable>();
            if (!IsHostile(d, myTeam) || list.Contains(d)) continue;
            if (Vector3.Distance(origin, d.Transform.position) > range) continue;
            list.Add(d);
        }
        list.Sort((a, b) => Vector3.SqrMagnitude(a.Transform.position - origin)
                    .CompareTo(Vector3.SqrMagnitude(b.Transform.position - origin)));
        return list;
    }

    public static bool IsHostile(IDamageable d, NeonTeam myTeam)
        => d != null && d.IsAlive && d.Team != myTeam && d.Team != NeonTeam.None
           && d.Transform != null;

    /// <summary>Resolve the NetworkObject to hand to AutoAttackController's ServerRpc.</summary>
    public static bool TryGetNetworkObject(IDamageable d, out NetworkObject no)
    {
        no = d?.Transform != null ? d.Transform.GetComponentInParent<NetworkObject>() : null;
        return no != null;
    }
}
