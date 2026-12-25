// Assets/NeonStrike/Scripts/Core/ProjectileMover.cs
// We Who Remain — generic network projectile (server-simulated, NetworkTransform syncs it)
//
// FIXES: hits use teams (not "different owner"), credit the shooting hero for
// kills, can damage minions/structures/camps, optional homing, and never double-hit.
// Prefab: NetworkObject + NetworkTransform + SphereCollider (Is Trigger) + kinematic Rigidbody + this.

using Unity.Netcode;
using UnityEngine;

public class ProjectileMover : NetworkBehaviour
{
    private Vector3     direction;
    private float       speed;
    private float       lifetime;
    private float       damage;
    private DamageType  damageType = DamageType.Physical;
    private NeonTeam    team;
    private BaseHero    sourceHero;
    private ITargetable homingTarget;
    private float       spawnTime;
    private bool        consumed;

    /// <summary>Server: straight-line shot. Call right after Spawn().</summary>
    public void Initialize(Vector3 dir, GameObject owner, float projSpeed = 15f, float projLifetime = 3f, float projDamage = 30f)
    {
        direction  = dir.normalized;
        speed      = projSpeed;
        lifetime   = projLifetime;
        damage     = projDamage;
        sourceHero = owner != null ? owner.GetComponent<BaseHero>() : null;
        var t      = owner != null ? owner.GetComponent<ITargetable>() : null;
        team       = t != null ? t.TargetTeam : NeonTeam.None;
        spawnTime  = Time.time;
    }

    /// <summary>Server: homing shot that cannot miss (tower bolts, lock-on abilities).</summary>
    public void InitializeHoming(ITargetable target, GameObject owner, float projSpeed, float projDamage, DamageType type = DamageType.Physical)
    {
        Initialize(target != null ? target.TargetTransform.position - transform.position : transform.forward, owner, projSpeed, 6f, projDamage);
        homingTarget = target;
        damageType   = type;
    }

    public void SetDamageType(DamageType type) => damageType = type;

    void Update()
    {
        if (!IsServer || consumed) return;

        if (homingTarget != null)
        {
            if (!homingTarget.IsTargetAlive) { Expire(); return; }
            Vector3 to = homingTarget.TargetTransform.position + Vector3.up - transform.position;
            if (to.magnitude <= speed * Time.deltaTime + 0.3f) { HitTarget(homingTarget); return; }
            direction = to.normalized;
        }

        transform.position += direction * speed * Time.deltaTime;
        if (Time.time - spawnTime > lifetime) Expire();
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsServer || consumed || homingTarget != null) return;
        var t = other.GetComponentInParent<ITargetable>();
        if (t == null || !t.IsTargetAlive || !Targeting.IsHostile(team, t.TargetTeam)) return;
        if (sourceHero != null && ReferenceEquals(t, sourceHero)) return;
        HitTarget(t);
    }

    void HitTarget(ITargetable t)
    {
        consumed = true;
        Targeting.Hit(t, damage, sourceHero, damageType);
        Expire();
    }

    void Expire()
    {
        consumed = true;
        if (NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn(true);
        else Destroy(gameObject);
    }
}
