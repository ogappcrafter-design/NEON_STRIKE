// Assets/Scripts/Heroes/CutieMenaces/WidgetHero.cs
// Neon Strike — WIDGET ("Smallest Engineer in the Strip")
// Lane:    CUTIE MENACES
// Role:    Builder / Support
// Age:     20
// Background: South Indian, Non-binary
// Faction: THE CATHEDRAL WATCH (founder)
// Stage:   None. Completely terrified of STRIKE.
//          Has built a containment suit to ensure it never touches them.
//
// Built their mechanical arm at age 12 after a factory accident
// nobody was held accountable for.
// Building a machine to reverse Stage 5 corruption
// because their mother is Cathedral and they refuse to accept she's gone.
// DR. ROT thinks it's impossible.
// Widget is beginning to make him uncertain.
//
// ──  KIT ─────────────────────────────────────────────────────────────────────
//
// PASSIVE — MECHANICAL ARM
//   Extended attack range (175 vs 125 standard).
//   Each basic attack: Overclock stack on target (max 5).
//   At 5 stacks: next incoming ability damage to target +25%.
//
// [Q] DEPLOY SENTRY — Structure, 20s CD, 600 placement
//   Autonomous turret. 25 (+30% AP) DPS. 150 HP.
//   Max 2 active. Recalling refunds 40% cooldown.
//
// [W] CONTAINMENT FIELD — Zone, 24s CD, 700 range / 350 radius
//   5s zone. STRIKE corruption abilities suppressed (−60% effectiveness).
//   15 (+scaling) DPS to all enemies inside.
//   Widget's fear of STRIKE is the source of their best weapon.
//
// [E] ARM GRAPPLE — Hook, 16s CD, 750 range
//   Terrain hit: Widget pulls themselves to it at high speed.
//   Enemy hit: pulls them toward Widget + 70 (+50% AP) magic + 0.6s stun.
//
// [R] REVERSAL ENGINE — AOE, 140s CD, 700 range
//   4s. STRIKE enemies: corruption abilities completely disabled.
//   60 (+40% AP) DPS as STRIKE energy drains from them.
//   Drained energy →  200 HP shield for Widget + nearby allies.
//   DR. ROT RIVALRY: deals +40% damage to Dr. Rot specifically.
//   Narrative: This is the machine they are building for their mother.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class WidgetHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Widget — Base Stats")]
    public float widgetAP = 65f;
    // ──  Passive — Overclock stacks ────────────────────────────────────────────
    [Header("Passive — Mechanical Arm")]
    public int   maxOverclockStacks    = 5;
    public float overclockDamageBuff   = 0.25f;  // +25% on next ability hit
    private Dictionary<ulong, int>   overclockStacks = new Dictionary<ulong, int>();
    private HashSet<ulong>           overclockReady  = new HashSet<ulong>();
    // ──  Q — Deploy Sentry ─────────────────────────────────────────────────────
    [Header("Q — Deploy Sentry")]
    public float sentryDamage          = 25f;
    public float sentryHP              = 150f;
    public int   maxSentries           = 2;
    public float sentryRecallCDRefund  = 0.40f;
    public float qCooldown             = 20f;
    public GameObject sentryPrefab;
    private List<SentryTurret> activeSentries = new List<SentryTurret>();
    // ──  W — Containment Field ─────────────────────────────────────────────────
    [Header("W — Containment Field")]
    public float containmentDPS        = 15f;
    public float containmentAPScaling  = 0.25f;
    public float containmentRadius     = 3.5f;
    public float containmentDuration   = 5f;
    public float strikeSuppressionPct  = 0.60f;  // 60% reduction to STRIKE abilities
    public float wCooldown             = 24f;
    // ──  E — Arm Grapple ───────────────────────────────────────────────────────
    [Header("E — Arm Grapple")]
    public float grappleDamage         = 70f;
    public float grappleAPScaling      = 0.50f;
    public float grappleStunDuration   = 0.6f;
    public float grappleRange          = 7.5f;
    public float grappleSpeed          = 20f;
    public float eCooldown             = 16f;
    // ──  R — Reversal Engine ───────────────────────────────────────────────────
    [Header("R — Reversal Engine")]
    public float reversalDPS           = 60f;
    public float reversalAPScaling     = 0.40f;
    public float reversalRadius        = 7f;
    public float reversalDuration      = 4f;
    public float reversalShieldAmount  = 200f;
    public float drRotDamageBonus      = 0.40f;  // +40% to Dr. Rot specifically
    public float rCooldown             = 140f;
    // ──  Cooldowns ─────────────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Dr. Rot rival reference ───────────────────────────────────────────────
    private BaseHero drRotEnemy;
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        abilityPower = widgetAP;
        if (IsServer)
        {
            maxHP.Value     = 960f;
            currentHP.Value = 960f;
            maxMP.Value     = 500f;
            currentMP.Value = 500f;
            StartCoroutine(ScanForDrRot());
        }
        moveSpeed   = 5.3f;
        attackRange = 1.75f; // Extended mechanical arm range
    }
    private IEnumerator ScanForDrRot()
    {
        yield return new WaitForSeconds(1.5f);
        var all = FindObjectsOfType<BaseHero>();
        foreach (var h in all)
        {
            if (h != null && h.GetType().Name == nameof(DrRotHero) && IsEnemy(h))
            {
                drRotEnemy = h;
                DrRotRivalryClientRpc();
                break;
            }
        }
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        activeSentries.RemoveAll(s => s == null);
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  OVERCLOCK PASSIVE — called on basic attack
    // ─────────────────────────────────────────────────────────────────────────
    public void OnBasicAttackHit(BaseHero target)
    {
        if (!IsServer || target == null) return;
        ulong id = target.OwnerClientId;
        if (!overclockStacks.ContainsKey(id)) overclockStacks[id] = 0;
        overclockStacks[id]++;
        OverclockVFXClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId,
                               overclockStacks[id]);
        if (overclockStacks[id] >= maxOverclockStacks)
        {
            overclockStacks.Remove(id);
            overclockReady.Add(id);
            OverclockReadyClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId);
        }
    }
    /// <summary>Call when an ability damages a target — consume Overclock if ready.</summary>
    public float ConsumeOverclock(BaseHero target)
    {
        if (!IsServer || target == null) return 1f;
        ulong id = target.OwnerClientId;
        if (!overclockReady.Contains(id)) return 1f;
        overclockReady.Remove(id);
        return 1f + overclockDamageBuff;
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
            case 3: CastRServerRpc(targetPosition); break;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  Q — DEPLOY SENTRY / RECALL
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        // If we have sentries and press Q near one — recall it
        SentryTurret nearest = FindNearestSentry(targetPos, 2f);
        if (nearest != null)
        {
            RecallSentry(nearest);
            return;
        }
        // Deploy new sentry
        if (qTimer > 0f || currentMP.Value < 55f) return;
        if (activeSentries.Count >= maxSentries) return;
        qTimer          = qCooldown;
        currentMP.Value -= 55f;
        if (sentryPrefab != null)
        {
            var go = Instantiate(sentryPrefab, targetPos, Quaternion.identity);
            var no = go.GetComponent<NetworkObject>();
            no?.Spawn();
            SentryTurret sentry = go.GetComponent<SentryTurret>();
            sentry?.Initialize(sentryDamage, abilityPower, OwnerClientId, sentryHP, this);
            if (sentry != null) activeSentries.Add(sentry);
        }
        else
        {
            // No prefab — placeholder sentry for testing
            Debug.Log($"[Widget] Sentry deployed at {targetPos} — assign sentryPrefab in Inspector.");
        }
        SentryDeployVFXClientRpc(targetPos);
    }
    private void RecallSentry(SentryTurret sentry)
    {
        // Refund 40% of cooldown
        qTimer = Mathf.Max(0f, qTimer - qCooldown * sentryRecallCDRefund);
        sentry.Recall();
    }
    private SentryTurret FindNearestSentry(Vector3 pos, float range)
    {
        SentryTurret nearest = null;
        float minDist = range;
        foreach (var s in activeSentries)
        {
            if (s == null) continue;
            float d = Vector3.Distance(pos, s.transform.position);
            if (d < minDist) { minDist = d; nearest = s; }
        }
        return nearest;
    }
    public void OnSentryDestroyed(SentryTurret sentry) => activeSentries.Remove(sentry);
    public void OnSentryRecalled(SentryTurret sentry)  => activeSentries.Remove(sentry);
    [ClientRpc] private void SentryDeployVFXClientRpc(Vector3 pos) { /* Deploy animation */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — CONTAINMENT FIELD
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 70f) return;
        wTimer          = wCooldown;
        currentMP.Value -= 70f;
        StartCoroutine(ContainmentFieldRoutine(targetPos));
        ContainmentFieldVFXClientRpc(targetPos);
    }
    private IEnumerator ContainmentFieldRoutine(Vector3 center)
    {
        float elapsed = 0f;
        while (elapsed < containmentDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, containmentRadius);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                // DPS
                float dps = (containmentDPS + abilityPower * containmentAPScaling)
                            * Time.deltaTime * GetDamageMultiplier();
                dps *= ConsumeOverclock(enemy);
                enemy.TakeDamageServerRpc(dps, DamageType.Magic);
                // STRIKE suppression — debuff corruption ability effectiveness
                enemy.buffManager?.AddBuff("ContainmentField_StrikeSuppress",
                    BuffType.DamageBonus, -strikeSuppressionPct, 0.3f);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    [ClientRpc] private void ContainmentFieldVFXClientRpc(Vector3 pos)
    {
        // Containment field — Widget's fear of STRIKE made into architecture
        // Blue-white containment ring. Clean. Precise.
        // Everything inside it gets quieter.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — ARM GRAPPLE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        if (eTimer > 0f || currentMP.Value < 50f) return;
        eTimer          = eCooldown;
        currentMP.Value -= 50f;
        StartCoroutine(ArmGrappleRoutine(targetPos));
    }
    private IEnumerator ArmGrappleRoutine(Vector3 targetPos)
    {
        Vector3 dir = (targetPos - transform.position).normalized;
        // Raycast to find what we hit
        RaycastHit hit;
        bool hitSomething = Physics.Raycast(transform.position + Vector3.up * 0.5f,
                                             dir, out hit, grappleRange);
        if (!hitSomething)
        {
            // Missed — no effect, but no cooldown refund (skill expression)
            ArmGrappleMissClientRpc();
            yield break;
        }
        BaseHero enemy = hit.collider.GetComponent<BaseHero>();
        if (enemy != null && IsEnemy(enemy))
        {
            // ENEMY HIT — pull them toward Widget
            float dmg = (grappleDamage + abilityPower * grappleAPScaling)
                        * GetDamageMultiplier()
                        * ConsumeOverclock(enemy);
            enemy.TakeDamageServerRpc(dmg, DamageType.Magic);
            // Stun
            enemy.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Stun, grappleStunDuration, 0f, OwnerClientId);
            // Pull enemy to Widget's position
            float pullTime = 0.3f;
            float elapsed  = 0f;
            Vector3 start  = enemy.transform.position;
            Vector3 end    = transform.position + dir * 1.5f;
            while (elapsed < pullTime)
            {
                if (enemy == null) break;
                enemy.transform.position = Vector3.Lerp(start, end, elapsed / pullTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
            ArmGrappleHitClientRpc(
                enemy.GetComponent<NetworkObject>().NetworkObjectId, false);
        }
        else
        {
            // TERRAIN HIT — pull Widget to it
            Vector3 hookPos   = hit.point;
            float   pullTime  = Vector3.Distance(transform.position, hookPos) / grappleSpeed;
            float   elapsed   = 0f;
            Vector3 startPos  = transform.position;
            while (elapsed < pullTime)
            {
                transform.position = Vector3.Lerp(startPos, hookPos, elapsed / pullTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
            ArmGrappleTerrainClientRpc(hookPos);
        }
    }
    [ClientRpc] private void ArmGrappleMissClientRpc()                        { }
    [ClientRpc] private void ArmGrappleHitClientRpc(ulong targetNetId, bool terrain) { }
    [ClientRpc] private void ArmGrappleTerrainClientRpc(Vector3 pos)          { }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — REVERSAL ENGINE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc(Vector3 targetPos)
    {
        if (rTimer > 0f || currentMP.Value < 120f) return;
        rTimer          = rCooldown;
        currentMP.Value -= 120f;
        StartCoroutine(ReversalEngineRoutine(targetPos));
        ReversalEngineStartClientRpc(targetPos);
    }
    private IEnumerator ReversalEngineRoutine(Vector3 center)
    {
        float elapsed       = 0f;
        float totalDrained  = 0f;
        while (elapsed < reversalDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, reversalRadius);
            foreach (var col in hits)
            {
                BaseHero enemy = col.GetComponent<BaseHero>();
                if (enemy == null || !IsEnemy(enemy)) continue;
                // Only Stage 1+ gets the full treatment
                CorruptionSystem cs = enemy.GetComponent<CorruptionSystem>();
                bool hasStage = cs != null && cs.currentStage.Value >= 1;
                float dps = (reversalDPS + abilityPower * reversalAPScaling)
                            * Time.deltaTime * GetDamageMultiplier();
                // Dr. Rot rivalry — 40% bonus damage
                if (enemy == drRotEnemy)
                {
                    dps *= (1f + drRotDamageBonus);
                    // He created what they're trying to undo.
                }
                if (hasStage)
                {
                    // Completely disable corruption abilities
                    enemy.buffManager?.AddBuff("ReversalEngine_Suppress",
                        BuffType.DamageBonus, -1.0f, 0.3f); // near-total suppress
                    // Full DPS to Stage characters
                    enemy.TakeDamageServerRpc(dps, DamageType.Magic);
                    totalDrained += dps;
                }
                else
                {
                    // Non-stage enemies still take partial damage
                    enemy.TakeDamageServerRpc(dps * 0.5f, DamageType.Magic);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        // Convert drained energy to shields for Widget + nearby allies
        float shieldPerAlly = Mathf.Min(reversalShieldAmount, totalDrained * 0.5f);
        shieldPerAlly       = Mathf.Max(shieldPerAlly, 100f); // floor
        Collider[] allyHits = Physics.OverlapSphere(center, reversalRadius);
        foreach (var col in allyHits)
        {
            BaseHero ally = col.GetComponent<BaseHero>();
            if (ally == null || (!IsAlly(ally) && ally != this)) continue;
            ally.buffManager?.AddBuff("ReversalEngine_Shield",
                BuffType.ArmorBonus, shieldPerAlly / 150f, 4f);
        }
        ReversalEngineEndClientRpc(shieldPerAlly);
    }
    [ClientRpc]
    private void ReversalEngineStartClientRpc(Vector3 pos)
    {
        // The machine Widget is building. Right here. Right now.
        // It drains STRIKE energy from corrupted enemies.
        // It converts that energy into protection for allies.
        // It is not finished. It is getting closer.
        // Their mother is Stage 5. They are not giving up.
    }
    [ClientRpc]
    private void ReversalEngineEndClientRpc(float shieldAmount)
    {
        // The shields pulse outward from the center.
        // The machine powered down. Widget made notes.
        // They will make it stronger.
        // Dr. Rot thinks it's impossible.
        // Widget is beginning to make him uncertain.
    }
    [ClientRpc]
    private void DrRotRivalryClientRpc()
    {
        if (NetworkManager.Singleton.LocalClientId != OwnerClientId) return;
        HUDManager hud = FindObjectOfType<HUDManager>();
        // No announcement. Just quiet acknowledgment.
        // He created what they're trying to undo.
        hud?.ShowSystemMessage("He's here.");
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  VFX HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    [ClientRpc] private void OverclockVFXClientRpc(ulong targetNetId, int stacks)  { }
    [ClientRpc] private void OverclockReadyClientRpc(ulong targetNetId)             { }
    // ─────────────────────────────────────────────────────────────────────────
    //  LEVEL UP
    // ─────────────────────────────────────────────────────────────────────────
    protected override void OnLevelUp()
    {
        base.OnLevelUp();
        abilityPower = widgetAP + level.Value * 4f;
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
    public float GetQCooldownRatio()    => qCooldown > 0 ? qTimer / qCooldown : 0f;
    public float GetWCooldownRatio()    => wCooldown > 0 ? wTimer / wCooldown : 0f;
    public float GetECooldownRatio()    => eCooldown > 0 ? eTimer / eCooldown : 0f;
    public float GetRCooldownRatio()    => rCooldown > 0 ? rTimer / rCooldown : 0f;
    public int   GetActiveSentryCount() => activeSentries.Count;
    public bool  HasDrRotEnemy()        => drRotEnemy != null;
}
