// Assets/NeonStrike/Scripts/AI/Minion.cs
// We Who Remain — lane minion (replaces MinionAI.cs and TowerAI.cs)
//
// • Belongs to a team and marches its lane's waypoints toward the enemy base.
// • Priority: enemy minions → enemy heroes → Structural Nodes → Nexus.
// • Last hit by a hero pays Neon + XP; nearby enemy heroes share XP.
// • Structural Node destruction empowers the attacking team's minions (Empower()).
//
// Prefab needs: NetworkObject, NetworkTransform, NavMeshAgent, CapsuleCollider, this.
// Everything visible hangs off a child "Rig" (team models or a capsule) that MinionVisual animates:
// walking bob, attack lunge / ranged bolt, and a topple-and-sink death before the minion is removed.

using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

public enum MinionType { Melee, Ranged, Siege }

[RequireComponent(typeof(NavMeshAgent))]
public class Minion : NetworkBehaviour, ITargetable
{
    [Header("Stats")]
    public MinionType type = MinionType.Melee;
    public float maxHealth      = 450f;
    public float attackDamage   = 14f;
    public float attackRange    = 1.8f;
    public float attackCooldown = 1.2f;
    public float sightRange     = 7f;
    [Tooltip("Damage multiplier vs Structural Nodes / Nexus")]
    public float structureDamageMult = 1f;

    [Header("Rewards")]
    public float neonOnLastHit = 20f;
    public float xpReward      = 60f;
    public float xpShareRadius = 12f;

    [Header("Visual")]
    public Renderer[] teamTintRenderers;                       // capsule stand-in only
    public Color architectureTint = new Color(0.55f, 0.85f, 1f);
    public Color stripTint        = new Color(0.72f, 0.36f, 1f); // purple
    public Transform  rig;                                     // animated; holds the models
    public GameObject stripModel, architectureModel;           // one shown per team
    public Material   boltMaterial;                            // ranged minion shot
    public float      visualHeight = 0.95f;

    /// <summary>Seconds a dead minion stays to play its fall before it's removed.</summary>
    const float DeathLinger = 1.2f;
    private MinionVisual visual;

    public NetworkVariable<float> health  = new NetworkVariable<float>(450f);
    public NetworkVariable<float> healthMax = new NetworkVariable<float>(450f);
    public NetworkVariable<int>   teamNet = new NetworkVariable<int>(0);

    private NavMeshAgent agent;
    private Transform[]  waypoints;
    private int          waypointIndex;
    private ITargetable  target;
    private float        nextAttack;
    private float        retargetTimer;
    private BaseHero     lastHeroHit;
    private bool         chasing;

    // Getting unstuck: a lane corner tucked against the walls, or a target on the far side of a wall
    private float        stuckTime, unreachableTime;
    private ITargetable  ignored;
    private float        ignoreUntil;
    public int WaypointIndex => waypointIndex;

