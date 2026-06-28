// Assets/Scripts/Heroes/CutieMenaces/ChompyHero.cs
// Neon Strike — CHOMPY | Bruiser / Disruptor
// Faction: THE LOST | Corruption: Stage 2 (Superhuman jaw strength)
// "An 18-year-old who has declared a two-block radius of The Strip
//  their personal territory. Don't ask about the teeth."
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class ChompyHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public ChompyAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// TERRITORIAL PRIDE stacks (0-15).
    /// Built by kills and time spent in owned territory.
    /// Each stack adds HP at spawn and bonus damage inside territory.
    /// Visible to all clients for UI and enemy awareness.
    /// </summary>
    public NetworkVariable<int> territorialPride = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Number of active territory zones (max 2).
    /// </summary>
    public NetworkVariable<int> activeZoneCount = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private readonly List<Vector3> claimedZones = new List<Vector3>();
    private bool inFrenzy;
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 1100f;
        float mp = data != null ? data.baseMP : 420f;
        // Territorial Pride stacks add bonus HP at spawn
        float prideHPBonus = territorialPride.Value * (data != null ? data.prideHPPerStack : 8f);
        maxHP.Value     = hp + prideHPBonus;
        currentHP.Value = maxHP.Value;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 5.5f;
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdateTerritoryPassive();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — THIS IS MY BLOCK
    // While standing inside an owned territory zone:
    //   - Chompy deals bonus damage (scales with pride stacks)
    //   - Slowly builds Territorial Pride stacks
    //   - Gains a small armor bonus
    // Killing an enemy inside territory grants +2 Pride stacks.
    // Max 2 territory zones active at once.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdateTerritoryPassive()
    {
        if (!InOwnedTerritory()) return;
        // Build pride stacks slowly while in territory
        if (Time.frameCount % 120 == 0 && territorialPride.Value < 15)
            territorialPride.Value++;
        // Passive armor bonus in territory
        float armorBonus = data != null ? data.territoryArmorBonus : 0.1f;
        buffManager?.AddBuff("Territory_Armor", BuffType.ArmorBonus, armorBonus, 0.5f);
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastChompServerRpc(targetPos);       break;
            case 1: CastThisIsMineServerRpc(targetPos);  break;
            case 2: CastCrunchServerRpc(targetPos);      break;
            case 3: CastFeedingFrenzyServerRpc();        break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — CHOMP
    // Short-range bite attack. Deals damage and applies a bleed.
    // If target is below 25% HP: damage doubles, Chompy heals,
    // and the attack animation changes (the big one).
    // Killing an enemy inside territory grants +2 Territorial Pride stacks.
    // Cooldown is shorter when inside owned territory.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastChompServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.chompMPCost : 35f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        float cd = data != null ? data.chompCooldown : 8f;
        // Faster in territory
        qTimer = InOwnedTerritory() ? cd * 0.7f : cd;
        currentMP.Value -= mpCost;
        var hits = Physics.OverlapSphere(target, data != null ? data.chompRadius : 1.75f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            float dmg = data != null ? data.chompDamage : 80f;
            bool finishing = e.currentHP.Value < e.maxHP.Value * 0.25f;
            if (finishing)
            {
                dmg *= 2f;
                Heal(data != null ? data.chompFinisherHeal : 60f);
                // Trigger "the big chomp" animation flag via RPC
                TriggerBigChompClientRpc();
            }
            e.TakeDamageServerRpc(D(dmg));
            // Bleed (Burn type — represents the bite wound)
            e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Burn,
                data != null ? data.chompBleedDuration : 3f,
                data != null ? data.chompBleedDPS : 18f,
                OwnerClientId);
            // Kill in territory — pride stacks
            if (e.currentHP.Value <= 0 && InOwnedTerritory())
                AddPrideStacks(2);
            return; // Only hit one target
        }
    }
    [ClientRpc]
    void TriggerBigChompClientRpc()
    {
        // Hook into Animator here — triggers the wide jaw animation
        GetComponent<Animator>()?.SetTrigger("BigChomp");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — THIS IS MINE
    // Places a territory zone at target location (max 2 active).
    // On placement: immediately roots and damages nearby enemies.
    // While zone is active:
    //   - Chompy gains passive bonuses (see PASSIVE above)
    //   - Enemies inside zone are slowed
    //   - Allies inside zone gain a small armor bonus
    // Zone lasts 12 seconds. Refreshes if Chompy re-enters it.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastThisIsMineServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.thisIsMineMP : 55f;
        int   maxZ   = data != null ? data.maxZones     : 2;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        if (claimedZones.Count >= maxZ)
        {
            // Can't place — notify player
            return;
        }
        wTimer = data != null ? data.thisIsMineCooldown : 20f;
        currentMP.Value -= mpCost;
        claimedZones.Add(target);
        activeZoneCount.Value++;
        // Immediate placement burst
        float burstRadius = data != null ? data.thisIsMineBurstRadius : 3f;
        var hits = Physics.OverlapSphere(target, burstRadius);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(data != null ? data.thisIsMineBurstDamage : 40f));
            e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Root, 1f, 0f, OwnerClientId);
        }
        StartCoroutine(TerritoryZoneLifetime(target));
    }
    IEnumerator TerritoryZoneLifetime(Vector3 center)
    {
        float lifetime    = data != null ? data.zoneLifetime    : 12f;
        float zoneRadius  = data != null ? data.zoneRadius      : 4f;
        float slowAmount  = data != null ? data.zoneSlowAmount  : 0.25f;
        float elapsed     = 0f;
        while (elapsed < lifetime)
        {
            // Refresh if Chompy is inside
            if (Vector3.Distance(transform.position, center) < zoneRadius)
                elapsed = Mathf.Max(0f, elapsed - Time.deltaTime * 0.5f);
            var hits = Physics.OverlapSphere(center, zoneRadius);
            foreach (var c in hits)
            {
                var u = c.GetComponent<BaseHero>();
                if (u == null) continue;
                if (u.OwnerClientId != OwnerClientId)
                {
                    // Slow enemies
                    u.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Slow, 0.2f, slowAmount, OwnerClientId);
                }
                else if (u != this)
                {
                    // Small armor bonus to allies
                    u.buffManager?.AddBuff("Zone_AllyArmor",
                        BuffType.ArmorBonus, 0.08f, 0.3f);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        claimedZones.Remove(center);
        if (activeZoneCount.Value > 0)
            activeZoneCount.Value--;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — CRUNCH
    // Charge forward. On hitting an enemy: deal damage and launch them
    // away from Chompy. If they hit a wall or terrain: bonus damage + stun.
    // Longer charge distance inside owned territory.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastCrunchServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.crunchMPCost : 55f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        eTimer = data != null ? data.crunchCooldown : 18f;
        currentMP.Value -= mpCost;
        StartCoroutine(Crunch(target));
    }
    IEnumerator Crunch(Vector3 target)
    {
        float chargeSpeed  = data != null ? data.crunchChargeSpeed  : 9f;
        float chargeDur    = data != null ? data.crunchDuration      : 0.25f;
        float crunchDmg    = data != null ? data.crunchDamage        : 90f;
        float wallBonusDmg = data != null ? data.crunchWallBonusDamage : 50f;
        float knockDist    = data != null ? data.crunchKnockbackDist : 3f;
        // Longer charge in territory
        if (InOwnedTerritory()) chargeDur *= 1.4f;
        Vector3 dir = (target - transform.position).normalized;
        dir.y = 0;
        var cc      = GetComponent<CharacterController>();
        float elapsed = 0f;
        BaseHero hitTarget = null;
        while (elapsed < chargeDur)
        {
            cc?.Move(dir * chargeSpeed * Time.deltaTime);
            if (hitTarget == null)
            {
                var hits = Physics.OverlapSphere(transform.position, 1.5f);
                foreach (var c in hits)
                {
                    var e = c.GetComponent<BaseHero>();
                    if (e != null && e.OwnerClientId != OwnerClientId)
                    { hitTarget = e; break; }
                }
            }
            if (hitTarget != null) break;
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (hitTarget == null) yield break;
        // Primary hit
        hitTarget.TakeDamageServerRpc(D(crunchDmg));
        // Launch them away
        Vector3 knockDir = (hitTarget.transform.position - transform.position).normalized;
        hitTarget.GetComponent<CharacterController>()?.Move(knockDir * knockDist);
        // Check for wall collision after knockback
        yield return new WaitForSeconds(0.08f);
        if (Physics.Raycast(hitTarget.transform.position, knockDir, 1f,
            LayerMask.GetMask("Default")))
        {
            // Wall hit — bonus damage + stun
            hitTarget.TakeDamageServerRpc(D(wallBonusDmg));
            hitTarget.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Stun,
                data != null ? data.crunchWallStunDuration : 1f,
                0f, OwnerClientId);
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — FEEDING FRENZY
    // Chompy enters a 6-second frenzy.
    // Territorial Pride stacks immediately set to 8.
    // All nearby enemies are continuously damaged and charmed toward Chompy.
    // Every kill during frenzy extends its duration by 1.5s (max 10s total).
    // On frenzy end: final slam deals bonus damage to all remaining nearby enemies.
    // Stage 2 jaw corruption peaks — teeth are very visible, very wrong.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastFeedingFrenzyServerRpc()
    {
        float mpCost = data != null ? data.frenzyMPCost : 100f;
        if (rTimer > 0 || currentMP.Value < mpCost || inFrenzy) return;
        rTimer = data != null ? data.frenzyCooldown : 115f;
        currentMP.Value -= mpCost;
        StartCoroutine(FeedingFrenzy());
    }
    IEnumerator FeedingFrenzy()
    {
        inFrenzy = true;
        // Force pride stacks to 8
        territorialPride.Value = Mathf.Max(territorialPride.Value, 8);
        float maxDur     = data != null ? data.frenzyMaxDuration   : 10f;
        float baseDur    = data != null ? data.frenzyBaseDuration   : 6f;
        float tickDmg    = data != null ? data.frenzyTickDamage     : 60f;
        float killExtend = data != null ? data.frenzyKillExtension  : 1.5f;
        float radius     = data != null ? data.frenzyRadius         : 5f;
        float finalDmg   = data != null ? data.frenzyFinalSlamDamage : 260f;
        float duration = baseDur;
        float elapsed  = 0f;
        // Frenzy buff — visual indicator for all players
        buffManager?.AddBuff("Frenzy_Active", BuffType.DamageBonus,
            0.15f + (territorialPride.Value * 0.02f), duration);
        while (elapsed < duration)
        {
            var hits = Physics.OverlapSphere(transform.position, radius);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                // Tick damage
                e.TakeDamageServerRpc(D(tickDmg) * Time.deltaTime);
                // Charm — pull enemies toward Chompy
                e.GetComponent<StatusEffectSystem>()?.ApplyCharmWithSource(
                    1.5f, transform);
                // Kill extends frenzy
                if (e.currentHP.Value <= 0)
                {
                    duration = Mathf.Min(duration + killExtend, maxDur);
                    AddPrideStacks(1);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Final slam — scaled by pride stacks
        float slamBonus = 1f + (territorialPride.Value * 0.04f);
        var finalHits = Physics.OverlapSphere(transform.position, radius * 0.6f);
        foreach (var c in finalHits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && e.OwnerClientId != OwnerClientId)
                e.TakeDamageServerRpc(D(finalDmg * slamBonus));
        }
        inFrenzy = false;
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Returns true if Chompy is inside any of their claimed zones.
    /// </summary>
    public bool InOwnedTerritory()
    {
        float radius = data != null ? data.zoneRadius : 4f;
        foreach (var zone in claimedZones)
        {
            if (Vector3.Distance(transform.position, zone) <= radius)
                return true;
        }
        return false;
    }
    /// <summary>
    /// Damage multiplier. Territory bonus + pride stack bonus + buff system.
    /// </summary>
    float D(float baseDmg)
    {
        float territory = InOwnedTerritory()
            ? 1f + (data != null ? data.territoryDamageBonus : 0.12f)
              + (territorialPride.Value * (data != null ? data.prideDamagePerStack : 0.02f))
            : 1f;
        float buffMult = buffManager?.GetDamageMultiplier() ?? 1f;
        return baseDmg * territory * buffMult;
    }
    void AddPrideStacks(int amount)
    {
        int max = data != null ? data.maxPrideStacks : 15;
        territorialPride.Value = Mathf.Min(territorialPride.Value + amount, max);
    }
    void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // ───  Public Accessors ────────────────────────────────────────────────────
    public float GetQCooldownPercent() => qTimer > 0 ? qTimer / (data != null ? data.chompCooldown       : 8f)   : 
0f;
    public float GetWCooldownPercent() => wTimer > 0 ? wTimer / (data != null ? data.thisIsMineCooldown  : 20f)  : 
0f;
    public float GetECooldownPercent() => eTimer > 0 ? eTimer / (data != null ? data.crunchCooldown      : 18f)  : 
0f;
    public float GetRCooldownPercent() => rTimer > 0 ? rTimer / (data != null ? data.frenzyCooldown      : 115f) : 
0f;
    public bool  IsInFrenzy()          => inFrenzy;
    public bool  IsInTerritory()       => InOwnedTerritory();
}
