// Assets/Scripts/Heroes/Babies/NineHero.cs
// Neon Strike — NINE | Skirmisher / Trickster
// Faction: THE LOST | Corruption: Stage 2 (Probability manipulation)
// "Father's youngest child; survivor guilt from the brother who died saving him."
// He doesn't remember his real name.
// He has been called Nine since he was eight years old.
// Nine lives. Nine chances. Nine times something should have killed him and didn't.
// He doesn't know why he keeps surviving.
// He just does.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class NineHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public NineAbilityData data;
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// LUCKY stacks (0-3).
    /// Build passively over time and from kills/assists.
    /// At 3 stacks: Q chains, W always hits, E is perfectly accurate.
    /// The gold sparkles are his Stage 2 corruption manifest.
    /// </summary>
    public NetworkVariable<int> luckyStacks = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether ELEVEN YEARS is currently active.
    /// During it: probability field fully active, all abilities enhanced.
    /// </summary>
    public NetworkVariable<bool> elevenYearsActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether Father is on Nine's team this match.
    /// Neither of them knows why it feels right.
    /// Passive stack generation is faster when true.
    /// Set by GameManager on match start.
    /// </summary>
    public NetworkVariable<bool> fatherOnTeam = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float passiveStackTimer;
    private float recentKillTimer; // Tracks time since last kill for stack burst
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        float hp = data != null ? data.baseHP : 990f;
        float mp = data != null ? data.baseMP : 450f;
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = data != null ? data.baseMoveSpeed : 6.0f;
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdateLuckyPassive();
        UpdateKillTimer();
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — PROBABILITY FIELD
    //
    // Nine's Stage 2 corruption manifests as genuine luck.
    // Not perceived luck. Actual, measurable statistical deviation.
    // The research team that documented him stopped publishing their findings
    // because the numbers made no sense.
    //
    // LUCKY STACKS (0-3):
    // - Build passively at a random interval (every 4-8 seconds, one stack).
    // - Build faster when Father is on Nine's team.
    //   Neither of them knows why. The data just shows it happens.
    // - +1 stack on kill or assist.
    // - Max 3. At max stacks, golden sparkles visible on Nine's model.
    //
    // STACK EFFECTS:
    //   1 stack — Q chains to 2 enemies, E variance reduced 50%
    //   2 stacks — Q chains to 3 enemies, W roll weighted toward good outcomes
    //   3 stacks — Q chains to 4 enemies, E perfectly accurate, W always jackpot
    //
    // NEAR-DEATH RESPONSE:
    // The first time Nine reaches 1 HP in a match without dying
    // (i.e. something that should have killed him doesn't),
    // he immediately gains 3 Lucky stacks.
    // His brother's death gave him a debt he doesn't know how to pay.
    // His body pays it differently — by refusing to stop.
    // ─────────────────────────────────────────────────────────────────────────
    private bool nearDeathTriggered = false;
    void UpdateLuckyPassive()
    {
        int max = data != null ? data.maxLuckyStacks : 3;
        if (luckyStacks.Value >= max) return;
        // Passive stack build — random interval
        float baseInterval = data != null ? data.passiveStackInterval : 6f;
        float fatherBonus  = fatherOnTeam.Value ? 0.6f : 1f; // Faster with Father
        passiveStackTimer += Time.deltaTime;
        float threshold = Random.Range(
            baseInterval * 0.6f * fatherBonus,
            baseInterval * 1.4f * fatherBonus);
        if (passiveStackTimer >= threshold)
        {
            luckyStacks.Value++;
            passiveStackTimer = 0f;
            if (fatherOnTeam.Value)
                FatherResonanceClientRpc(); // Subtle golden spark VFX
        }
    }
    void UpdateKillTimer()
    {
        if (recentKillTimer > 0)
            recentKillTimer -= Time.deltaTime;
    }
    // Called by kill system when Nine gets a kill or assist
    public void OnKillOrAssist()
    {
        if (!IsServer) return;
        int max = data != null ? data.maxLuckyStacks : 3;
        if (luckyStacks.Value < max)
            luckyStacks.Value++;
        recentKillTimer = 3f;
    }
    // Called when Nine is hit to near-death
    public override void TakeDamageServerRpc(float amount)
    {
        base.TakeDamageServerRpc(amount);
        if (!nearDeathTriggered && currentHP.Value <= 1f && currentHP.Value > 0f)
        {
            nearDeathTriggered = true;
            luckyStacks.Value = data != null ? data.maxLuckyStacks : 3;
            NearDeathClientRpc();
        }
    }
    [ClientRpc]
    void NearDeathClientRpc()
    {
        // Burst of golden sparkles — the probability field protecting him
        GetComponent<Animator>()?.SetTrigger("NearDeath");
    }
    [ClientRpc]
    void FatherResonanceClientRpc()
    {
        // Subtle warm gold spark — they don't know why
        GetComponent<Animator>()?.SetTrigger("FatherResonance");
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastLuckyShotServerRpc(targetPos); break;
            case 1: CastRollDiceServerRpc(targetPos);  break;
            case 2: CastScatterDashServerRpc(targetPos); break;
            case 3: CastElevenYearsServerRpc();        break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — LUCKY SHOT
    // Fires a probability bolt at the target.
    // Always hits the primary target.
    // Chains to additional enemies based on Lucky stacks:
    //   0 stacks — 1 target (primary only)
    //   1 stack  — chains to 1 additional target
    //   2 stacks — chains to 2 additional targets
    //   3 stacks — chains to 3 additional targets (4 total)
    // Each chain does 50% of primary damage.
    // The chain order is slightly random — Nine doesn't fully control it.
    // That's the point.
    // Consuming max stacks: primary hit also briefly stuns.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastLuckyShotServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.luckyShotMPCost : 38f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        qTimer = data != null ? data.luckyShotCooldown : 7f;
        currentMP.Value -= mpCost;
        int stacks = luckyStacks.Value;
        bool maxStacks = stacks >= (data != null ? data.maxLuckyStacks : 3);
        // Reduce stacks (not consume fully — luck is renewable)
        if (stacks > 0) luckyStacks.Value--;
        StartCoroutine(LuckyShot(target, stacks, maxStacks));
    }
    IEnumerator LuckyShot(Vector3 target, int stacks, bool maxStacks)
    {
        float baseDmg    = data != null ? data.luckyShotDamage    : 65f;
        float chainDmg   = baseDmg * (data != null ? data.luckyShotChainPct : 0.5f);
        float searchR    = data != null ? data.luckyShotChainRadius : 7f;
        float dmgMult    = 1f + (stacks * (data != null ? data.luckyShotStackMult : 0.15f));
        // Primary hit
        var primaryHits = Physics.OverlapSphere(target, 1.5f);
        BaseHero firstHit = null;
        foreach (var c in primaryHits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(baseDmg * dmgMult));
            if (maxStacks)
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun,
                    data != null ? data.luckyShotMaxStackStun : 0.7f,
                    0f, OwnerClientId);
            firstHit = e;
            break;
        }
        if (firstHit == null || stacks == 0) yield break;
        // Chain hits — random order among nearby enemies
        var chainCandidates = new List<BaseHero>();
        var nearby = Physics.OverlapSphere(target, searchR);
        foreach (var c in nearby)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId || e == firstHit) continue;
            chainCandidates.Add(e);
        }
        // Shuffle — Nine doesn't fully control where luck goes
        for (int i = chainCandidates.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (chainCandidates[i], chainCandidates[j]) = (chainCandidates[j], chainCandidates[i]);
        }
        int chains = Mathf.Min(stacks, chainCandidates.Count);
        for (int i = 0; i < chains; i++)
        {
            yield return new WaitForSeconds(0.1f); // Visible chain delay
            chainCandidates[i].TakeDamageServerRpc(D(chainDmg * dmgMult));
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — ROLL THE DICE
    // Nine throws probability at a target.
    // The outcome is random but weighted by Lucky stacks:
    //
    //   OUTCOMES (base weights, modified by stacks):
    //   STUN    — base 35% chance | +15% per stack
    //   ROOT    — base 30% chance | +10% per stack
    //   SLOW    — base 20% chance | -10% per stack (luck reduces boring results)
    //   NOTHING — base 15% chance | -15% per stack (luck eliminates whiffs)
    //
    // At 3 stacks: STUN guaranteed (100%).
    // Regardless of outcome: Nine always gains a Lucky stack from the
    // attempt. Even when the dice miss, he learns something.
    //
    // On NOTHING result: damage is still applied (he throws the dice
    // itself at them as a last resort).
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRollDiceServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.diceMPCost : 45f;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        wTimer = data != null ? data.diceCooldown : 18f;
        currentMP.Value -= mpCost;
        int stacks = luckyStacks.Value;
        // Roll the dice
        int outcome = RollOutcome(stacks);
        var hits = Physics.OverlapSphere(target, 1.5f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            float baseDmg = data != null ? data.diceDamage : 50f;
            e.TakeDamageServerRpc(D(baseDmg));
            switch (outcome)
            {
                case 0: // STUN
                    e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Stun,
                        data != null ? data.diceStunDuration : 0.8f,
                        0f, OwnerClientId);
                    break;
                case 1: // ROOT
                    e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Root,
                        data != null ? data.diceRootDuration : 1f,
                        0f, OwnerClientId);
                    break;
                case 2: // SLOW
                    e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Slow,
                        data != null ? data.diceSlowDuration : 2f,
                        data != null ? data.diceSlowAmount   : 0.4f,
                        OwnerClientId);
                    break;
                case 3: // NOTHING — damage already applied above
                    break;
            }
            break; // Single target
        }
        // Always gain a lucky stack — even from failure
        int max = data != null ? data.maxLuckyStacks : 3;
        if (luckyStacks.Value < max)
            luckyStacks.Value++;
        RollResultClientRpc(outcome);
        yield return null;
    }
    IEnumerator EmptyCoroutine() { yield return null; }
    int RollOutcome(int stacks)
    {
        int max = data != null ? data.maxLuckyStacks : 3;
        if (stacks >= max) return 0; // Max stacks: guaranteed stun
        // Weighted random
        float stunChance    = 0.35f + (stacks * 0.15f);
        float rootChance    = 0.30f + (stacks * 0.10f);
        float slowChance    = 0.20f - (stacks * 0.10f);
        // Nothing = remainder
        float roll = Random.value;
        if (roll < stunChance)            return 0; // Stun
        if (roll < stunChance + rootChance) return 1; // Root
        if (roll < stunChance + rootChance + slowChance) return 2; // Slow
        return 3; // Nothing
    }
    [ClientRpc]
    void RollResultClientRpc(int outcome)
    {
        string[] outcomes = { "STUN", "ROOT", "SLOW", "NOTHING" };
        GetComponent<Animator>()?.SetTrigger($"Dice_{outcomes[outcome]}");
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — SCATTER DASH
    // Nine dashes in approximately the target direction.
    // The direction has a random variance — he doesn't always go
    // exactly where he wants. That's the corruption.
    // But at 3 Lucky stacks: variance is zero. He goes exactly where he aims.
    // For one moment, probability obeys him completely.
    //
    // Deals damage to any enemy he passes through.
    // After the dash: brief speed boost.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastScatterDashServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.scatterMPCost : 45f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        eTimer = data != null ? data.scatterCooldown : 14f;
        currentMP.Value -= mpCost;
        int stacks = luckyStacks.Value;
        int max    = data != null ? data.maxLuckyStacks : 3;
        // Direction variance — less at more stacks
        float maxVariance = data != null ? data.scatterMaxVariance : 0.3f;
        float variance    = stacks >= max ? 0f :
            maxVariance * (1f - (stacks / (float)max));
        Vector3 intendedDir = (target - transform.position).normalized;
        intendedDir.y = 0;
        Vector3 actualDir = Vector3.Lerp(
            intendedDir,
            new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)).normalized,
            variance).normalized;
        StartCoroutine(ScatterDash(actualDir, stacks >= max));
    }
    IEnumerator ScatterDash(Vector3 dir, bool perfect)
    {
        float speed    = data != null ? data.scatterSpeed    : 4.5f;
        float duration = data != null ? data.scatterDuration : 0.2f;
        float dmg      = data != null ? data.scatterDamage   : 75f;
        var cc = GetComponent<CharacterController>();
        float elapsed  = 0f;
        var hit = new HashSet<ulong>();
        while (elapsed < duration)
        {
            cc?.Move(dir * (speed / duration) * Time.deltaTime);
            var hits = Physics.OverlapSphere(transform.position, 1.5f);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                if (hit.Contains(e.OwnerClientId)) continue;
                hit.Add(e.OwnerClientId);
                e.TakeDamageServerRpc(D(dmg));
                // Perfect dash stuns briefly
                if (perfect)
                    e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Stun, 0.4f, 0f, OwnerClientId);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Post-dash speed boost
        float boostDur = data != null ? data.scatterBoostDuration : 1.5f;
        buffManager?.AddBuff("Scatter_SpeedBoost",
            BuffType.MoveSpeedBonus,
            data != null ? data.scatterBoostAmount : 0.25f,
            boostDur);
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — ELEVEN YEARS
    // He has been running for eleven years.
    // He doesn't know what he's running from.
    // He doesn't know what he's running toward.
    // He just knows he's still here.
    //
    // Lucky stacks immediately set to maximum.
    // Massive probability burst erupts from Nine — damages nearby enemies,
    // heals nearby allies.
    // For 11 seconds after cast: Nine's probability field is fully active.
    //   - All abilities enhanced as if at max stacks regardless of actual stacks.
    //   - Lucky stacks regenerate twice as fast.
    //   - Every ability that hits an enemy generates a Lucky stack.
    //
    // The 11 seconds is not a coincidence.
    // That's how old he was when his brother died saving him.
    // He has been trying to deserve it ever since.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastElevenYearsServerRpc()
    {
        float mpCost = data != null ? data.elevenYearsMPCost : 100f;
        if (rTimer > 0 || currentMP.Value < mpCost || elevenYearsActive.Value) return;
        rTimer = data != null ? data.elevenYearsCooldown : 120f;
        currentMP.Value -= mpCost;
        StartCoroutine(ElevenYears());
    }
    IEnumerator ElevenYears()
    {
        elevenYearsActive.Value = true;
        // Set stacks to max
        luckyStacks.Value = data != null ? data.maxLuckyStacks : 3;
        float radius      = data != null ? data.elevenYearsRadius    : 6f;
        float enemyDmg    = data != null ? data.elevenYearsDamage    : 260f;
        float allyHeal    = data != null ? data.elevenYearsHeal      : 160f;
        float duration    = data != null ? data.elevenYearsDuration  : 11f;
        float healMult    = buffManager?.GetHealingMultiplier() ?? 1f;
        // Initial burst
        var hits = Physics.OverlapSphere(transform.position, radius);
        foreach (var c in hits)
        {
            var u = c.GetComponent<BaseHero>();
            if (u == null || u == this) continue;
            if (u.OwnerClientId == OwnerClientId)
                u.Heal(allyHeal * healMult);
            else
                u.TakeDamageServerRpc(D(enemyDmg));
        }
        ElevenYearsActivateClientRpc();
        // 11 second probability field — everything enhanced
        float elapsed = 0f;
        while (elapsed < duration)
        {
            // Keep stacks topped during the field
            int max = data != null ? data.maxLuckyStacks : 3;
            if (Time.frameCount % 60 == 0 && luckyStacks.Value < max)
                luckyStacks.Value++;
            elapsed += Time.deltaTime;
            yield return null;
        }
        elevenYearsActive.Value = false;
        luckyStacks.Value = 0; // Field expires — stacks reset
        ElevenYearsExpireClientRpc();
    }
    [ClientRpc]
    void ElevenYearsActivateClientRpc()
    {
        // Full golden sparkle storm around Nine
        // The probability field visible as an aura
        GetComponent<Animator>()?.SetTrigger("ElevenYears");
    }
    [ClientRpc]
    void ElevenYearsExpireClientRpc()
    {
        // Sparkles fade — he's still here
        GetComponent<Animator>()?.SetTrigger("ElevenYearsEnd");
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Damage multiplier. Lucky stacks add compounding bonus.
    /// ElevenYears active treats stacks as always maxed.
    /// </summary>
    float D(float baseDmg)
    {
        int effectiveStacks = elevenYearsActive.Value
            ? (data != null ? data.maxLuckyStacks : 3)
            : luckyStacks.Value;
        float stackBonus = 1f + (effectiveStacks *
            (data != null ? data.stackDamageBonus : 0.1f));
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
    public float GetQCooldownPercent()  => qTimer > 0 ? qTimer / (data != null ? data.luckyShotCooldown   : 7f)   
: 0f;
    public float GetWCooldownPercent()  => wTimer > 0 ? wTimer / (data != null ? data.diceCooldown        : 18f)  
: 0f;
    public float GetECooldownPercent()  => eTimer > 0 ? eTimer / (data != null ? data.scatterCooldown     : 14f)  
: 0f;
    public float GetRCooldownPercent()  => rTimer > 0 ? rTimer / (data != null ? data.elevenYearsCooldown : 120f) 
: 0f;
    public int   GetLuckyStacks()       => luckyStacks.Value;
    public bool  IsElevenYearsActive()  => elevenYearsActive.Value;
    public bool  IsFatherOnTeam()       => fatherOnTeam.Value;
}
