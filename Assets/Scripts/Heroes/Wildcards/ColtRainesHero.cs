// Assets/Scripts/Heroes/Wildcards/ColtRainesHero.cs
// Neon Strike — COLT RAINES ("The Last Order Standing")
// Lane:    WILDCARDS  (provisional — his faction is THE REMNANT; may move to a
//          dedicated Remnant lane in a later season)
// Role:    Field Commander — Marksman / Support-Tank hybrid (physical, ranged)
// Faction: THE REMNANT
//
// FUTURE-RELEASE HERO. Not part of the Season 1 playable roster (see
// hero_art_manifest.json → _futureHeroes). The kit is implemented and ready;
// wire a prefab into NeonNetworkManager.heroPrefabs when his model ships.
//
// A career field commander from the last unbroken squad. He doesn't out-gun
// the corruption — he out-*holds* it. The fewer of his people are left
// standing, the harder he fights. That's not bravery. That's arithmetic.
//
// NOTE ON DEFENSIVE BUFFS: the +armor / damage-reduction values in this kit use
// the shared BuffType.ArmorBonus channel with the roster's fractional-DR
// convention (0.20 == 20% reduction). As of this writing BaseHero mitigation
// does not yet read that channel — a latent gap affecting every hero that grants
// armor/shield buffs — so these land as designed only once GetArmorBonus() is
// wired into mitigation. Colt's offensive scaling (DamageBonus via
// GetDamageMultiplier) is fully live today.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — FIELD PROMOTION
//   Leadership aura (900 units). Allied heroes gain +8% attack damage and
//   +6 armor while in range. Colt gains +4 flat AD for every allied hero
//   currently in the aura (he fights better with a squad at his back).
//   REMNANT: whenever a nearby ally *dies*, Colt gains a stack of Resolve
//   (+5% damage, 8s, max 5). The last order standing hits the hardest.
//
// [Q] TACTICAL ADVANCE — Rally Dash, 12s CD, 450 dash / 500 rally radius
//   Colt repositions toward the target point and calls an advance. He and
//   allies within 500 units gain +25% move speed (2.5s) and +25% armor
//   (2s). Engage, peel, or cover a retreat.
//
// [W] SUPPRESSING FIRE — Cone, 9s CD, 600 range / 60°
//   Sustained fire in a cone. Enemies take 70 + 70% AD physical damage and
//   are slowed 35% for 2s (suppressed). Hits everything in the arc.
//
// [E] DEAD RECKONING — Marked Shot, 14s CD, 700 range
//   A called shot to the first enemy struck: 90 + 90% AD physical damage and
//   -15% (the target is ranged in — everyone hits it harder) for 4s.
//
// [R] LAST MAN — Rally Ultimate, 100s CD, 900 radius, 8s
//   Colt and allied heroes in range gain +15% attack damage and +10% damage
//   reduction, PLUS +5% of each per allied hero (incl. Colt) currently below
//   40% HP or dead — desperation bonus capped at +30% (so up to +45% damage /
//   +40% reduction). Also grants +20% move speed to shake slows. The more
//   desperate the field, the stronger the order to hold.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public class ColtRainesHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Colt Raines — Base Stats")]
    public float coreAD = 68f;   // AD before Field Promotion rally bonus / items

    // ──  Passive — Field Promotion ─────────────────────────────────────────────
    [Header("Passive — Field Promotion")]
    public float auraRadius        = 9f;     // 900 units
    public float allyADBonusPct     = 0.08f; // +8% AD to allies in aura
    public float allyArmorBonus     = 0.06f; // +6% damage reduction to allies in aura
                                             // (ArmorBonus channel — fractional DR
                                             //  convention, matching the roster)
    public float rallyADPerAlly      = 4f;   // +4 flat AD to Colt per ally in aura
    public float resolveDamagePerStack = 0.05f; // +5% dmg per Remnant stack
    public int   resolveMaxStacks    = 5;
    public float resolveDuration     = 8f;
    private const float AuraTickInterval = 0.5f;
    private float auraTickTimer;
    private int   resolveStacks;
    private float resolveTimer;
    // tracks nearby allies' alive state to detect deaths (for Remnant stacks)
    private readonly Dictionary<ulong, bool> _allyAlive = new Dictionary<ulong, bool>();

    // ──  Q — Tactical Advance ──────────────────────────────────────────────────
    [Header("Q — Tactical Advance")]
    public float qDashDistance   = 4.5f;   // 450 units
    public float qRallyRadius    = 5f;     // 500 units
    public float qMoveSpeedBonus = 0.25f;
    public float qMoveSpeedDur   = 2.5f;
    public float qArmorBonus     = 0.20f;  // +20% damage reduction (fractional DR)
    public float qArmorDur       = 2f;
    public float qCooldown       = 12f;
    public float qManaCost       = 55f;

    // ──  W — Suppressing Fire ──────────────────────────────────────────────────
    [Header("W — Suppressing Fire")]
    public float wBaseDamage   = 70f;
    public float wADScaling    = 0.70f;
    public float wRange        = 6f;     // 600 units
    public float wConeDegrees  = 60f;
    public float wSlowAmount   = 0.35f;
    public float wSlowDuration = 2f;
    public float wCooldown     = 9f;
    public float wManaCost     = 60f;

    // ──  E — Dead Reckoning ────────────────────────────────────────────────────
    [Header("E — Dead Reckoning")]
    public float eBaseDamage    = 90f;
    public float eADScaling     = 0.90f;
    public float eRange         = 7f;    // 700 units
    public float eArmorShredPct = 0.15f; // -15% (negative DR — target takes more)
    public float eArmorShredDur = 4f;
    public float eCooldown      = 14f;
    public float eManaCost      = 65f;

    // ──  R — Last Man ──────────────────────────────────────────────────────────
    [Header("R — Last Man")]
    public float rRadius            = 9f;    // 900 units
    public float rDuration          = 8f;
    public float rBaseDamageBonus   = 0.15f; // +15% AD (base)
    public float rBaseDamageReduce  = 0.10f; // +10% damage reduction (base)
    public float rBonusPerLowAlly   = 0.05f; // +5% each per low/dead ally
    public float rBonusCap          = 0.30f; // desperation bonus capped at +30%
                                             // → dmg max +45%, DR max +40%
    public float rLowHPThreshold    = 0.40f;
    public float rMoveSpeedBonus    = 0.20f;
    public float rCooldown          = 100f;
    public float rManaCost          = 100f;

    // ──  State ─────────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        baseAttackDamage = coreAD;
        moveSpeed   = 5.2f;
        attackRange = 5.5f;   // rifle — ranged
        armor       = 28f;
        magicResist = 24f;
        if (IsServer)
        {
            maxHP.Value     = 1080f;
            currentHP.Value = 1080f;
            maxMP.Value     = 400f;
            currentMP.Value = 400f;
        }
    }

    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickResolve();
        TickFieldPromotion();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PASSIVE — FIELD PROMOTION (aura + Remnant death tracking)
    // ─────────────────────────────────────────────────────────────────────────
    private void TickFieldPromotion()
    {
        auraTickTimer -= Time.deltaTime;
        if (auraTickTimer > 0f) return;
        auraTickTimer = AuraTickInterval;

        int alliesInAura = 0;
        var seenThisTick = new HashSet<ulong>();
        Collider[] hits = Physics.OverlapSphere(transform.position, auraRadius);
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null || h == this || !IsAlly(h)) continue;

            seenThisTick.Add(h.OwnerClientId);
            // Detect alive -> dead transition for a nearby ally => Remnant stack.
            bool wasAlive = !_allyAlive.TryGetValue(h.OwnerClientId, out bool prev) || prev;
            bool isAlive  = h.IsAlive;
            if (wasAlive && !isAlive) AddResolveStack();
            _allyAlive[h.OwnerClientId] = isAlive;

            if (!isAlive) continue;
            alliesInAura++;
            // Refreshing short buffs so they fall off when the ally leaves the aura.
            h.buffManager?.AddBuff("Colt_FieldPromo_AD", BuffType.DamageBonus,
                                    allyADBonusPct, AuraTickInterval + 0.15f);
            h.buffManager?.AddBuff("Colt_FieldPromo_Armor", BuffType.ArmorBonus,
                                    allyArmorBonus, AuraTickInterval + 0.15f);
        }

        // Rally: Colt's flat AD scales with the squad currently at his back.
        baseAttackDamage = coreAD + alliesInAura * rallyADPerAlly;
    }

    private void AddResolveStack()
    {
        resolveStacks = Mathf.Min(resolveStacks + 1, resolveMaxStacks);
        resolveTimer  = resolveDuration;
        ApplyResolveBuff();
        ResolveStackClientRpc(resolveStacks);
    }

    private void ApplyResolveBuff()
    {
        // Remnant resolve = flat % outgoing damage while the timer runs.
        buffManager?.AddBuff("Colt_Resolve", BuffType.DamageBonus,
                              resolveStacks * resolveDamagePerStack, resolveDuration);
    }

    private void TickResolve()
    {
        if (resolveStacks <= 0) return;
        resolveTimer -= Time.deltaTime;
        if (resolveTimer <= 0f)
        {
            resolveStacks = 0;
            buffManager?.RemoveBuff("Colt_Resolve");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ABILITY DISPATCH
    // ─────────────────────────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPosition)
    {
        switch (slot)
        {
            case 0: CastQServerRpc(targetPosition); break;
            case 1: CastWServerRpc(targetPosition); break;
            case 2: CastEServerRpc(targetPosition); break;
            case 3: CastRServerRpc();               break;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Q — TACTICAL ADVANCE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < qManaCost) return;
        qTimer          = qCooldown;
        currentMP.Value -= qManaCost;

        // Reposition toward the target point, capped at the dash distance.
        Vector3 flatTo = targetPos - transform.position; flatTo.y = 0f;
        Vector3 dir    = flatTo.sqrMagnitude > 0.01f ? flatTo.normalized : transform.forward;
        float   dist   = Mathf.Min(qDashDistance, flatTo.magnitude);
        transform.position += dir * dist;

        // Rally self + nearby allies.
        Collider[] hits = Physics.OverlapSphere(transform.position, qRallyRadius);
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null || (!IsAlly(h) && h != this) || !h.IsAlive) continue;
            h.buffManager?.AddBuff("Colt_Advance_Speed", BuffType.MoveSpeedBonus,
                                    qMoveSpeedBonus, qMoveSpeedDur);
            h.buffManager?.AddBuff("Colt_Advance_Armor", BuffType.ArmorBonus,
                                    qArmorBonus, qArmorDur);
        }
        TacticalAdvanceClientRpc(transform.position);
    }
    [ClientRpc] private void TacticalAdvanceClientRpc(Vector3 pos) { /* dash trail + rally flare */ }

    // ─────────────────────────────────────────────────────────────────────────
    //  W — SUPPRESSING FIRE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < wManaCost) return;
        wTimer          = wCooldown;
        currentMP.Value -= wManaCost;

        Vector3 flat = targetPos - transform.position; flat.y = 0f;
        Vector3 dir  = flat.sqrMagnitude > 0.01f ? flat.normalized : transform.forward;
        float   halfCone = wConeDegrees * 0.5f;
        float   damage   = (wBaseDamage + EffectiveAD * wADScaling) * GetDamageMultiplier();

        Collider[] hits = Physics.OverlapSphere(transform.position, wRange);
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null || !IsEnemy(h) || !h.IsAlive) continue;
            Vector3 toTarget = h.transform.position - transform.position; toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f) continue;
            if (Vector3.Angle(dir, toTarget) > halfCone) continue;

            h.TakeDamageServerRpc(damage, DamageType.Physical);
            h.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Slow, wSlowDuration, wSlowAmount, OwnerClientId);
        }
        SuppressingFireClientRpc(dir);
    }
    [ClientRpc] private void SuppressingFireClientRpc(Vector3 dir) { /* muzzle cone + tracer VFX */ }

    // ─────────────────────────────────────────────────────────────────────────
    //  E — DEAD RECKONING
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        if (eTimer > 0f || currentMP.Value < eManaCost) return;
        eTimer          = eCooldown;
        currentMP.Value -= eManaCost;

        BaseHero target = FindClosestEnemy(targetPos, 2.5f) ?? FindClosestEnemy(targetPos, eRange);
        if (target == null) { EmptyShotClientRpc(targetPos); return; }

        float damage = (eBaseDamage + EffectiveAD * eADScaling) * GetDamageMultiplier();
        target.TakeDamageServerRpc(damage, DamageType.Physical);
        // Range it in — negative armor makes ALL incoming damage land harder.
        target.buffManager?.AddBuff("Colt_DeadReckoning_Shred", BuffType.ArmorBonus,
                                     -eArmorShredPct, eArmorShredDur);
        DeadReckoningClientRpc(
            target.gameObject.GetComponent<NetworkObject>().NetworkObjectId);
    }
    [ClientRpc] private void EmptyShotClientRpc(Vector3 pos) { /* dust puff — missed */ }
    [ClientRpc] private void DeadReckoningClientRpc(ulong targetNetId) { /* called-shot mark VFX */ }

    // ─────────────────────────────────────────────────────────────────────────
    //  R — LAST MAN
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        if (rTimer > 0f || currentMP.Value < rManaCost) return;
        rTimer          = rCooldown;
        currentMP.Value -= rManaCost;

        // Gather the allied squad (incl. Colt) once, then measure desperation.
        var squad = new List<BaseHero>();
        Collider[] hits = Physics.OverlapSphere(transform.position, rRadius);
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null || (!IsAlly(h) && h != this)) continue;
            squad.Add(h);
        }

        int desperate = 0;
        foreach (var h in squad)
            if (!h.IsAlive || h.currentHP.Value <= h.maxHP.Value * rLowHPThreshold)
                desperate++;

        float bonus = Mathf.Min(rBonusCap, desperate * rBonusPerLowAlly);
        float dmgBonus    = rBaseDamageBonus  + bonus;
        float dmgReduce   = rBaseDamageReduce + bonus;

        foreach (var h in squad)
        {
            if (!h.IsAlive) continue;
            h.buffManager?.AddBuff("Colt_LastMan_Dmg",    BuffType.DamageBonus,   dmgBonus,   rDuration);
            // Damage reduction modeled as a bonus-armor shield channel.
            h.buffManager?.AddBuff("Colt_LastMan_Reduce", BuffType.ArmorBonus,    dmgReduce,  rDuration);
            h.buffManager?.AddBuff("Colt_LastMan_Speed",  BuffType.MoveSpeedBonus, rMoveSpeedBonus, rDuration);
        }
        LastManClientRpc(desperate);
    }
    [ClientRpc] private void LastManClientRpc(int desperate) { /* rally banner + shout; intensity scales with desperate */ }

    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP — AD scales with level
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        coreAD = 68f + level.Value * 4f;
        // baseAttackDamage is recomputed from coreAD every Field Promotion tick.
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private BaseHero FindClosestEnemy(Vector3 pos, float range)
    {
        Collider[] hits    = Physics.OverlapSphere(pos, range);
        BaseHero   closest = null;
        float      minDist = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h != null && IsEnemy(h) && h.IsAlive)
            {
                float d = Vector3.Distance(pos, col.transform.position);
                if (d < minDist) { minDist = d; closest = h; }
            }
        }
        return closest;
    }

    private void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }

    // HUD accessors (BaseHero.GetCooldownRatio picks these up via reflection)
    public float GetQCooldownRatio() => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio() => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio() => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio() => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public int   GetResolveStacks()  => resolveStacks;
}
