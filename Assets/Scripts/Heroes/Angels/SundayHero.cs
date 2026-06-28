// Assets/Scripts/Heroes/Angels/SundayHero.cs
// Neon Strike — SUNDAY ("Grace Under Absolute Pressure")
// Lane:    ANGELS
// Role:    Primary Healer / Support
// Faction: THE REMNANTS
// Corruption: None
//
// PASSIVE — TRIAGE
//   Auto-assesses most critically wounded ally within 800 range.
//   That ally receives 8% bonus healing from ALL sources. Updates every 2s.
//   STATIC CONNECTION: if Static is on same team, TRIAGE always prioritizes
//   him at critical health — she doesn't know he's here. Her instincts do.
//
// [Q] FIELD DRESS — single-target heal, +50% if target below 30% HP,
//                   overheal shield (30% of heal value) for 3s
// [W] SUBWAY CLINIC — healing zone for 5s, burst heal on low-HP entry
// [E] STEADY HANDS — cleanse CC + shield, shield doubled if CC was removed
// [R] NOT ON MY WATCH — global save: heal + cleanse + shield any ally anywhere
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class SundayHero : BaseHero
{
    // ──  Base stats ────────────────────────────────────────────────────────────
    [Header("Sunday — Base Stats")]
    public float sundayAP = 80f;    // local AP tracker — scales with items
    // ──  Q — Field Dress ───────────────────────────────────────────────────────
    [Header("Q — Field Dress")]
    public float fieldDressBaseHeal     = 80f;   // rank 1 (scales: 80/130/180/230)
    public float fieldDressAPScaling    = 0.70f;
    public float fieldDressCritThresh   = 0.30f; // below 30% HP = +50% heal
    public float fieldDressCritBonus    = 0.50f;
    public float fieldDressShieldRatio  = 0.30f; // shield = 30% of final heal
    public float fieldDressShieldDur    = 3f;
    public float qCooldown              = 6f;    // 6/5.5/5/4.5 — starts at rank 1
    // ──  W — Subway Clinic ─────────────────────────────────────────────────────
    [Header("W — Subway Clinic")]
    public float clinicHPS              = 25f;   // 25/40/55/70 HPS
    public float clinicBurstHeal        = 80f;   // 80/120/160/200 burst on low-HP entry
    public float clinicBurstThreshold   = 0.40f; // below 40% HP on entry = burst
    public float clinicDuration         = 5f;
    public float clinicRadius           = 3.5f;
    public float wCooldown              = 22f;   // 22/20/18/16s
    // ──  E — Steady Hands ─────────────────────────────────────────────────────
    [Header("E — Steady Hands")]
    public float steadyHandsShield      = 100f;  // 100/160/220/280
    public float steadyHandsAPScaling   = 0.80f;
    public float steadyHandsDoubleThresh = 2.5f; // shield duration
    public float eCooldownBase          = 20f;   // 20/18/16/14s
    public float eCooldownCritReduction = 4f;    // -4s if CC was removed
    // ──  R — Not On My Watch ──────────────────────────────────────────────────
    [Header("R — Not On My Watch")]
    public float ultimateHealPercent    = 0.30f; // 30% max HP
    public float ultimateShield         = 300f;  // 300/450/600
    public float ultimateAPScaling      = 1.00f;
    public float ultimateShieldDur      = 3f;
    public float rCooldown              = 180f;  // 180/160/140s
    // ──  Cooldown timers ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    // ──  Triage passive ────────────────────────────────────────────────────────
    private float  triageUpdateInterval = 2f;
    private float  triageTimer;
    private BaseHero triageTarget;    // the ally currently receiving the 8% bonus
    private ulong  staticClientId = ulong.MaxValue; // set if Static is on same team
    // ──  Active clinic zones ───────────────────────────────────────────────────
    private List<Vector3> activeClinics = new List<Vector3>();
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer)
        {
            maxHP.Value     = 1000f;
            currentHP.Value = 1000f;
            maxMP.Value     = 560f;
            currentMP.Value = 560f;
        }
        moveSpeed    = 5.1f;
        attackRange  = 1.5f;
        abilityPower = sundayAP;
    }
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        TickTriagePassive();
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
    //  Q — FIELD DRESS
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastQServerRpc(Vector3 targetPos)
    {
        if (qTimer > 0f || currentMP.Value < 40f) return;
        qTimer           = qCooldown;
        currentMP.Value -= 40f;
        // Find closest ally at target position
        BaseHero target = FindClosestAlly(targetPos, 7f);
        if (target == null) target = this; // self-cast fallback
        // Calculate heal
        float heal = fieldDressBaseHeal + sundayAP * fieldDressAPScaling;
        // +50% if target below critical threshold
        bool isCrit = target.currentHP.Value < target.maxHP.Value * fieldDressCritThresh;
        if (isCrit) heal *= (1f + fieldDressCritBonus);
        // Apply healing (respects BuffManager healing bonus on target)
        target.Heal(heal);
        // Apply Triage bonus if this is the assessed target
        if (triageTarget == target)
            target.Heal(heal * 0.08f);
        // Grant overheal shield
        float shieldAmount = heal * fieldDressShieldRatio;
        target.buffManager?.AddBuff("FieldDress_Shield", BuffType.ArmorBonus,
                                     shieldAmount / 100f, fieldDressShieldDur);
        QHealClientRpc(target.gameObject.GetComponent<NetworkObject>().NetworkObjectId,
                       heal, isCrit);
    }
    [ClientRpc]
    private void QHealClientRpc(ulong targetNetId, float healAmount, bool wasCrit)
    {
        // Trigger heal number VFX on target
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  W — SUBWAY CLINIC
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWServerRpc(Vector3 targetPos)
    {
        if (wTimer > 0f || currentMP.Value < 65f) return;
        wTimer           = wCooldown;
        currentMP.Value -= 65f;
        // Max 1 active clinic — remove oldest if we'd exceed that
        if (activeClinics.Count >= 1) activeClinics.RemoveAt(0);
        activeClinics.Add(targetPos);
        StartCoroutine(RunClinic(targetPos));
        ClinicSpawnClientRpc(targetPos);
    }
    private IEnumerator RunClinic(Vector3 center)
    {
        HashSet<ulong> bursthealed = new HashSet<ulong>(); // track burst per-player
        float elapsed = 0f;
        while (elapsed < clinicDuration)
        {
            Collider[] hits = Physics.OverlapSphere(center, clinicRadius);
            foreach (var col in hits)
            {
                BaseHero ally = col.GetComponent<BaseHero>();
                if (ally == null || !IsAlly(ally) && ally != this) continue;
                // Continuous healing
                ally.Heal(clinicHPS * Time.deltaTime);
                // Burst heal on entry for low-HP allies (once per ally)
                ulong id = ally.OwnerClientId;
                if (!bursthealed.Contains(id) &&
                    ally.currentHP.Value < ally.maxHP.Value * clinicBurstThreshold)
                {
                    ally.Heal(clinicBurstHeal);
                    bursthealed.Add(id);
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        activeClinics.Remove(center);
        ClinicExpireClientRpc(center);
    }
    [ClientRpc] private void ClinicSpawnClientRpc(Vector3 pos)  { /* Spawn clinic VFX */ }
    [ClientRpc] private void ClinicExpireClientRpc(Vector3 pos) { /* Despawn clinic VFX */ }
    // ─────────────────────────────────────────────────────────────────────────
    //  E — STEADY HANDS
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastEServerRpc(Vector3 targetPos)
    {
        float cd = eCooldownBase;
        if (eTimer > 0f || currentMP.Value < 55f) return;
        currentMP.Value -= 55f;
        BaseHero target = FindClosestAlly(targetPos, 7f);
        if (target == null) target = this;
        // Cleanse CC — returns true if any CC was removed
        StatusEffectSystem ses = target.GetComponent<StatusEffectSystem>();
        bool hadCC = ses != null && ses.Cleanse();
        // Shield value — doubled if CC was removed
        float shieldVal = steadyHandsShield + sundayAP * steadyHandsAPScaling;
        if (hadCC) shieldVal *= 2f;
        target.buffManager?.AddBuff("SteadyHands_Shield", BuffType.ArmorBonus,
                                     shieldVal / 150f, steadyHandsDoubleThresh);
        // Cooldown reduction at critical health
        bool atCritHP = target.currentHP.Value < target.maxHP.Value * 0.30f;
        if (atCritHP) cd -= eCooldownCritReduction;
        eTimer = Mathf.Max(cd, 8f); // floor at 8s no matter what
        EShieldClientRpc(target.gameObject.GetComponent<NetworkObject>().NetworkObjectId,
                         hadCC);
    }
    [ClientRpc]
    private void EShieldClientRpc(ulong targetNetId, bool cleansed)
    {
        // Trigger cleanse VFX if cleansed=true, shield VFX always
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  R — NOT ON MY WATCH (Global Save)
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastRServerRpc(Vector3 targetPos)
    {
        if (rTimer > 0f || currentMP.Value < 150f) return;
        rTimer           = rCooldown;
        currentMP.Value -= 150f;
        // Find ANY ally across the entire map at target position
        // In a real match, the player aims at minimap or last-known position
        BaseHero target = FindClosestAlly(targetPos, 9999f); // global range
        if (target == null) return;
        // 30% max HP heal
        float heal = target.maxHP.Value * ultimateHealPercent;
        target.Heal(heal);
        // Cleanse all debuffs
        target.GetComponent<StatusEffectSystem>()?.Cleanse();
        // Shield
        float shield = ultimateShield + sundayAP * ultimateAPScaling;
        target.buffManager?.AddBuff("NotOnMyWatch_Shield", BuffType.ArmorBonus,
                                     shield / 200f, ultimateShieldDur);
        // Burst heal all allies currently inside active Clinic zones to 50% HP
        foreach (Vector3 clinicPos in activeClinics)
        {
            Collider[] hits = Physics.OverlapSphere(clinicPos, clinicRadius);
            foreach (var col in hits)
            {
                BaseHero ally = col.GetComponent<BaseHero>();
                if (ally == null || (!IsAlly(ally) && ally != this)) continue;
                float healToHalf = ally.maxHP.Value * 0.5f - ally.currentHP.Value;
                if (healToHalf > 0f) ally.Heal(healToHalf);
            }
        }
        UltimateClientRpc(target.gameObject.GetComponent<NetworkObject>().NetworkObjectId);
    }
    [ClientRpc]
    private void UltimateClientRpc(ulong targetNetId)
    {
        // Global beam VFX from Sunday to target — one of the most important
        // visuals in the game. Hook into VFX system when built.
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  PASSIVE — TRIAGE
    // ─────────────────────────────────────────────────────────────────────────
    private void TickTriagePassive()
    {
        triageTimer += Time.deltaTime;
        if (triageTimer < triageUpdateInterval) return;
        triageTimer = 0f;
        // Remove bonus from previous target
        if (triageTarget != null)
            triageTarget.buffManager?.RemoveBuff("Triage_8pct");
        BaseHero newTarget = FindMostCriticalAlly();
        triageTarget = newTarget;
        if (triageTarget != null)
            triageTarget.buffManager?.AddBuff("Triage_8pct", BuffType.HealingBonus,
                                               0.08f, triageUpdateInterval + 0.1f);
    }
    private BaseHero FindMostCriticalAlly()
    {
        // STATIC CONNECTION — if Static is on same team and at critical HP,
        // always prioritize him. She doesn't know he's here. Her instincts do.
        if (staticClientId != ulong.MaxValue &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(staticClientId, out var sc))
        {
            BaseHero staticHero = sc.PlayerObject?.GetComponent<BaseHero>();
            if (staticHero != null &&
                staticHero.currentHP.Value < staticHero.maxHP.Value * 0.40f)
                return staticHero;
        }
        Collider[] hits = Physics.OverlapSphere(transform.position, 8f); // 800 range
        BaseHero mostCritical = null;
        float lowestRatio = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero ally = col.GetComponent<BaseHero>();
            if (ally == null || ally == this) continue;
            if (!IsAlly(ally)) continue;
            float ratio = ally.currentHP.Value / ally.maxHP.Value;
            if (ratio < lowestRatio) { lowestRatio = ratio; mostCritical = ally; }
        }
        return mostCritical;
    }
    /// <summary>
    /// Called by TeamManager (or matchmaking) when team rosters are confirmed.
    /// Registers Static's client ID for the STATIC CONNECTION passive.
    /// </summary>
    public void RegisterStaticConnection(ulong staticId)
    {
        staticClientId = staticId;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    private BaseHero FindClosestAlly(Vector3 pos, float range)
    {
        Collider[] hits = Physics.OverlapSphere(pos, range);
        float closestDist = float.MaxValue;
        BaseHero closest = null;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null) continue;
            if (h != this && !IsAlly(h)) continue;
            float dist = Vector3.Distance(pos, col.transform.position);
            if (dist < closestDist) { closestDist = dist; closest = h; }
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
    public float GetECooldownRatio() => eCooldownBase > 0 ? eTimer / eCooldownBase : 0f;
    public float GetRCooldownRatio() => rCooldown > 0 ? rTimer / rCooldown : 0f;
}
