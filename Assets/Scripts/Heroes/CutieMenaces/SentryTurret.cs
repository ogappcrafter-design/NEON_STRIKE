// Assets/Scripts/Heroes/CutieMenaces/SentryTurret.cs
// Neon Strike — SENTRY TURRET
// Widget-only structure. Deployed via Q — DEPLOY SENTRY.
// Autonomous targeting — finds nearest enemy in range and fires.
// Networked health so enemies can destroy it.
// Owner: Widget's OwnerClientId — cannot be damaged by allies.
// Call Initialize() immediately after NetworkObject.Spawn().
using UnityEngine;
using Unity.Netcode;
using System.Collections;
public class SentryTurret : NetworkBehaviour
{
    // ──  Stats — set by WidgetHero.Initialize() ────────────────────────────────
    public float damage;
    public float attackInterval  = 1.5f;
    public float detectionRange  = 7f;
    public float abilityPower;
    public ulong ownerClientId;
    // ──  Health ────────────────────────────────────────────────────────────────
    public NetworkVariable<float> currentHP = new NetworkVariable<float>(
        150f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> maxHP = new NetworkVariable<float>(
        150f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // ──  State ─────────────────────────────────────────────────────────────────
    private float     nextAttackTime;
    private bool      initialized;
    private WidgetHero ownerWidget;
    // ─────────────────────────────────────────────────────────────────────────
    //  INITIALIZE
    // ─────────────────────────────────────────────────────────────────────────
    public void Initialize(float dmg, float ap, ulong ownerId, float hp, WidgetHero widget)
    {
        if (!IsServer) return;
        damage         = dmg;
        abilityPower   = ap;
        ownerClientId  = ownerId;
        ownerWidget    = widget;
        maxHP.Value    = hp;
        currentHP.Value= hp;
        initialized    = true;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  AUTONOMOUS ATTACK
    // ─────────────────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer || !initialized) return;
        if (Time.time < nextAttackTime) return;
        BaseHero target = FindTarget();
        if (target == null) return;
        nextAttackTime = Time.time + attackInterval;
        float dmg = (damage + abilityPower * 0.30f); // 30% AP scaling per spec
        target.TakeDamageServerRpc(dmg, DamageType.Magic);
        ShootVFXClientRpc(target.GetComponent<NetworkObject>().NetworkObjectId);
    }
    private BaseHero FindTarget()
    {
        Collider[] hits    = Physics.OverlapSphere(transform.position, detectionRange);
        BaseHero   closest = null;
        float      minDist = float.MaxValue;
        foreach (var col in hits)
        {
            BaseHero h = col.GetComponent<BaseHero>();
            if (h == null || h.OwnerClientId == ownerClientId) continue;
            // Ally check — don't shoot Widget's teammates
            if (ownerWidget != null && ownerWidget.IsAlly(h)) continue;
            float d = Vector3.Distance(transform.position, col.transform.position);
            if (d < minDist) { minDist = d; closest = h; }
        }
        return closest;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  TAKE DAMAGE — enemies can destroy sentries
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float amount, ulong attackerClientId)
    {
        if (!IsServer) return;
        currentHP.Value = Mathf.Max(0f, currentHP.Value - amount);
        if (currentHP.Value <= 0f) DestroySentry();
    }
    private void DestroySentry()
    {
        // Notify Widget to remove from tracked list
        ownerWidget?.OnSentryDestroyed(this);
        DestroyVFXClientRpc();
        GetComponent<NetworkObject>()?.Despawn(true);
    }
    // ──  Recall — called by WidgetHero when player recalls sentry ─────────────
    public void Recall()
    {
        if (!IsServer) return;
        ownerWidget?.OnSentryRecalled(this);
        GetComponent<NetworkObject>()?.Despawn(true);
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT VFX
    // ─────────────────────────────────────────────────────────────────────────
    [ClientRpc] private void ShootVFXClientRpc(ulong targetNetId)  { /* Sentry shot VFX */ }
    [ClientRpc] private void DestroyVFXClientRpc()                  { /* Sentry explosion */ }
}
