// Assets/Scripts/Objectives/JungleCamp.cs
// Neon Strike — Jungle Camp
// One jungle monster per camp, on both jungle sides: The Maintenance Level
// (Architecture) and The Dead Zone (Strip).
//
// Kill rewards (to the hero who lands the killing blow):
//   • a small Neon bonus
//   • XP
//   • a temporary buff — ATK (+15% damage), DEF (+25 armor & resist), or BOTH.
//     Boss camps give BOTH to the killer's whole team and last longer.
// Monsters fight back. Hit one from range and it pounces at you (a leap with its attack animation, never a
// slide), but only inside its den: walk out of the leash and it hops home, roars, and heals up.

using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public enum CampDifficulty { Weak, Standard, Hard }
public enum CampBuff       { None, ArchitectureBuff, StripBuff }
public enum CampReward     { Attack, Defense, Both }

public class JungleCamp : NetworkBehaviour, ITargetable
{
    [Header("Camp Identity")]
    public string      campName;
    [Tooltip("What the players see, e.g. ALPHA WARG")]
    public string      monsterName = "MONSTER";
    public NeonTeam    associatedTeam;
    public CampDifficulty difficulty;
    public float       respawnTime = 90f;

    [Header("Rewards")]
    public CampReward  reward = CampReward.Attack;
    [Tooltip("Boss camps share the buff with the killer's whole team")]
    public bool        teamWideBuff;
    public float       neonRewardMin   = 40f;
    public float       neonRewardMax   = 55f;
    public float       xpReward        = 60f;
    public float       buffDuration    = 60f;
    [Tooltip("0.15 = +15% damage")]       public float attackBuff  = 0.15f;
    [Tooltip("0.25 = +25 armor & resist")] public float defenseBuff = 0.25f;
    public float       corruptionPointsOnKill = 30f;
    public bool        grantStrikeExposure = false;
    [HideInInspector] public CampBuff buffOnKill = CampBuff.None;   // legacy field, kept for old scenes

    [Header("Combat")]
    public float attackRange   = 3.6f;
    public float leashRadius   = 9f;
    public float attackInterval = 1.6f;
    [Tooltip("Seconds between pounces at a target standing out of reach")]
    public float pounceCooldown = 1.1f;

