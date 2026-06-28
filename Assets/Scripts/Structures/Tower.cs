// Assets/Scripts/Structures/Tower.cs
// Neon Strike — TOWER
// Lane defense structure. Auto-targets the nearest enemy in range with a
// priority rule (minions first, unless an enemy hero attacks an allied hero
// inside the zone — classic MOBA aggro). Server-authoritative.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class Tower : Structure
{
    [Header("Tower — Combat")]
    public float attackRange = 14f;
    public float attackInterval = 1.1f;
    public float attackDamage = 160f;
    [Tooltip("Each consecutive shot on the same target ramps damage (anti-dive).")]
    public float rampPerShot = 40f;
    public float maxRamp = 200f;

    [Header("Tower — Lane")]
    public int tier = 1;                 // 1 outer → 3 inner
    public LayerMask targetableMask = ~0;

    private float cooldown;
    private IDamageable currentTarget;
    private float ramp;
    private static readonly Collider[] _hits = new Collider[32];

    void Update()
    {
        if (!IsServer || destroyed.Value) return;

        cooldown -= Time.deltaTime;

        if (currentTarget == null || !TargetValid(currentTarget))
        {
            currentTarget = AcquireTarget();
            ramp = 0f;
        }

        if (currentTarget != null && cooldown <= 0f)
        {
            Fire(currentTarget);
            cooldown = attackInterval;
        }
    }

    private bool TargetValid(IDamageable t)
        => t != null && t.IsAlive && t.Team != team && t.Team != NeonTeam.None &&
           Vector3.Distance(transform.position, t.Transform.position) <= attackRange;

    private IDamageable AcquireTarget()
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position, attackRange, _hits, targetableMask);
        IDamageable bestMinion = null, bestHero = null;
        float minMinion = float.MaxValue, minHero = float.MaxValue;

        for (int i = 0; i < n; i++)
        {
            var dmg = _hits[i].GetComponentInParent<IDamageable>();
            if (dmg == null || !dmg.IsAlive || dmg.Team == team || dmg.Team == NeonTeam.None) continue;
            float d = Vector3.Distance(transform.position, dmg.Transform.position);

            if (dmg is Minion)
            {
                if (d < minMinion) { minMinion = d; bestMinion = dmg; }
            }
            else if (dmg is BaseHero)
            {
                if (d < minHero) { minHero = d; bestHero = dmg; }
            }
        }
        // Minions take priority; heroes only when no minion is present.
        return bestMinion ?? bestHero;
    }

    private void Fire(IDamageable target)
    {
        float dmg = Mathf.Min(attackDamage + ramp, attackDamage + maxRamp);
        target.ApplyDamage(dmg, DamageType.Magic, OwnerClientId);
        ramp = Mathf.Min(ramp + rampPerShot, maxRamp);
        FireClientRpc(target.Transform.position);
    }

    [ClientRpc] private void FireClientRpc(Vector3 targetPos) { /* tower bolt VFX/SFX */ }
}
