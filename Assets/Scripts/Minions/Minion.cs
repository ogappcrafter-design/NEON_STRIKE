// Assets/Scripts/Minions/Minion.cs
// Neon Strike — MINION
// NavMesh lane creep. Walks its lane's waypoints toward the enemy Nexus,
// stopping to attack the nearest enemy (minion > hero > structure) in range.
// Server-authoritative; clients interpolate position via NetworkTransform.
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

public enum MinionType { Melee, Caster, Siege, Super }

[RequireComponent(typeof(NavMeshAgent))]
public class Minion : NetworkBehaviour, IDamageable
{
    [Header("Identity")]
    public MinionType type = MinionType.Melee;
    public NeonTeam team = NeonTeam.None;
    public int lane = 1;

    [Header("Stats")]
    public float maxHealth = 480f;
    public float attackDamage = 30f;
    public float attackRange = 2.2f;
    public float attackInterval = 1.0f;
    public float aggroRange = 6f;
    public DamageType damageType = DamageType.Physical;
    public int neonReward = 21;
    public int xpReward = 60;

    public NetworkVariable<float> currentHealth = new NetworkVariable<float>(
        480f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // IDamageable
    public NeonTeam Team => team;
    public bool IsAlive => currentHealth.Value > 0f;
    public Transform Transform => transform;

    private NavMeshAgent agent;
    private Vector3[] waypoints;
    private int waypointIndex;
    private float cooldown;
    private IDamageable target;
    private static readonly Collider[] _hits = new Collider[24];
    public LayerMask targetableMask = ~0;

    void Awake() => agent = GetComponent<NavMeshAgent>();

    /// <summary>Called by MinionSpawner right after Spawn().</summary>
    public void Initialize(NeonTeam t, int laneIndex, Vector3[] lanePath, bool empowered)
    {
        team = t; lane = laneIndex; waypoints = lanePath; waypointIndex = 0;
        if (empowered) { maxHealth *= 1.4f; attackDamage *= 1.3f; }
        currentHealth.Value = maxHealth;
        if (agent != null) agent.speed = 3.5f;
    }

    void Update()
    {
        if (!IsServer || !IsAlive) return;
        cooldown -= Time.deltaTime;

        if (target == null || !TargetValid(target)) target = AcquireTarget();

        if (target != null)
        {
            float d = Vector3.Distance(transform.position, target.Transform.position);
            if (d <= attackRange)
            {
                agent.isStopped = true;
                if (cooldown <= 0f) { target.ApplyDamage(attackDamage, damageType, OwnerClientId); cooldown = attackInterval; }
            }
            else
            {
                agent.isStopped = false;
                agent.SetDestination(target.Transform.position);
            }
        }
        else
        {
            agent.isStopped = false;
            AdvanceLane();
        }
    }

    private void AdvanceLane()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        Vector3 wp = waypoints[waypointIndex];
        agent.SetDestination(wp);
        if (Vector3.Distance(transform.position, wp) < 2.5f && waypointIndex < waypoints.Length - 1)
            waypointIndex++;
    }

    private bool TargetValid(IDamageable t)
        => t != null && t.IsAlive && t.Team != team && t.Team != NeonTeam.None &&
           Vector3.Distance(transform.position, t.Transform.position) <= aggroRange + 2f;

    private IDamageable AcquireTarget()
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position, aggroRange, _hits, targetableMask);
        IDamageable bestMinion = null, bestOther = null;
        float minM = float.MaxValue, minO = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var dmg = _hits[i].GetComponentInParent<IDamageable>();
            if (dmg == null || (object)dmg == this || !dmg.IsAlive || dmg.Team == team || dmg.Team == NeonTeam.None) continue;
            float d = Vector3.Distance(transform.position, dmg.Transform.position);
            if (dmg is Minion) { if (d < minM) { minM = d; bestMinion = dmg; } }
            else { if (d < minO) { minO = d; bestOther = dmg; } }
        }
        return bestMinion ?? bestOther;
    }

    // IDamageable
    public void ApplyDamage(float amount, DamageType dtype, ulong sourceClientId)
    {
        if (!IsServer || !IsAlive) return;
        float mitigated = DamageCalculator.Mitigate(amount, dtype, 0f, 0f);
        currentHealth.Value = Mathf.Max(0f, currentHealth.Value - mitigated);
        if (currentHealth.Value <= 0f) Die(sourceClientId);
    }

    private void Die(ulong killerClientId)
    {
        // Last-hit gold to the killer; shared XP handled by GameManager proximity rules.
        GameManager.Instance?.OnMinionKilled(this, killerClientId);
        if (NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        else Destroy(gameObject);
    }
}
