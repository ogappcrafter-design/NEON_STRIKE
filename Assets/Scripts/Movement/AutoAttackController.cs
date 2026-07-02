// Assets/Scripts/Movement/AutoAttackController.cs
// Neon Strike — AUTO-ATTACK CONTROLLER
// Server-authoritative basic attacks. Holds an enemy target, chases it into
// range via MovementController, and fires on the hero's attack-speed interval.
// Melee = instant hit; ranged = spawns a projectile if assigned, else hitscan.
using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(MovementController))]
public class AutoAttackController : NetworkBehaviour
{
    [Header("Attack")]
    public bool ranged = false;
    public float windup = 0.1f;
    public GameObject projectilePrefab;   // optional; ranged hitscan if null

    private BaseHero hero;
    private MovementController move;
    private StatusEffectSystem fx;
    private IDamageable target;
    private float cooldown;

    void Awake()
    {
        hero = GetComponent<BaseHero>();
        move = GetComponent<MovementController>();
        fx = GetComponent<StatusEffectSystem>();
    }

    // ── Owner → server intent ────────────────────────────────────────────────
    [ServerRpc] public void AttackTargetServerRpc(NetworkObjectReference targetRef)
    {
        if (!IsServer) return;
        if (targetRef.TryGet(out var no))
        {
            var dmg = no.GetComponent<IDamageable>() ?? no.GetComponentInChildren<IDamageable>();
            if (dmg != null && IsHostile(dmg)) target = dmg;
        }
    }

    [ServerRpc] public void StopAttackServerRpc() { if (IsServer) target = null; }

    // Server-side entry points for AI bots (no RPC/ownership needed).
    public void ServerSetTarget(IDamageable d) { if (IsServer && IsHostile(d)) target = d; }
    public void StopServerAttack() { if (IsServer) target = null; }

    private bool IsHostile(IDamageable d)
        => d != null && d.IsAlive && d.Team != hero.Team && d.Team != NeonTeam.None;

    // ── Server simulation ────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        cooldown -= Time.deltaTime;

        if (target == null || !target.IsAlive) { target = null; return; }

        float dist = Vector3.Distance(transform.position, target.Transform.position);
        if (dist > hero.attackRange)
        {
            move.ChaseToward(target.Transform.position);   // walk into range
            return;
        }

        move.Stop();                                       // in range — hold
        FaceTarget();

        if (cooldown <= 0f && (fx == null || fx.CanAutoAttack()))
        {
            Fire(target);
            cooldown = 1f / Mathf.Max(0.1f, hero.attackSpeed);
        }
    }

    private void FaceTarget()
    {
        Vector3 dir = target.Transform.position - transform.position; dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 16f * Time.deltaTime);
    }

    private void Fire(IDamageable t)
    {
        float dmg = hero.EffectiveAD;
        if (ranged && projectilePrefab != null)
        {
            var go = Instantiate(projectilePrefab, transform.position + Vector3.up + transform.forward, transform.rotation);
            var no = go.GetComponent<NetworkObject>();
            if (no != null) no.Spawn(true);
            var proj = go.GetComponent<AutoAttackProjectile>();
            if (proj != null) proj.Launch(t, dmg, hero.Team, OwnerClientId);
            else { t.ApplyDamage(dmg, DamageType.Physical, OwnerClientId); }
        }
        else
        {
            // Melee / ranged hitscan: apply after a short windup.
            t.ApplyDamage(dmg, DamageType.Physical, OwnerClientId);
        }
        AttackVFXClientRpc(t.Transform.position, ranged);
    }

    [ClientRpc] private void AttackVFXClientRpc(Vector3 targetPos, bool wasRanged) { /* swing / muzzle VFX */ }

    public bool HasTarget => target != null;
}
