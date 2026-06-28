// Assets/Scripts/Heroes/CutieMenaces/PocketsHero.cs
// Neon Strike — POCKETS ("The Gremlin of Grid 9")
// Lane:    CUTIE MENACES
// Role:    Assassin / Trapper
// Age:     17
// Faction: THE LOST
// Stage:   1 — Glowing fingertips. She finds this extremely useful.
//
// Her older brother went Cathedral three weeks ago and she is
// absolutely going to get him back and she has absolutely no plan.
// She is six blocks from FATHER at any given time and neither of
// them knows what the other is looking for.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — STICKY FINGERS
//   Entering stealth or brush: auto-lifts consumable from nearest enemy
//   within 400 range. 18s cooldown. Goes into WindbreakerInventory.
//   Enemy notified something was taken. Not what.
//   FATHER CONNECTION: If Little Dove, Rex, or Nine on team →  +10% move speed.
//
// [Q] GADGET TOSS — Skillshot, 7s CD, 650 range
//   Bouncing gadget. Detonates on second contact.
//   70 (+60% AP) magic damage + 30% slow 1.5s.
//   Bounced off wall first: +40% damage.
//
// [W] TRIPWIRE — Trap, 14s CD, 500 placement
//   Invisible wire between two anchor points (300 units apart, max).
//   First enemy to cross: rooted 1.2s + 50 (+40% AP) magic damage.
//   Max 4 active. Persist 90s.
//   Dashing through own tripwire (E) resets E cooldown immediately.
//
// [E] GHOST RUN — Dash/Stealth, 16s CD, 450 range
//   Dashes and enters stealth 2.5s. +25% move speed in stealth.
//   Attack or ability breaks stealth.
//   Triggers STICKY FINGERS attempt on stealth entry.
//   Dashing through own tripwire: E cooldown resets.
//
// [R] WINDBREAKER BOMB — Deploy, 110s CD, 700 range
//   Throws BunBun at target. Lands, detonates 1.5s later.
//   250 (+80% AP) magic damage in large AOE.
//   Neon-slick zone: 50% slow for 4s.
//   Direct BunBun hit: stun 1s before explosion.
//   Stolen items detonate with BunBun — bonus effects per item type.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
[RequireComponent(typeof(WindbreakerInventory))]
public class PocketsHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Pockets — Base Stats")]
    public float pocketsAP = 60f;
    // ──  Q — Gadget Toss ───────────────────────────────────────────────────────
    [Header("Q — Gadget Toss")]
    public float gadgetBaseDamage   = 70f;
    public float gadgetAPScaling    = 0.60f;
    public float gadgetBounceBonus  = 0.40f;  // +40% if wall-bounced first
    public float gadgetSlowAmount   = 0.30f;
    public float gadgetSlowDuration = 1.5f;
    public float gadgetRange        = 6.5f;
    public float gadgetSpeed        = 12f;
    public float qCooldown          = 7f;
    // ──  W — Tripwire ──────────────────────────────────────────────────────────
    [Header("W — Tripwire")]
    public float tripwireDamage     = 50f;
    public float tripwireAPScaling  = 0.40f;
    public float tripwireRootDur    = 1.2f;
    public float tripwirePersist    = 90f;
    public int   maxTripwires       = 4;
    public float tripwireWidth      = 0.3f;   // collision width
    public float wCooldown          = 14f;
    // ──  E — Ghost Run ─────────────────────────────────────────────────────────
    [Header("E — Ghost Run")]
    public float ghostRunRange      = 4.5f;
    public float ghostRunSpeed      = 16f;
    public float stealthDuration    = 2.5f;
    public float stealthSpeedBonus  = 0.25f;
    public float eCooldown          = 16f;
    // ──  R — Windbreaker Bomb ──────────────────────────────────────────────────
    [Header("R — Windbreaker Bomb")]
    public float bunbunDamage       = 250f;
    public float bunbunAPScaling    = 0.80f;
    public float bunbunRadius       = 5f;
    public float bunbunDirectRadius = 1.2f;   // direct hit detection
    public float bunbunSlowAmount   = 0.50f;
    public float bunbunSlowDuration = 4f;
    public float bunbunStunDuration = 1f;
    public float bunbunFuseTime     = 1.5f;
    public float rCooldown          = 110f;
    // ──  Cooldown timers ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Stealth state ─────────────────────────────────────────────────────────
    public NetworkVariable<bool> isInStealth = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float stealthTimer;
    // ──  Tripwire tracking ─────────────────────────────────────────────────────
    private List<TripwireData> activeTripwires = new List<TripwireData>();
    // ──  Components ────────────────────────────────────────────────────────────
    private WindbreakerInventory windbreaker;
    // ──  Father connection passive ─────────────────────────────────────────────
    private bool fatherChildOnTeam = false;
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        windbreaker  = GetComponent<WindbreakerInventory>();
        abilityPower = pocketsAP;
        if (IsServer)
        {
            maxHP.Value     = 950f;
            currentHP.Value = 950f;
            maxMP.Value     = 480f;
            currentMP.Value = 480f;
            // Check for Father's children on team (Father connection passive)
            StartCoroutine(CheckFatherConnection());
        }
        moveSpeed   = 6.0f;
        attackRange = 2.5f;
    }
    private IEnumerator CheckFatherConnection()
    {
        yield return new WaitForSeconds(1.5f);
        var allHeroes = FindObjectsOfType<BaseHero>();
        foreach (var hero in allHeroes)
        {
            if (hero == null || !IsAlly(hero)) continue;
            string t = hero.GetType().Name;
            if (t == nameof(LittleDoveHero) ||
                t == nameof(RexHero)         ||
                t == nameof(NineHero))
            {
                fatherChildOnTeam = true;
                moveSpeed         = 6.6f;  // +10% from 6.0
                break;
            }
        }
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickStealth();
        TickTripwires();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  ABILITY DISPATCH
    // ─────────────────────────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPosition)
    {
        switch (slot)
        {
            case 0: CastQServerRpc(targetPosition); break;
            case 1: CastWServerRpc(targetPosition); break;
            case 2: CastEServerRpc(targetPosition); break;
            case 3: CastRServerRpc(targetPosition); break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  Q — GADGET TOSS
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 45f) return;
        qTimer          = qCooldown;
        currentMP.Value -= 45f;
        StartCoroutine(GadgetTossRoutine(targetPos));
    }
    private IEnumerator GadgetTossRoutine(Vector3 targetPos)
    {
        Vector3 dir      = (targetPos - transform.position).normalized;
        dir.y            = 0f;
        Vector3 pos      = transform.position + Vector3.up * 0.5f;
        float   traveled = 0f;
        bool    bounced  = false;
        bool    detonated= false;
        GadgetTossVFXClientRpc(pos, dir);
        while (traveled < gadgetRange && !detonated)
        {
            float step = gadgetSpeed * Time.deltaTime;
            // Wall check — bounce off terrain
            if (Physics.Raycast(pos, dir, out RaycastHit wallHit, step + 0.1f,
                                LayerMask.GetMask("Default", "Terrain")))
            {
                if (!bounced)
                {
                    dir     = Vector3.Reflect(dir, wallHit.normal);
                    dir.y   = 0f;
                    bounced = true;
                    GadgetBounceVFXClientRpc(wallHit.point);
                }
                else
                {
                    // Second wall hit — detonate here
                    DetonateGadget(pos, bounced);
                    detonated = true;
                    break;
                }
            }
            // Enemy check
            Collider[] hits = Physics.OverlapSphere(pos, 0.4f);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy != null && IsEnemy(enemy))
                {
                    DetonateGadget(pos, bounced);
                    detonated = true;
                    break;
                }
            }
            pos      += dir * step;
            traveled += step;
            yield return null;
        }
        if (!detonated)
            DetonateGadget(pos, bounced);
    }
    private void DetonateGadget(Vector3 center, bool walledFirst)
    {
        float dmg = (gadgetBaseDamage + abilityPower * gadgetAPScaling)
                    * GetDamageMultiplier()
                    * (walledFirst ? 1f + gadgetBounceBonus : 1f);
        Collider[] hits = Physics.OverlapSphere(center, 2.5f);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
            enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Slow, gadgetSlowDuration, gadgetSlowAmount, OwnerClientId);
        }
        GadgetDetonateVFXClientRpc(center, walledFirst);
    }
    [ClientRpc] private void GadgetTossVFXClientRpc(Vector3 origin, Vector3 dir)  { }
    [ClientRpc] private void GadgetBounceVFXClientRpc(Vector3 bouncePos)          { }
    [ClientRpc] private void GadgetDetonateVFXClientRpc(Vector3 pos, bool boosted){ }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — TRIPWIRE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 40f) return;
        if (activeTripwires.Count >= maxTripwires)
        {
            // Remove oldest wire to make room
            activeTripwires.RemoveAt(0);
        }
        wTimer          = wCooldown;
        currentMP.Value -= 40f;
        // Anchor point A: Pockets' position
        // Anchor point B: target position (clamped to 3 units max)
        Vector3 anchorA  = transform.position;
        Vector3 dirToB   = (targetPos - anchorA);
        if (dirToB.magnitude > 3f) dirToB = dirToB.normalized * 3f;
        Vector3 anchorB  = anchorA + dirToB;
        var wire = new TripwireData
        {
            anchorA   = anchorA,
            anchorB   = anchorB,
            lifetime  = tripwirePersist,
            active    = true
        };
        activeTripwires.Add(wire);
        TripwireSpawnClientRpc(anchorA, anchorB);
    }
    private void TickTripwires()
    {
        for (int i = activeTripwires.Count - 1; i >= 0; i--)
        {
            var wire = activeTripwires[i];
            if (!wire.active) { activeTripwires.RemoveAt(i); continue; }
            wire.lifetime -= Time.deltaTime;
            if (wire.lifetime <= 0f) { activeTripwires.RemoveAt(i); continue; }
            // Check if any enemy crosses the wire
            Collider[] hits = Physics.OverlapCapsule(wire.anchorA, wire.anchorB, tripwireWidth);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                // Enemy triggered the wire
                float dmg = (tripwireDamage + abilityPower * tripwireAPScaling)
                            * GetDamageMultiplier();
                enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Root, tripwireRootDur, 0f, OwnerClientId);
                TripwireTriggerClientRpc(wire.anchorA, wire.anchorB);
                wire.active = false;
                activeTripwires.RemoveAt(i);
                break;
            }
        }
    }
    /// <summary>
    /// Called by Ghost Run (E) when Pockets dashes through her own tripwire.
    /// Resets E cooldown immediately.
    /// </summary>
    private void CheckTripwirePassthrough(Vector3 dashStart, Vector3 dashEnd)
    {
        foreach (var wire in activeTripwires)
        {
            if (!wire.active) continue;
            // Simple check: did the dash path intersect the wire segment?
            if (LineSegmentsIntersect(dashStart, dashEnd, wire.anchorA, wire.anchorB))
            {
                eTimer = 0f;  // Reset E cooldown
                TripwirePassthroughVFXClientRpc();
                break;
            }
        }
    }
    private bool LineSegmentsIntersect(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4)
    {
        // 2D intersection check (ignore Y)
        Vector2 a = new Vector2(p1.x, p1.z);
        Vector2 b = new Vector2(p2.x, p2.z);
        Vector2 c = new Vector2(p3.x, p3.z);
        Vector2 d = new Vector2(p4.x, p4.z);
        float denom = (b.x - a.x) * (d.y - c.y) - (b.y - a.y) * (d.x - c.x);
        if (Mathf.Abs(denom) < 0.001f) return false;
        float t = ((c.x - a.x) * (d.y - c.y) - (c.y - a.y) * (d.x - c.x)) / denom;
        float u = -((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) / denom;
        return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
    }
    [ClientRpc] private void TripwireSpawnClientRpc(Vector3 a, Vector3 b)      { /* Invisible wire VFX — only 
visible to Pockets' team */ }
    [ClientRpc] private void TripwireTriggerClientRpc(Vector3 a, Vector3 b)    { /* Snap + burst VFX */ }
    [ClientRpc] private void TripwirePassthroughVFXClientRpc()                 { /* E cooldown reset flash on HUD 
*/ }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — GHOST RUN
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        if (eTimer > 0f || currentMP.Value < 55f) return;
        eTimer          = eCooldown;
        currentMP.Value -= 55f;
        StartCoroutine(GhostRunRoutine(targetPos));
    }
    private IEnumerator GhostRunRoutine(Vector3 targetPos)
    {
        Vector3 dir      = (targetPos - transform.position).normalized;
        dir.y            = 0f;
        Vector3 dashStart = transform.position;
        float   elapsed  = 0f;
        float   duration = ghostRunRange / ghostRunSpeed;
        GhostRunVFXClientRpc(true);
        while (elapsed < duration)
        {
            GetComponent<CharacterController>()?.Move(
                dir * ghostRunSpeed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        Vector3 dashEnd = transform.position;
        // Check if we passed through our own tripwire
        CheckTripwirePassthrough(dashStart, dashEnd);
        // Enter stealth
        EnterStealth();
        // Trigger Sticky Fingers attempt
        windbreaker?.TryStealItem();
    }
    private void EnterStealth()
    {
        isInStealth.Value = true;
        stealthTimer      = stealthDuration;
        buffManager?.AddBuff("GhostRun_Speed", BuffType.MoveSpeedBonus,
                              stealthSpeedBonus, stealthDuration);
        StealthVFXClientRpc(true);
    }
    public void BreakStealth()
    {
        if (!isInStealth.Value) return;
        isInStealth.Value = false;
        stealthTimer      = 0f;
        buffManager?.RemoveBuff("GhostRun_Speed");
        StealthVFXClientRpc(false);
    }
    private void TickStealth()
    {
        if (!isInStealth.Value) return;
        stealthTimer -= Time.deltaTime;
        if (stealthTimer <= 0f) BreakStealth();
    }
    [ClientRpc] private void GhostRunVFXClientRpc(bool dashing) { /* Dash trail + fade out */ }
    [ClientRpc] private void StealthVFXClientRpc(bool entering)
    {
        // Entering: Pockets fades out — ally team sees shimmer, enemy sees nothing
        // Exiting: fade back in
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — WINDBREAKER BOMB (BunBun)
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc(Vector3 targetPos)
    {
        if (rTimer > 0f || currentMP.Value < 100f) return;
        rTimer          = rCooldown;
        currentMP.Value -= 100f;
        // Break stealth on R cast
        BreakStealth();
        // Collect stolen item effects BEFORE detonation
        List<WindbreakerItemType> bonusEffects = windbreaker != null
            ? windbreaker.ConsumeAllForDetonation()
            : new List<WindbreakerItemType>();
        StartCoroutine(BunBunRoutine(targetPos, bonusEffects));
    }
    private IEnumerator BunBunRoutine(Vector3 targetPos, List<WindbreakerItemType> bonusEffects)
    {
        BunBunThrowVFXClientRpc(transform.position, targetPos);
        // BunBun travels to target
        float travelTime = 0.4f;
        yield return new WaitForSeconds(travelTime);
        // Check for direct hit (stun before explosion)
        bool directHit = false;
        Collider[] directHits = Physics.OverlapSphere(targetPos, bunbunDirectRadius);
        foreach (var col in directHits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy != null && IsEnemy(enemy))
            {
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun, bunbunStunDuration, 0f, OwnerClientId);
                directHit = true;
            }
        }
        // Wait for fuse
        yield return new WaitForSeconds(bunbunFuseTime);
        // DETONATION
        float dmg = (bunbunDamage + abilityPower * bunbunAPScaling) * GetDamageMultiplier();
        Collider[] hits = Physics.OverlapSphere(targetPos, bunbunRadius);
        foreach (var col in hits)
        {
            BaseHero hero = col.GetComponent<BaseHero>();
            if (hero == null) continue;
            if (IsEnemy(hero))
            {
                hero.TakeDamageServerRpc(dmg, DamageType.Magic);
                // Neon-slick slow zone
                hero.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, bunbunSlowDuration, bunbunSlowAmount, OwnerClientId);
            }
        }
        // Apply stolen item bonus effects
        ApplyWindbreakerBonuses(targetPos, bonusEffects, hits);
        BunBunDetonateClientRpc(targetPos, bonusEffects.Count > 0);
    }
    private void ApplyWindbreakerBonuses(Vector3 center,
                                          List<WindbreakerItemType> effects,
                                          Collider[] nearbyColliders)
    {
        foreach (var effect in effects)
        {
            switch (effect)
            {
                case WindbreakerItemType.Health:
                    // Heal nearby allies
                    foreach (var col in nearbyColliders)
                    {
                        BaseHero ally = col.GetComponent<BaseHero>();
                        if (ally != null && (IsAlly(ally) || ally == this))
                            ally.Heal(150f);
                    }
                    break;
                case WindbreakerItemType.Speed:
                    // Speed boost for allies
                    foreach (var col in nearbyColliders)
                    {
                        BaseHero ally = col.GetComponent<BaseHero>();
                        if (ally != null && (IsAlly(ally) || ally == this))
                            ally.buffManager?.AddBuff("BunBun_Speed",
                                BuffType.MoveSpeedBonus, 0.30f, 3f);
                    }
                    break;
                case WindbreakerItemType.Damage:
                    // Bonus damage already applied — add extra hit to nearby enemies
                    Collider[] extraHits = Physics.OverlapSphere(center, bunbunRadius);
                    foreach (var col in extraHits)
                    {
                        BaseHero enemy = col.GetComponent<BaseHero>();
                        if (enemy != null && IsEnemy(enemy))
                            enemy.TakeDamageServerRpc(100f, DamageType.True);
                    }
                    break;
                case WindbreakerItemType.Mana:
                    // Refund mana to nearby allies
                    foreach (var col in nearbyColliders)
                    {
                        BaseHero ally = col.GetComponent<BaseHero>();
                        if (ally != null && (IsAlly(ally) || ally == this))
                        {
                            ally.currentMP.Value = Mathf.Min(
                                ally.currentMP.Value + 80f, ally.maxMP.Value);
                        }
                    }
                    break;
            }
        }
    }
    [ClientRpc] private void BunBunThrowVFXClientRpc(Vector3 from, Vector3 to) { /* BunBun arc throw */ }
    [ClientRpc] private void BunBunDetonateClientRpc(Vector3 pos, bool hasBonus)
    {
        // Massive neon explosion
        // hasBonus: extra color burst for each stolen item effect
        // The neon-slick zone persists visually for 4s
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        abilityPower = pocketsAP + level.Value * 4f;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // HUD accessors
    public float GetQCooldownRatio()    => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio()    => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio()    => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio()    => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public bool  IsInStealth()          => isInStealth.Value;
    public int   GetStolenItemCount()   => windbreaker?.stolenItemCount.Value ?? 0;
    public int   GetActiveTripwires()   => activeTripwires.Count;
}
// ─────────────────────────────────────────────────────────────────────────────
//  TRIPWIRE DATA
// ─────────────────────────────────────────────────────────────────────────────
[System.Serializable]
public class TripwireData
{
    public Vector3 anchorA;
    public Vector3 anchorB;
    public float   lifetime;
    public bool    active;
}
