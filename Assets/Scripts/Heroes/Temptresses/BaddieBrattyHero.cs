// Assets/Scripts/Heroes/Temptresses/BaddieBrattyHero.cs
// Neon Strike — BADDIE BRATTY ("For You, Baby. All Of It.")
// Lane:    TEMPTRESSES
// Role:    Artillery / Chaos Mage
// Faction: THE LOST
// Stage:   3 — powered by something beyond STRIKE. Something that feels
//          like love that refused to die when it was supposed to.
//
// ──  KIT OVERVIEW ────────────────────────────────────────────────────────────
//
// PASSIVE — DANNY'S GIRL
//   Grief Meter (0-100). Builds on damage taken, ally death, kill secured.
//   Drains slowly out of combat. Below 20% HP — never drains.
//   50+ Grief: +20% ability damage.
//   100 Grief = BREAKING POINT: next ability auto-crits. Resets to 40.
//   Visual: mascara runs heavier as grief builds.
//   Danny's name is etched into the HUD frame. This is intentional.
//
// [Q] TANTRUM SHOT — Skillshot, 6s CD
//   Explosive charge, 70 base + 60% AP magic damage in 250 radius.
//   50+ Grief: explosion radius +50%.
//   Breaking Point: splits into 3 charges on impact.
//
// [W] BRAT STOMP — Ground Target, 14s CD
//   AOE shockwave, 80 base + 70% AP magic damage.
//   Knocks enemies airborne 0.8s. Generates 15 Grief.
//   Breaking Point: 3 sequential shockwaves in a line.
//
// [E] PINK STATIC — Self Shield, 18s CD
//   Shield absorbs 100 base + 80% AP damage.
//   Every 10 damage absorbed = 5 Grief.
//   Full absorption without breaking = +20 bonus Grief.
//   Danny's handwriting glows across the shield.
//
// [R] PROMISED HIM — Channel 1s, 130s CD
//   Unstoppable channel. Detonates for 280 base + 90% AP magic damage.
//   +1% damage per point of current Grief (max +100% at 100 Grief).
//   Generates 30 Grief on cast (BEFORE damage — feeds into multiplier).
//   At Breaking Point + max Grief: nearly double base damage.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
[RequireComponent(typeof(GriefMeter))]
public class BaddieBrattyHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Bratty — Base Stats")]
    public float brattyAP = 70f;
    // ──  Q — Tantrum Shot ──────────────────────────────────────────────────────
    [Header("Q — Tantrum Shot")]
    public float tantrumShotDamage  = 70f;
    public float tantrumShotAP      = 0.60f;
    public float tantrumRadius      = 2.5f;   // 250 units →  2.5 world units
    public float tantrumGriefRadius = 3.75f;  // +50% at 50+ grief
    public float qCooldown          = 6f;
    public float qProjectileSpeed   = 18f;
    // ──  W — Brat Stomp ────────────────────────────────────────────────────────
    [Header("W — Brat Stomp")]
    public float bratStompDamage    = 80f;
    public float bratStompAP        = 0.70f;
    public float bratStompRadius    = 4f;
    public float bratStompAirTime   = 0.8f;
    public float wCooldown          = 14f;
    // ──  E — Pink Static ───────────────────────────────────────────────────────
    [Header("E — Pink Static")]
    public float pinkStaticShield   = 100f;
    public float pinkStaticAP       = 0.80f;
    public float eCooldown          = 18f;
    // ──  R — Promised Him ─────────────────────────────────────────────────────
    [Header("R — Promised Him")]
    public float promisedHimDamage  = 280f;
    public float promisedHimAP      = 0.90f;
    public float promisedHimRadius  = 9f;   // 900 units
    public float rCooldown          = 130f;
    // ──  Cooldown timers ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Shield state ──────────────────────────────────────────────────────────
    private bool  shieldActive;
    private float shieldRemaining;
    private float shieldAbsorbedTotal;
    private float shieldMaxValue;
    // ──  Components ────────────────────────────────────────────────────────────
    private GriefMeter griefMeter;
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        griefMeter   = GetComponent<GriefMeter>();
        abilityPower = brattyAP;
        if (IsServer)
        {
            maxHP.Value     = 1050f;
            currentHP.Value = 1050f;
            maxMP.Value     = 480f;
            currentMP.Value = 480f;
        }
        moveSpeed   = 5.0f;
        attackRange = 2f;
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickShield();
        // Below 20% HP visual shift — notified to all clients
        if (currentHP.Value < maxHP.Value * 0.20f)
            UpdateLowHPVisualClientRpc(true);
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
            case 2: CastEServerRpc();               break;
            case 3: CastRServerRpc();               break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  Q — TANTRUM SHOT
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 50f) return;
        qTimer           = qCooldown;
        currentMP.Value -= 50f;
        bool atBreaking = griefMeter.IsAtBreakingPoint();
        bool griefBonus = griefMeter.IsGriefBonusActive();
        float mult      = griefMeter.ConsumeAbilityMultiplier();
        float radius = griefBonus || atBreaking ? tantrumGriefRadius : tantrumRadius;
        if (atBreaking)
        {
            // Split into 3 charges
            float spreadAngle = 25f;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * spreadAngle, 0) *
                              (targetPos - transform.position).normalized;
                FireTantrumShot(dir, radius, mult);
            }
        }
        else
        {
            FireTantrumShot((targetPos - transform.position).normalized, radius, mult);
        }
    }
    private void FireTantrumShot(Vector3 direction, float radius, float damageMult)
    {
        // Raycast for projectile travel
        float   baseDmg = (tantrumShotDamage + abilityPower * tantrumShotAP) * damageMult;
        float   range   = 8.5f; // 850 units
        RaycastHit hit;
        Vector3 start  = transform.position + Vector3.up * 0.5f;
        if (Physics.Raycast(start, direction, out hit, range))
        {
            // Hit something — detonate at impact point
            DetonateShot(hit.point, radius, baseDmg);
        }
        else
        {
            // Traveled full range — detonate at end
            DetonateShot(start + direction * range, radius, baseDmg);
        }
        TantrumShotVFXClientRpc(start, direction, radius);
    }
    private void DetonateShot(Vector3 center, float radius, float damage)
    {
        Collider[] hits = Physics.OverlapSphere(center, radius);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy != null && IsEnemy(enemy))
                enemy.TakeDamageServerRpc(damage, DamageType.Magic);
        }
        ExplosionVFXClientRpc(center, radius);
    }
    [ClientRpc] private void TantrumShotVFXClientRpc(Vector3 origin, Vector3 dir, float radius) { }
    [ClientRpc] private void ExplosionVFXClientRpc(Vector3 pos, float radius) { }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — BRAT STOMP
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 60f) return;
        wTimer           = wCooldown;
        currentMP.Value -= 60f;
        // Generates grief regardless of breaking point
        griefMeter.AddGrief(15f);
        float mult = griefMeter.ConsumeAbilityMultiplier();
        bool atBreaking = !griefMeter.IsAtBreakingPoint(); // already consumed above if was breaking
        // Recalc: if mult was crit that means breaking point was active
        bool wasCrit = mult >= GriefMeter.CRIT_DAMAGE_MULT;
        if (wasCrit)
            StartCoroutine(TripleShockwave(targetPos, mult));
        else
            Shockwave(targetPos, mult);
    }
    private void Shockwave(Vector3 center, float damageMult)
    {
        float dmg = (bratStompDamage + abilityPower * bratStompAP) * damageMult;
        Collider[] hits = Physics.OverlapSphere(center, bratStompRadius);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy != null && IsEnemy(enemy))
            {
                enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun, bratStompAirTime, 0f, OwnerClientId);
            }
        }
        StompVFXClientRpc(center);
    }
    private IEnumerator TripleShockwave(Vector3 origin, float damageMult)
    {
        Vector3 dir = (origin - transform.position).normalized;
        for (int i = 0; i < 3; i++)
        {
            Vector3 pos = origin + dir * (i * 3f);
            Shockwave(pos, damageMult);
            yield return new WaitForSeconds(0.25f);
        }
    }
    [ClientRpc] private void StompVFXClientRpc(Vector3 pos) { }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — PINK STATIC
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc()
    {
        if (eTimer > 0f || currentMP.Value < 55f) return;
        eTimer           = eCooldown;
        currentMP.Value -= 55f;
        shieldMaxValue      = pinkStaticShield + abilityPower * pinkStaticAP;
        shieldRemaining     = shieldMaxValue;
        shieldAbsorbedTotal = 0f;
        shieldActive        = true;
        PinkStaticVFXClientRpc(true);
    }
    private void TickShield()
    {
        // Shield consumes incoming damage — handled by overriding TakeDamage below
        // This tick just watches for full absorption bonus
    }
    // Override TakeDamage to intercept shield absorption
    // Called by base TakeDamageServerRpc — we intercept before HP reduction
    public new void TakeDamageServerRpc(float amount, DamageType type = DamageType.Physical)
    {
        if (!IsServer) return;
        if (shieldActive && shieldRemaining > 0f)
        {
            float absorbed = Mathf.Min(amount, shieldRemaining);
            shieldRemaining     -= absorbed;
            shieldAbsorbedTotal += absorbed;
            amount              -= absorbed;
            // Every 10 absorbed = 5 grief
            griefMeter.AddGrief((absorbed / 10f) * 5f);
            // Full absorption without breaking
            if (shieldRemaining <= 0f)
            {
                shieldActive = false;
                griefMeter.AddGrief(20f);
                PinkStaticVFXClientRpc(false);
            }
        }
        if (amount > 0f)
        {
            // Remaining damage hits HP — also builds grief from damage
            griefMeter.AddGriefFromDamage(amount);
            base.TakeDamageServerRpc(amount, type);
        }
        else
        {
            // Even fully blocked hits register as combat time
        }
    }
    [ClientRpc]
    private void PinkStaticVFXClientRpc(bool activating)
    {
        // Shield glow — Danny's handwriting across the surface
        // Pink →  white gradient pulsing as grief builds
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — PROMISED HIM
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        if (rTimer > 0f || currentMP.Value < 120f) return;
        rTimer           = rCooldown;
        currentMP.Value -= 120f;
        StartCoroutine(PromisedHimRoutine());
    }
    private IEnumerator PromisedHimRoutine()
    {
        // Channel — 1s — unstoppable
        // Prevent displacement during channel
        buffManager?.AddBuff("PromisedHim_Unstoppable",
            BuffType.ArmorBonus, 999f, 1f);
        PromisedHimChannelClientRpc(true);
        yield return new WaitForSeconds(1f);
        PromisedHimChannelClientRpc(false);
        // Add 30 grief BEFORE calculating damage — it feeds into the multiplier
        griefMeter.AddGrief(30f);
        float currentGrief = griefMeter.grief.Value;
        float griefBonus   = currentGrief / 100f;     // 0 → 1.0 (0% → 100% bonus)
        float mult         = griefMeter.ConsumeAbilityMultiplier(); // crit if Breaking Point
        float damage = (promisedHimDamage + abilityPower * promisedHimAP)
                       * (1f + griefBonus)
                       * mult;
        // Detonate
        Collider[] hits = Physics.OverlapSphere(transform.position, promisedHimRadius);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy != null && IsEnemy(enemy))
                enemy.TakeDamageServerRpc(damage, DamageType.Magic);
        }
        PromisedHimDetonateClientRpc(currentGrief);
    }
    [ClientRpc]
    private void PromisedHimChannelClientRpc(bool starting)
    {
        // Starting: she stands still, whispers Danny's name
        // Heart emblem blazes. Neon bleeds off her in waves.
        // Mascara fully runs. Eyes close for a half-second.
        // Ending: DETONATION. Every visual element peaks simultaneously.
    }
    [ClientRpc]
    private void PromisedHimDetonateClientRpc(float griefAtCast)
    {
        // Shockwave size scales with griefAtCast visually
        // Full grief = the entire screen feels it
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  GRIEF FROM ALLY DEATH — TeamManager calls this
    // ─────────────────────────────────────────────────────────────────────────
    public void OnAllyKilled()
    {
        if (!IsServer) return;
        griefMeter.OnAllyDied();
    }
    public void OnKillSecured()
    {
        if (!IsServer) return;
        griefMeter.OnKillSecured();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LOW HP VISUAL — below 20% everything changes
    // ─────────────────────────────────────────────────────────────────────────
    [ClientRpc]
    private void UpdateLowHPVisualClientRpc(bool active)
    {
        // Mascara runs harder. Heart pulses. Voice drops quiet and dangerous.
        // She stands back up. Neon bleeds off her like grief made visible.
        // Animator: trigger "LowHP" bool
        // VFX: increase mascara run particle intensity
        // Audio: voice state switches to "quiet_dangerous" variant
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP — Bratty scales AP on level
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        abilityPower = brattyAP + level.Value * 4f;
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
    public float GetQCooldownRatio() => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio() => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio() => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio() => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public float GetShieldPercent()  => shieldMaxValue > 0 ? shieldRemaining / shieldMaxValue : 0f;
}
