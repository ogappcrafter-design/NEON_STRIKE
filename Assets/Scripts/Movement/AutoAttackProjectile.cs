// Assets/Scripts/Movement/AutoAttackProjectile.cs
// Neon Strike — AUTO-ATTACK PROJECTILE
// Server-driven homing bolt for ranged basic attacks. Travels to its target and
// applies damage on arrival. Clients interpolate via NetworkTransform.
using UnityEngine;
using Unity.Netcode;

public class AutoAttackProjectile : NetworkBehaviour
{
    public float speed = 24f;
    public float maxLifetime = 3f;

    private IDamageable target;
    private float damage;
    private NeonTeam ownerTeam;
    private ulong ownerClientId;
    private float life;

    public void Launch(IDamageable t, float dmg, NeonTeam team, ulong owner)
    {
        target = t; damage = dmg; ownerTeam = team; ownerClientId = owner;
    }

    void Update()
    {
        if (!IsServer) return;
        life += Time.deltaTime;
        if (life > maxLifetime || target == null || !target.IsAlive) { Despawn(); return; }

        Vector3 to = target.Transform.position + Vector3.up - transform.position;
        float step = speed * Time.deltaTime;
        if (to.magnitude <= step + 0.4f)
        {
            target.ApplyDamage(damage, DamageType.Physical, ownerClientId);
            Despawn();
            return;
        }
        transform.position += to.normalized * step;
        transform.rotation = Quaternion.LookRotation(to);
    }

    private void Despawn()
    {
        if (NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        else Destroy(gameObject);
    }
}