    // ── ITargetable ──────────────────────────────────────────────────────────
    public NeonTeam   TargetTeam      => (NeonTeam)teamNet.Value;
    public bool       IsTargetAlive   => IsSpawned && health.Value > 0f;
    public Transform  TargetTransform => transform;
    public TargetKind Kind            => TargetKind.Minion;
    public float      TargetHealth    => health.Value;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        gameObject.layer = UnitLayers.Minions;   // heroes pass through (UnitLayers)
    }

    /// <summary>Ground distance to the target's edge. Towers and the nexus are big: measuring to their centre
    /// (which sits 2.5-3 m up) kept melee minions from ever reaching one.</summary>
    float EdgeDistance(ITargetable t)
    {
        Vector3 a = transform.position, b = t.TargetTransform.position;
        a.y = 0f; b.y = 0f;
        float d = Vector3.Distance(a, b);
        if (t.Kind == TargetKind.Structure || t.Kind == TargetKind.Nexus)
        {
            var col = (t as Component) != null ? ((Component)t).GetComponent<Collider>() : null;
            if (col != null) d -= Mathf.Min(col.bounds.extents.x, col.bounds.extents.z);
        }
        return Mathf.Max(0f, d);
    }

    /// <summary>Server: call right after Instantiate, before Spawn.</summary>
    public void Init(NeonTeam team, Transform[] laneWaypoints, float hpBonus, float damageBonus)
    {
        teamNet.Value = (int)team;
        waypoints     = laneWaypoints;
        health.Value  = maxHealth + hpBonus;
        healthMax.Value = health.Value;
        attackDamage += damageBonus;
    }

    public override void OnNetworkSpawn()
    {
        WorldBars.Track(transform, WorldBars.Style.Minion, () => health.Value, () => healthMax.Value, () => TargetTeam,
                        () => IsSpawned && health.Value > 0f);
        visual = GetComponent<MinionVisual>();
        if (visual == null) visual = gameObject.AddComponent<MinionVisual>();
        visual.Setup(rig, visualHeight, type, boltMaterial);
        ApplyTint();
        teamNet.OnValueChanged += (a, b) => ApplyTint();
        if (!IsServer) { if (agent != null) agent.enabled = false; return; }
        agent.stoppingDistance = attackRange * 0.9f;
        waypointIndex = 0;
        MoveToWaypoint();
    }

    void ApplyTint()
    {
        bool arch = TargetTeam == NeonTeam.Architecture;
        if (stripModel != null) stripModel.SetActive(!arch);
        if (architectureModel != null) architectureModel.SetActive(arch);
        if (visual != null) visual.SetModel(arch ? architectureModel : stripModel);
        Color c = arch ? architectureTint : stripTint;
        if (visual != null) visual.teamColor = arch ? new Color(0.35f, 0.85f, 1f) : new Color(0.8f, 0.4f, 1f);
        if (teamTintRenderers == null) return;
        foreach (var r in teamTintRenderers) if (r != null) r.material.color = c;
    }

    void Update()
    {
        if (!IsServer || !IsTargetAlive) return;

        retargetTimer -= Time.deltaTime;
        if (target == null || !target.IsTargetAlive || retargetTimer <= 0f || OutOfSight(target))
        {
            target = Targeting.FindTarget(transform.position, sightRange, TargetTeam, this,
                TargetKind.Minion, TargetKind.Hero, TargetKind.Structure, TargetKind.Nexus);
            if (target != null && ReferenceEquals(target, ignored) && Time.time < ignoreUntil) target = null;
            retargetTimer = 0.5f;
        }

        if (target != null)
        {
            chasing = true;
            float dist = EdgeDistance(target);
            if (dist > attackRange)
            {
                agent.isStopped = false;
                agent.SetDestination(target.TargetTransform.position);
                // Sight ignores walls, paths don't: something we can't walk to (or can't get closer to) gets
                // ignored for a while instead of freezing the whole wave against the wall.
                bool blocked = !agent.pathPending && (agent.pathStatus != NavMeshPathStatus.PathComplete || agent.velocity.sqrMagnitude < 0.04f);
                unreachableTime = blocked ? unreachableTime + Time.deltaTime : 0f;
                if (unreachableTime > 1.5f) { ignored = target; ignoreUntil = Time.time + 6f; target = null; unreachableTime = 0f; }
            }
            else
            {
                agent.isStopped = true;
                unreachableTime = 0f;
                Vector3 look = target.TargetTransform.position - transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                if (Time.time >= nextAttack)
                {
                    nextAttack = Time.time + attackCooldown;
                    float dmg = attackDamage;
                    if (target.Kind == TargetKind.Structure || target.Kind == TargetKind.Nexus) dmg *= structureDamageMult;
                    Targeting.Hit(target, dmg, null);
                    AttackVisualClientRpc(target.TargetTransform.position);
                }
            }
        }
        else
        {
            agent.isStopped = false;
            if (chasing) { chasing = false; MoveToWaypoint(); }            // fight's over: back to the lane, same waypoint
            // Next waypoint once this one is reached (by distance, so a detour never skips one).
            // A corner point can sit too close to the walls to stand on, and a whole wave crowds it: so the end
            // of the path, or a couple of seconds not moving near it, also counts as there.
            if (waypoints != null && waypointIndex < waypoints.Length && waypoints[waypointIndex] != null)
            {
                Vector3 d = waypoints[waypointIndex].position - transform.position; d.y = 0f;
                float far = d.sqrMagnitude;
                bool there = far < 2.5f * 2.5f;
                if (!there && far < 12f * 12f && agent.hasPath && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 1.5f)
                    there = true;
                stuckTime = agent.velocity.sqrMagnitude < 0.04f ? stuckTime + Time.deltaTime : 0f;
                if (!there && far < 14f * 14f && stuckTime > 2f) there = true;
                if (there && waypointIndex < waypoints.Length - 1) { waypointIndex++; stuckTime = 0f; MoveToWaypoint(); }
            }
        }
    }

    bool OutOfSight(ITargetable t) => (t.TargetTransform.position - transform.position).sqrMagnitude > sightRange * sightRange * 1.5f;

    void MoveToWaypoint()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        waypointIndex = Mathf.Clamp(waypointIndex, 0, waypoints.Length - 1);
        if (waypoints[waypointIndex] == null) return;
        Vector3 p = waypoints[waypointIndex].position;
        if (NavMesh.SamplePosition(p, out var hit, 8f, NavMesh.AllAreas)) p = hit.position;   // closest standable spot
        agent.SetDestination(p);
    }

    /// <summary>Server: Structural Node destroyed in this minion's favor.</summary>
    public void Empower(float hp, float dmg)
    {
        if (!IsServer) return;
        health.Value += hp;
        healthMax.Value += hp;
        attackDamage += dmg;
    }

    // ── Damage ───────────────────────────────────────────────────────────────
    public void ReceiveHit(float amount, BaseHero sourceHero, DamageType dmgType)
    {
        if (!IsServer || !IsTargetAlive) return;
        if (sourceHero != null) lastHeroHit = sourceHero;
        health.Value = Mathf.Max(0f, health.Value - amount);
        if (health.Value <= 0f) Die(sourceHero);
    }

    void Die(BaseHero killer)
    {
        if (killer != null)
        {
            killer.GetComponent<NeonCurrency>().Real()?.OnMinionKill(true);
            killer.AddXP(xpReward);
        }
        // XP share to enemy heroes nearby (no Neon — last hits matter)
        foreach (var col in Physics.OverlapSphere(transform.position, xpShareRadius))
        {
            var h = col.GetComponent<BaseHero>();
            if (h != null && h != killer && !h.IsDead && h.Team != TargetTeam) h.AddXP(xpReward * 0.6f);
        }
        // Stop, stop blocking, play the fall on every screen, then remove it
        if (agent != null && agent.enabled) { agent.isStopped = true; agent.enabled = false; }
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        DeathVisualClientRpc();
        StartCoroutine(DespawnAfter(DeathLinger));
    }

    System.Collections.IEnumerator DespawnAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (IsSpawned) NetworkObject.Despawn(true);
    }

    [ClientRpc] void AttackVisualClientRpc(Vector3 targetPos)
    {
        if (visual != null) visual.PlayAttack(targetPos);
    }

    [ClientRpc] void DeathVisualClientRpc()
    {
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (visual != null) visual.PlayDeath();
    }
}
