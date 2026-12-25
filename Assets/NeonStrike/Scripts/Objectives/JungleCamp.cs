// Assets/Scripts/Objectives/JungleCamp.cs
// We Who Remain — Jungle Camp
// One jungle monster per camp, on both jungle sides: The Maintenance Level
// (Architecture) and The Dead Zone (Strip).
//
// Kill rewards (to the hero who lands the killing blow):
//   • a small Neon bonus
//   • XP
//   • a temporary buff — ATK (+15% damage), DEF (+25 armor & resist), or BOTH.
//     Boss camps give BOTH to the killer's whole team and last longer.
// Bosses: RUBBLE (8:00) leaps and spins. GROAN (12:00) is a heavy boss: he walks, warns you with a ring on the
// floor before every slam, drags runaways in with his claw, and speeds up when he's badly hurt.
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

    [Header("Mid-game boss (RUBBLE, Kayla's armored cyber-rat, Dec 21)")]
    [Tooltip("> 0: the pit stays empty until this game time (seconds), then the monster wakes")]
    public float firstSpawnAt = 0f;
    [Tooltip("> 0: max HP instead of the difficulty's")] public float hpOverride = 0f;
    [Tooltip("> 0: damage per attack instead of the difficulty's")] public float damageOverride = 0f;
    [Tooltip("> 0: every attack hits all heroes this close (a spin), not just its target")] public float aoeRadius = 0f;
    [Tooltip("Seconds from the attack starting to the hit landing")] public float hitDelay = 0.35f;
    [Tooltip("Map-wide banners: 30 s before it wakes, when it wakes, and when a team kills it")] public bool announce;
    [Tooltip("Buff id prefix, so a boss buff stacks with the camp buffs instead of replacing them")] public string buffId = "Jungle";

    [Tooltip("Where the pit is, for the banners: \"He wakes <this> in 30 seconds\"")] public string pitPlace = "by The Channel";
    [Tooltip("Banner line when it wakes")] public string wakeLine = "Kill him together: the whole team gets ATK + DEF";

    [Header("Heavy boss (GROAN, Kayla's scrap robot, Dec 23)")]
    [Tooltip("> 0: walks at this speed instead of leaping, and turns slowly")] public float walkSpeed = 0f;
    [Tooltip("Metres in front of him that the slam lands")] public float slamAhead = 0f;
    [Tooltip("0.4 = everyone hit by the slam is slowed 40%")] public float slamSlow = 0f;
    [Tooltip("> 0: seconds between claw grabs")] public float grabInterval = 0f;
    public float grabMinRange = 4.5f, grabMaxRange = 11f;
    [Tooltip("Seconds between the warning ring and the claw shutting")] public float grabDelay = 0.9f;
    [Tooltip("Stand this close to the warning ring's middle and you're caught")] public float grabRadius = 1.9f;
    public float grabDamage = 90f, grabStun = 0.8f;
    [Tooltip("> 0: below this share of his health he moves and hits faster and his furnace burns red")] public float overdriveBelow = 0f;
    [Tooltip("The killer also gets the Extraction Charge (+20% move speed for 60 s)")] public bool extractionCharge;
    bool Heavy => walkSpeed > 0f;
    bool Overdrive => overdriveBelow > 0f && isAlive.Value && campHP.Value < campMaxHP.Value * overdriveBelow;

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
        WorldBars.Track(transform, announce ? WorldBars.Style.Boss : WorldBars.Style.Monster, () => campHP.Value, () => campMaxHP.Value, () => NeonTeam.None,
                        () => IsSpawned && isAlive.Value);
        isAlive.OnValueChanged += OnAliveChanged;
        campHP.OnValueChanged  += OnHPChanged;
        ApplyAliveVisuals(isAlive.Value, false);

        if (!IsServer) return;
        float hp = hpOverride > 0f ? hpOverride
                 : difficulty == CampDifficulty.Weak ? 350f : difficulty == CampDifficulty.Standard ? 650f : 1400f;
        campMaxHP.Value = hp;
        campHP.Value    = hp;
        if (firstSpawnAt > 0f) { isAlive.Value = false; StartCoroutine(FirstWake()); }
        else isAlive.Value = true;
    }

    static float GameTime => GameManager.Instance != null ? GameManager.Instance.gameTime.Value : 0f;

    /// <summary>Server: the boss pit sits empty until firstSpawnAt on the match clock (warning 30 s before).</summary>
    IEnumerator FirstWake()
    {
        bool warned = false;
        while (!isAlive.Value)
        {
            float t = GameTime;
            if (!warned && t >= firstSpawnAt - 30f) { warned = true; if (announce) BossBannerClientRpc(0, -1); }
            if (t >= firstSpawnAt) { Wake(); yield break; }
            yield return new WaitForSeconds(0.5f);
        }
    }

    void Wake()
    {
        if (isAlive.Value) return;
        ResetToHome();
        campHP.Value  = campMaxHP.Value;
        if (Heavy) { busyUntil = Time.time + 3.3f; nextGrab = Time.time + 6f; attackTimer = 0f; wasOverdrive = false; }   // time to stand up
        isAlive.Value = true;
        if (announce) BossBannerClientRpc(1, -1);
    }

    /// <summary>Server: wake the boss right now (CI smoke test, debugging).</summary>
    public void ServerWakeNow() { if (IsServer) { StopAllCoroutines(); Wake(); } }

    public override void OnNetworkDespawn()
    {
        isAlive.OnValueChanged -= OnAliveChanged;
        campHP.OnValueChanged  -= OnHPChanged;
    }

    void Update()
    {
        if (Heavy) HeavyVisuals();
        if (!IsServer || !isAlive.Value) return;
        if (leapT >= 0f) { StepLeap(); return; }
        if (Heavy) { HeavyFight(); return; }
        Fight();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HEAVY BOSS (GROAN)
    // ─────────────────────────────────────────────────────────────────────────

    float busyUntil, nextGrab, nextTurn;   // server
    bool wasOverdrive;
    /// <summary>What he has done so far (CI playtest).</summary>
    public int Slams { get; private set; } public int SlamHits { get; private set; }
    public int Grabs { get; private set; } public int GrabHits { get; private set; }

    /// <summary>Server: walk after them, slam when close, claw whoever keeps their distance.</summary>
    void HeavyFight()
    {
        if (Time.time < busyUntil) return;                       // mid-slam, mid-grab, roaring or still standing up

        bool over = Overdrive;
        if (over && !wasOverdrive)
        {
            wasOverdrive = true;
            OverdriveClientRpc();
            busyUntil = Time.time + 1.8f;
            return;
        }
        if (!over && campHP.Value >= campMaxHP.Value * 0.99f) wasOverdrive = false;
        float haste = over ? 1.35f : 1f;

        if (aggro != null && (aggro.IsDead || !aggro.IsSpawned || Flat(aggro.transform.position - home) > leashRadius + attackRange)) aggro = null;
        if (aggro == null) aggro = NearestHero(attackRange);
        if (aggro == null)
        {
            if (Flat(transform.position - home) > 0.4f) { StepWalk(home, walkSpeed); return; }
            if (Time.time - lastEngaged > 4f && campHP.Value < campMaxHP.Value)
                campHP.Value = Mathf.Min(campMaxHP.Value, campHP.Value + campMaxHP.Value * 0.12f * Time.deltaTime);
            return;
        }

        lastEngaged = Time.time;
        attackTimer += Time.deltaTime * haste;

        // The claw goes for whoever is hanging back the furthest
        if (grabInterval > 0f && Time.time >= nextGrab)
        {
            BaseHero far = null; float farD = grabMinRange;
            foreach (var h in BaseHero.All)
            {
                if (h == null || h.IsDead || !h.IsSpawned) continue;
                float d = Flat(h.transform.position - transform.position);
                if (d >= farD && d <= grabMaxRange && Flat(h.transform.position - home) <= leashRadius + attackRange) { far = h; farD = d; }
            }
            if (far != null)
            {
                nextGrab = Time.time + grabInterval / haste;
                busyUntil = Time.time + 1.6f;
                attackTimer = Mathf.Min(attackTimer, attackInterval - 0.8f);   // time to walk out before the next slam
                Vector3 spot = far.transform.position;
                Grabs++;
                GrabClientRpc(spot);
                StartCoroutine(LandGrab(spot));
                return;
            }
        }

        float gap = Flat(aggro.transform.position - transform.position);
        if (gap > attackRange * 0.85f) StepWalk(aggro.transform.position, walkSpeed * haste);
        else if (Time.time >= nextTurn) { nextTurn = Time.time + 0.3f; TurnClientRpc(aggro.transform.position); }
        if (gap > attackRange || attackTimer < attackInterval) return;

        attackTimer = 0f;
        busyUntil = Time.time + 1.75f;
        Vector3 dir = aggro.transform.position - transform.position; dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        Vector3 at = transform.position + dir * Mathf.Min(slamAhead, Mathf.Max(1f, gap));
        Slams++;
        SlamClientRpc(at);
        StartCoroutine(LandSlam(at));
    }

    /// <summary>Server: one frame of walking, never past the end of his leash or off the walkable floor.</summary>
    void StepWalk(Vector3 to, float speed)
    {
        Vector3 off = to - home; off.y = 0f;
        if (off.magnitude > leashRadius) to = home + off.normalized * leashRadius;
        Vector3 d = to - transform.position; d.y = 0f;
        float left = d.magnitude;
        if (left < 0.05f) return;
        Vector3 next = transform.position + d / left * Mathf.Min(left, speed * Time.deltaTime);
        if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(next.x, home.y, next.z), out var floor, 2.5f, UnityEngine.AI.NavMesh.AllAreas)
            || Flat(floor.position - next) > 0.6f) return;        // a wall or the edge of the walkable floor
        next.y = Mathf.MoveTowards(transform.position.y, StandY(next), 4f * Time.deltaTime);
        transform.position = next;
        if (Time.time >= nextTurn) { nextTurn = Time.time + 0.25f; TurnClientRpc(to); }
    }

    IEnumerator LandSlam(Vector3 at)
    {
        yield return new WaitForSeconds(hitDelay);
        if (!isAlive.Value) yield break;
        float dmg = damageOverride > 0f ? damageOverride : 60f;
        foreach (var h in BaseHero.All.ToArray())
        {
            if (h == null || h.IsDead || !h.IsSpawned || Flat(h.transform.position - at) > aoeRadius) continue;
            SlamHits++;
            h.ApplyDamage(dmg);
            if (slamSlow > 0f && !h.IsDead)
                h.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Slow, 1.5f, slamSlow, ulong.MaxValue);
        }
    }

    IEnumerator LandGrab(Vector3 spot)
    {
        yield return new WaitForSeconds(grabDelay);
        if (!isAlive.Value) yield break;
        BaseHero caught = null; float best = grabRadius;
        foreach (var h in BaseHero.All)
        {
            if (h == null || h.IsDead || !h.IsSpawned) continue;
            float d = Flat(h.transform.position - spot);
            if (d <= best) { caught = h; best = d; }
        }
        if (caught == null) yield break;                          // they moved: the claw shuts on nothing
        GrabHits++;
        caught.ApplyDamage(grabDamage);
        if (caught.IsDead) yield break;
        caught.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Stun, grabStun, 0f, ulong.MaxValue);
        Vector3 dir = caught.transform.position - transform.position; dir.y = 0f; dir.Normalize();
        for (float t = 0f; t < 0.3f && caught != null && !caught.IsDead && caught.IsSpawned; t += Time.deltaTime)
        {
            Vector3 pull = transform.position + dir * 3.2f - caught.transform.position; pull.y = 0f;
            if (pull.magnitude < 0.3f) break;
            caught.Displace(pull * Mathf.Clamp01(Time.deltaTime / Mathf.Max(0.02f, 0.3f - t)));
            yield return null;
        }
        if (caught != null && !caught.IsDead) aggro = caught;
    }

    // Every client: smooth turning, the walk cycle, footfalls and the furnace
    Quaternion face; bool faceSet;
    Vector3 seenAt; float seenSpeed, nextStomp;
    Renderer[] glow; MaterialPropertyBlock glowBlock; Color glowBase; float heat;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    Transform TurnRoot => anim.transform.parent != null && anim.transform.parent != transform ? anim.transform.parent : anim.transform;

    void FaceTowards(Vector3 p)
    {
        Vector3 look = p - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) { face = Quaternion.LookRotation(look.normalized); faceSet = true; }
    }

    void HeavyVisuals()
    {
        if (anim == null || !IsSpawned) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        seenSpeed = Mathf.Lerp(seenSpeed, Flat(transform.position - seenAt) / dt, 1f - Mathf.Exp(-8f * dt));
        seenAt = transform.position;
        if (!isAlive.Value) return;
        if (faceSet) TurnRoot.rotation = Quaternion.RotateTowards(TurnRoot.rotation, face, 200f * dt);

        if (seenSpeed > 0.6f && anim.IsPlaying(CreatureAnimator.Clip.Idle)) anim.Play(CreatureAnimator.Clip.Walk, 0.25f);
        else if (seenSpeed < 0.25f && anim.IsPlaying(CreatureAnimator.Clip.Walk)) anim.Play(CreatureAnimator.Clip.Idle, 0.25f);
        if (anim.IsPlaying(CreatureAnimator.Clip.Walk) && Time.time >= nextStomp)
        {
            nextStomp = Time.time + 0.73f;                        // two steps per 44-frame loop
            NeonFX.Play("SmokePuff", transform.position + Vector3.down * 0.8f, 2f, new Color(0.6f, 0.55f, 0.5f, 0.6f));
            Sfx.At("gen_explosion", transform.position, 0.22f, 0.55f);
        }

        // The furnace: cold white-blue, burning red once he's in overdrive
        heat = Mathf.MoveTowards(heat, Overdrive ? 1f : 0f, dt * 0.8f);
        if (glow == null)
        {
            glow = anim.GetComponentsInChildren<Renderer>(true);
            glowBlock = new MaterialPropertyBlock();
            glowBase = glow.Length > 0 && glow[0].sharedMaterial != null && glow[0].sharedMaterial.HasProperty(EmissionId)
                     ? glow[0].sharedMaterial.GetColor(EmissionId) : Color.white;
        }
        float beat = 0.85f + 0.15f * Mathf.Sin(Time.time * Mathf.Lerp(2f, 11f, heat));
        glowBlock.SetColor(EmissionId, Color.Lerp(glowBase, new Color(6f, 0.9f, 0.15f), heat) * beat);
        foreach (var r in glow) if (r != null) r.SetPropertyBlock(glowBlock);
    }

    [ClientRpc]
    private void SlamClientRpc(Vector3 at)
    {
        if (anim == null) return;
        FaceTowards(at);
        anim.Play(CreatureAnimator.Clip.Attack, 0.12f);
        Vector3 floor = at + Vector3.down * 0.9f;
        NeonFX.Play("SummonCircle", floor, aoeRadius * 2f, new Color(1f, 0.28f, 0.1f), hitDelay, ground: true, spin: 60f);   // stand in this and get flattened
        NeonFX.Play("PurpleWave", floor, aoeRadius * 2.3f, new Color(1f, 0.6f, 0.2f), 0.8f, ground: true, delay: hitDelay - 0.05f);
        NeonFX.Play("SmokeCloud", floor + Vector3.up * 0.4f, aoeRadius * 1.3f, new Color(0.65f, 0.58f, 0.5f, 0.85f), delay: hitDelay);
        NeonFX.Play("SparkCloud", floor + Vector3.up * 0.6f, aoeRadius, new Color(1f, 0.7f, 0.3f), delay: hitDelay);
        StartCoroutine(SoundLater("gen_explosion", at, 0.9f, 0.55f, hitDelay));
    }

    [ClientRpc]
    private void GrabClientRpc(Vector3 spot)
    {
        if (anim == null) return;
        FaceTowards(spot);
        anim.Play(CreatureAnimator.Clip.Grab, 0.12f);
        Vector3 floor = spot + Vector3.down * 0.9f;
        NeonFX.Play("SummonCircle", floor, grabRadius * 2f, new Color(1f, 0.8f, 0.1f), grabDelay, ground: true, spin: -200f);
        NeonFX.Play("Scratch", spot, 2.4f, new Color(1f, 0.75f, 0.35f), delay: grabDelay - 0.05f);
        NeonFX.Play("SparkCloud", spot, 2f, new Color(1f, 0.7f, 0.3f), delay: grabDelay);
        StartCoroutine(SoundLater("gen_shockwave", spot, 0.7f, 0.7f, grabDelay));
    }

    [ClientRpc]
    private void OverdriveClientRpc()
    {
        if (anim != null) anim.Play(CreatureAnimator.Clip.Roar, 0.15f);
        NeonFX.Play("NovaBurst", transform.position + Vector3.up, 7f, new Color(1f, 0.35f, 0.1f));
        Sfx.At("gen_shockwave", transform.position, 1f, 0.4f);
        Sfx.At("gen_explosion", transform.position, 0.6f, 0.4f);
    }

    IEnumerator SoundLater(string clip, Vector3 at, float volume, float pitch, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (isAlive.Value) Sfx.At(clip, at, volume, pitch);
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

        float dmg = damageOverride > 0f ? damageOverride
                  : difficulty == CampDifficulty.Weak ? 18f : difficulty == CampDifficulty.Standard ? 34f : 60f;
        AttackClientRpc(aggro.transform.position);
        StartCoroutine(LandHit(aggro, dmg, hitDelay));
    }

    IEnumerator LandHit(BaseHero target, float dmg, float delay)
    {
        yield return new WaitForSeconds(delay);   // let the bite/swipe animation connect
        if (aoeRadius > 0f)
        {
            // Rubble's spin: everyone standing in it gets hit, not just the one he picked
            if (!isAlive.Value) yield break;
            foreach (var h in BaseHero.All)
                if (h != null && !h.IsDead && h.IsSpawned && Flat(h.transform.position - transform.position) <= aoeRadius)
                    h.ApplyDamage(dmg);
            yield break;
        }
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
                if (atk) bm.AddBuff(buffId + "_ATK", BuffType.DamageBonus, attackBuff, buffDuration);
                if (def)
                {
                    bm.AddBuff(buffId + "_DEF_Armor", BuffType.ArmorBonus, defenseBuff, buffDuration);
                    bm.AddBuff(buffId + "_DEF_Resist", BuffType.MagicResistBonus, defenseBuff, buffDuration);
                }
            }

            CampRewardClientRpc((int)killer.Team, killer.OwnerClientId, killer.isBot, teamWideBuff, atk, def, buffDuration, neon, monsterName);
        }

        if (extractionCharge && killer != null) CathedralObjectiveBuffs.GrantExtractionCharge(killer);
        if (announce) BossBannerClientRpc(2, killer != null ? (int)killer.Team : -1);
        try { Slain?.Invoke(this, killer); } catch (System.Exception e) { Debug.LogException(e); }
        StartCoroutine(RespawnCamp());
    }

    private IEnumerator RespawnCamp()
    {
        if (announce && respawnTime > 30f)
        {
            yield return new WaitForSeconds(respawnTime - 30f);
            BossBannerClientRpc(0, -1);
            yield return new WaitForSeconds(30f);
        }
        else yield return new WaitForSeconds(respawnTime);
        Wake();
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
            StartCoroutine(HideAfter(Heavy ? 6f : 3.5f));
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
        if (aoeRadius > 0f)
        {
            // A spin: a shockwave ring the size of what it hits, as the blow lands
            Vector3 floor = transform.position + Vector3.down * 0.9f;
            NeonFX.Play("PurpleWave", floor, aoeRadius * 2f, new Color(1f, 0.75f, 0.25f), 0.8f, ground: true, delay: hitDelay - 0.05f);
            NeonFX.Play("SmokePuff", floor + Vector3.up * 0.3f, aoeRadius, new Color(0.7f, 0.65f, 0.6f, 0.7f), delay: hitDelay);
            return;
        }
        // Claws/teeth land a beat into the bite animation
        Vector3 hit = new Vector3(targetPos.x, transform.position.y, targetPos.z);
        NeonFX.Play("Scratch", hit, 1.6f, new Color(1f, 0.55f, 0.45f), delay: 0.32f);
        NeonFX.Play("BloodImpact", hit, 1.3f, delay: 0.36f);
    }

    [ClientRpc]
    private void TurnClientRpc(Vector3 towards)
    {
        if (anim == null) return;
        if (Heavy) { FaceTowards(towards); return; }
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

    static readonly Color BossAmber = new Color(1f, 0.72f, 0.18f);

    /// <summary>Everyone: 0 = wakes in 30 s, 1 = awake, 2 = slain by <paramref name="team"/>.</summary>
    [ClientRpc]
    private void BossBannerClientRpc(int kind, int team)
    {
        if (kind == 0)
        {
            StrikeSurgeFX.Banner($"{monsterName} STIRS", $"He wakes {pitPlace} in 30 seconds", 4f, BossAmber);
            Sfx.UI("gen_shockwave", 0.6f, 0.6f);
        }
        else if (kind == 1)
        {
            StrikeSurgeFX.Banner($"{monsterName} HAS WOKEN", wakeLine, 4.5f, BossAmber);
            Sfx.UI("gen_explosion", 0.8f, 0.6f);
            Sfx.UI("gen_shockwave", 0.9f, 0.5f);
        }
        else
        {
            var nm = NetworkManager.Singleton;
            var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
            var me = po != null ? po.GetComponent<BaseHero>() : null;
            bool ours = me != null && (int)me.Team == team;
            if (team < 0) StrikeSurgeFX.Banner($"{monsterName} FELL", "Nobody claimed him", 3.5f, BossAmber);
            else if (ours) StrikeSurgeFX.Banner($"YOUR TEAM SLEW {monsterName}", $"ATK + DEF for {Mathf.RoundToInt(buffDuration / 60f * 10f) / 10f:0.#} minutes. Push.", 4.5f, BossAmber);
            else StrikeSurgeFX.Banner($"THE ENEMY SLEW {monsterName}", "They're stronger for a while. Don't take fights you can avoid.", 4.5f, new Color(1f, 0.35f, 0.35f));
            Sfx.UI("gen_explosion", 0.7f, 0.5f);
        }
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
