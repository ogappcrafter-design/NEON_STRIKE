// Assets/Scripts/Heroes/Angels/LumenHero.cs
// Neon Strike — LUMEN | Healer / Tank Hybrid
// Faction: THE REMNANTS | Corruption: Stage 1 (Metabolizing STRIKE uniquely)
// "A gentle giant who lost his family and decided to keep everyone else's alive."
//
// LIGHT IN THE ABSOLUTE DARK.
//
// Design Notes:
// Lumen is the immovable support. He is not fast. He is not clever.
// He made a decision and he is keeping it.
// His Stage 1 corruption metabolizes STRIKE differently than anyone else —
// warm amber glow instead of neon. His body is turning the poison into light.
// His ultimate — I DECIDED — is the most costly ability in the game.
// He drops himself to 1 HP to save everyone around him.
// He does it without hesitation. He already decided.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class LumenHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public LumenAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// WARMTH stacks (0-8). Built by healing allies.
    /// Each stack increases Lumen's own armor and heal power slightly.
    /// Lumen gets stronger the more he gives. That's the whole character.
    /// </summary>
    public NetworkVariable<int> warmthStacks = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether I DECIDED is currently active.
    /// Locked to true during the cast — prevents stacking.
    /// </summary>
    public NetworkVariable<bool> iDecidedActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether Lumen's GOLDEN WALL is currently active.
    /// Allies inside the wall know they're safe.
    /// </summary>
    public NetworkVariable<bool> wallActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float warmthDecayTimer;
    private int totalHealsGiven; // Tracks for passive milestone
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 1350f;
        float mp = data != null ? data.baseMP : 460f;
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 4.8f;
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdateWarmthPassive();
        UpdateAmberGlow();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — AMBER WARMTH
    //
    // Lumen metabolizes STRIKE differently. His corruption doesn't burn —
    // it warms. Stage 1 gives him warmth instead of hunger.
    //
    // Mechanic:
    // Every time Lumen heals an ally, he builds a WARMTH stack (max 8).
    // Each stack provides:
    //   - +3% armor bonus (Lumen gets harder to kill as he heals more)
    //   - +2% healing power (the more he heals, the better he gets at it)
    //
    // Stacks decay slowly when Lumen hasn't healed anyone for 8 seconds.
    //
    // MILESTONE: At 50 total heals given in a match, Lumen's amber glow
    // visibly intensifies — his corruption stage visual upgrades.
    // (Visual only — no mechanical change. Just acknowledgment.)
    //
    // PASSIVE AURA: Allies within 5 units of Lumen receive 5% bonus
    // healing from all sources (not just Lumen). He makes the world
    // around him safer just by being there.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdateWarmthPassive()
    {
        // Passive healing aura for nearby allies
        float auraRadius = data != null ? data.passiveAuraRadius : 5f;
        float auraBonus  = data != null ? data.passiveAuraHealBonus : 0.05f;
        var nearby = Physics.OverlapSphere(transform.position, auraRadius);
        foreach (var c in nearby)
        {
            var a = c.GetComponent<BaseHero>();
            if (a == null || a == this || a.OwnerClientId != OwnerClientId) continue;
            a.buffManager?.AddBuff("Lumen_Aura_Heal", BuffType.HealingBonus, auraBonus, 0.5f);
        }
        // Warmth stack decay
        int maxW = data != null ? data.maxWarmthStacks : 8;
        if (warmthStacks.Value <= 0) return;
        warmthDecayTimer += Time.deltaTime;
        float decayTime = data != null ? data.warmthDecayTime : 8f;
        if (warmthDecayTimer >= decayTime)
        {
            warmthDecayTimer = 0f;
            warmthStacks.Value = Mathf.Max(0, warmthStacks.Value - 1);
        }
        // Apply warmth stack bonuses
        float armorBonus = warmthStacks.Value * (data != null ? data.warmthArmorPerStack : 0.03f);
        float healBonus  = warmthStacks.Value * (data != null ? data.warmthHealPerStack  : 0.02f);
        buffManager?.AddBuff("Warmth_Armor", BuffType.ArmorBonus,    armorBonus, 0.5f);
        buffManager?.AddBuff("Warmth_Heal",  BuffType.HealingBonus,  healBonus,  0.5f);
    }
    void UpdateAmberGlow()
    {
        // Milestone visual trigger at 50 heals
        if (totalHealsGiven == 50)
            AmberGlowIntensifyClientRpc();
    }
    [ClientRpc]
    void AmberGlowIntensifyClientRpc()
    {
        // Trigger intensified amber glow shader on Lumen's model
        GetComponent<Animator>()?.SetTrigger("AmberIntensify");
    }
    // Called whenever Lumen successfully heals someone
    void OnHealGiven()
    {
        totalHealsGiven++;
        warmthDecayTimer = 0f; // Reset decay on heal
        int max = data != null ? data.maxWarmthStacks : 8;
        if (warmthStacks.Value < max)
            warmthStacks.Value++;
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastWarmthServerRpc(targetPos);    break;
            case 1: CastGoldenWallServerRpc(targetPos); break;
            case 2: CastAnchorServerRpc();             break;
            case 3: CastIDecidedServerRpc();           break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — WARMTH
    // Lumen sends a pulse of amber light toward the target.
    // Heals the first ally it reaches.
    // If the ally is below 30% HP: heal is doubled (triage priority).
    // If no ally is in range: Lumen heals himself (he doesn't waste it).
    // Builds 1 Warmth stack per cast.
    // Short cooldown — this is his bread and butter.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWarmthServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.warmthMPCost : 50f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        qTimer = data != null ? data.warmthCooldown : 8f;
        currentMP.Value -= mpCost;
        float healAmt   = data != null ? data.warmthHeal : 130f;
        float healMult  = buffManager?.GetHealingMultiplier() ?? 1f;
        // Find nearest ally in range
        var hits = Physics.OverlapSphere(target, data != null ? data.warmthRadius : 7f);
        BaseHero bestTarget = null;
        float    lowestHP   = Mathf.Infinity;
        foreach (var c in hits)
        {
            var a = c.GetComponent<BaseHero>();
            if (a == null || a.OwnerClientId != OwnerClientId) continue;
            // Prioritize lowest HP
            if (a.currentHP.Value < lowestHP)
            { lowestHP = a.currentHP.Value; bestTarget = a; }
        }
        if (bestTarget != null)
        {
            bool critical = bestTarget.currentHP.Value < bestTarget.maxHP.Value * 0.3f;
            float finalHeal = critical ? healAmt * 2f : healAmt;
            finalHeal *= healMult;
            bestTarget.Heal(finalHeal);
            OnHealGiven();
            WarmthHealClientRpc(bestTarget.NetworkObjectId, critical);
        }
        else
        {
            Heal(healAmt * healMult);
            OnHealGiven();
        }
    }
    [ClientRpc]
    void WarmthHealClientRpc(ulong targetId, bool critical)
    {
        // Trigger heal VFX — amber pulse on target
        // Critical heal gets a brighter burst
        GetComponent<Animator>()?.SetTrigger(critical ? "WarmthCritical" : "Warmth");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — GOLDEN WALL
    // Lumen places himself as a barrier.
    // Creates a 3-second zone at the target location.
    // Allies inside: healed per second, +10% armor.
    // Enemies inside: slowed, take minor damage per second.
    // Lumen can cast this on himself — he becomes the wall.
    // While active, Lumen cannot use Q (he's committed to the wall).
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastGoldenWallServerRpc(Vector3 pos)
    {
        float mpCost = data != null ? data.wallMPCost : 60f;
        if (wTimer > 0 || currentMP.Value < mpCost || wallActive.Value) return;
        wTimer = data != null ? data.wallCooldown : 20f;
        currentMP.Value -= mpCost;
        wallActive.Value = true;
        StartCoroutine(GoldenWall(pos));
    }
    IEnumerator GoldenWall(Vector3 center)
    {
        float duration   = data != null ? data.wallDuration   : 3f;
        float radius     = data != null ? data.wallRadius     : 3.5f;
        float allyHPS    = data != null ? data.wallAllyHPS    : 40f;
        float enemyDPS   = data != null ? data.wallEnemyDPS   : 20f;
        float elapsed    = 0f;
        float healMult   = buffManager?.GetHealingMultiplier() ?? 1f;
        while (elapsed < duration)
        {
            var hits = Physics.OverlapSphere(center, radius);
            foreach (var c in hits)
            {
                var u = c.GetComponent<BaseHero>();
                if (u == null) continue;
                if (u.OwnerClientId == OwnerClientId)
                {
                    u.Heal(allyHPS * healMult * Time.deltaTime);
                    u.buffManager?.AddBuff("GoldenWall_Armor",
                        BuffType.ArmorBonus, 0.1f, 0.3f);
                    if (u != this) OnHealGiven();
                }
                else
                {
                    u.TakeDamageServerRpc(enemyDPS * Time.deltaTime);
                    u.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Slow, 0.2f, 0.3f, OwnerClientId);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        wallActive.Value = false;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — ANCHOR
    // Lumen roots himself in place for 2 seconds.
    // While rooted:
    //   - Heals nearby allies per second (more than Warmth tick)
    //   - Damages nearby enemies per second
    //   - Takes 30% reduced damage (he chose to be here)
    // He cannot move but he can still cast Q.
    // This is the ability of someone who plants their feet.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastAnchorServerRpc()
    {
        float mpCost = data != null ? data.anchorMPCost : 65f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        eTimer = data != null ? data.anchorCooldown : 16f;
        currentMP.Value -= mpCost;
        StartCoroutine(Anchor());
    }
    IEnumerator Anchor()
    {
        float duration   = data != null ? data.anchorDuration  : 2f;
        float radius     = data != null ? data.anchorRadius    : 4f;
        float allyHPS    = data != null ? data.anchorAllyHPS   : 35f;
        float enemyDPS   = data != null ? data.anchorEnemyDPS  : 50f;
        float healMult   = buffManager?.GetHealingMultiplier() ?? 1f;
        // Root Lumen
        GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
            StatusEffectType.Root, duration, 0f, OwnerClientId);
        // Damage reduction while anchored
        buffManager?.AddBuff("Anchor_DR", BuffType.ArmorBonus, 0.3f, duration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            var hits = Physics.OverlapSphere(transform.position, radius);
            foreach (var c in hits)
            {
                var u = c.GetComponent<BaseHero>();
                if (u == null) continue;
                if (u.OwnerClientId == OwnerClientId)
                {
                    u.Heal(allyHPS * healMult * Time.deltaTime);
                    if (u != this) OnHealGiven();
                }
                else
                {
                    u.TakeDamageServerRpc(enemyDPS * Time.deltaTime);
                    u.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Slow, 0.2f, 0.45f, OwnerClientId);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — I DECIDED
    // The most costly ability in the game.
    //
    // Lumen drops himself to 1 HP.
    // In return: every ally within 10 units is healed for 45% of their max HP.
    // Every enemy within 10 units takes significant damage.
    // Then: Lumen regenerates — healing back to 40% HP over 4 seconds.
    //
    // He cannot die during the regeneration phase.
    //   (HP is locked at 1 minimum until regen completes.)
    //
    // This ability has no cooldown in the traditional sense.
    // If Lumen drops himself to 1 HP and there is no one nearby to save,
    // it still works. He still does it. Because he already decided.
    //
    // The decision was made before the match started.
    // Before The Strip. Before STRIKE.
    // When he lost his family and looked around and saw
    // everyone else about to lose theirs.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastIDecidedServerRpc()
    {
        float mpCost = data != null ? data.iDecidedMPCost : 130f;
        if (rTimer > 0 || currentMP.Value < mpCost || iDecidedActive.Value) return;
        rTimer = data != null ? data.iDecidedCooldown : 150f;
        currentMP.Value -= mpCost;
        StartCoroutine(IDecided());
    }
    IEnumerator IDecided()
    {
        iDecidedActive.Value = true;
        float allyHealPct = data != null ? data.iDecidedAllyHealPct  : 0.45f;
        float enemyDmg    = data != null ? data.iDecidedEnemyDamage   : 150f;
        float enemyHPPct  = data != null ? data.iDecidedEnemyHPDmgPct : 0.3f;
        float radius      = data != null ? data.iDecidedRadius        : 10f;
        float regenDur    = data != null ? data.iDecidedRegenDuration : 4f;
        float regenTarget = maxHP.Value  * (data != null ? data.iDecidedRegenPct : 0.4f);
        float healMult    = buffManager?.GetHealingMultiplier() ?? 1f;
        // Drop to 1 HP
        currentHP.Value = 1f;
        IDecidedActivateClientRpc();
        // Heal allies, damage enemies
        var hits = Physics.OverlapSphere(transform.position, radius);
        foreach (var c in hits)
        {
            var u = c.GetComponent<BaseHero>();
            if (u == null || u == this) continue;
            if (u.OwnerClientId == OwnerClientId)
            {
                u.Heal(u.maxHP.Value * allyHealPct * healMult);
                OnHealGiven();
            }
            else
            {
                u.TakeDamageServerRpc(enemyDmg + (u.currentHP.Value * enemyHPPct));
            }
        }
        // Regeneration phase — cannot die during this
        float healPerTick  = regenTarget / regenDur;
        float elapsed      = 0f;
        while (elapsed < regenDur)
        {
            // Lock HP floor at 1 during regen
            if (currentHP.Value < 1f) currentHP.Value = 1f;
            Heal(healPerTick * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        iDecidedActive.Value = false;
        IDecidedCompleteClientRpc();
    }
    [ClientRpc]
    void IDecidedActivateClientRpc()
    {
        // Trigger ambient light burst — golden explosion outward
        // All nearby screens briefly wash amber
        GetComponent<Animator>()?.SetTrigger("IDecided");
    }
    [ClientRpc]
    void IDecidedCompleteClientRpc()
    {
        // Regen complete — amber glow settles
        GetComponent<Animator>()?.SetTrigger("IDecidedRegen");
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
    public float GetQCooldownPercent() => qTimer > 0 ? qTimer / (data != null ? data.warmthCooldown    : 8f)   : 
0f;
    public float GetWCooldownPercent() => wTimer > 0 ? wTimer / (data != null ? data.wallCooldown      : 20f)  : 
0f;
    public float GetECooldownPercent() => eTimer > 0 ? eTimer / (data != null ? data.anchorCooldown    : 16f)  : 
0f;
    public float GetRCooldownPercent() => rTimer > 0 ? rTimer / (data != null ? data.iDecidedCooldown  : 150f) : 
0f;
    public int   GetWarmthStacks()     => warmthStacks.Value;
    public bool  IsAnchored()          => eTimer > (data != null ? data.anchorCooldown - data.anchorDuration : 
14f);
    public bool  IsIDecidedActive()    => iDecidedActive.Value;
    public bool  IsWallActive()        => wallActive.Value;
}
