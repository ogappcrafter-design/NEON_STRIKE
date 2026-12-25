// Assets/NeonStrike/Scripts/AI/BotBrain.cs
// We Who Remain — simple server-side hero bot. Good enough to test every hero solo
// and to fill empty slots. Not meant to be smart; meant to be honest:
// it pushes its lane, fights what it sees, uses its kit, and runs home when low.

using UnityEngine;

public class BotBrain : MonoBehaviour
{
    [Header("Behaviour")]
    /// <summary>Tutorial: every bot stands still at its fountain until released.</summary>
    public static bool HoldAll;
    public float thinkInterval   = 0.25f;
    public float aggroRange      = 9f;
    public float castRange       = 7f;
    public float retreatHpPct    = 0.25f;
    public float recoverHpPct    = 0.85f;
    [Tooltip("Seconds between ability attempts")]
    public float castInterval    = 1.6f;

    private BaseHero   hero;
    private LaneID     lane;
    private Transform[] laneWaypoints;
    private int        waypointIndex;
    private float      thinkTimer, nextCast;
    private bool       retreating;

    public void Init(BaseHero h, LaneID assignedLane)
    {
        hero = h;
        lane = assignedLane;
        foreach (var spawner in FindObjectsOfType<MinionSpawner>())
        {
            if (spawner.team != hero.Team) continue;
            foreach (var l in spawner.lanes) if (l.lane == lane) laneWaypoints = l.waypoints;
        }
    }

    void Update()
    {
        if (hero == null || !hero.IsServer) return;
        if (HoldAll) { hero.SetMoveInputLocal(Vector2.zero); return; }   // tutorial: bots wait at the fountain
        if (hero.IsDead) { hero.SetMoveInputLocal(Vector2.zero); retreating = false; waypointIndex = 0; return; }

        thinkTimer -= Time.deltaTime;
        if (thinkTimer > 0f) return;
        thinkTimer = thinkInterval;

        float hpPct = hero.maxHP.Value > 0f ? hero.currentHP.Value / hero.maxHP.Value : 1f;
        if (hpPct < retreatHpPct) retreating = true;
        if (retreating && hpPct > recoverHpPct) retreating = false;

        if (retreating) { Retreat(); return; }

        var enemyHero = Targeting.FindTarget(transform.position, aggroRange, hero.Team, hero, TargetKind.Hero) as BaseHero;
        if (enemyHero != null)
        {
            Fight(enemyHero);
            return;
        }

        var other = Targeting.FindTarget(transform.position, aggroRange, hero.Team, hero,
            TargetKind.Minion, TargetKind.Structure, TargetKind.Nexus);
        if (other != null)
        {
            if (!hero.TryBasicAttack()) MoveToward(other.TargetTransform.position);
            else hero.SetMoveInputLocal(Vector2.zero);
            return;
        }

        PushLane();
    }

    void Fight(BaseHero enemy)
    {
        float dist = Vector3.Distance(transform.position, enemy.transform.position);
        if (Time.time >= nextCast && dist <= castRange)
        {
            nextCast = Time.time + castInterval * Random.Range(0.8f, 1.3f);
            int slot = PickSlot();
            if (slot >= 0) hero.ServerCast(slot, enemy.transform.position);
        }
        if (dist > hero.attackRange) MoveToward(enemy.transform.position);
        else { hero.SetMoveInputLocal(Vector2.zero); hero.TryBasicAttack(); }
    }

    int PickSlot()
    {
        // Prefer the ultimate when the enemy is in range, otherwise any ready basic ability
        if (hero.GetCooldownRatio(3) <= 0f && Random.value < 0.35f) return 3;
        int start = Random.Range(0, 3);
        for (int i = 0; i < 3; i++) { int s = (start + i) % 3; if (hero.GetCooldownRatio(s) <= 0f) return s; }
        return Random.Range(0, 3);   // heroes without HUD timers: just try
    }

    void PushLane()
    {
        if (laneWaypoints == null || laneWaypoints.Length == 0) { hero.SetMoveInputLocal(Vector2.zero); return; }
        waypointIndex = Mathf.Clamp(waypointIndex, 0, laneWaypoints.Length - 1);
        Vector3 wp = laneWaypoints[waypointIndex].position;
        if (Vector3.Distance(Flat(transform.position), Flat(wp)) < 2f && waypointIndex < laneWaypoints.Length - 1) waypointIndex++;
        MoveToward(wp);
    }

    void Retreat()
    {
        Transform home = TeamManager.Instance != null ? TeamManager.Instance.GetSpawnPoint(hero.Team) : null;
        if (home == null) { hero.SetMoveInputLocal(Vector2.zero); return; }
        waypointIndex = 0;
        MoveToward(home.position);
    }

    // Bots walk the NavMesh route (refreshed twice a second) instead of a straight line, so the Architecture
    // plateau's walls, the lane walls and the jungle walls send them round to the stairs and gaps, not into a corner.
    // Made on first use, not in a field initializer: a NavMeshPath built while Unity constructs the component has
    // no native path behind it, and every CalculatePath then threw (bots stood still instead of walking the lane).
    UnityEngine.AI.NavMeshPath route;
    Vector3[] corners;
    int corner;
    float repathAt;
    Vector3 routeGoal;

    void MoveToward(Vector3 p)
    {
        if (Time.time >= repathAt || (Flat(p) - Flat(routeGoal)).sqrMagnitude > 4f)
        {
            repathAt = Time.time + 0.5f;
            routeGoal = p;
            corners = null;
            if (route == null) route = new UnityEngine.AI.NavMeshPath();
            if (UnityEngine.AI.NavMesh.SamplePosition(transform.position, out var from, 2.5f, UnityEngine.AI.NavMesh.AllAreas) &&
                UnityEngine.AI.NavMesh.SamplePosition(p, out var to, 4f, UnityEngine.AI.NavMesh.AllAreas) &&
                UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, UnityEngine.AI.NavMesh.AllAreas, route) &&
                route.status != UnityEngine.AI.NavMeshPathStatus.PathInvalid && route.corners.Length > 1)
            {
                corners = route.corners;
                corner = 1;
            }
        }
        Vector3 aim = p;
        if (corners != null)
        {
            while (corner < corners.Length - 1 && (Flat(corners[corner]) - Flat(transform.position)).sqrMagnitude < 1.2f * 1.2f) corner++;
            if (corner < corners.Length - 1) aim = corners[corner];   // the last corner is the goal itself
        }
        Vector3 d = aim - transform.position; d.y = 0f;
        hero.SetMoveInputLocal(d.sqrMagnitude > 0.25f ? new Vector2(d.x, d.z).normalized : Vector2.zero);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