    // ── Networked State ──────────────────────────────────────────────────────
    public NetworkVariable<bool> isAlive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> campHP = new NetworkVariable<float>(
        500f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> campMaxHP = new NetworkVariable<float>(
        500f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Private ──────────────────────────────────────────────────────────────
    CreatureAnimator anim;
    Collider[] cols;
    Vector3 home;
    BaseHero aggro;
    float attackTimer, lastEngaged = -99f;
    // Leaps (server): pounce at a target out of reach, or hop back home
    float leapT = -1f, leapDur, leapHeight, nextPounce;
    Vector3 leapFrom, leapTo;
    bool leapHome;
    static readonly Collider[] overlap = new Collider[32];

    public override void OnNetworkSpawn()
    {
        home = transform.position;
        anim = GetComponentInChildren<CreatureAnimator>(true);
        cols = GetComponents<Collider>();
        WorldBars.Track(transform, WorldBars.Style.Monster, () => campHP.Value, () => campMaxHP.Value, () => NeonTeam.None,
                        () => IsSpawned && isAlive.Value);
        isAlive.OnValueChanged += OnAliveChanged;
        campHP.OnValueChanged  += OnHPChanged;
        ApplyAliveVisuals(isAlive.Value, false);

        if (!IsServer) return;
        float hp = difficulty == CampDifficulty.Weak ? 350f : difficulty == CampDifficulty.Standard ? 650f : 1400f;
        campMaxHP.Value = hp;
        campHP.Value    = hp;
        isAlive.Value   = true;
    }

    public override void OnNetworkDespawn()
    {
        isAlive.OnValueChanged -= OnAliveChanged;
        campHP.OnValueChanged  -= OnHPChanged;
    }

    void Update()
    {
        if (!IsServer || !isAlive.Value) return;
        if (leapT >= 0f) { StepLeap(); return; }
        Fight();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  LEAPS (the creature packs have no walk cycle, so monsters move in jumps)
    // ─────────────────────────────────────────────────────────────────────────

    // The map has raised sidewalks (Dec 19), so a leap lands on whatever floor is at the far end instead of
    // keeping the den's height (that floated monsters over the road or sank them into a curb).
    float lift = float.NaN;   // pivot height above the floor at the den
    float FloorUnder(Vector3 p) =>
        UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.x, p.y, p.z), out var hit, 2.5f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position.y : float.NaN;
    float StandY(Vector3 p)
    {
        if (float.IsNaN(lift)) { float f = FloorUnder(home); lift = float.IsNaN(f) ? 0f : home.y - f; }
        float y = FloorUnder(new Vector3(p.x, home.y, p.z));
        return float.IsNaN(y) ? home.y : y + lift;
    }

    void Leap(Vector3 to, float duration, float height, bool home)
    {
        leapFrom = transform.position; leapTo = to; leapTo.y = home ? this.home.y : StandY(to);
        leapDur = Mathf.Max(0.15f, duration); leapHeight = height; leapHome = home; leapT = 0f;
    }

    void StepLeap()
    {
        leapT += Time.deltaTime / leapDur;
        float t = Mathf.Clamp01(leapT);
        float e = t * t * (3f - 2f * t);
        Vector3 p = Vector3.Lerp(leapFrom, leapTo, e);
        p.y = Mathf.Lerp(leapFrom.y, leapTo.y, e) + 4f * leapHeight * t * (1f - t);   // a real arc: up and down, feet off the ground
        transform.position = p;
        if (t < 1f) return;
        leapT = -1f;
        transform.position = leapTo;
        if (leapHome) LandedHomeClientRpc();
    }

    /// <summary>Snap back to the den (respawn, reset).</summary>
    void ResetToHome()
    {
        leapT = -1f;
        transform.position = home;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DAMAGE
    // ─────────────────────────────────────────────────────────────────────────

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float amount, ulong attackerClientId)
    {
        BaseHero h = null;
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(attackerClientId, out var client))
            h = client.PlayerObject != null ? client.PlayerObject.GetComponent<BaseHero>() : null;
        ServerTakeDamage(amount, h);
    }

    /// <summary>Server-side damage entry point. Old callers pass a client id.</summary>
    public void ServerTakeDamage(float amount, ulong attackerClientId)
    {
        BaseHero h = null;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.TryGetValue(attackerClientId, out var client))
            h = client.PlayerObject != null ? client.PlayerObject.GetComponent<BaseHero>() : null;
        ServerTakeDamage(amount, h);
    }

