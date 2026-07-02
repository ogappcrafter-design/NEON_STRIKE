// Assets/Scripts/AI/HeroBotController.cs
// Neon Strike — HERO BOT
// Server-only AI that drives a BaseHero for testing/coop-fill. Simple three-state
// brain: PUSH the lane toward the enemy base, ENGAGE the nearest enemy in aggro
// range (chase + auto-attack + occasional ability), RETREAT home when low HP.
//
// Plain MonoBehaviour (not a NetworkBehaviour) so it can be AddComponent'd onto a
// bot hero at runtime after Spawn(). It only ever runs on the server/host and
// drives the hero's networked controllers (Movement/AutoAttack) + CastAbility.
using UnityEngine;
using Unity.Netcode;

public class HeroBotController : MonoBehaviour
{
    [Header("Behaviour")]
    public float aggroRange = 14f;
    public float abilityRange = 12f;
    public float retreatHpPct = 0.25f;
    public Vector3 pushTarget;   // enemy base direction (set by spawner)
    public Vector3 homePoint;    // own fountain (set by spawner)

    private BaseHero hero;
    private MovementController move;
    private AutoAttackController attack;
    private StatusEffectSystem fx;

    private float decisionTimer;
    private float abilityTimer;
    private static readonly Collider[] _hits = new Collider[48];

    void Awake()
    {
        hero = GetComponent<BaseHero>();
        move = GetComponent<MovementController>();
        attack = GetComponent<AutoAttackController>();
        fx = GetComponent<StatusEffectSystem>();
    }

    void Update()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer) return;
        if (hero == null || !hero.IsAlive) return;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.InGame) return;

        decisionTimer -= Time.deltaTime;
        abilityTimer -= Time.deltaTime;
        if (decisionTimer > 0f) return;
        decisionTimer = 0.2f;

        // RETREAT — low HP, head home.
        if (hero.HPPercent <= retreatHpPct)
        {
            attack?.StopServerAttack();
            move?.SetDestination(homePoint);
            return;
        }

        // ENGAGE — nearest enemy in range.
        var enemy = AcquireEnemy();
        if (enemy != null)
        {
            attack?.ServerSetTarget(enemy);   // AutoAttackController handles chase + attack
            float d = Vector3.Distance(transform.position, enemy.Transform.position);
            if (abilityTimer <= 0f && d <= abilityRange)
            {
                TryCastAbility(enemy.Transform.position);
                abilityTimer = Random.Range(2.0f, 4.0f);
            }
            return;
        }

        // PUSH — no enemy, walk the lane.
        attack?.StopServerAttack();
        move?.SetDestination(pushTarget);
    }

    private IDamageable AcquireEnemy()
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position, aggroRange, _hits);
        IDamageable nearestHero = null, nearestAny = null;
        float minHero = float.MaxValue, minAny = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var d = _hits[i].GetComponentInParent<IDamageable>();
            if (d == null || (object)d == hero || !d.IsAlive) continue;
            if (d.Team == hero.Team || d.Team == NeonTeam.None) continue;
            float dist = Vector3.Distance(transform.position, d.Transform.position);
            if (dist < minAny) { minAny = dist; nearestAny = d; }
            if (d is BaseHero && dist < minHero) { minHero = dist; nearestHero = d; }
        }
        return nearestHero ?? nearestAny;   // prefer enemy heroes
    }

    private void TryCastAbility(Vector3 targetPos)
    {
        // Fire the first ready ability we can afford, R-first for impact.
        int[] order = { 3, 1, 2, 0 };   // R, W, E, Q
        foreach (int slot in order)
        {
            if (hero.GetCooldownRatio(slot) <= 0.01f && hero.currentMP.Value > 40f)
            {
                hero.CastAbility(slot, targetPos);
                return;
            }
        }
    }
}
