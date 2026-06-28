// Assets/Scripts/Heroes/Babies/StaticHero.cs
// Neon Strike — STATIC ("Too Smart For A World This Stupid")
// Lane:    THE BABIES
// Role:    Mage / Support
// Age:     14
// Faction: THE LOST
//
// His mother is SUNDAY. She doesn't know he's out here.
// He doesn't know how to tell her. He's been doing it for a year.
// Every time he patches someone up he uses techniques he learned
// watching her through a doorway she didn't know was open.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — BORN WITH IT
//   Prenatal STRIKE exposure. Corruption doesn't behave normally.
//   Abilities cost 15% less mana. Healing effects 20% stronger.
//   He is the only character for whom STRIKE was never a choice.
//   HUD: Stage exposure indicator subtle below his ability bar.
//
// [Q] STATIC SHOCK — Chain Lightning, 7s CD, 700 range
//   Chains to up to 3 enemies. 65 base + 55% AP magic damage to first.
//   50% of that to each chain. Chains preferentially jump enemies over allies.
//   W EMPOWERMENT: If W was cast recently, chains to +1 target (4 total).
//
// [W] FIELD MEDIC — Single Target Heal, 16s CD, 700 range
//   Heals ally 80 base + 65% AP. +60% if target below 25% HP.
//   Generates charge energy: next Q chains to +1 additional target.
//   Techniques learned watching through a doorway she didn't know was open.
//
// [E] BACKPACK BATTERY — Zone, 20s CD, 600 range / 350 radius
//   Charge field from his backpack for 4s.
//   Allies: +20% movement speed, 15% reduced cooldowns.
//   Enemies: 30/50/70/90 magic DPS, 15% slow.
//
// [R] FULL DISCHARGE — AOE Overload, 120s CD, 700 range
//   Releases all stored STRIKE energy.
//   Deals 280/420/560 + 85% AP magic damage to all enemies in range.
//   Stuns enemies 1.5s.
//   Heals all allies in range 150/225/300 HP.
//   After discharge: 10% speed reduction for 2s. He's exhausted. He does it anyway.
//   SUNDAY CONNECTION: if Sunday within 800 range, ally heal is DOUBLED.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
[RequireComponent(typeof(PrenatalStrikeSystem))]
public class StaticHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Static — Base Stats")]
    public float staticAP = 75f;
    // ──  Q — Static Shock ──────────────────────────────────────────────────────
    [Header("Q — Static Shock")]
    public float shockBaseDamage    = 65f;
    public float shockAPScaling     = 0.55f;
    public float shockChainFalloff  = 0.50f;  // each chain = 50% of previous
    public int   shockBaseChains    = 3;
    public float shockChainRange    = 4.5f;   // 450 units — jump radius per chain
    public float qCooldown          = 7f;
    // ──  W — Field Medic ───────────────────────────────────────────────────────
    [Header("W — Field Medic")]
    public float fieldMedicHeal      = 80f;
    public float fieldMedicAPScaling = 0.65f;
    public float fieldMedicCritBonus = 0.60f;  // +60% if target below 25%
    public float fieldMedicCritThresh= 0.25f;
    public float wCooldown           = 16f;
    public float chargeEmpowerDur    = 8f;     // window where Q gets +1 chain
    // ──  E — Backpack Battery ─────────────────────────────────────────────────
    [Header("E — Backpack Battery")]
    public float batteryDPS         = 30f;
    public float batterySlowAmount  = 0.15f;
    public float batteryRadius      = 3.5f;   // 350 units
    public float batteryDuration    = 4f;
    public float batterySpeedBonus  = 0.20f;
    public float batteryCDR         = 0.15f;
    public float eCooldown          = 20f;
    // ──  R — Full Discharge ────────────────────────────────────────────────────
    [Header("R — Full Discharge")]
    public float dischargeDamage    = 280f;
    public float dischargeAPScaling = 0.85f;
    public float dischargeRadius    = 7f;     // 700 units
    public float dischargeStunDur   = 1.5f;
    public float dischargeAllyHeal  = 150f;
    public float dischargeDrainDur  = 2f;
    public float dischargeDrainSlow = 0.10f;
    public float rCooldown          = 120f;
    // ──  State ─────────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private bool  qEmpowered;       // W gives +1 chain to next Q
    private float chargeEmpowerTimer;
    private PrenatalStrikeSystem prenatal;
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        prenatal     = GetComponent<PrenatalStrikeSystem>();
        abilityPower = staticAP;
        if (IsServer)
        {
            maxHP.Value     = 900f;
            currentHP.Value = 900f;
            maxMP.Value     = 600f;   // High mana pool — reduced costs offset it
            currentMP.Value = 600f;
        }
        moveSpeed   = 5.3f;
        attackRange = 2f;
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        if (chargeEmpowerTimer > 0f)
        {
            chargeEmpowerTimer -= Time.deltaTime;
            if (chargeEmpowerTimer <= 0f) qEmpowered = false;
        }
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
            case 3: CastRServerRpc();               break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  Q — STATIC SHOCK
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        float manaCost = prenatal.ApplyManaCostReduction(50f);
        if (qTimer > 0f || currentMP.Value < manaCost) return;
        qTimer          = qCooldown;
        currentMP.Value -= manaCost;
        // Find initial target at targetPos
        BaseHero primaryTarget = FindClosestEnemy(targetPos, 7f);
        if (primaryTarget == null) return;
        int maxChains = shockBaseChains + (qEmpowered ? 1 : 0);
        qEmpowered        = false;
        chargeEmpowerTimer = 0f;
        StartCoroutine(ChainLightning(primaryTarget, maxChains));
        ShockVFXClientRpc(primaryTarget.gameObject.GetComponent<NetworkObject>().NetworkObjectId);
    }
    private IEnumerator ChainLightning(BaseHero firstTarget, int maxChains)
    {
        float damage = shockBaseDamage + abilityPower * shockAPScaling;
        var   hit    = new HashSet<ulong>();
        BaseHero current     = firstTarget;
        float   currentDamage = damage;
        for (int i = 0; i < maxChains; i++)
        {
            if (current == null) break;
            hit.Add(current.OwnerClientId);
            current.TakeDamageServerRpc(currentDamage, DamageType.Magic);
            currentDamage *= shockChainFalloff;
            // Short visual delay between chains
            yield return new WaitForSeconds(0.1f);
            // Find next chain target — prefer enemies
            BaseHero next = FindChainTarget(current.transform.position, hit);
            current       = next;
        }
    }
    private BaseHero FindChainTarget(Vector3 from, HashSet<ulong> alreadyHit)
    {
        Collider[] hits = Physics.OverlapSphere(from, shockChainRange);
        BaseHero   bestEnemy = null;
        BaseHero   bestAlly  = null;
        float      closestEnemy = float.MaxValue;
        float      closestAlly  = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null || alreadyHit.Contains(h.OwnerClientId)) continue;
            float dist = Vector3.Distance(from, col.transform.position);
            if (IsEnemy(h) && dist < closestEnemy)
            { closestEnemy = dist; bestEnemy = h; }
            else if (IsAlly(h) && dist < closestAlly)
            { closestAlly = dist; bestAlly = h; }
        }
        // Prefer enemies — only chain to allies if no enemies available
        return bestEnemy ?? bestAlly;
    }
    [ClientRpc] private void ShockVFXClientRpc(ulong targetNetId) { /* Lightning arc VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — FIELD MEDIC
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        float manaCost = prenatal.ApplyManaCostReduction(55f);
        if (wTimer > 0f || currentMP.Value < manaCost) return;
        wTimer          = wCooldown;
        currentMP.Value -= manaCost;
        BaseHero target = FindClosestAlly(targetPos, 7f);
        if (target == null) target = this;
        float healAmount = fieldMedicHeal + abilityPower * fieldMedicAPScaling;
        // +60% if target critically low
        bool isCrit = target.currentHP.Value < target.maxHP.Value * fieldMedicCritThresh;
        if (isCrit) healAmount *= (1f + fieldMedicCritBonus);
        // Apply prenatal 20% heal bonus
        healAmount = prenatal.ApplyHealBonus(healAmount);
        target.Heal(healAmount);
        // Grant charge empowerment for next Q
        qEmpowered         = true;
        chargeEmpowerTimer = chargeEmpowerDur;
        FieldMedicVFXClientRpc(
            target.gameObject.GetComponent<NetworkObject>().NetworkObjectId, isCrit);
    }
    [ClientRpc]
    private void FieldMedicVFXClientRpc(ulong targetNetId, bool wasCrit)
    {
        // Green heal VFX on target. If crit: brighter burst.
        // The technique looks familiar to anyone who's seen Sunday work.
        // Nobody has made the connection yet.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — BACKPACK BATTERY
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        float manaCost = prenatal.ApplyManaCostReduction(65f);
        if (eTimer > 0f || currentMP.Value < manaCost) return;
        eTimer          = eCooldown;
        currentMP.Value -= manaCost;
        StartCoroutine(RunBattery(targetPos));
        BatterySpawnClientRpc(targetPos);
    }
    private IEnumerator RunBattery(Vector3 center)
    {
        float elapsed = 0f;
        while (elapsed < batteryDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, batteryRadius);
            foreach (var col in hits)
            {
                BaseHero h = col.GetComponent<BaseHero>();
                if (h == null) continue;
                if (IsAlly(h) || h == this)
                {
                    // Speed + CDR buffs
                    h.buffManager?.AddBuff("Battery_Speed", BuffType.MoveSpeedBonus,
                                            batterySpeedBonus, 0.3f);
                    h.buffManager?.AddBuff("Battery_CDR",   BuffType.CooldownReduction,
                                            batteryCDR, 0.3f);
                }
                else if (IsEnemy(h))
                {
                    h.TakeDamageServerRpc(batteryDPS * Time.deltaTime, DamageType.Magic);
                    h.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Slow, 0.3f, batterySlowAmount, OwnerClientId);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        BatteryExpireClientRpc(center);
    }
    [ClientRpc] private void BatterySpawnClientRpc(Vector3 pos)  { /* Deploy VFX + field glow */ }
    [ClientRpc] private void BatteryExpireClientRpc(Vector3 pos) { /* Field fade VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — FULL DISCHARGE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        float manaCost = prenatal.ApplyManaCostReduction(120f);
        if (rTimer > 0f || currentMP.Value < manaCost) return;
        rTimer          = rCooldown;
        currentMP.Value -= manaCost;
        StartCoroutine(FullDischargeRoutine());
    }
    private IEnumerator FullDischargeRoutine()
    {
        // Brief wind-up visual
        DischargeWindupClientRpc();
        yield return new WaitForSeconds(0.3f);
        float damage    = dischargeDamage + abilityPower * dischargeAPScaling;
        float healAmount = prenatal.ApplyHealBonus(dischargeAllyHeal);
        // SUNDAY CONNECTION — double ally heal if she's nearby
        if (prenatal.IsSundayNearby())
            healAmount *= 2f;
        // Hit all enemies in range
        Collider[] hits = Physics.OverlapSphere(transform.position, dischargeRadius);
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null) continue;
            if (IsEnemy(h))
            {
                h.TakeDamageServerRpc(damage, DamageType.Magic);
                h.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun, dischargeStunDur, 0f, OwnerClientId);
            }
            else if (IsAlly(h) || h == this)
            {
                h.Heal(healAmount);
            }
        }
        // Post-discharge drain — he's 14. He gave everything.
        buffManager?.AddBuff("Discharge_Drain", BuffType.MoveSpeedBonus,
                              -dischargeDrainSlow, dischargeDrainDur);
        DischargeDetonateClientRpc(prenatal.IsSundayNearby());
    }
    [ClientRpc]
    private void DischargeWindupClientRpc()
    {
        // Backpack surges, electric field expands, eyes glow
    }
    [ClientRpc]
    private void DischargeDetonateClientRpc(bool sundayBoosted)
    {
        // Full screen electric burst. If sundayBoosted: additional warm
        // golden pulse overlaid on the blue electricity.
        // He doesn't know why it's stronger when she's close.
        // She doesn't know he's here at all.
        // The system knew before either of them did.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP — AP scales with level
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        abilityPower = staticAP + level.Value * 5f;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private BaseHero FindClosestEnemy(Vector3 pos, float range)
    {
        Collider[] hits    = Physics.OverlapSphere(pos, range);
        BaseHero   closest = null;
        float      minDist = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h != null && IsEnemy(h))
            {
                float d = Vector3.Distance(pos, col.transform.position);
                if (d < minDist) { minDist = d; closest = h; }
            }
        }
        return closest;
    }
    private BaseHero FindClosestAlly(Vector3 pos, float range)
    {
        Collider[] hits    = Physics.OverlapSphere(pos, range);
        BaseHero   closest = null;
        float      minDist = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h != null && (IsAlly(h) || h == this))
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
    // HUD accessors
    public float GetQCooldownRatio() => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio() => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio() => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio() => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public bool  IsQEmpowered()      => qEmpowered;
    public bool  IsSundayNearby()    => prenatal != null && prenatal.IsSundayNearby();
}
