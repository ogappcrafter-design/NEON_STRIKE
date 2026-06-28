// Assets/Scripts/Heroes/MadScientists/SpliceHero.cs
// Neon Strike — SPLICE | Assassin / Engineer
// Faction: THE ARCHITECTURE (Double Agent) | Corruption: Stage 2 (Modified cybernetics)
// "Hired to fix STRIKE, she found what they lost and kept it for her own endgame."
//
// SHE IMPROVED THE DESIGN.
//
// Design Notes:
// Splice is the most calculated character in the roster.
// Every ability has a setup and a payoff.
// She was Architecture — she still has their access codes.
// She is no longer Architecture — she used their tools against them.
// The cybernetics on her arm are not standard issue.
// She kept something. Nobody knows what it is yet.
// That's the endgame.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class SpliceHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public SpliceAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// OPTIMIZATION stacks (0-5).
    /// Built by landing ability hits.
    /// Consumed by Q for bonus damage and passive effects.
    /// Visible to enemies — they need to know when she's fully loaded.
    /// </summary>
    public NetworkVariable<int> optimizationStacks = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Number of active cyber mines on the map (max 3).
    /// </summary>
    public NetworkVariable<int> activeMineCount = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether WEAPONIZED is currently active.
    /// </summary>
    public NetworkVariable<bool> weaponizedActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether Splice has used her GHOST PROTOCOL this match.
    /// Architecture access codes — one use per match. See passive.
    /// </summary>
    public NetworkVariable<bool> ghostProtocolUsed = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float stackDecayTimer;
    private readonly List<Coroutine> mineCoroutines = new List<Coroutine>();
    // Tracks enemies she has marked with vulnerability (client IDs)
    private readonly HashSet<ulong> vulnerabilityMarked = new HashSet<ulong>();
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 1030f;
        float mp = data != null ? data.baseMP : 470f;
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
        UpdateOptimizationDecay();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — OPTIMIZED SYSTEMS
    //
    // Splice's cybernetic modifications are not Architecture standard.
    // She improved them. They learn from combat.
    //
    // OPTIMIZATION STACKS (0-5):
    // Built by landing any ability hit on an enemy (+1 per hit, max 5).
    // Each stack gives Precision Strike (Q) a damage bonus on next cast.
    // Stacks decay after 6 seconds without a hit.
    //
    // VULNERABILITY MARK:
    // Any enemy Splice dashes through (Q) receives a vulnerability mark
    // for 4 seconds. Marked enemies take +20% damage from ALL sources —
    // not just Splice. Her information is everyone's information now.
    //
    // GHOST PROTOCOL (Once per match):
    // Splice still has Architecture access codes.
    // Once per match, she can briefly broadcast as a friendly unit to
    // the enemy team's minimap — appearing as one of their own for 4 seconds.
    // Activated automatically when she enters stealth below 25% HP.
    // She didn't delete the credentials. She just stopped using them for them.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdateOptimizationDecay()
    {
        if (optimizationStacks.Value <= 0) return;
        float decayTime = data != null ? data.stackDecayTime : 6f;
        stackDecayTimer += Time.deltaTime;
        if (stackDecayTimer >= decayTime)
        {
            optimizationStacks.Value = Mathf.Max(0, optimizationStacks.Value - 1);
            stackDecayTimer = 0f;
        }
    }
    void AddOptimizationStack()
    {
        int max = data != null ? data.maxOptimizationStacks : 5;
        if (optimizationStacks.Value < max)
        {
            optimizationStacks.Value++;
            stackDecayTimer = 0f; // Reset decay on new stack
        }
    }
    void TriggerGhostProtocol()
    {
        if (ghostProtocolUsed.Value) return;
        if (currentHP.Value > maxHP.Value * 0.25f) return;
        ghostProtocolUsed.Value = true;
        StartCoroutine(GhostProtocol());
    }
    IEnumerator GhostProtocol()
    {
        float duration = data != null ? data.ghostProtocolDuration : 4f;
        GhostProtocolClientRpc(true);
        yield return new WaitForSeconds(duration);
        GhostProtocolClientRpc(false);
    }
    [ClientRpc]
    void GhostProtocolClientRpc(bool active)
    {
        // Toggle Architecture minimap broadcast
        // MinimapManager.Instance?.SetGhostProtocol(OwnerClientId, active);
        // While active: Splice appears as enemy-team-colored on enemy minimap
        Debug.Log($"[SPLICE GHOST PROTOCOL] Active: {active}. " +
                  "She still has the access codes.");
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastPrecisionStrikeServerRpc(targetPos); break;
            case 1: CastCyberMineServerRpc(targetPos);       break;
            case 2: CastSelfModifyServerRpc();               break;
            case 3: CastWeaponizedServerRpc();               break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — PRECISION STRIKE
    // Short-range cybernetic dash. Deals damage on hit.
    // Consumes Optimization stacks — each stack adds bonus damage.
    // Dashing THROUGH an enemy (not stopping on them) applies
    // VULNERABILITY MARK (+20% damage taken from all sources, 4s).
    // At max stacks (5): also silences the target briefly.
    // Cooldown reduces by 0.5s per Optimization stack consumed.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastPrecisionStrikeServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.precisionMPCost : 45f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        int stacks = optimizationStacks.Value;
        float baseCd = data != null ? data.precisionCooldown : 8f;
        float cdReduction = stacks * (data != null ? data.precisionCDPerStack : 0.5f);
        qTimer = Mathf.Max(baseCd - cdReduction, 3f);
        currentMP.Value -= mpCost;
        // Consume stacks
        int consumed = stacks;
        optimizationStacks.Value = 0;
        stackDecayTimer = 0f;
        StartCoroutine(PrecisionStrike(target, consumed));
    }
    IEnumerator PrecisionStrike(Vector3 target, int stacksConsumed)
    {
        float baseDmg     = data != null ? data.precisionDamage     : 95f;
        float stackBonus  = data != null ? data.precisionStackBonus : 0.2f;
        float dashDur     = data != null ? data.precisionDashDur    : 0.15f;
        float finalDmg = baseDmg * (1f + (stacksConsumed * stackBonus));
        bool  maxStack = stacksConsumed >= (data != null ? data.maxOptimizationStacks : 5);
        Vector3 startPos = transform.position;
        Vector3 dir = (target - transform.position).normalized;
        dir.y = 0;
        var cc = GetComponent<CharacterController>();
        float elapsed = 0f;
        HashSet<ulong> hitThisDash = new HashSet<ulong>();
        while (elapsed < dashDur)
        {
            cc?.Move(dir * (Vector3.Distance(startPos, target) / dashDur) * Time.deltaTime);
            // Hit check during dash
            var hits = Physics.OverlapSphere(transform.position, 1.5f);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                if (hitThisDash.Contains(e.OwnerClientId)) continue;
                hitThisDash.Add(e.OwnerClientId);
                e.TakeDamageServerRpc(D(finalDmg));
                AddOptimizationStack(); // Hit reward
                // Max stack silence
                if (maxStack)
                    e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Silence,
                        data != null ? data.precisionMaxStackSilence : 0.8f,
                        0f, OwnerClientId);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Vulnerability mark on enemies dashed through
        foreach (var id in hitThisDash)
        {
            if (!vulnerabilityMarked.Contains(id))
            {
                vulnerabilityMarked.Add(id);
                StartCoroutine(ApplyVulnerabilityMark(id));
            }
        }
    }
    IEnumerator ApplyVulnerabilityMark(ulong targetClientId)
    {
        float markDur = data != null ? data.vulnerabilityDuration : 4f;
        // Find the hero and apply mark
        var allHeroes = FindObjectsOfType<BaseHero>();
        foreach (var hero in allHeroes)
        {
            if (hero.OwnerClientId != targetClientId) continue;
            hero.buffManager?.AddBuff("Splice_VulnMark",
                BuffType.DamageBonus, -(data != null ? data.vulnerabilityBonus : 0.2f),
                markDur);
            break;
        }
        yield return new WaitForSeconds(markDur);
        vulnerabilityMarked.Remove(targetClientId);
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — CYBER MINE
    // Places an invisible triggered explosive at target location (max 3).
    // Arms after 1 second. Detonates 1.5 seconds after an enemy triggers it.
    // AOE damage on detonation. Knocks enemies away from blast.
    // Mine persists for 60 seconds if not triggered.
    // At max Optimization stacks when placed: mine is upgraded —
    //   larger radius, deals bonus damage, and applies a brief root.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastCyberMineServerRpc(Vector3 pos)
    {
        float mpCost = data != null ? data.mineMPCost : 60f;
        int   maxM   = data != null ? data.maxMines   : 3;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        if (activeMineCount.Value >= maxM) return;
        wTimer = data != null ? data.mineCooldown : 20f;
        currentMP.Value -= mpCost;
        bool upgraded = optimizationStacks.Value >=
            (data != null ? data.maxOptimizationStacks : 5);
        activeMineCount.Value++;
        var co = StartCoroutine(CyberMine(pos, upgraded));
        mineCoroutines.Add(co);
    }
    IEnumerator CyberMine(Vector3 pos, bool upgraded)
    {
        float armTime    = data != null ? data.mineArmTime    : 1f;
        float lifetime   = data != null ? data.mineLifetime   : 60f;
        float triggerR   = data != null ? data.mineTriggerRadius : 1f;
        float blastR     = data != null ? data.mineBlastRadius : 3.5f;
        float dmg        = data != null ? data.mineDamage     : 110f;
        if (upgraded) { blastR *= 1.4f; dmg *= 1.3f; }
        // Arming delay
        yield return new WaitForSeconds(armTime);
        float elapsed = 0f;
        while (elapsed < lifetime - armTime)
        {
            // Trigger check
            var triggers = Physics.OverlapSphere(pos, triggerR);
            bool triggered = false;
            foreach (var c in triggers)
            {
                var e = c.GetComponent<BaseHero>();
                if (e != null && e.OwnerClientId != OwnerClientId)
                { triggered = true; break; }
            }
            if (triggered)
            {
                // Detonation delay
                yield return new WaitForSeconds(
                    data != null ? data.mineDetonationDelay : 1.5f);
                Detonate(pos, blastR, dmg, upgraded);
                break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (activeMineCount.Value > 0)
            activeMineCount.Value--;
    }
    void Detonate(Vector3 pos, float radius, float damage, bool upgraded)
    {
        var hits = Physics.OverlapSphere(pos, radius);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            // Damage with falloff
            float dist    = Vector3.Distance(pos, e.transform.position);
            float falloff = Mathf.Lerp(1f, 0.5f, dist / radius);
            e.TakeDamageServerRpc(D(damage * falloff));
            // Knockback away from blast
            Vector3 knockDir = (e.transform.position - pos).normalized;
            e.GetComponent<CharacterController>()?.Move(knockDir * 3f);
            AddOptimizationStack(); // Successful mine = optimization data
            // Upgraded mine roots
            if (upgraded)
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Root, 1f, 0f, OwnerClientId);
        }
        DetonateClientRpc(pos, upgraded);
    }
    [ClientRpc]
    void DetonateClientRpc(Vector3 pos, bool upgraded)
    {
        // Trigger explosion VFX at position
        // Upgraded mines have a larger, brighter blast
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — SELF-MODIFICATION
    // Splice accesses her cybernetic modification suite mid-combat.
    // Heals herself. Upgrades her NEXT ability cast.
    // If below 25% HP: also resets Precision Strike cooldown AND
    //   triggers Ghost Protocol if not yet used this match.
    //
    // The upgrade varies by which ability is cast next:
    //   Q — +40% damage on next strike
    //   W — Mine placed is automatically upgraded regardless of stacks
    //   R — Weaponized duration extended by 2 seconds
    //
    // Splice designed this. She knows exactly what she's doing.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastSelfModifyServerRpc()
    {
        float mpCost = data != null ? data.selfModMPCost : 70f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        eTimer = data != null ? data.selfModCooldown : 25f;
        currentMP.Value -= mpCost;
        float healAmt = data != null ? data.selfModHeal : 110f;
        float stackMult = 1f + (optimizationStacks.Value *
            (data != null ? data.selfModStackHealBonus : 0.3f));
        Heal(healAmt * stackMult);
        AddOptimizationStack(); // Self-mod gives stack
        AddOptimizationStack(); // Two stacks — she improved the design
        // Low HP response
        bool lowHP = currentHP.Value < maxHP.Value * 0.25f;
        if (lowHP)
        {
            qTimer = 0f; // Reset Q
            TriggerGhostProtocol();
        }
        // Grant next-ability upgrade flag
        buffManager?.AddBuff("SelfMod_NextAbilityUpgrade",
            BuffType.DamageBonus, 0.4f, 8f);
        SelfModClientRpc(lowHP);
    }
    [ClientRpc]
    void SelfModClientRpc(bool lowHP)
    {
        GetComponent<Animator>()?.SetTrigger(lowHP ? "SelfModCritical" : "SelfMod");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — WEAPONIZED
    // The thing she kept activates.
    //
    // Splice goes fully operational for 7 seconds.
    // +25% move speed, +30% damage dealt.
    // Every ability cast during WEAPONIZED generates an additional
    // Optimization stack (her systems are running hot).
    //
    // On expiry: the accumulated energy detonates outward from Splice —
    // dealing damage to all nearby enemies based on how many stacks
    // she built during WEAPONIZED.
    //
    // Nobody knows what she kept. The detonation is a glimpse.
    // It doesn't look like Architecture technology.
    // It doesn't look like anything recognizable.
    // She improved the design.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWeaponizedServerRpc()
    {
        float mpCost = data != null ? data.weaponizedMPCost : 120f;
        if (rTimer > 0 || currentMP.Value < mpCost || weaponizedActive.Value) return;
        rTimer = data != null ? data.weaponizedCooldown : 120f;
        currentMP.Value -= mpCost;
        StartCoroutine(Weaponized());
    }
    IEnumerator Weaponized()
    {
        weaponizedActive.Value = true;
        float duration    = data != null ? data.weaponizedDuration     : 7f;
        float speedBonus  = data != null ? data.weaponizedSpeedBonus    : 0.25f;
        float damageBonus = data != null ? data.weaponizedDamageBonus   : 0.3f;
        float detonR      = data != null ? data.weaponizedDetonRadius   : 5f;
        float baseDetonDmg = data != null ? data.weaponizedBaseDetonDmg : 260f;
        float stackDetonScale = data != null ? data.weaponizedStackScale : 30f;
        buffManager?.AddBuff("Weaponized_Speed",  BuffType.MoveSpeedBonus, speedBonus,  duration);
        buffManager?.AddBuff("Weaponized_Damage", BuffType.DamageBonus,    damageBonus, duration);
        int stacksBuilt = 0;
        float elapsed   = 0f;
        while (elapsed < duration)
        {
            // Track stack building during weaponized
            // (Additional stack per ability is handled by checking stack count changes)
            elapsed += Time.deltaTime;
            yield return null;
        }
        stacksBuilt = optimizationStacks.Value;
        weaponizedActive.Value = false;
        // Detonation — scales with stacks built
        float detonDmg = baseDetonDmg + (stacksBuilt * stackDetonScale);
        var hits = Physics.OverlapSphere(transform.position, detonR);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            float dist    = Vector3.Distance(transform.position, e.transform.position);
            float falloff = Mathf.Lerp(1f, 0.6f, dist / detonR);
            e.TakeDamageServerRpc(D(detonDmg * falloff));
        }
        optimizationStacks.Value = 0;
        WeaponizedDetonateClientRpc(stacksBuilt);
    }
    [ClientRpc]
    void WeaponizedDetonateClientRpc(int stacksBuilt)
    {
        // Detonate VFX — color/intensity scales with stacks
        // The color is not Architecture white/blue. It's something else.
        GetComponent<Animator>()?.SetTrigger("WeaponizedDetonate");
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Damage multiplier. Optimization stacks add a compounding bonus.
    /// Weaponized status handled via buff system.
    /// </summary>
    float D(float baseDmg)
    {
        float stackBonus = 1f + (optimizationStacks.Value *
            (data != null ? data.passiveStackDamageBonus : 0.05f));
        float buffMult = buffManager?.GetDamageMultiplier() ?? 1f;
        return baseDmg * stackBonus * buffMult;
    }
    void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // ───  Public Accessors ────────────────────────────────────────────────────
    public float GetQCooldownPercent()    => qTimer > 0 ? qTimer / (data != null ? data.precisionCooldown  : 8f)   
: 0f;
    public float GetWCooldownPercent()    => wTimer > 0 ? wTimer / (data != null ? data.mineCooldown        : 
20f)  : 0f;
    public float GetECooldownPercent()    => eTimer > 0 ? eTimer / (data != null ? data.selfModCooldown     : 
25f)  : 0f;
    public float GetRCooldownPercent()    => rTimer > 0 ? rTimer / (data != null ? data.weaponizedCooldown  : 
120f) : 0f;
    public int   GetOptimizationStacks() => optimizationStacks.Value;
    public bool  IsWeaponizedActive()    => weaponizedActive.Value;
    public bool  IsGhostProtocolUsed()   => ghostProtocolUsed.Value;
}
