// Assets/Scripts/Heroes/MadScientists/DrRotHero.cs
// Neon Strike — DR. ROT ("Progress At Any Cost")
// Lane:    MAD SCIENTISTS
// Role:    Mage / Poisoner
// Age:     60s
// Background: German-Ghanaian
// Faction: THE ARCHITECTURE (Rogue)
// Stage:   3 — self-administered. For research. He says.
//
// Created STRIKE. Regrets approximately 15% of that decision.
// Still working on increasing the percentage.
// Genuinely believes he is helping.
// The tragedy is that he might not be entirely wrong about everything —
// just enough wrong to have caused all of this.
//
// The laugh is genuine. Which is worse.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — FOR RESEARCH
//   +1 Compound stack when any poison he applied kills an enemy. Max 20.
//   Each stack: +2% ability power, +0.1s poison duration.
//   HUD: Compound stack counter displayed prominently (dev note: key to late-game).
//
// [Q] INJECT — Targeted, 6s CD, 600 range
//   30 (+40% AP) magic damage + poison 15 (+20% AP) DPS for 5s.
//   Second Inject on already-poisoned target: MUTATES —
//   doubles ALL remaining tick damage on that target.
//
// [W] CONTAMINATION CLOUD — Zone, 18s CD, 700 placement / 400 radius
//   Cloud lasts 5s. 20 (+30% AP) DPS inside.
//   New poison application every 1.5s to enemies inside.
//   Enemies who leave cloud: continue ticking for 2s.
//
// [E] EXPERIMENT — Self-Buff, 22s CD
//   Injects himself. For research.
//   4s: all poisons spread to 1 nearby enemy on application.
//   +25% move speed. Heals 60 HP over duration.
//   The laugh plays. Always.
//
// [R] FULL FORMULA — AOE Detonation, 140s CD, 1000 range
//   Detonates all active poison stacks on all enemies in range.
//   80 (+50% AP) magic damage per stack per enemy.
//   3+ stacks: root 1.5s (compound crystallizes).
//   Then reapplies full poison duration to all affected enemies.
//   His proudest work. He regrets it's necessary. Approximately 15%.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class DrRotHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Dr. Rot — Base Stats")]
    public float rotAP = 80f;
    // ──  Passive — For Research ────────────────────────────────────────────────
    [Header("Passive — For Research")]
    public NetworkVariable<int> compoundStacks = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public const int   MAX_COMPOUND_STACKS  = 20;
    public const float AP_PER_STACK         = 0.02f;  // +2% AP per stack
    public const float DURATION_PER_STACK   = 0.1f;   // +0.1s poison duration per stack
    // ──  Q — Inject ────────────────────────────────────────────────────────────
    [Header("Q — Inject")]
    public float injectDamage       = 30f;
    public float injectAPScaling    = 0.40f;
    public float poisonDPS          = 15f;
    public float poisonDPSAPScaling = 0.20f;
    public float poisonBaseDuration = 5f;
    public float qCooldown          = 6f;
    // ──  W — Contamination Cloud ───────────────────────────────────────────────
    [Header("W — Contamination Cloud")]
    public float cloudDPS           = 20f;
    public float cloudAPScaling     = 0.30f;
    public float cloudPoisonInterval= 1.5f;
    public float cloudDuration      = 5f;
    public float cloudRadius        = 4f;
    public float cloudLingerTime    = 2f;
    public float wCooldown          = 18f;
    // ──  E — Experiment ────────────────────────────────────────────────────────
    [Header("E — Experiment")]
    public float experimentDuration = 4f;
    public float experimentSpeedBonus = 0.25f;
    public float experimentHeal     = 60f;
    public float experimentSpreadRange = 5f;
    public float eCooldown          = 22f;
    // ──  R — Full Formula ──────────────────────────────────────────────────────
    [Header("R — Full Formula")]
    public float formulaDamagePerStack = 80f;
    public float formulaAPScaling      = 0.50f;
    public float formulaRootDuration   = 1.5f;
    public int   formulaRootStacks     = 3;
    public float rCooldown             = 140f;
    public float rRange                = 10f;
    // ──  Cooldowns ─────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Experiment buff state ─────────────────────────────────────────────────
    private bool  experimentActive;
    private float experimentTimer;
    // ──  Poison tracking ───────────────────────────────────────────────────────
    // Per-enemy poison data — this is the core of his kit
    private class PoisonData
    {
        public float dps;               // Current DPS (can double on mutation)
        public float remainingDuration; // How long left
        public int   stackCount;        // Number of separate applications
        public bool  mutated;           // Has been double-mutated
    }
    private Dictionary<ulong, PoisonData> activePoisonsById
        = new Dictionary<ulong, PoisonData>();
    // ──  Cloud linger tracking ─────────────────────────────────────────────────
    private HashSet<ulong> cloudLingeringTargets = new HashSet<ulong>();
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        abilityPower = rotAP;
        if (IsServer)
        {
            maxHP.Value     = 940f;
            currentHP.Value = 940f;
            maxMP.Value     = 520f;
            currentMP.Value = 520f;
        }
        moveSpeed   = 5.2f;
        attackRange = 6f;   // Ranged auto-attack
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickPoisons();
        TickExperiment();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  COMPOUND STACK PASSIVE
    // ─────────────────────────────────────────────────────────────────────────
    private void AddCompoundStack()
    {
        if (compoundStacks.Value >= MAX_COMPOUND_STACKS) return;
        compoundStacks.Value++;
        // Update AP based on stacks
        abilityPower = rotAP * (1f + compoundStacks.Value * AP_PER_STACK);
        CompoundStackClientRpc(compoundStacks.Value);
    }
    private float GetPoisonDuration()
        => poisonBaseDuration + compoundStacks.Value * DURATION_PER_STACK;
    [ClientRpc]
    private void CompoundStackClientRpc(int stacks)
    {
        // HUD: prominent compound counter update
        // VFX: subtle green pulse on Dr. Rot
        // Dev note: stacks are KEY to late-game payoff — make this visible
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
    //  Q — INJECT
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 30f) return;
        qTimer          = qCooldown;
        currentMP.Value -= 30f;
        BaseHero target = FindClosestEnemy(targetPos, 6f);
        if (target == null) return;
        // Initial magic damage
        float dmg = (injectDamage + abilityPower * injectAPScaling) * GetDamageMultiplier();
        target.TakeDamageServerRpc(dmg, DamageType.Magic);
        ulong targetId = target.OwnerClientId;
        if (activePoisonsById.ContainsKey(targetId))
        {
            // MUTATION — second inject on already-poisoned target
            var poison       = activePoisonsById[targetId];
            poison.dps      *= 2f;    // Double ALL remaining tick damage
            poison.mutated   = true;
            poison.stackCount++;
            MutationVFXClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId);
        }
        else
        {
            // Fresh poison application
            float dps      = poisonDPS + abilityPower * poisonDPSAPScaling;
            ApplyPoison(target, dps, GetPoisonDuration(), 1);
        }
        // Experiment: spread to nearby enemy
        if (experimentActive)
            SpreadPoison(target, targetPos);
        InjectVFXClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId);
    }
    private void ApplyPoison(BaseHero target, float dps, float duration, int stacks)
    {
        ulong id = target.OwnerClientId;
        activePoisonsById[id] = new PoisonData
        {
            dps              = dps,
            remainingDuration = duration,
            stackCount       = stacks,
            mutated          = false
        };
    }
    private void SpreadPoison(BaseHero originalTarget, Vector3 origin)
    {
        // Find a different nearby enemy to spread to
        Collider[] hits = Physics.OverlapSphere(origin, experimentSpreadRange);
        foreach (var col in hits)
        {
            BaseHero spreadTarget = col.GetComponent<BaseHero>();
            if (spreadTarget == null || !IsEnemy(spreadTarget)) continue;
            if (spreadTarget.OwnerClientId == originalTarget.OwnerClientId) continue;
            float dps = poisonDPS + abilityPower * poisonDPSAPScaling;
            ApplyPoison(spreadTarget, dps, GetPoisonDuration(), 1);
            SpreadVFXClientRpc(
                col.GetComponent<NetworkObject>().NetworkObjectId);
            break;
        }
    }
    [ClientRpc] private void InjectVFXClientRpc(ulong targetNetId)    { /* Syringe animation + green toxic VFX */ 
}
    [ClientRpc] private void MutationVFXClientRpc(ulong targetNetId)  { /* Bubbling mutation VFX — more aggressive 
green */ }
    [ClientRpc] private void SpreadVFXClientRpc(ulong targetNetId)    { /* Green tendril connecting original to 
spread target */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — CONTAMINATION CLOUD
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 55f) return;
        wTimer          = wCooldown;
        currentMP.Value -= 55f;
        StartCoroutine(ContaminationCloud(targetPos));
        CloudSpawnClientRpc(targetPos);
    }
    private IEnumerator ContaminationCloud(Vector3 center)
    {
        float   elapsed      = 0f;
        float   nextPoison   = 0f;
        var     inCloudSet   = new HashSet<ulong>();
        while (elapsed < cloudDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, cloudRadius);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                // Continuous DPS
                float dps = (cloudDPS + abilityPower * cloudAPScaling) * Time.deltaTime;
                enemy.TakeDamageServerRpc(dps, DamageType.Magic);
                // Track who's inside for linger
                inCloudSet.Add(enemy.OwnerClientId);
            }
            // Periodic poison application
            if (elapsed >= nextPoison)
            {
                nextPoison += cloudPoisonInterval;
                foreach (var col in hits)
                {
                    BaseHero enemy = col.GetComponent<BaseHero>();
                    if (enemy == null || !IsEnemy(enemy)) continue;
                    float dps2 = poisonDPS + abilityPower * poisonDPSAPScaling;
                    ApplyPoison(enemy, dps2, GetPoisonDuration(), 1);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Cloud expires — start linger on everyone who was inside
        foreach (ulong id in inCloudSet)
        {
            if (!cloudLingeringTargets.Contains(id))
            {
                cloudLingeringTargets.Add(id);
                StartCoroutine(CloudLinger(id));
            }
        }
        CloudExpireClientRpc(center);
    }
    private IEnumerator CloudLinger(ulong enemyClientId)
    {
        float elapsed = 0f;
        while (elapsed < cloudLingerTime)
        {
            // Apply poison tick during linger
            if (NetworkManager.Singleton.ConnectedClients.TryGetValue(
                enemyClientId, out var client))
            {
                BaseHero enemy = client.PlayerObject?.GetComponent<BaseHero>();
                if (enemy != null && IsEnemy(enemy))
                {
                    float dps = (cloudDPS + abilityPower * cloudAPScaling) * Time.deltaTime;
                    enemy.TakeDamageServerRpc(dps, DamageType.Magic);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        cloudLingeringTargets.Remove(enemyClientId);
    }
    [ClientRpc] private void CloudSpawnClientRpc(Vector3 pos)  { /* Toxic green cloud VFX */ }
    [ClientRpc] private void CloudExpireClientRpc(Vector3 pos) { /* Cloud dissipates */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — EXPERIMENT
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc()
    {
        if (eTimer > 0f || currentMP.Value < 50f) return;
        eTimer          = eCooldown;
        currentMP.Value -= 50f;
        experimentActive = true;
        experimentTimer  = experimentDuration;
        buffManager?.AddBuff("Experiment_Speed", BuffType.MoveSpeedBonus,
                              experimentSpeedBonus, experimentDuration);
        StartCoroutine(ExperimentHeal());
        ExperimentClientRpc(true);
    }
    private IEnumerator ExperimentHeal()
    {
        float elapsed  = 0f;
        float hpsPerSec = experimentHeal / experimentDuration;
        while (elapsed < experimentDuration && experimentActive)
        {
            Heal(hpsPerSec * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    private void TickExperiment()
    {
        if (!experimentActive) return;
        experimentTimer -= Time.deltaTime;
        if (experimentTimer <= 0f)
        {
            experimentActive = false;
            ExperimentClientRpc(false);
        }
    }
    [ClientRpc]
    private void ExperimentClientRpc(bool starting)
    {
        // Starting: Dr. Rot injects himself with visible enthusiasm
        // His coat glows slightly. He laughs.
        // The laugh is genuine. Which is worse.
        // Ending: glow fades. He's already taking notes.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — FULL FORMULA
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        if (rTimer > 0f || currentMP.Value < 110f) return;
        rTimer          = rCooldown;
        currentMP.Value -= 110f;
        FullFormulaClientRpc();
        StartCoroutine(FullFormulaRoutine());
    }
    private IEnumerator FullFormulaRoutine()
    {
        // Brief wind-up
        yield return new WaitForSeconds(0.5f);
        Collider[] hits = Physics.OverlapSphere(transform.position, rRange);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            ulong id = enemy.OwnerClientId;
            if (!activePoisonsById.ContainsKey(id)) continue;
            var poison    = activePoisonsById[id];
            int stacks    = poison.stackCount;
            // Detonate: damage per stack
            float dmgPerStack = (formulaDamagePerStack + abilityPower * formulaAPScaling)
                                * GetDamageMultiplier();
            float totalDmg    = dmgPerStack * stacks;
            enemy.TakeDamageServerRpc(totalDmg, DamageType.Magic);
            // 3+ stacks: root
            if (stacks >= formulaRootStacks)
            {
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Root, formulaRootDuration, 0f, OwnerClientId);
            }
            // Reapply full poison duration
            poison.remainingDuration = GetPoisonDuration();
            DetonateTargetClientRpc(
                enemy.GetComponent<NetworkObject>().NetworkObjectId, stacks);
        }
    }
    [ClientRpc]
    private void FullFormulaClientRpc()
    {
        // His proudest work.
        // Every active poison on the map starts glowing simultaneously.
        // For a half second before detonation the enemies can see them too.
        // Then it all goes off at once.
        // He regrets it's necessary. Approximately 15%.
    }
    [ClientRpc]
    private void DetonateTargetClientRpc(ulong targetNetId, int stackCount)
    {
        // Per-target detonation VFX — scales with stack count
        // 1-2 stacks: green burst
        // 3+ stacks: massive crystalline explosion + root visual
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  POISON TICK SYSTEM
    // ─────────────────────────────────────────────────────────────────────────
    private void TickPoisons()
    {
        var toRemove = new List<ulong>();
        foreach (var kvp in activePoisonsById)
        {
            ulong     id     = kvp.Key;
            PoisonData poison = kvp.Value;
            poison.remainingDuration -= Time.deltaTime;
            // Apply DPS tick
            if (NetworkManager.Singleton.ConnectedClients.TryGetValue(id, out var client))
            {
                BaseHero enemy = client.PlayerObject?.GetComponent<BaseHero>();
                if (enemy != null && IsEnemy(enemy))
                {
                    enemy.TakeDamageServerRpc(poison.dps * Time.deltaTime, DamageType.Magic);
                    // Check if this tick killed them
                    if (enemy.currentHP.Value <= 0f)
                    {
                        AddCompoundStack();
                        neonCurrency?.OnMinionKill(true); // Treat as kill reward
                    }
                }
            }
            if (poison.remainingDuration <= 0f)
                toRemove.Add(id);
        }
        foreach (var id in toRemove)
            activePoisonsById.Remove(id);
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        // Recalculate AP with compound stack bonus preserved
        abilityPower = (rotAP + level.Value * 4f)
                       * (1f + compoundStacks.Value * AP_PER_STACK);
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
    public int   GetCompoundStacks()    => compoundStacks.Value;
    public bool  IsExperimenting()      => experimentActive;
    public int   GetActivePoisonCount() => activePoisonsById.Count;
}