    public void ServerTakeDamage(float amount, BaseHero attacker)
    {
        if (!IsServer || !isAlive.Value || amount <= 0f) return;
        if (attacker != null && !attacker.IsDead)
        {
            if (aggro == null || aggro.IsDead) aggro = attacker;
            lastEngaged = Time.time;
        }
        campHP.Value = Mathf.Max(0f, campHP.Value - amount);
        if (campHP.Value <= 0f) OnCampKilled(attacker);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  FIGHTING BACK
    // ─────────────────────────────────────────────────────────────────────────

    void Fight()
    {
        // Drop targets that died or left the den
        if (aggro != null && (aggro.IsDead || !aggro.IsSpawned || Flat(aggro.transform.position - home) > leashRadius)) aggro = null;
        if (aggro == null) aggro = NearestHero(attackRange);

        // Nobody around for a while: hop home, then heal back up (no free half-HP kills)
        if (aggro == null)
        {
            if (Flat(transform.position - home) > 0.6f)
            {
                float back = Flat(transform.position - home);
                Leap(home, Mathf.Clamp(back / 12f, 0.35f, 0.7f), 1.1f, true);
                TurnClientRpc(home);
                return;
            }
            if (Time.time - lastEngaged > 4f && campHP.Value < campMaxHP.Value)
                campHP.Value = Mathf.Min(campMaxHP.Value, campHP.Value + campMaxHP.Value * 0.12f * Time.deltaTime);
            return;
        }

        lastEngaged = Time.time;
        attackTimer += Time.deltaTime;

        // Out of reach (ranged heroes, kiting): pounce at them, as far as the den allows
        if (Flat(aggro.transform.position - transform.position) > attackRange + 0.8f)
        {
            if (Time.time < nextPounce) return;
            Vector3 tp = aggro.transform.position;
            Vector3 dir = tp - transform.position; dir.y = 0f;
            Vector3 to = tp - dir.normalized * (attackRange * 0.7f);
            Vector3 off = to - home; off.y = 0f;
            if (off.magnitude > leashRadius - 0.5f) off = off.normalized * (leashRadius - 0.5f);
            to = home + off;
            float travel = Flat(to - transform.position);
            nextPounce = Time.time + pounceCooldown;
            if (travel < 1f) return;                                  // already at the edge of the den
            Leap(to, Mathf.Clamp(travel / 16f, 0.28f, 0.6f), Mathf.Clamp(travel * 0.12f, 0.4f, 1.2f), false);
            AttackClientRpc(tp);                                      // the lunge IS the attack animation
            attackTimer = attackInterval * 0.6f;                      // the bite lands soon after touching down
            return;
        }
        if (attackTimer < attackInterval) return;
        attackTimer = 0f;

        float dmg = difficulty == CampDifficulty.Weak ? 18f : difficulty == CampDifficulty.Standard ? 34f : 60f;
        AttackClientRpc(aggro.transform.position);
        StartCoroutine(LandHit(aggro, dmg, 0.35f));
    }

    IEnumerator LandHit(BaseHero target, float dmg, float delay)
    {
        yield return new WaitForSeconds(delay);   // let the bite/swipe animation connect
        if (target != null && !target.IsDead && isAlive.Value &&
            Flat(target.transform.position - transform.position) <= attackRange + 1.2f)
            target.ApplyDamage(dmg);
    }

    BaseHero NearestHero(float range)
    {
        BaseHero best = null; float bestD = float.MaxValue;
        foreach (var h in BaseHero.All)
        {
            if (h == null || h.IsDead || !h.IsSpawned) continue;
            float d = Flat(h.transform.position - transform.position);
            if (d <= range && d < bestD) { best = h; bestD = d; }
        }
        return best;
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    // ─────────────────────────────────────────────────────────────────────────
    //  KILL REWARDS
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Server: a camp died (killer may be null).</summary>
    public static event System.Action<JungleCamp, BaseHero> Slain;

    private void OnCampKilled(BaseHero killer)
    {
        if (leapT >= 0f) { leapT = -1f; transform.position = leapTo; }   // never die mid-air
        isAlive.Value = false;
        aggro = null;

        float neon = Mathf.Round(Random.Range(neonRewardMin, neonRewardMax));
        bool atk = reward != CampReward.Defense, def = reward != CampReward.Attack;

        if (killer != null)
        {
            killer.GetComponent<NeonCurrency>().Real()?.AwardNeon(neon);
            killer.AddXP(xpReward);
            var cs = killer.GetComponent<CorruptionSystem>();
            cs?.AddCorruptionPoints(corruptionPointsOnKill + (grantStrikeExposure ? 25f : 0f));

            var receivers = new List<BaseHero>();
            if (teamWideBuff) { foreach (var h in BaseHero.All) if (h != null && h.Team == killer.Team && !h.IsDead) receivers.Add(h); }
            else receivers.Add(killer);

            foreach (var h in receivers)
            {
                var bm = h.buffManager;
                if (bm == null) continue;
                if (atk) bm.AddBuff("Jungle_ATK", BuffType.DamageBonus, attackBuff, buffDuration);
                if (def)
                {
                    bm.AddBuff("Jungle_DEF_Armor", BuffType.ArmorBonus, defenseBuff, buffDuration);
                    bm.AddBuff("Jungle_DEF_Resist", BuffType.MagicResistBonus, defenseBuff, buffDuration);
                }
            }

            CampRewardClientRpc((int)killer.Team, killer.OwnerClientId, killer.isBot, teamWideBuff, atk, def, buffDuration, neon, monsterName);
        }

        try { Slain?.Invoke(this, killer); } catch (System.Exception e) { Debug.LogException(e); }
        StartCoroutine(RespawnCamp());
    }

    private IEnumerator RespawnCamp()
    {
        yield return new WaitForSeconds(respawnTime);
        ResetToHome();
        campHP.Value  = campMaxHP.Value;
        isAlive.Value = true;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  VISUALS (every client)
    // ─────────────────────────────────────────────────────────────────────────

    float lastHitFx;

    void OnAliveChanged(bool was, bool now)
    {
        ApplyAliveVisuals(now, true);
        Vector3 floor = transform.position + Vector3.down * 0.9f;
        if (!now) NeonFX.Play("WispySmoke", floor + Vector3.up, 3.2f, new Color(0.75f, 0.7f, 0.8f), delay: 0.8f);
        else NeonFX.Play("SummonCircle", floor, 4f, new Color(1f, 0.6f, 0.3f), 1.5f, ground: true, spin: 80f);
    }

    void ApplyAliveVisuals(bool alive, bool animate)
    {
        if (cols != null) foreach (var c in cols) if (c != null) c.enabled = alive;
        if (anim == null) return;
        if (alive)
        {
            anim.gameObject.SetActive(true);
            anim.Play(animate ? CreatureAnimator.Clip.Spawn : CreatureAnimator.Clip.Idle, animate ? 0f : -1f);
        }
        else if (animate)
        {
            anim.Play(CreatureAnimator.Clip.Death, 0.1f);
            StartCoroutine(HideAfter(3.5f));
        }
        else anim.gameObject.SetActive(false);
    }

    IEnumerator HideAfter(float t)
    {
        yield return new WaitForSeconds(t);
        if (!isAlive.Value && anim != null) anim.gameObject.SetActive(false);
    }

    void OnHPChanged(float before, float after)
    {
        if (anim != null && after < before && after > 0f && isAlive.Value) anim.Play(CreatureAnimator.Clip.Hit, 0.08f);
        if (after < before && after > 0f && Time.time - lastHitFx > 0.35f)
        {
            lastHitFx = Time.time;
            NeonFX.Play("BloodImpact", transform.position + Random.insideUnitSphere * 0.4f, 1.2f);
        }
    }

    [ClientRpc]
    private void AttackClientRpc(Vector3 targetPos)
    {
        if (anim == null) return;
        var turn = anim.transform.parent != null && anim.transform.parent != transform ? anim.transform.parent : anim.transform;
        Vector3 look = targetPos - turn.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) turn.rotation = Quaternion.LookRotation(look.normalized);
        anim.Play(CreatureAnimator.Clip.Attack, 0.1f);
        // Claws/teeth land a beat into the bite animation
        Vector3 hit = new Vector3(targetPos.x, transform.position.y, targetPos.z);
        NeonFX.Play("Scratch", hit, 1.6f, new Color(1f, 0.55f, 0.45f), delay: 0.32f);
        NeonFX.Play("BloodImpact", hit, 1.3f, delay: 0.36f);
    }

    [ClientRpc]
    private void TurnClientRpc(Vector3 towards)
    {
        if (anim == null) return;
        var turn = anim.transform.parent != null && anim.transform.parent != transform ? anim.transform.parent : anim.transform;
        Vector3 look = towards - turn.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) turn.rotation = Quaternion.LookRotation(look.normalized);
    }

    [ClientRpc]
    private void LandedHomeClientRpc()
    {
        if (anim != null && isAlive.Value) anim.Play(CreatureAnimator.Clip.Roar, 0.12f);
        NeonFX.Play("SmokeCloud", transform.position + Vector3.down * 0.5f, 2.4f, new Color(0.75f, 0.7f, 0.65f, 0.8f));
    }

    [ClientRpc]
    private void CampRewardClientRpc(int team, ulong killerClient, bool killerIsBot, bool teamWide, bool atk, bool def, float duration, float neon, string monster)
    {
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        var me = po != null ? po.GetComponent<BaseHero>() : null;
        if (me == null) return;
        bool iKilled = !killerIsBot && killerClient == nm.LocalClientId;
        bool shared = teamWide && (int)me.Team == team;
        if (!iKilled && !shared) return;

        string buff = atk && def ? "ATK + DEF BOOST" : atk ? "ATK BOOST" : "DEF BOOST";
        var hud = FindObjectOfType<HUDManager>();
        if (hud == null) return;
        hud.ShowSystemMessage(iKilled ? $"{monster} SLAIN · +{neon:0} ¢ · {buff}" : $"TEAM SLEW {monster} · {buff}");
        hud.ShowJungleBuff(atk, def, duration);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, leashRadius);
    }

    // ── ITargetable ──────────────────────────────────────────────────────────
    public NeonTeam   TargetTeam      => NeonTeam.None;
    public bool       IsTargetAlive   => IsSpawned && isAlive.Value;
    public Transform  TargetTransform => transform;
    public TargetKind Kind            => TargetKind.Monster;
    public float      TargetHealth    => campHP.Value;
    public void ReceiveHit(float amount, BaseHero sourceHero, DamageType type) => ServerTakeDamage(amount, sourceHero);
}
