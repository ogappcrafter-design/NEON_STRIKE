// Assets/Scripts/Heroes/Temptresses/WidowEightHero.cs
// Neon Strike — WIDOW EIGHT ("The Beautiful Catastrophe")
// Lane:    TEMPTRESSES
// Role:    Assassin / Controller
// Faction: THE FRACTURED
// Stage:   4 — Crystallized neon limbs. Voluntary.
//          She retained her clarity of mind entirely.
//          That is what makes her exceptional.
//          That is what makes her terrifying.
//
// Her twin sister is PRISM. Prism is looking for a cure.
// Widow Eight already knows what she chose.
// The ability is called CHOSE TO STAY.
// Because she did.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — FULL CLARITY
//   +15% bonus damage per debuff currently on her target.
//   Eight secondary crystallized limbs deflect 8% incoming physical damage.
//   PRISM RIVALRY: when damaged by Prism, Widow Eight gains an extra
//   FULL CLARITY stack (+1 debuff counted) on Prism as the next target.
//   They make each other stronger and they both know it.
//
// [Q] EIGHT STRIKE — Multi-hit melee, 8s CD, 250 range
//   8 rapid hits. 15 (+20% AD) physical each.
//   Each hit applies 1 Venom stack. At 8 stacks: poisoned 5s at 20 DPS.
//
// [W] WEB LINE — Tether, 16s CD, 750 range
//   Tethers target for 3s. If they move >400 units away from tether origin:
//   yanked back to origin + stunned 1s + 60 (+50% AP) magic damage.
//
// [E] CRYSTALLIZE — Zone, 18s CD, 600 range / 400 radius
//   Crystallized terrain for 3s. 50% slow + 30 DPS.
//   SHATTERS at end: 80 (+60% AP) magic to all enemies inside.
//
// [R] CHOSE TO STAY — Transform, 120s CD
//   Full 8-limb deploy for 6s.
//   Basic attacks become ranged (500 range).
//   All abilities: +30% damage. Physical deflection: 8% →  20%.
//   Any enemy entering 800 range: auto-webbed (tethered 2s).
//   Duration end: limbs collapse inward — 200 (+80% AP) to all nearby.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class WidowEightHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Widow Eight — Base Stats")]
    public float widowAD = 72f;
    public float widowAP = 55f;
    // ──  Passive — Full Clarity ────────────────────────────────────────────────
    [Header("Passive — Full Clarity")]
    public float damagePerDebuff        = 0.15f;   // +15% per debuff on target
    public float physicalDeflection     = 0.08f;   // 8% physical deflect
    public float prismExtraStack        = 1f;      // +1 debuff count when hit by Prism
    // NetworkVariable so HUD can show deploy state
    public NetworkVariable<bool> isDeployed = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // ──  Venom tracking ────────────────────────────────────────────────────────
    private Dictionary<ulong, int>   venomStacks   = new Dictionary<ulong, int>();
    private Dictionary<ulong, float> venomTimers   = new Dictionary<ulong, float>();
    private const int   MAX_VENOM_STACKS = 8;
    private const float VENOM_DURATION   = 8f;  // stacks expire if not capped
    // ──  Q — Eight Strike ──────────────────────────────────────────────────────
    [Header("Q — Eight Strike")]
    public float eightStrikeDmgPerHit  = 15f;
    public float eightStrikeADScaling  = 0.20f;   // per hit
    public float poisonDPSAtMaxStacks  = 20f;
    public float poisonDuration        = 5f;
    public float qCooldown             = 8f;
    public float qRange                = 2.5f;
    // ──  W — Web Line ──────────────────────────────────────────────────────────
    [Header("W — Web Line")]
    public float webRange              = 7.5f;
    public float tetherDuration        = 3f;
    public float tetherBreakDistance   = 4f;    // 400 units →  4 world units
    public float yankDamage            = 60f;
    public float yankAPScaling         = 0.50f;
    public float yankStunDuration      = 1f;
    public float wCooldown             = 16f;
    // ──  E — Crystallize ───────────────────────────────────────────────────────
    [Header("E — Crystallize")]
    public float crystallizeRadius     = 4f;
    public float crystallizeSlowAmount = 0.50f;
    public float crystallizeDPS        = 30f;
    public float crystallizeDuration   = 3f;
    public float shatterDamage         = 80f;
    public float shatterAPScaling      = 0.60f;
    public float eCooldown             = 18f;
    // ──  R — Chose To Stay ─────────────────────────────────────────────────────
    [Header("R — Chose To Stay")]
    public float deployDuration        = 6f;
    public float deployDamageBonus     = 0.30f;
    public float deployDeflection      = 0.20f;  // replaces base 8%
    public float deployWebRadius       = 8f;     // 800 units
    public float deployWebDuration     = 2f;
    public float collapseDamage        = 200f;
    public float collapseAPScaling     = 0.80f;
    public float rCooldown             = 120f;
    // ──  Cooldowns ─────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Deploy state ──────────────────────────────────────────────────────────
    private float  deployTimer;
    private HashSet<ulong> deployWebbed = new HashSet<ulong>();
    // ──  Tether tracking ───────────────────────────────────────────────────────
    private class TetherData
    {
        public ulong    targetClientId;
        public Vector3  originPosition;  // where target was when tethered
        public float    expiry;
        public bool     triggered;
    }
    private List<TetherData> activeTethers = new List<TetherData>();
    // ──  Prism rivalry ─────────────────────────────────────────────────────────
    private bool  prismIsEnemy;
    private ulong prismClientId = ulong.MaxValue;
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        abilityPower     = widowAP;
        baseAttackDamage = widowAD;
        armor            = 22f;
        if (IsServer)
        {
            maxHP.Value     = 1080f;
            currentHP.Value = 1080f;
            maxMP.Value     = 460f;
            currentMP.Value = 460f;
            StartCoroutine(ScanForPrism());
        }
        moveSpeed   = 5.6f;
        attackRange = 2.5f;
    }
    private IEnumerator ScanForPrism()
    {
        yield return new WaitForSeconds(1.5f);
        var all = FindObjectsOfType<BaseHero>();
        foreach (var h in all)
        {
            if (h != null && h.GetType().Name == nameof(PrismHero) && IsEnemy(h))
            {
                prismIsEnemy  = true;
                prismClientId = h.OwnerClientId;
                PrismRivalryClientRpc();
                break;
            }
        }
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickVenom();
        TickTethers();
        TickDeploy();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  DAMAGE INTERCEPT — Prism rivalry + physical deflection
    // ─────────────────────────────────────────────────────────────────────────
    public new void TakeDamageServerRpc(float amount, DamageType type = DamageType.Physical)
    {
        if (!IsServer) return;
        // Physical deflection from crystallized limbs
        float effectiveDeflect = isDeployed.Value ? deployDeflection : physicalDeflection;
        if (type == DamageType.Physical)
            amount *= (1f - effectiveDeflect);
        base.TakeDamageServerRpc(amount, type);
    }
    // Called by PrismHero when her abilities hit Widow Eight
    public void OnHitByPrism()
    {
        if (!IsServer) return;
        // Prism damage to Widow Eight adds +1 to Prism's debuff count
        // for Full Clarity passive — stored as a flag, queried in GetFullClarityMult
        PrismHitVFXClientRpc();
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  FULL CLARITY MULTIPLIER
    // ─────────────────────────────────────────────────────────────────────────
    private float GetFullClarityMultiplier(BaseHero target)
    {
        if (target == null) return GetDamageMultiplier();
        StatusEffectSystem ses = target.GetComponent<StatusEffectSystem>();
        int debuffCount = 0;
        if (ses != null)
        {
            if (ses.isRooted.Value)            debuffCount++;
            if (ses.isStunned.Value)           debuffCount++;
            if (ses.isSilenced.Value)          debuffCount++;
            if (ses.isBlinded.Value)           debuffCount++;
            if (ses.isBurning.Value)           debuffCount++;
            if (ses.isCharmed.Value)           debuffCount++;
            if (ses.totalSlowAmount.Value > 0) debuffCount++;
        }
        // Venom stacks as debuffs
        if (venomStacks.ContainsKey(target.OwnerClientId))
            debuffCount += Mathf.Min(venomStacks[target.OwnerClientId], 3); // cap at 3 bonus
        // Prism rivalry: +1 extra stack when Prism is target
        if (prismIsEnemy && target.OwnerClientId == prismClientId)
            debuffCount += (int)prismExtraStack;
        float clarityMult = 1f + (debuffCount * damagePerDebuff);
        return GetDamageMultiplier() * (isDeployed.Value ? 1f + deployDamageBonus : 1f)
               * clarityMult;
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
    //  Q — EIGHT STRIKE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 40f) return;
        qTimer          = qCooldown;
        currentMP.Value -= 40f;
        BaseHero target = FindClosestEnemy(targetPos, qRange);
        if (target == null) return;
        StartCoroutine(EightStrikeRoutine(target));
    }
    private IEnumerator EightStrikeRoutine(BaseHero target)
    {
        EightStrikeVFXClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId);
        for (int i = 0; i < 8; i++)
        {
            if (target == null || target.currentHP.Value <= 0f) yield break;
            float dmg = (eightStrikeDmgPerHit + baseAttackDamage * eightStrikeADScaling)
                        * GetFullClarityMultiplier(target);
            target.TakeDamageServerRpc(dmg, DamageType.Physical);
            // Add venom stack
            AddVenomStack(target);
            yield return new WaitForSeconds(0.08f); // rapid-fire cadence
        }
    }
    private void AddVenomStack(BaseHero target)
    {
        ulong id = target.OwnerClientId;
        if (!venomStacks.ContainsKey(id)) venomStacks[id] = 0;
        venomStacks[id]++;
        venomTimers[id] = VENOM_DURATION;
        VenomStackClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId,
                             venomStacks[id]);
        // At 8 stacks: apply poison
        if (venomStacks[id] >= MAX_VENOM_STACKS)
        {
            target.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Burn, poisonDuration, poisonDPSAtMaxStacks, OwnerClientId);
            venomStacks.Remove(id);
            venomTimers.Remove(id);
            VenomMaxClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId);
        }
    }
    private void TickVenom()
    {
        var expired = new List<ulong>();
        var keys = new List<ulong>(venomTimers.Keys);
        foreach (var id in keys)
        {
            venomTimers[id] -= Time.deltaTime;
            if (venomTimers[id] <= 0f) expired.Add(id);
        }
        foreach (var id in expired)
        {
            venomStacks.Remove(id);
            venomTimers.Remove(id);
        }
    }
    [ClientRpc] private void EightStrikeVFXClientRpc(ulong targetNetId)          { /* 8-limb rapid strike VFX */ }
    [ClientRpc] private void VenomStackClientRpc(ulong targetNetId, int stacks)   { /* Venom stack indicator */ }
    [ClientRpc] private void VenomMaxClientRpc(ulong targetNetId)                 { /* Full venom burst →  poison 
VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — WEB LINE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 55f) return;
        BaseHero target = FindClosestEnemy(targetPos, webRange);
        if (target == null) return;
        wTimer          = wCooldown;
        currentMP.Value -= 55f;
        var tether = new TetherData
        {
            targetClientId = target.OwnerClientId,
            originPosition = target.transform.position,
            expiry         = Time.time + tetherDuration,
            triggered      = false
        };
        activeTethers.Add(tether);
        WebLineVFXClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId,
                             tether.originPosition);
    }
    private void TickTethers()
    {
        for (int i = activeTethers.Count - 1; i >= 0; i--)
        {
            var tether = activeTethers[i];
            if (Time.time > tether.expiry || tether.triggered)
            {
                activeTethers.RemoveAt(i);
                continue;
            }
            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
                tether.targetClientId, out var client)) continue;
            BaseHero enemy = client.PlayerObject?.GetComponent<BaseHero>();
            if (enemy == null) continue;
            float dist = Vector3.Distance(enemy.transform.position, tether.originPosition);
            if (dist >= tetherBreakDistance)
            {
                // YANK — pull back to origin
                enemy.transform.position = tether.originPosition;
                float dmg = (yankDamage + abilityPower * yankAPScaling)
                            * GetFullClarityMultiplier(enemy);
                enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Stun, yankStunDuration, 0f, OwnerClientId);
                tether.triggered = true;
                YankVFXClientRpc(enemy.GetComponent<NetworkObject>().NetworkObjectId,
                                  tether.originPosition);
            }
        }
    }
    [ClientRpc] private void WebLineVFXClientRpc(ulong targetNetId, Vector3 origin) { /* Web thread VFX */ }
    [ClientRpc] private void YankVFXClientRpc(ulong targetNetId, Vector3 snapPos)   { /* Yank snap VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — CRYSTALLIZE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        if (eTimer > 0f || currentMP.Value < 60f) return;
        eTimer          = eCooldown;
        currentMP.Value -= 60f;
        StartCoroutine(CrystallizeRoutine(targetPos));
        CrystallizeSpawnClientRpc(targetPos);
    }
    private IEnumerator CrystallizeRoutine(Vector3 center)
    {
        float elapsed = 0f;
        while (elapsed < crystallizeDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, crystallizeRadius);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                enemy.TakeDamageServerRpc(
                    crystallizeDPS * Time.deltaTime * GetFullClarityMultiplier(enemy),
                    DamageType.Magic);
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, 0.3f, crystallizeSlowAmount, OwnerClientId);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // SHATTER
        Collider[] finalHits = Physics.OverlapSphere(center, crystallizeRadius);
        foreach (var col in finalHits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            float dmg = (shatterDamage + abilityPower * shatterAPScaling)
                        * GetFullClarityMultiplier(enemy);
            enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
        }
        ShatterVFXClientRpc(center);
    }
    [ClientRpc] private void CrystallizeSpawnClientRpc(Vector3 pos) { /* Crystal terrain zone VFX */ }
    [ClientRpc] private void ShatterVFXClientRpc(Vector3 pos)        { /* Explosion shatter VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — CHOSE TO STAY
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc()
    {
        if (rTimer > 0f || currentMP.Value < 100f || isDeployed.Value) return;
        rTimer          = rCooldown;
        currentMP.Value -= 100f;
        StartCoroutine(ChoseToStayRoutine());
    }
    private IEnumerator ChoseToStayRoutine()
    {
        isDeployed.Value = true;
        deployTimer      = deployDuration;
        deployWebbed.Clear();
        DeployClientRpc(true);
        float elapsed = 0f;
        while (elapsed < deployDuration)
        {
            // Auto-web any enemy entering range
            Collider[] hits = Physics.OverlapSphere(transform.position, deployWebRadius);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                if (deployWebbed.Contains(enemy.OwnerClientId)) continue;
                deployWebbed.Add(enemy.OwnerClientId);
                enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Root, deployWebDuration, 0f, OwnerClientId);
                AutoWebClientRpc(enemy.GetComponent<NetworkObject>().NetworkObjectId);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // COLLAPSE — limbs retract inward
        Collider[] collapseHits = Physics.OverlapSphere(transform.position, deployWebRadius * 0.6f);
        foreach (var col in collapseHits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !IsEnemy(enemy)) continue;
            float dmg = (collapseDamage + abilityPower * collapseAPScaling)
                        * GetFullClarityMultiplier(enemy);
            enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
        }
        isDeployed.Value = false;
        DeployClientRpc(false);
    }
    private void TickDeploy()
    {
        if (!isDeployed.Value) return;
        deployTimer -= Time.deltaTime;
    }
    [ClientRpc]
    private void DeployClientRpc(bool deploying)
    {
        // deploying=true: full 8-limb crystalline expansion
        // The transformation animation needs to be slow enough to be seen
        // but not so slow it's punishing — per dev notes
        // This is one of the most visually impressive moments in the game.
        // She chose this. The animation should feel like a choice.
        //
        // deploying=false: limbs collapse inward
        // The sound is the most important part of the collapse.
    }
    [ClientRpc] private void AutoWebClientRpc(ulong targetNetId)    { /* Web strand snap VFX */ }
    [ClientRpc]
    private void PrismRivalryClientRpc()
    {
        if (NetworkManager.Singleton.LocalClientId != OwnerClientId) return;
        HUDManager hud = FindObjectOfType<HUDManager>();
        // Widow Eight knows Prism is here.
        // She knew before the match started.
        // No surprise. No grief visible. Just clarity.
        hud?.ShowSystemMessage("She's looking for you.");
    }
    [ClientRpc] private void PrismHitVFXClientRpc() { /* Subtle light fracture on hit from Prism */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        baseAttackDamage = widowAD + level.Value * 4f;
        abilityPower     = widowAP + level.Value * 3f;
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
    public float GetQCooldownRatio()       => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio()       => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio()       => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio()       => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public bool  IsDeployed()              => isDeployed.Value;
    public int   GetVenomStacks(ulong id)  => venomStacks.ContainsKey(id) ? venomStacks[id] : 0;
}
