// Assets/Scripts/Heroes/DarkMysteries/NaughtHero.cs
// Neon Strike — NAUGHT | Assassin / Controller
// Faction: THE FRACTURED | Corruption: Stage 3 (Temporal micro-stutters)
// "Searching for his pre-STRIKE self; uniquely able to perceive NON."
// The space between seconds. He lives in it.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class NaughtHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public NaughtAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// Number of Fragment Zones currently active on the map.
    /// Visible to all clients — enemies can see zone count as pressure.
    /// </summary>
    public NetworkVariable<int> activeFragmentZones = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether THE SPACE BETWEEN is currently active.
    /// Used by UI and by NON interaction system.
    /// </summary>
    public NetworkVariable<bool> spaceActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Stutter charges (0-2). Built passively over time.
    /// Each Stutter Q cast consumes one charge.
    /// Resets on successful Rewind.
    /// </summary>
    public NetworkVariable<int> stutterCharges = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float chargeBuildTimer;
    private float posHistoryTimer;
    // Position history for Rewind (server only)
    // Stores snapshots every 0.1s — 20 entries = 2 seconds of history
    private readonly Queue<Vector3> posHistory = new Queue<Vector3>();
    // Fragment zone tracking
    private readonly List<Coroutine> zoneCoroutines = new List<Coroutine>();
    // Stutter passive tracking
    private bool stutterFlickerActive;
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 1010f;
        float mp = data != null ? data.baseMP : 475f;
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 5.9f;
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdatePositionHistory();
        UpdateStutterCharges();
        UpdateStutterFlicker();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — MICRO-STUTTER
    //
    // Part 1 — Position History:
    // Records Naught's position every 0.1s (20 snapshots = 2s history).
    // Used by Rewind (W) to send him back in time.
    //
    // Part 2 — Stutter Charges:
    // Builds a charge every 8 seconds (max 2).
    // Charges empower Stutter (Q) — see Q for details.
    //
    // Part 3 — Temporal Flicker:
    // Every 12 seconds, Naught briefly phases — a ghost of his past
    // position appears. Any enemy attack during the flicker has a 30% chance
    // to pass through him entirely (server-resolved dodge).
    // Visual: his model stutters between current and past position.
    //
    // NON PERCEPTION:
    // Naught is the only character who can perceive NON.
    // If a NonHero is in the match, Naught's minimap always shows NON's
    // true position regardless of NON's stealth or presence configuration.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdatePositionHistory()
    {
        posHistoryTimer += Time.deltaTime;
        if (posHistoryTimer >= 0.1f)
        {
            posHistory.Enqueue(transform.position);
            if (posHistory.Count > 20)
                posHistory.Dequeue();
            posHistoryTimer = 0f;
        }
    }
    void UpdateStutterCharges()
    {
        int maxCharges = data != null ? data.maxStutterCharges : 2;
        if (stutterCharges.Value >= maxCharges) return;
        float buildTime = data != null ? data.chargeBuiltTime : 8f;
        chargeBuildTimer += Time.deltaTime;
        if (chargeBuildTimer >= buildTime)
        {
            stutterCharges.Value++;
            chargeBuildTimer = 0f;
        }
    }
    void UpdateStutterFlicker()
    {
        // Flicker handled separately via coroutine to avoid per-frame cost
        // Triggered on a timer — see OnNetworkSpawn StartCoroutine below
    }
    // Called from OnNetworkSpawn after base — starts the flicker loop
    // We do it this way so it's server-only and clean
    IEnumerator StutterFlickerLoop()
    {
        float interval = data != null ? data.flickerInterval : 12f;
        while (true)
        {
            yield return new WaitForSeconds(interval);
            if (!stutterFlickerActive)
                StartCoroutine(StutterFlicker());
        }
    }
    IEnumerator StutterFlicker()
    {
        stutterFlickerActive = true;
        float flickerDur = data != null ? data.flickerDuration : 0.4f;
        float dodgeChance = data != null ? data.flickerDodgeChance : 0.3f;
        // Notify clients to play flicker VFX
        TriggerFlickerClientRpc();
        // Brief dodge window — handled in TakeDamage override
        float elapsed = 0f;
        while (elapsed < flickerDur)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        stutterFlickerActive = false;
    }
    [ClientRpc]
    void TriggerFlickerClientRpc()
    {
        GetComponent<Animator>()?.SetTrigger("StutterFlicker");
    }
    /// <summary>
    /// Override TakeDamage to implement flicker dodge chance.
    /// </summary>
    public override void TakeDamageServerRpc(float amount)
    {
        float dodgeChance = data != null ? data.flickerDodgeChance : 0.3f;
        if (stutterFlickerActive && Random.value < dodgeChance)
        {
            // Dodge — damage passes through
            TriggerDodgeClientRpc();
            return;
        }
        base.TakeDamageServerRpc(amount);
    }
    [ClientRpc]
    void TriggerDodgeClientRpc()
    {
        GetComponent<Animator>()?.SetTrigger("Dodge");
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastStutterServerRpc(targetPos);      break;
            case 1: CastRewindServerRpc();                break;
            case 2: CastFragmentZoneServerRpc(targetPos); break;
            case 3: CastSpaceBetweenServerRpc(targetPos); break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — STUTTER
    // Blink to target. Deal damage and apply a brief stun on arrival.
    // If Naught has 1 Stutter Charge: bonus damage.
    // If Naught has 2 Stutter Charges: double blink — blinks to target,
    //   hits them, then blinks to a second nearby enemy automatically.
    //   Both hits deal bonus damage.
    // Charges are consumed on cast (1 per cast).
    // Cooldown is shorter with charges loaded.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastStutterServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.stutterMPCost : 45f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        // Cooldown reduces with charges
        float baseCd = data != null ? data.stutterCooldown : 8f;
        float cdReduction = stutterCharges.Value * (data != null ? data.stutterChargeCD : 1.5f);
        qTimer = Mathf.Max(baseCd - cdReduction, 3f);
        currentMP.Value -= mpCost;
        bool hasCharge  = stutterCharges.Value >= 1;
        bool doubleStut = stutterCharges.Value >= 2;
        if (stutterCharges.Value > 0)
            stutterCharges.Value--;
        StartCoroutine(Stutter(target, hasCharge, doubleStut));
    }
    IEnumerator Stutter(Vector3 target, bool charged, bool doubleStutter)
    {
        float baseDmg    = data != null ? data.stutterDamage    : 75f;
        float bonusMult  = data != null ? data.stutterChargeMult : 1.35f;
        float stunDur    = data != null ? data.stutterStunDuration : 0.6f;
        float dmg = charged ? baseDmg * bonusMult : baseDmg;
        // Primary blink
        yield return StartCoroutine(Blink(target));
        BaseHero firstHit = HitNearestEnemy(dmg, stunDur);
        // Double stutter — find second nearby enemy
        if (doubleStutter && firstHit != null)
        {
            yield return new WaitForSeconds(0.12f);
            BaseHero secondTarget = FindSecondTarget(firstHit, 6f);
            if (secondTarget != null)
            {
                yield return StartCoroutine(Blink(secondTarget.transform.position));
                HitNearestEnemy(dmg * 0.8f, stunDur * 0.5f);
            }
        }
    }
    BaseHero HitNearestEnemy(float damage, float stunDuration)
    {
        var hits = Physics.OverlapSphere(transform.position, 2.2f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(damage));
            e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Stun, stunDuration, 0f, OwnerClientId);
            return e;
        }
        return null;
    }
    BaseHero FindSecondTarget(BaseHero exclude, float searchRadius)
    {
        var hits = Physics.OverlapSphere(transform.position, searchRadius);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            if (e == exclude) continue;
            return e;
        }
        return null;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — REWIND
    // Teleport back to where Naught was 2 seconds ago.
    // Any enemies at the destination take damage from the temporal impact.
    // Resets Stutter Charges to 1 (a partial echo of who he was).
    // If cast while below 30% HP: destination heal activates —
    //   Naught heals for a portion of max HP on arrival.
    // This is his only escape tool. Use it right.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRewindServerRpc()
    {
        float mpCost = data != null ? data.rewindMPCost : 60f;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        if (posHistory.Count == 0) return;
        wTimer = data != null ? data.rewindCooldown : 20f;
        currentMP.Value -= mpCost;
        Vector3 rewindPos = posHistory.Peek(); // Oldest = furthest back in time
        StartCoroutine(Rewind(rewindPos));
    }
    IEnumerator Rewind(Vector3 destination)
    {
        float impactDmg  = data != null ? data.rewindImpactDamage : 60f;
        float impactR    = data != null ? data.rewindImpactRadius : 2.5f;
        float healPct    = data != null ? data.rewindLowHPHealPct : 0.15f;
        bool  lowHP      = currentHP.Value < maxHP.Value * 0.3f;
        // Teleport
        var cc = GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.enabled = false;
            transform.position = destination;
            cc.enabled = true;
        }
        // Impact — damage enemies at destination
        var hits = Physics.OverlapSphere(destination, impactR);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(impactDmg));
            e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Slow, 1f, 0.4f, OwnerClientId);
        }
        // Low HP heal
        if (lowHP)
            Heal(maxHP.Value * healPct);
        // Partial charge reset — a fragment of his former self
        stutterCharges.Value = Mathf.Max(stutterCharges.Value, 1);
        yield return null;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — FRAGMENT ZONE
    // Places a temporal distortion zone at target location.
    // Enemies inside the zone:
    //   - Take damage per second
    //   - Have ability cooldowns frozen (they cannot cast abilities)
    //   - Move at reduced speed
    // Zone lasts 3 seconds. Max 3 active zones simultaneously.
    // Zones from multiple casts can overlap for compounding slow.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastFragmentZoneServerRpc(Vector3 pos)
    {
        float mpCost = data != null ? data.fragmentMPCost : 55f;
        int   maxZ   = data != null ? data.maxFragmentZones : 3;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        if (activeFragmentZones.Value >= maxZ) return;
        eTimer = data != null ? data.fragmentCooldown : 16f;
        currentMP.Value -= mpCost;
        activeFragmentZones.Value++;
        var co = StartCoroutine(FragmentZone(pos));
        zoneCoroutines.Add(co);
    }
    IEnumerator FragmentZone(Vector3 center)
    {
        float lifetime   = data != null ? data.fragmentLifetime : 3f;
        float radius     = data != null ? data.fragmentRadius   : 3.5f;
        float dps        = data != null ? data.fragmentDPS      : 55f;
        float slowAmt    = data != null ? data.fragmentSlowAmt  : 0.35f;
        float elapsed    = 0f;
        while (elapsed < lifetime)
        {
            var hits = Physics.OverlapSphere(center, radius);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                // Damage
                e.TakeDamageServerRpc(dps * Time.deltaTime);
                // Frozen cooldowns — flag on StatusEffectSystem
                // This prevents casting by applying a brief Silence type effect
                // (silenced = can't cast, which approximates cooldown freeze)
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Silence, 0.15f, 0f, OwnerClientId);
                // Slow
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, 0.2f, slowAmt, OwnerClientId);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (activeFragmentZones.Value > 0)
            activeFragmentZones.Value--;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — THE SPACE BETWEEN SECONDS
    // Naught reaches into the space between seconds and pulls a target out.
    // The target is suspended — completely frozen in time for 3 seconds.
    // They cannot move, cast, or be affected by other abilities during freeze.
    // After the freeze expires: massive damage detonates.
    // Damage scales based on how far the target would have traveled
    // (their velocity at time of cast × freeze duration × scale factor).
    // If the frozen target dies from another source during the freeze:
    //   Naught absorbs the temporal energy — all cooldowns reset.
    // This is the ability that proves he exists in a different relationship
    // with time than anyone else on The Strip.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastSpaceBetweenServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.spaceMPCost : 120f;
        if (rTimer > 0 || currentMP.Value < mpCost || spaceActive.Value) return;
        // Find target
        var hits = Physics.OverlapSphere(target, 1.5f);
        BaseHero victim = null;
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && e.OwnerClientId != OwnerClientId) { victim = e; break; }
        }
        if (victim == null) return;
        rTimer = data != null ? data.spaceCooldown : 130f;
        currentMP.Value -= mpCost;
        spaceActive.Value = true;
        StartCoroutine(SpaceBetween(victim));
    }
    IEnumerator SpaceBetween(BaseHero victim)
    {
        float freezeDur = data != null ? data.spaceFreezeDuration : 3f;
        float baseDmg   = data != null ? data.spaceBaseDamage     : 360f;
        float velScale  = data != null ? data.spaceVelocityScale  : 12f;
        // Capture velocity at time of cast for scaling
        var victimCC = victim.GetComponent<CharacterController>();
        float capturedSpeed = victimCC != null ? victimCC.velocity.magnitude : 0f;
        // Freeze the target
        victim.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Root, freezeDur, 0f, OwnerClientId);
        victim.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Silence, freezeDur, 0f, OwnerClientId);
        // Wait for freeze duration — watch for early death
        float elapsed = 0f;
        bool earlyDeath = false;
        while (elapsed < freezeDur)
        {
            if (victim == null || victim.currentHP.Value <= 0)
            {
                earlyDeath = true;
                break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (earlyDeath)
        {
            // Temporal absorption — reset all cooldowns
            qTimer = 0f;
            wTimer = 0f;
            eTimer = 0f;
            stutterCharges.Value = 2;
            AbsorptionClientRpc();
        }
        else if (victim != null)
        {
            // Detonation — scales with captured velocity
            float scaledDmg = baseDmg + (capturedSpeed * velScale);
            victim.TakeDamageServerRpc(D(scaledDmg));
            victim.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Stun, 1.5f, 0f, OwnerClientId);
        }
        spaceActive.Value = false;
    }
    [ClientRpc]
    void AbsorptionClientRpc()
    {
        // Trigger absorption VFX — time flows back into Naught
        GetComponent<Animator>()?.SetTrigger("TemporalAbsorb");
    }
    // ───  Movement Helpers ────────────────────────────────────────────────────
    IEnumerator Blink(Vector3 target)
    {
        float blinkDur = data != null ? data.blinkDuration : 0.15f;
        float speed    = Vector3.Distance(transform.position, target) / blinkDur;
        Vector3 dir    = (target - transform.position).normalized;
        dir.y = 0;
        var cc = GetComponent<CharacterController>();
        float elapsed = 0f;
        while (elapsed < blinkDur)
        {
            cc?.Move(dir * speed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    float D(float baseDmg) => baseDmg * (buffManager?.GetDamageMultiplier() ?? 1f);
    void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // ───  Public Accessors ────────────────────────────────────────────────────
    public float GetQCooldownPercent() => qTimer > 0 ? qTimer / (data != null ? data.stutterCooldown  : 8f)   : 
0f;
    public float GetWCooldownPercent() => wTimer > 0 ? wTimer / (data != null ? data.rewindCooldown   : 20f)  : 
0f;
    public float GetECooldownPercent() => eTimer > 0 ? eTimer / (data != null ? data.fragmentCooldown : 16f)  : 
0f;
    public float GetRCooldownPercent() => rTimer > 0 ? rTimer / (data != null ? data.spaceCooldown    : 130f) : 
0f;
    public bool  IsSpaceActive()       => spaceActive.Value;
    public int   GetStutterCharges()   => stutterCharges.Value;
    public bool  IsFlickering()        => stutterFlickerActive;
}
