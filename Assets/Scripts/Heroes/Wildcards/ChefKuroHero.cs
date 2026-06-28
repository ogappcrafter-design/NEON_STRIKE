// Assets/Scripts/Heroes/Wildcards/ChefKuroHero.cs
// Neon Strike — CHEF KURO ("The Last Good Meal In The Strip")
// Lane:    WILDCARDS
// Role:    Skirmisher / Duelist
// Age:     58
// Faction: THE LOST
// Stage:   1 — contaminated water supply. He takes this personally.
//
// Still opens his restaurant every day. Feeds anyone who shows up
// regardless of ability to pay. Fighting STRIKE's creators not for
// ideology but because they ruined his ingredient supply chain.
// This is both a joke and not a joke.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — MISE EN PLACE
//   Everything in order.
//   First ability in any combat sequence: +25% bonus damage (prep bonus).
//   Each subsequent ability in same engagement: +5% cumulative (max +40%).
//   Out of combat for 4s: resets back to 0. He prepares. He executes.
//
// [Q] KNIFE WORK — 2-hit melee, 6s CD, 225 range
//   Precise knife sequence. 75 (+70% AD) physical per hit.
//   Second hit: Bleed 15 DPS for 3s.
//   Mise en Place active: both hits reduce enemy armor 10% for 3s.
//
// [W] CONTAMINATED SUPPLY — Skillshot, 14s CD, 700 range
//   Hurls contaminated ingredient. 80 (+65% AP) magic damage + poison 25 DPS/5s.
//   Enemy killed while poisoned: bonus Neon award to Kuro's entire team.
//
// [E] RESTAURANT RULES — Zone, 30s CD, 800 range / 400 radius
//   Neutral ground zone for 10s. No faction/buff bonuses inside.
//   Enemies inside revealed to all allies.
//   Allies inside regenerate 2% max HP per second.
//   He knows where it belongs. He's been doing this for 40 years.
//
// [R] SERVICE — Dash Series, 115s CD
//   Full service mode for 5s. Up to 5 dashes (180 units each).
//   Each dash deals 80 (+50% AD) physical to enemies passed through.
//   Each dash applies a different debuff in order:
//     1st — Bleed (15 DPS / 3s)
//     2nd — Poison (25 DPS / 4s)  
//     3rd — Slow 50% / 2s
//     4th — Armor reduction 20% / 3s
//     5th — Silence 1.5s
//   The blade is just how he communicates.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class ChefKuroHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Kuro — Base Stats")]
    public float kuroAD = 68f;
    public float kuroAP = 40f;   // He's AD-primary but W has AP scaling
    // ──  Passive — Mise en Place ───────────────────────────────────────────────
    [Header("Passive — Mise en Place")]
    public float miseFirstBonus     = 0.25f;   // +25% on first ability
    public float miseStackBonus     = 0.05f;   // +5% each subsequent
    public float miseMaxBonus       = 0.40f;   // cap at +40%
    public float miseResetDelay     = 4f;      // out of combat reset
    // Networked so HUD can show prep stack visually
    public NetworkVariable<float> miseBonus = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<bool> miseReady = new NetworkVariable<bool>(
        true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float lastAbilityTime;
    private bool  firstAbilityInSequence = true;
    // ──  Q — Knife Work ────────────────────────────────────────────────────────
    [Header("Q — Knife Work")]
    public float knifeWorkDamage    = 75f;
    public float knifeWorkADScaling = 0.70f;
    public float knifeBleedDPS      = 15f;
    public float knifeBleedDuration = 3f;
    public float knifeArmorShred    = 0.10f;
    public float knifeArmorDuration = 3f;
    public float qCooldown          = 6f;
    public float qRange             = 2.25f;
    // ──  W — Contaminated Supply ───────────────────────────────────────────────
    [Header("W — Contaminated Supply")]
    public float contaminatedDamage = 80f;
    public float contaminatedAP     = 0.65f;
    public float poisonDPS          = 25f;
    public float poisonDuration     = 5f;
    public float wCooldown          = 14f;
    public float wProjectileSpeed   = 20f;
    public float wRange             = 7f;
    public float teamPoisonKillNeon = 50f;   // bonus Neon to whole team on poison kill
    // ──  E — Restaurant Rules ──────────────────────────────────────────────────
    [Header("E — Restaurant Rules")]
    public float restaurantRadius   = 4f;
    public float restaurantDuration = 10f;
    public float restaurantHPSPct   = 0.02f;  // 2% max HP per second
    public float eCooldown          = 30f;
    // ──  R — Service ───────────────────────────────────────────────────────────
    [Header("R — Service")]
    public float serviceDamage      = 80f;
    public float serviceADScaling   = 0.50f;
    public float serviceDashRange   = 1.8f;   // 180 units
    public float serviceWindowDur   = 5f;     // 5s to use all 5 dashes
    public float rCooldown          = 115f;
    // ──  Cooldown timers ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Service state ─────────────────────────────────────────────────────────
    private bool  inServiceMode;
    private int   dashesUsed;
    private float serviceTimer;
    // ──  Poison kill tracking (for team bonus) ─────────────────────────────────
    private HashSet<ulong> poisonedTargets = new HashSet<ulong>();
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        abilityPower = kuroAP;
        baseAttackDamage = kuroAD;
        if (IsServer)
        {
            maxHP.Value     = 1080f;
            currentHP.Value = 1080f;
            maxMP.Value     = 455f;
            currentMP.Value = 455f;
        }
        moveSpeed   = 5.8f;   // Kitchen speed — fastest duelist on foot
        attackRange = 2.25f;
        armor       = 25f;
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickMiseReset();
        TickServiceMode();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  ABILITY DISPATCH
    // ─────────────────────────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPosition)
    {
        // R during Service mode = use a dash
        if (inServiceMode && slot == 3)
        {
            UseServiceDashServerRpc(targetPosition);
            return;
        }
        switch (slot)
        {
            case 0: CastQServerRpc(targetPosition); break;
            case 1: CastWServerRpc(targetPosition); break;
            case 2: CastEServerRpc(targetPosition); break;
            case 3: CastRServerRpc();               break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  PASSIVE — MISE EN PLACE
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Call before every ability to get damage multiplier and update prep state.
    /// </summary>
    private float ConsumeMiseBonus()
    {
        lastAbilityTime = Time.time;
        float currentBonus;
        if (firstAbilityInSequence)
        {
            // First ability in this engagement
            currentBonus           = miseFirstBonus;
            miseBonus.Value        = miseFirstBonus;
            firstAbilityInSequence = false;
        }
        else
        {
            // Subsequent ability — stack up to cap
            currentBonus    = miseBonus.Value + miseStackBonus;
            miseBonus.Value = Mathf.Min(currentBonus, miseMaxBonus);
            currentBonus    = miseBonus.Value;
        }
        miseReady.Value = false;
        return 1f + currentBonus;
    }
    private void TickMiseReset()
    {
        if (firstAbilityInSequence) return;
        if (Time.time - lastAbilityTime < miseResetDelay) return;
        // Out of combat — reset prep
        firstAbilityInSequence = true;
        miseBonus.Value        = 0f;
        miseReady.Value        = true;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  Q — KNIFE WORK
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 35f) return;
        qTimer           = qCooldown;
        currentMP.Value -= 35f;
        float mult      = ConsumeMiseBonus();
        bool  miseWasOn = mult > 1.25f; // true if we had prep stacks beyond first
        Collider[] hits = Physics.OverlapSphere(targetPos, qRange);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            float hitDamage = (knifeWorkDamage + baseAttackDamage * knifeWorkADScaling) * mult;
            // Hit 1
            enemy.TakeDamageServerRpc(hitDamage, DamageType.Physical);
            // Hit 2 — small delay, applies Bleed
            StartCoroutine(SecondKnifeHit(enemy, hitDamage, miseWasOn));
            break; // Single target
        }
        KnifeWorkVFXClientRpc(targetPos);
    }
    private IEnumerator SecondKnifeHit(BaseHero enemy, float damage, bool armorShred)
    {
        yield return new WaitForSeconds(0.18f); // two-hit cadence
        if (enemy == null || enemy.currentHP.Value <= 0f) yield break;
        enemy.TakeDamageServerRpc(damage, DamageType.Physical);
        // Second hit: Bleed (handled as Burn — same tick mechanic, different VFX)
        enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Burn, knifeBleedDuration, knifeBleedDPS, OwnerClientId);
        // Mise en Place active: armor shred
        if (armorShred)
            enemy.buffManager?.AddBuff("KuroArmorShred", BuffType.ArmorBonus,
                                        -knifeArmorShred, knifeArmorDuration);
    }
    [ClientRpc] private void KnifeWorkVFXClientRpc(Vector3 pos) { /* Precision slash VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — CONTAMINATED SUPPLY
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 50f) return;
        wTimer           = wCooldown;
        currentMP.Value -= 50f;
        float mult = ConsumeMiseBonus();
        StartCoroutine(ContaminatedProjectile(targetPos, mult));
    }
    private IEnumerator ContaminatedProjectile(Vector3 targetPos, float mult)
    {
        Vector3 dir     = (targetPos - transform.position).normalized;
        Vector3 current = transform.position + Vector3.up * 0.5f;
        float   traveled = 0f;
        ContaminatedVFXClientRpc(transform.position, dir);
        while (traveled < wRange)
        {
            current  += dir * wProjectileSpeed * Time.deltaTime;
            traveled += wProjectileSpeed * Time.deltaTime;
            Collider[] hits = Physics.OverlapSphere(current, 0.4f);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                float damage = (contaminatedDamage + abilityPower * contaminatedAP) * mult;
                enemy.TakeDamageServerRpc(damage, DamageType.Magic);
                // Apply poison
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Burn, poisonDuration, poisonDPS, OwnerClientId);
                // Track for kill bonus
                poisonedTargets.Add(enemy.OwnerClientId);
                StartCoroutine(TrackPoisonKill(enemy));
                yield break; // Hit something — stop projectile
            }
            yield return null;
        }
    }
    private IEnumerator TrackPoisonKill(BaseHero enemy)
    {
        float elapsed = 0f;
        while (elapsed < poisonDuration + 0.5f)
        {
            if (enemy == null || enemy.currentHP.Value <= 0f)
            {
                // Enemy died — award team bonus Neon
                AwardTeamPoisonKillNeon();
                poisonedTargets.Remove(enemy != null ? enemy.OwnerClientId : 0);
                yield break;
            }
            elapsed += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }
        if (enemy != null) poisonedTargets.Remove(enemy.OwnerClientId);
    }
    private void AwardTeamPoisonKillNeon()
    {
        if (TeamManager.Instance == null) return;
        var teammates = TeamManager.Instance.GetTeamMembers((NeonTeam)teamId.Value);
        foreach (var client in teammates)
        {
            var nc = client.PlayerObject?.GetComponent<NeonCurrency>();
            nc?.AwardNeon(teamPoisonKillNeon);
        }
        PoisonKillBonusClientRpc();
    }
    [ClientRpc] private void ContaminatedVFXClientRpc(Vector3 origin, Vector3 dir) { }
    [ClientRpc] private void PoisonKillBonusClientRpc() { /* Team gold notification VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — RESTAURANT RULES
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        if (eTimer > 0f || currentMP.Value < 65f) return;
        eTimer           = eCooldown;
        currentMP.Value -= 65f;
        // Mise en Place doesn't consume on E — it's a utility ability
        // (He doesn't prepare the dining room as a weapon)
        StartCoroutine(RestaurantZone(targetPos));
        RestaurantSpawnClientRpc(targetPos);
    }
    private IEnumerator RestaurantZone(Vector3 center)
    {
        float elapsed = 0f;
        while (elapsed < restaurantDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, restaurantRadius);
            foreach (var col in hits)
            {
                BaseHero hero = col.GetComponent<BaseHero>();
                if (hero == null) continue;
                if (IsAlly(hero) || hero == this)
                {
                    // Ally HP regen: 2% max HP per second
                    hero.Heal(hero.maxHP.Value * restaurantHPSPct * Time.deltaTime);
                    // Suppress faction bonuses while inside
                    // (buffManager debuff entry with 0 duration — refreshed each tick)
                    hero.buffManager?.AddBuff("RestaurantNeutral", BuffType.DamageBonus,
                                              0f, 0.3f);
                }
                else if (IsEnemy(hero))
                {
                    // Enemies inside are revealed to all allies
                    // VisionSystem handles this via "RestaurantRevealed" buff flag
                    hero.buffManager?.AddBuff("RestaurantRevealed", BuffType.DamageBonus,
                                              0f, 0.3f);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        RestaurantExpireClientRpc(center);
    }
    [ClientRpc] private void RestaurantSpawnClientRpc(Vector3 pos)  { /* Warm interior lighting zone */ }
    [ClientRpc] private void RestaurantExpireClientRpc(Vector3 pos) { /* Zone fade */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — SERVICE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        if (rTimer > 0f || currentMP.Value < 100f || inServiceMode) return;
        rTimer           = rCooldown;
        currentMP.Value -= 100f;
        inServiceMode = true;
        dashesUsed    = 0;
        serviceTimer  = serviceWindowDur;
        ConsumeMiseBonus(); // Service is an ability — prep counts
        ServiceModeClientRpc(true);
    }
    [ServerRpc]
    public void UseServiceDashServerRpc(Vector3 targetPos)
    {
        if (!inServiceMode || dashesUsed >= 5) return;
        StartCoroutine(ExecuteServiceDash(targetPos, dashesUsed));
        dashesUsed++;
        if (dashesUsed >= 5)
        {
            inServiceMode = false;
            ServiceModeClientRpc(false);
        }
    }
    private IEnumerator ExecuteServiceDash(Vector3 targetPos, int dashIndex)
    {
        Vector3 dir      = (targetPos - transform.position).normalized;
        Vector3 start    = transform.position;
        Vector3 end      = transform.position + dir * serviceDashRange;
        float   elapsed  = 0f;
        float   dashTime = 0.15f;
        // Move through the dash
        while (elapsed < dashTime)
        {
            float   t       = elapsed / dashTime;
            Vector3 pos     = Vector3.Lerp(start, end, t);
            Vector3 moveDelta = pos - transform.position;
            GetComponent<CharacterController>()?.Move(moveDelta);
            // Check for enemies along path
            Collider[] hits = Physics.OverlapSphere(transform.position, 0.8f);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                float dmg = (serviceDamage + baseAttackDamage * serviceADScaling)
                            * (1f + miseBonus.Value);
                enemy.TakeDamageServerRpc(dmg, DamageType.Physical);
                ApplyServiceDebuff(enemy, dashIndex);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        ServiceDashVFXClientRpc(start, end, dashIndex);
    }
    private void ApplyServiceDebuff(BaseHero enemy, int dashIndex)
    {
        StatusEffectSystem ses = enemy.GetComponent<StatusEffectSystem>();
        if (ses == null) return;
        switch (dashIndex)
        {
            case 0: // 1st dash — Bleed
                ses.ApplyEffectServerRpc(StatusEffectType.Burn, 3f, 15f, OwnerClientId);
                break;
            case 1: // 2nd dash — Poison
                ses.ApplyEffectServerRpc(StatusEffectType.Burn, 4f, 25f, OwnerClientId);
                break;
            case 2: // 3rd dash — Slow 50%
                ses.ApplyEffectServerRpc(StatusEffectType.Slow, 2f, 0.50f, OwnerClientId);
                break;
            case 3: // 4th dash — Armor reduction 20%
                enemy.buffManager?.AddBuff("Service_ArmorShred", BuffType.ArmorBonus,
                                            -0.20f, 3f);
                break;
            case 4: // 5th dash — Silence 1.5s
                ses.ApplyEffectServerRpc(StatusEffectType.Silence, 1.5f, 0f, OwnerClientId);
                break;
        }
    }
    private void TickServiceMode()
    {
        if (!inServiceMode) return;
        serviceTimer -= Time.deltaTime;
        if (serviceTimer <= 0f)
        {
            inServiceMode = false;
            ServiceModeClientRpc(false);
        }
    }
    [ClientRpc]
    private void ServiceModeClientRpc(bool entering)
    {
        // Entering: knife blur VFX, speed lines, service mode indicator on HUD
        // Exiting: return to idle
    }
    [ClientRpc]
    private void ServiceDashVFXClientRpc(Vector3 from, Vector3 to, int dashIndex)
    {
        // Each dash has a different color tint matching its debuff:
        // 1=red(bleed), 2=green(poison), 3=blue(slow), 4=orange(shred), 5=white(silence)
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        baseAttackDamage = kuroAD + level.Value * 4f;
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
    public float GetQCooldownRatio()   => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio()   => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio()   => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio()   => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public float GetMiseBonus()        => miseBonus.Value;
    public bool  IsInServiceMode()     => inServiceMode;
    public int   GetDashesRemaining()  => Mathf.Max(0, 5 - dashesUsed);
}
