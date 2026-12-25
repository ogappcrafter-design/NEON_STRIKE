// Assets/NeonStrike/Scripts/Hero/BaseHero.cs
// We Who Remain — Base Hero (CANONICAL — replaces BaseHero.cs, BaseHero_Updated.cs, BaseHero_Patch.cs)
//
// Every hero inherits from this. It owns:
//   • Networked HP / MP (server writes, everyone reads)
//   • Team awareness — IsEnemy / IsAlly use TeamManager, never OwnerClientId
//   • Server-side damage pipeline with kill credit (Neon + corruption to the killer)
//   • Server-side ability dispatch — the owner's button press becomes ONE ServerRpc,
//     then the hero's CastAbility() runs on the server where it is allowed to
//     write NetworkVariables, spawn objects and move characters.
//   • Server-authoritative movement input (HeroController sends joystick input)
//   • Teleport that actually works with a CharacterController
//
// Rules for hero scripts:
//   1. Override CastAbility(slot, target). It runs ON THE SERVER. Never mark
//      per-ability methods [ServerRpc] — the dispatch below already crossed the wire.
//   2. Deal damage with  enemy.TakeDamageFrom(this, amount)
//   3. Pick targets with IsEnemy(hero) / IsAlly(hero).
//   4. Apply crowd control with  status.ApplyEffect(type, duration, magnitude, OwnerClientId)

using System;
using Unity.Netcode;
using UnityEngine;

/// <summary>Physical is reduced by armor-type effects, Magic by resist-type effects, True ignores both.</summary>
public enum DamageType { Physical, Magic, True }

public abstract class BaseHero : NetworkBehaviour, ITargetable
{
    // ─────────────────────────────────────────────────────────────────────────
    //  NETWORKED STATS
    // ─────────────────────────────────────────────────────────────────────────

    [Header("Hero Stats")]
    public NetworkVariable<float> currentHP = new NetworkVariable<float>(100f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> maxHP = new NetworkVariable<float>(100f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> currentMP = new NetworkVariable<float>(50f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> maxMP = new NetworkVariable<float>(50f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Team as an int so it can sync. 0 = None, 1 = Architecture, 2 = The Strip.</summary>
    public NetworkVariable<int> teamId = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Header("Level & XP")]
    public NetworkVariable<int>   level = new NetworkVariable<int>(1,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> xp = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public const int MaxLevel = 18;
    [Tooltip("Max HP gained per level")] public float hpPerLevel = 85f;
    [Tooltip("Max MP gained per level")] public float mpPerLevel = 30f;
    [Tooltip("XP for the first level; each level needs 100 more than the last")]
    public float baseXpToLevel = 280f;

    [Header("Identity")]
    public string heroDisplayName = "Hero";

    [Header("Movement & Combat")]
    /// <summary>Every champion walks at this speed (m/s). Only boots make anyone faster (see BuffManager); slows
    /// still slow. Kayla, Dec 20: low-HP enemies were running away too fast to chase.</summary>
    public const float ChampionMoveSpeed = 3.6f;
    [Tooltip("Old per-hero walk speed. No longer used for walking: everyone moves at ChampionMoveSpeed + boots")]
    public float moveSpeed   = 5f;
    public float attackRange = 2f;

    [Header("Ability Power")]
    [Tooltip("Base ability power. Heroes scale their ability numbers with this; level-ups and items raise it.")]
    public float abilityPower = 50f;

    /// <summary>Each hero's starting ability power. Override this instead of redeclaring abilityPower
    /// (Unity can't serialize two fields with the same name in one class chain).</summary>
    protected virtual float StartingAbilityPower => 50f;

    protected virtual void Awake()
    {
        abilityPower = StartingAbilityPower;
    }

    [Header("Item Stats (Black Market purchases add to these)")]
    [Tooltip("Flat bonus from items. Each point = +1/300 outgoing ability damage")]
    public float baseAttackDamage   = 0f;
    [Tooltip("Flat bonus from items. Each point = +1/300 outgoing ability damage")]
    public float bonusAbilityPower  = 0f;
    [Tooltip("Reduces Physical damage: taken = dmg * 100 / (100 + armor)")]
    public float armor              = 0f;
    [Tooltip("Reduces Magic damage: taken = dmg * 100 / (100 + magicResist)")]
    public float magicResist        = 0f;

    [Header("Basic Attack")]
    public float autoAttackDamage = 55f;
    [Tooltip("Attacks per second")]
    public float attackSpeed      = 0.9f;
    [Tooltip("Basic attack damage gained per level")]
    public float autoAttackPerLevel = 3f;

    [Header("Bots")]
    [Tooltip("Set by MatchSpawner before Spawn(). Bots ignore local input and camera.")]
    public bool isBot;

    [Header("Regeneration (per second)")]
    public float hpRegen = 2f;

    // ── Shop item stats (server; ShopManager adds/removes these) ──────────────
    [Header("Item Stats (from the shop)")]
    [Tooltip("0.15 = +15% attack speed")]        public float attackSpeedBonus;
    [Tooltip("0.12 = 12% chance to crit")]       public float critChance;
    [Tooltip("Added on top of the 1.5x crit")]   public float critDamageBonus;
    [Tooltip("0.2 = ignore 20% of armor")]       public float armorPen;
    [Tooltip("0.2 = +20% basic attack range")]   public float attackRangeBonus;
    [Tooltip("0.1 = +10% ability damage")]       public float abilityDamageBonus;
    [Tooltip("0.1 = dodge 10% of basic attacks")] public float evasion;
    [Tooltip("0.1 = slows on you 10% weaker")]   public float slowResist;
    [Tooltip("0.3 = crowd control 30% shorter")] public float tenacity;
    [HideInInspector] public int deflectStacks, detectStacks;
    private float deflectReadyAt, detectTimer;
    public const float DeflectBlock = 0.6f, DeflectCooldown = 10f, DetectRadius = 10f;

    // ── ABILITY RANKS (League-style skill points) ──────────────────────────────
    // Q/W/E: ranks 1-5, never above (level+1)/2. R: rank 1/2/3 at levels 6/11/16.
    // One skill point per level. Unlearned abilities can't be cast.
    public NetworkVariable<int> abilityRanks = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);   // 4 bits per slot
    public NetworkVariable<int> skillPoints = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private int lastCastSlot = -1; private float lastCastTime = -99f;

    /// <summary>Server: an ability cast went through the gates (the tutorial listens).</summary>
    public event Action<int> ServerCasting;

    public int AbilityRank(int slot) => slot < 0 || slot > 3 ? 0 : (abilityRanks.Value >> (slot * 4)) & 0xF;
    public static int MaxRankFor(int slot, int lvl) => slot == 3 ? (lvl >= 16 ? 3 : lvl >= 11 ? 2 : lvl >= 6 ? 1 : 0) : Mathf.Min(5, (lvl + 1) / 2);
    public int MaxRank(int slot) => MaxRankFor(slot, level.Value);
    public static int RankCap(int slot) => slot == 3 ? 3 : 5;
    public bool CanRankUp(int slot) => skillPoints.Value > 0 && AbilityRank(slot) < MaxRank(slot);

    /// <summary>Owner: spend a skill point on Q/W/E/R.</summary>
    public void RequestRankUp(int slot) { if (IsServer) ServerRankUp(slot); else RankUpServerRpc(slot); }
    [ServerRpc] private void RankUpServerRpc(int slot) => ServerRankUp(slot);

    public bool ServerRankUp(int slot)
    {
        if (!IsServer || slot < 0 || slot > 3 || !CanRankUp(slot)) return false;
        abilityRanks.Value += 1 << (slot * 4);
        skillPoints.Value--;
        return true;
    }

    /// <summary>Bots: R whenever possible, then Q > W > E.</summary>
    public void ServerAutoRank()
    {
        int guard = 8;
        while (skillPoints.Value > 0 && guard-- > 0)
            if (!ServerRankUp(3) && !ServerRankUp(0) && !ServerRankUp(1) && !ServerRankUp(2)) break;
    }

    /// <summary>Damage multiplier from the rank of the ability that's hitting (Q/W/E 0.8 → 1.4, R 0.85 → 1.45).</summary>
    public float RankDamageMultiplier
    {
        get
        {
            int slot = Time.time - lastCastTime <= 6f ? lastCastSlot : -1;
            if (slot < 0)
            {
                // Lingering effects (poison clouds, turrets): use the average learned rank
                float sum = 0f; int n = 0;
                for (int i = 0; i < 4; i++) { int r = AbilityRank(i); if (r > 0) { sum += RankMult(i, r); n++; } }
                return n > 0 ? sum / n : 1f;
            }
            return RankMult(slot, Mathf.Max(1, AbilityRank(slot)));
        }
    }
    static float RankMult(int slot, int rank) => slot == 3 ? 0.85f + 0.3f * (rank - 1) : 0.8f + 0.15f * (rank - 1);

    // ── RECALL (League "B"): channel 8s, then teleport to your fountain ─────────
    public const float RecallTime = 8f;
    public NetworkVariable<bool> recalling = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<double> recallEndsAt = new NetworkVariable<double>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private Vector3 recallStartPos;
    /// <summary>Clients: fires when a recall finishes (from, to).</summary>
    public event Action<Vector3, Vector3> RecallCompleted;

    /// <summary>0..1 progress of the current recall (any client).</summary>
    public float RecallProgress
    {
        get
        {
            if (!recalling.Value || NetworkManager == null) return 0f;
            double left = recallEndsAt.Value - NetworkManager.ServerTime.Time;
            return Mathf.Clamp01(1f - (float)(left / RecallTime));
        }
    }

    /// <summary>Owner: press RECALL. Tapping again cancels.</summary>
    public void RequestRecall()
    {
        if (IsServer) ServerToggleRecall(); else RecallServerRpc();
    }

    [ServerRpc] private void RecallServerRpc() => ServerToggleRecall();

    void ServerToggleRecall()
    {
        if (!IsServer) return;
        if (recalling.Value) { ServerCancelRecall(); return; }
        if (IsDead || (statusEffects != null && (statusEffects.isStunned.Value || statusEffects.isRooted.Value))) return;
        recallStartPos = transform.position;
        recallEndsAt.Value = NetworkManager.ServerTime.Time + RecallTime;
        recalling.Value = true;
        attackHeld = false;
    }

    public void ServerCancelRecall()
    {
        if (IsServer && recalling.Value) recalling.Value = false;
    }

    void ServerTickRecall()
    {
        if (!recalling.Value) return;
        bool interrupted = serverMoveInput.sqrMagnitude > 0.04f || attackHeld ||
                           (statusEffects != null && (statusEffects.isStunned.Value || statusEffects.isCharmed.Value)) ||
                           (transform.position - recallStartPos).sqrMagnitude > 0.5f;     // knocked back / pulled
        if (interrupted) { ServerCancelRecall(); return; }
        if (NetworkManager.ServerTime.Time < recallEndsAt.Value) return;

        recalling.Value = false;
        Transform home = TeamManager.Instance != null ? TeamManager.Instance.GetSpawnPoint(Team) : null;
        if (home == null) return;
        Vector3 from = transform.position;
        TeleportTo(home.position);
        RecallDoneClientRpc(from, home.position);
    }

    [ClientRpc] private void RecallDoneClientRpc(Vector3 from, Vector3 to) => RecallCompleted?.Invoke(from, to);

    /// <summary>Stealth heroes override these so DETECT items can reveal them.</summary>
    public virtual bool IsStealthed => false;
    public virtual void RevealFromStealth() { }
    public float mpRegen = 4f;

    [Header("Kill Credit")]
    [Tooltip("Seconds an attacker stays credited for an assist after hitting this hero")]
    public float assistWindow = 10f;

    /// <summary>Every spawned hero, on every peer (fountains, towers and health bars use it).
    /// Can briefly hold a destroyed hero, so null-check entries.</summary>
    public static readonly System.Collections.Generic.List<BaseHero> All = new System.Collections.Generic.List<BaseHero>();

    /// <summary>The hero with this NetworkObjectId, or null. Use NetworkObjectId (not OwnerClientId) to
    /// remember a target: every bot and the host's hero share OwnerClientId 0.</summary>
    public static BaseHero FindHero(ulong networkObjectId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || nm.SpawnManager == null) return null;
        return nm.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var no) && no != null ? no.GetComponent<BaseHero>() : null;
    }

    /// <summary>Q W E R cooldowns for the HUD, synced from the server: x,y,z,w = slots 0..3.</summary>
    public NetworkVariable<Vector4> syncedCooldownRatio = new NetworkVariable<Vector4>(Vector4.zero,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<Vector4> syncedCooldownSeconds = new NetworkVariable<Vector4>(Vector4.zero,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float cooldownSyncTimer;

    // ─────────────────────────────────────────────────────────────────────────
    //  COMPONENT REFERENCES
    // ─────────────────────────────────────────────────────────────────────────

    protected CharacterController controller;
    public    AbilitySystem      abilitySystem    { get; protected set; }
    public    CorruptionSystem   corruptionSystem { get; protected set; }
    public    StatusEffectSystem statusEffects    { get; protected set; }
    protected RespawnSystem      respawnSystem;
    protected NeonCurrency       neonCurrency;
    [HideInInspector] public BuffManager buffManager;

    /// <summary>Raised on the server after this hero takes damage (amount after modifiers, attacker or null).</summary>
    public event Action<float, BaseHero> ServerDamaged;
    /// <summary>Raised on the server when this hero dies (killer or null).</summary>
    public event Action<BaseHero> ServerDied;

    // Server-only bookkeeping
    private BaseHero lastAttacker;
    private float    lastAttackTime;
    private readonly System.Collections.Generic.Dictionary<BaseHero, float> recentAttackers =
        new System.Collections.Generic.Dictionary<BaseHero, float>();
    private Vector2  serverMoveInput;
    private float    regenTimer;

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    public override void OnNetworkSpawn()
    {
        if (IsServer && abilityRanks.Value == 0 && skillPoints.Value == 0) skillPoints.Value = level.Value;   // 1 at level 1
        controller       = GetComponent<CharacterController>();
        abilitySystem    = GetComponent<AbilitySystem>();
        corruptionSystem = GetComponent<CorruptionSystem>();
        statusEffects    = GetComponent<StatusEffectSystem>();
        respawnSystem    = GetComponent<RespawnSystem>();
        neonCurrency     = GetComponent<NeonCurrency>();
        buffManager      = GetComponent<BuffManager>();
        if (GetComponent<HeroSfx>() == null) gameObject.AddComponent<HeroSfx>();   // attack/ability/hurt/death sounds
        // Walk through minions (UnitLayers) and have them step around you instead of into you
        gameObject.layer = UnitLayers.Heroes;
        if (GetComponent<UnityEngine.AI.NavMeshObstacle>() == null)
        {
            var avoid = gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            avoid.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule;
            avoid.carving = false;   // only local avoidance: minions steer round, the NavMesh stays as baked
            avoid.radius = 0.45f; avoid.height = 2f; avoid.center = Vector3.zero;
        }
        if (!All.Contains(this)) All.Add(this);
        WorldBars.TrackHero(this);
        if (GetComponent<RecallFX>() == null) gameObject.AddComponent<RecallFX>();
        DamageNumbers.EnsureHandler();

        if (IsServer && TeamManager.Instance != null)
            teamId.Value = (int)TeamManager.Instance.GetTeamForClient(OwnerClientId);

        if (IsOwner && !isBot)
        {
            CameraFollow cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (cam != null) cam.SetTarget(transform);
        }
    }

    /// <summary>
    /// Server tick shared by every hero. Subclasses that declare their own
    /// Update() hide this one — that is fine; ServerTick is also called from
    /// HeroController so movement and regen keep running regardless.
    /// </summary>
    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        base.OnNetworkDespawn();
    }

    public void ServerTick(float dt)
    {
        if (!IsServer) return;
        SyncCooldowns(dt);
        if (IsDead) return;

        // Regen once per second
        regenTimer += dt;
        if (regenTimer >= 1f)
        {
            regenTimer -= 1f;
            if (currentHP.Value < maxHP.Value) currentHP.Value = Mathf.Min(maxHP.Value, currentHP.Value + hpRegen);
            if (currentMP.Value < maxMP.Value) currentMP.Value = Mathf.Min(maxMP.Value, currentMP.Value + mpRegen);
        }

        ApplyServerMovement(dt);
        if (attackHeld) TryBasicAttack();
        ServerTickRecall();

        // DETECT: knock nearby enemies out of stealth
        if (detectStacks > 0 && (detectTimer -= dt) <= 0f)
        {
            detectTimer = 0.5f;
            foreach (var h in All)
                if (h != null && h != this && h.IsEnemy(this) && h.IsStealthed &&
                    (h.transform.position - transform.position).sqrMagnitude <= DetectRadius * DetectRadius)
                    h.RevealFromStealth();
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  BASIC ATTACK (server)
    // ─────────────────────────────────────────────────────────────────────────

    private bool  attackHeld;
    private float nextBasicAttack;

    /// <summary>Owner: hold the attack button. Server auto-attacks the best target in range.</summary>
    [ServerRpc]
    public void SetAttackHeldServerRpc(bool held) => attackHeld = held;

    public void SetAttackHeldLocal(bool held) { if (IsServer) attackHeld = held; }

    /// <summary>Server: one basic attack if off cooldown and something hostile is in range.</summary>
    public bool TryBasicAttack()
    {
        if (!IsServer || IsDead || Time.time < nextBasicAttack) return false;
        if (statusEffects != null && (statusEffects.isStunned.Value || statusEffects.isBlinded.Value)) return false;

        ITargetable t = Targeting.FindTarget(transform.position, attackRange * (1f + attackRangeBonus) + 0.6f, Team, this,
            TargetKind.Hero, TargetKind.Minion, TargetKind.Monster, TargetKind.Objective, TargetKind.Structure, TargetKind.Nexus);
        if (t == null) return false;

        nextBasicAttack = Time.time + 1f / Mathf.Max(0.2f, attackSpeed * (1f + attackSpeedBonus));
        Vector3 look = t.TargetTransform.position - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.forward = look.normalized;

        float dmg = (autoAttackDamage + autoAttackPerLevel * (level.Value - 1)) * OutgoingDamageMultiplier;
        if (critChance > 0f && UnityEngine.Random.value < Mathf.Min(critChance, 1f)) dmg *= 1.5f + critDamageBonus;   // CRIT
        DamageNumbers.BasicAttack = true;
        try
        {
            if (t is BaseHero h) h.TakeDamageFrom(this, dmg, DamageType.Physical);
            else Targeting.Hit(t, dmg * (1f + (baseAttackDamage + bonusAbilityPower) / 300f), this, DamageType.Physical);
        }
        finally { DamageNumbers.BasicAttack = false; }
        BasicAttackClientRpc(t.TargetTransform.position);
        return true;
    }

    [ClientRpc] private void BasicAttackClientRpc(Vector3 targetPos) => VisualAction?.Invoke(-1, targetPos);

    // ── ITargetable ──────────────────────────────────────────────────────────
    public NeonTeam   TargetTeam      => Team;
    public bool       IsTargetAlive   => IsSpawned && !IsDead;
    public Transform  TargetTransform => transform;
    public TargetKind Kind            => TargetKind.Hero;
    public void ReceiveHit(float amount, BaseHero sourceHero, DamageType type)
    {
        if (sourceHero != null) TakeDamageFrom(sourceHero, amount, type);
        else ApplyDamage(amount, null, type);
    }
    public float TargetHealth => currentHP.Value;

    // ─────────────────────────────────────────────────────────────────────────
    //  ABILITIES vs MINIONS AND MONSTERS (server)
    //  Ability code finds heroes with OverlapSphere; pass the same colliders here
    //  and minions, jungle monsters and the Cathedral Signal get hit too.
    //  Towers and the Nexus are left out on purpose: like League, you take
    //  structures down with basic attacks and minions, not spells.
    // ─────────────────────────────────────────────────────────────────────────

    static readonly System.Collections.Generic.List<ITargetable> unitScratch = new System.Collections.Generic.List<ITargetable>();

    /// <summary>Ability damage multiplier for non-hero targets (same scaling heroes get, no armor).</summary>
    public float UnitDamageScale
    {
        get
        {
            float m = 1f + (baseAttackDamage + bonusAbilityPower) / 300f;
            if (corruptionSystem != null) m *= corruptionSystem.GetDamageMultiplier();
            return m;
        }
    }

    static bool IsAbilityUnit(ITargetable t) => t != null && !(t is BaseHero)
        && (t.Kind == TargetKind.Minion || t.Kind == TargetKind.Monster || t.Kind == TargetKind.Objective);

    /// <summary>Server: damages hostile minions/monsters among these colliders. max limits how many (nearest
    /// to 'near' first). skip remembers who was already hit, for dashes and projectiles that tick every frame.
    /// Returns how many were hit.</summary>
    protected int HitUnits(Collider[] cols, float amount, DamageType type = DamageType.Physical,
        int max = int.MaxValue, Vector3? near = null, System.Collections.Generic.HashSet<ITargetable> skip = null)
    {
        if (!IsServer || cols == null || amount <= 0f || max <= 0) return 0;
        unitScratch.Clear();
        foreach (var c in cols)
        {
            if (c == null) continue;
            var t = c.GetComponentInParent<ITargetable>();
            if (!IsAbilityUnit(t) || unitScratch.Contains(t) || !t.IsTargetAlive) continue;
            if (!Targeting.IsHostile(Team, t.TargetTeam)) continue;
            if (skip != null && skip.Contains(t)) continue;
            unitScratch.Add(t);
        }
        if (unitScratch.Count == 0) return 0;
        Vector3 from = near ?? transform.position;
        if (unitScratch.Count > max)
            unitScratch.Sort((a, b) => (a.TargetTransform.position - from).sqrMagnitude.CompareTo((b.TargetTransform.position - from).sqrMagnitude));
        var targets = unitScratch.ToArray();             // a kill can despawn things mid-loop
        int hit = 0;
        float dmg = amount * UnitDamageScale;
        foreach (var t in targets)
        {
            if (hit >= max) break;
            skip?.Add(t);
            Targeting.Hit(t, dmg, this, type);
            hit++;
        }
        return hit;
    }

    /// <summary>Server: same as above for a sphere.</summary>
    protected int HitUnits(Vector3 center, float radius, float amount, DamageType type = DamageType.Physical,
        int max = int.MaxValue, System.Collections.Generic.HashSet<ITargetable> skip = null)
        => HitUnits(Physics.OverlapSphere(center, radius), amount, type, max, center, skip);

    /// <summary>Nearest hostile minion or monster to pos within range, or null.</summary>
    protected ITargetable FindNearestUnit(Vector3 pos, float range)
    {
        ITargetable best = null; float bestD = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(pos, range))
        {
            var t = c.GetComponentInParent<ITargetable>();
            if (!IsAbilityUnit(t) || !t.IsTargetAlive || !Targeting.IsHostile(Team, t.TargetTeam)) continue;
            float d = (t.TargetTransform.position - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = t; }
        }
        return best;
    }

    /// <summary>Server: one ability hit on a single minion/monster (already-found target).</summary>
    protected void HitUnit(ITargetable t, float amount, DamageType type = DamageType.Physical)
    {
        if (!IsServer || t == null || !t.IsTargetAlive) return;
        Targeting.Hit(t, amount * UnitDamageScale * (1f + abilityDamageBonus) * RankDamageMultiplier, this, type);
    }

    /// <summary>Server: damage over time on a minion/monster (poison, bleed). Stops if it dies.</summary>
    protected void DotUnit(ITargetable t, float dps, float duration, DamageType type = DamageType.Magic)
    {
        if (!IsServer || t == null || dps <= 0f || duration <= 0f) return;
        StartCoroutine(DotUnitRoutine(t, dps, duration, type));
    }

    System.Collections.IEnumerator DotUnitRoutine(ITargetable t, float dps, float duration, DamageType type)
    {
        float left = duration;
        while (left > 0f)
        {
            yield return new WaitForSeconds(0.5f);
            if (t == null || (t as UnityEngine.Object) == null || !t.IsTargetAlive) yield break;
            float step = Mathf.Min(0.5f, left);
            Targeting.Hit(t, dps * step * UnitDamageScale, this, type);
            left -= 0.5f;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  TEAMS
    // ─────────────────────────────────────────────────────────────────────────

    public NeonTeam Team => (NeonTeam)teamId.Value;
    public bool IsDead => currentHP.Value <= 0f;

    /// <summary>True for a living hero on the other team. Never true for yourself.</summary>
    public bool IsEnemy(BaseHero other)
    {
        if (other == null || other == this || other.IsDead) return false;
        if (Team != NeonTeam.None && other.Team != NeonTeam.None) return Team != other.Team;
        // Fallback for test scenes with no TeamManager: different owner = enemy
        return other.OwnerClientId != OwnerClientId;
    }

    /// <summary>True for yourself and for living heroes on your team.</summary>
    public bool IsAlly(BaseHero other)
    {
        if (other == null) return false;
        if (other == this) return true;
        if (other.IsDead) return false;
        if (Team != NeonTeam.None && other.Team != NeonTeam.None) return Team == other.Team;
        return other.OwnerClientId == OwnerClientId;
    }

    /// <summary>Server only — set by TeamManager when teams are assigned or a bot is spawned.</summary>
    public void ServerSetTeam(NeonTeam team)
    {
        if (IsServer) teamId.Value = (int)team;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DAMAGE
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Hero-to-hero damage. Server only. Use this from ability code.</summary>
    public void TakeDamageFrom(BaseHero source, float amount, DamageType type = DamageType.Physical)
    {
        if (source != null && !source.IsEnemy(this)) return;   // no friendly fire
        ApplyDamage(amount, source, type);
    }

    /// <summary>Environmental / structure / minion damage with no hero attacker. Server only.</summary>
    public void ApplyDamage(float amount) => ApplyDamage(amount, null, DamageType.Physical);

    /// <summary>Core damage pipeline. Server only.</summary>
    public virtual void ApplyDamage(float amount, BaseHero source, DamageType type = DamageType.Physical)
    {
        if (!IsServer || IsDead || amount <= 0f) return;

        if (type != DamageType.True)
        {
            if (corruptionSystem != null) amount *= corruptionSystem.GetIncomingDamageMultiplier();
            if (corruptionSystem != null) amount *= 1f - corruptionSystem.GetCurrentStageData().damageReductionBonus;
        }
        if (source != null && source.corruptionSystem != null) amount *= source.corruptionSystem.GetDamageMultiplier();
        if (source != null) amount *= 1f + (source.baseAttackDamage + source.bonusAbilityPower) / 300f;
        bool basic = DamageNumbers.BasicAttack;
        if (source != null && !basic) amount *= (1f + source.abilityDamageBonus) * source.RankDamageMultiplier;   // items + ability rank
        if (source != null && basic && evasion > 0f && UnityEngine.Random.value < Mathf.Min(evasion, 0.4f)) return; // EVADED
        float pen = source != null ? Mathf.Clamp(source.armorPen, 0f, 0.6f) : 0f;
        if (type == DamageType.Physical) amount *= 100f / (100f + Mathf.Max(0f, (armor + BuffStat(BuffType.ArmorBonus) * 100f) * (1f - pen)));
        if (type == DamageType.Magic)    amount *= 100f / (100f + Mathf.Max(0f, magicResist + BuffStat(BuffType.MagicResistBonus) * 100f));

        if (recalling.Value) ServerCancelRecall();   // any hit breaks a recall

        // DEFLECT item: soak most of one enemy hero hit, then recharge
        if (deflectStacks > 0 && source != null && Time.time >= deflectReadyAt)
        {
            amount *= 1f - DeflectBlock;
            deflectReadyAt = Time.time + DeflectCooldown;
        }

        // Hero-specific interception: shields, dodges, deflection, cheat-death
        amount = ModifyIncomingDamage(amount, source, type);
        if (amount <= 0f) return;

        if (source != null)
        {
            lastAttacker   = source;
            lastAttackTime = Time.time;
            recentAttackers[source] = Time.time;
        }

        float hpBefore = currentHP.Value;
        currentHP.Value = Mathf.Max(0f, currentHP.Value - amount);
        DamageNumbers.Report(this, transform.position, amount, source, type);
        StrikeDose.Dealt(source, hpBefore - currentHP.Value, type);     // STRIKE lifesteal
        OnDamaged(amount, source);
        ServerDamaged?.Invoke(amount, source);

        if (currentHP.Value <= 0f) Die();
    }

    /// <summary>Kept for older scripts and clients. Prefer TakeDamageFrom on the server.</summary>
    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float amount) => ApplyDamage(amount, null, DamageType.Physical);

    /// <summary>
    /// Override to intercept damage before it lands: shields absorb, dodges return 0,
    /// deflection scales it down. Return the damage that should actually hit HP.
    /// </summary>
    protected virtual float ModifyIncomingDamage(float amount, BaseHero source, DamageType type) => amount;

    /// <summary>Hook for heroes that react to being hit (Baddie Bratty's grief, shields, etc).</summary>
    protected virtual void OnDamaged(float amount, BaseHero source) { }

    // ─────────────────────────────────────────────────────────────────────────
    //  HEALING / MANA
    // ─────────────────────────────────────────────────────────────────────────

    public void Heal(float amount)
    {
        if (!IsServer || IsDead || amount <= 0f) return;
        float mult = buffManager != null ? buffManager.GetHealingMultiplier() : 1f;
        float before = currentHP.Value;
        currentHP.Value = Mathf.Min(currentHP.Value + amount * mult, maxHP.Value);
        DamageNumbers.ReportHeal(this, currentHP.Value - before);
    }

    public void RestoreMana(float amount)
    {
        if (!IsServer || amount <= 0f) return;
        currentMP.Value = Mathf.Min(currentMP.Value + amount, maxMP.Value);
    }

    /// <summary>Server: checks mana and spends it. Returns false if there is not enough.</summary>
    public bool TrySpendMana(float cost)
    {
        if (!IsServer || currentMP.Value < cost) return false;
        currentMP.Value -= cost;
        return true;
    }

    /// <summary>Scaled frame time for cooldown timers — cooldown reduction makes timers tick faster (capped at 40%).</summary>
    public float CooldownDelta => strikeDose != null && strikeDose.NoCooldowns
        ? Time.deltaTime * 400f                                                     // STRIKE Echo Chamber: no cooldowns
        : Time.deltaTime / Mathf.Max(0.6f, 1f - BuffStat(BuffType.CooldownReduction));

    /// <summary>Server: STRIKE doses running on this hero (null until they take one).</summary>
    [System.NonSerialized] public StrikeDose strikeDose;

    private float BuffStat(BuffType t) => buffManager != null ? buffManager.GetTotal(t) : 0f;

    /// <summary>Outgoing multiplier from buffs (Cathedral Empowerment, Lullaby, etc). Corruption is applied in the damage pipeline.</summary>
    protected float GetDamageMultiplier() => buffManager != null ? buffManager.GetDamageMultiplier() : 1f;

    /// <summary>Damage multiplier from buffs + corruption, for heroes that scale their own numbers.</summary>
    public float OutgoingDamageMultiplier => buffManager != null ? buffManager.GetDamageMultiplier() : 1f;

    // ─────────────────────────────────────────────────────────────────────────
    //  ABILITIES
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Override in every hero. Runs on the SERVER (called from CastAbilityServerRpc
    /// or directly on host/server). slot: 0=Q 1=W 2=E 3=R.
    /// </summary>
    public virtual void CastAbility(int slot, Vector3 targetPosition) { }

    /// <summary>Owner → server. The only RPC an ability button press needs.</summary>
    [ServerRpc]
    public void CastAbilityServerRpc(int slot, Vector3 targetPosition) => ServerCast(slot, targetPosition);

    /// <summary>
    /// Server-side cast with every rule applied (dead, crowd control, range clamp).
    /// Players (via RPC or as host) and bots all come through here, so nobody skips the checks.
    /// </summary>
    public void ServerCast(int slot, Vector3 targetPosition)
    {
        if (!IsServer || IsDead || slot < 0 || slot > 3) return;
        if (statusEffects != null && !statusEffects.CanCastAbilities()) return;
        if (isBot && AbilityRank(slot) == 0) ServerAutoRank();
        if (AbilityRank(slot) == 0) return;                 // not learned yet
        lastCastSlot = slot; lastCastTime = Time.time;
        ServerCancelRecall();
        try { ServerCasting?.Invoke(slot); } catch (Exception e) { Debug.LogException(e); }

        // Anti-cheat: clamp the target to a sane distance from the caster
        Vector3 offset = targetPosition - transform.position;
        if (offset.magnitude > 30f) targetPosition = transform.position + offset.normalized * 30f;

        float before = GetCooldownRatio(slot);
        CastAbility(slot, targetPosition);
        float after = GetCooldownRatio(slot);
        // Heroes report cooldowns; a cooldown that just started means the cast went off
        if ((before < 0.05f && after > 0.05f) || (!ReportsCooldowns() && before == 0f && after == 0f))
            CastVisualClientRpc(slot, targetPosition);
    }

    /// <summary>Fires on every client when this hero attacks or casts, for animation and effects.</summary>
    public event System.Action<int, Vector3> VisualAction;   // slot -1 = basic attack

    [ClientRpc] private void CastVisualClientRpc(int slot, Vector3 target) => VisualAction?.Invoke(slot, target);

    /// <summary>Remaining cooldown fraction 0..1 for the HUD. Heroes override to expose their timers.</summary>
    public virtual float GetCooldownRatio(int slot) => 0f;

    /// <summary>Seconds left on a cooldown (0 = ready). Heroes override with their own timers.</summary>
    public virtual float GetCooldownSeconds(int slot) => 0f;

    /// <summary>Mana each ability costs (0 = free). Shown on the HUD buttons. Override per hero.</summary>
    public virtual float GetManaCost(int slot) => 0f;

    /// <summary>HUD reads these: live on the host, server-synced on a client.</summary>
    public float HudCooldownRatio(int slot)   => IsServer ? GetCooldownRatio(slot)   : Slot(syncedCooldownRatio.Value, slot);
    public float HudCooldownSeconds(int slot) => IsServer ? GetCooldownSeconds(slot) : Slot(syncedCooldownSeconds.Value, slot);
    static float Slot(Vector4 v, int i) => i == 0 ? v.x : i == 1 ? v.y : i == 2 ? v.z : v.w;

    /// <summary>Server: send this hero's cooldowns to clients ~10 times a second (players only; bots have no HUD).</summary>
    void SyncCooldowns(float dt)
    {
        if (isBot) return;
        cooldownSyncTimer -= dt;
        if (cooldownSyncTimer > 0f) return;
        cooldownSyncTimer = 0.1f;
        var r = new Vector4(GetCooldownRatio(0), GetCooldownRatio(1), GetCooldownRatio(2), GetCooldownRatio(3));
        var sec = new Vector4(GetCooldownSeconds(0), GetCooldownSeconds(1), GetCooldownSeconds(2), GetCooldownSeconds(3));
        if ((r - syncedCooldownRatio.Value).sqrMagnitude > 0.00001f) syncedCooldownRatio.Value = r;
        if ((sec - syncedCooldownSeconds.Value).sqrMagnitude > 0.0001f) syncedCooldownSeconds.Value = sec;
    }

    /// <summary>The enemy hero that hit this one in the last 2 seconds (towers use it to defend their team).</summary>
    public BaseHero RecentHeroAttacker => lastAttacker != null && Time.time - lastAttackTime <= 2f && !lastAttacker.IsDead ? lastAttacker : null;

    // Heroes whose script reports cooldowns only show the cast effect when a cooldown actually started
    static readonly System.Collections.Generic.Dictionary<Type, bool> reportsCooldowns = new System.Collections.Generic.Dictionary<Type, bool>();
    bool ReportsCooldowns()
    {
        var t = GetType();
        if (!reportsCooldowns.TryGetValue(t, out bool r))
        {
            var m = t.GetMethod(nameof(GetCooldownRatio), new[] { typeof(int) });
            r = m != null && m.DeclaringType != typeof(BaseHero);
            reportsCooldowns[t] = r;
        }
        return r;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  MOVEMENT (server-authoritative)
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Owner sends joystick input ~20 times a second. Server moves the hero.</summary>
    [ServerRpc(Delivery = RpcDelivery.Unreliable)]
    public void SubmitMoveInputServerRpc(Vector2 input)
    {
        serverMoveInput = input.sqrMagnitude > 1f ? input.normalized : input;
    }

    /// <summary>Host/server player sets input directly without an RPC.</summary>
    public void SetMoveInputLocal(Vector2 input)
    {
        if (IsServer) serverMoveInput = input.sqrMagnitude > 1f ? input.normalized : input;
    }

    private void ApplyServerMovement(float dt)
    {
        if (controller == null) return;

        float statusMult = statusEffects != null ? statusEffects.GetMoveSpeedMultiplier() : 1f;
        float buffMult   = buffManager   != null ? buffManager.GetMoveSpeedMultiplier()   : 1f;

        Vector3 dir;
        if (statusEffects != null && statusEffects.isCharmed.Value)
            dir = statusEffects.GetCharmMoveDirection();
        else
            dir = new Vector3(serverMoveInput.x, 0f, serverMoveInput.y);

        Vector3 motion = Vector3.zero;
        if (statusMult > 0f && dir.sqrMagnitude > 0.01f)
        {
            motion = dir.normalized * ChampionMoveSpeed * statusMult * Mathf.Max(0.1f, buffMult) * dt;
            transform.forward = dir.normalized;
        }
        // On the floor, hold the feet down a little more than the slope drops: walking down the plaza steps (a
        // smooth hidden ramp) then stays glued to it instead of stepping off the slope and dropping back every
        // frame, which read as hopping down the stairs. The controller climbs and slides sideways in a separate
        // pass from this downward push, so it costs no speed going up.
        if (controller.isGrounded) motion.y -= Mathf.Max(0.02f, new Vector2(motion.x, motion.z).magnitude * 1.2f);
        else motion += Vector3.down * 9.8f * dt;
        controller.Move(motion);
    }

    /// <summary>Instantly moves the hero. Server only. Safe with CharacterController and NetworkTransform.</summary>
    public void TeleportTo(Vector3 position)
    {
        if (!IsServer) return;
        // Land on the floor that's actually there: the Architecture plateau stands 1.2 m above the lanes, and a
        // blink onto it at lane height would otherwise put the hero inside it (or under its top).
        if (UnityEngine.AI.NavMesh.SamplePosition(position, out var floorHit, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
        {
            Vector2 off = new Vector2(floorHit.position.x - position.x, floorHit.position.z - position.z);
            float standY = floorHit.position.y + (controller != null ? controller.height * 0.5f - controller.center.y : 1f);
            if (off.sqrMagnitude < 0.6f * 0.6f && Mathf.Abs(standY - position.y) > 0.25f) position.y = standY;
        }
        if (controller != null) controller.enabled = false;
        var nt = GetComponent<Unity.Netcode.Components.NetworkTransform>();
        if (nt != null) nt.Teleport(position, transform.rotation, transform.localScale);
        else transform.position = position;
        if (controller != null) controller.enabled = true;
    }

    /// <summary>Server: pushes this hero by an offset (knockback / pull) respecting walls.</summary>
    public void Displace(Vector3 offset)
    {
        if (!IsServer || controller == null) return;
        if (strikeDose != null && strikeDose.CCImmune) return;          // STRIKE Blackout: nothing moves you
        controller.Move(offset);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  LEVELING
    // ─────────────────────────────────────────────────────────────────────────

    public float XpToNextLevel => baseXpToLevel + (level.Value - 1) * 100f;

    /// <summary>Server: grant experience (minions, camps, takedowns, objectives).</summary>
    public void AddXP(float amount)
    {
        if (!IsServer || amount <= 0f || level.Value >= MaxLevel) return;
        xp.Value += amount;
        while (level.Value < MaxLevel && xp.Value >= XpToNextLevel)
        {
            xp.Value -= XpToNextLevel;
            level.Value++;
            skillPoints.Value++;
            if (isBot) ServerAutoRank();
            OnLevelUp();
            LevelUpClientRpc(level.Value);
        }
    }

    /// <summary>Server: stat growth. Heroes override to scale their own numbers, and call base.</summary>
    protected virtual void OnLevelUp()
    {
        maxHP.Value     += hpPerLevel;
        currentHP.Value  = Mathf.Min(currentHP.Value + hpPerLevel, maxHP.Value);
        maxMP.Value     += mpPerLevel;
        currentMP.Value  = Mathf.Min(currentMP.Value + mpPerLevel, maxMP.Value);
    }

    /// <summary>Every client: this hero just levelled up (effects).</summary>
    public event System.Action<int> LeveledUp;

    [ClientRpc]
    private void LevelUpClientRpc(int newLevel)
    {
        if (IsOwner) HUDManager.PostToast($"LEVEL {newLevel}");
        LeveledUp?.Invoke(newLevel);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DEATH
    // ─────────────────────────────────────────────────────────────────────────

    protected virtual void Die()
    {
        if (!IsServer) return;
        ServerCancelRecall();

        BaseHero killer = (lastAttacker != null && Time.time - lastAttackTime <= assistWindow) ? lastAttacker : null;

        if (killer != null)
        {
            killer.GetComponent<NeonCurrency>().Real()?.OnPlayerKill();
            killer.AddXP(120f + level.Value * 20f);
            foreach (var kv in new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<BaseHero, float>>(recentAttackers))
            {
                if (kv.Key == null || kv.Key == killer) continue;
                if (Time.time - kv.Value <= assistWindow)
                {
                    kv.Key.GetComponent<NeonCurrency>().Real()?.OnPlayerAssist();
                    kv.Key.AddXP(60f + level.Value * 10f);
                }
            }
        }
        recentAttackers.Clear();
        serverMoveInput = Vector2.zero;
        attackHeld = false;

        ServerDied?.Invoke(killer);
        KillFeedClientRpc(heroDisplayName, killer != null ? killer.heroDisplayName : "The Strip");

        respawnSystem?.TriggerDeath();
    }

    [ClientRpc]
    private void KillFeedClientRpc(string victim, string killer)
    {
        HUDManager.PostKillFeed(killer, victim);
    }

    /// <summary>Server: full reset after respawn.</summary>
    public virtual void OnRespawned()
    {
        if (!IsServer) return;
        currentHP.Value = maxHP.Value;
        currentMP.Value = maxMP.Value;
        lastAttacker = null;
        statusEffects?.Cleanse();
    }
}
