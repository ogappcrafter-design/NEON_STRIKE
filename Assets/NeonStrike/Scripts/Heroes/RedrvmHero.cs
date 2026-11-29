using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// 11. REDRVM — Mage / Disruptor
// ─────────────────────────────────────────────────────────────────────────────
public class RedrvmHero : BaseHero
{
    [Header("Redrvm Stats")] public float abilityPower = 70f;
    [Header("Q")] public float dropDamage = 65f; public float qCooldown = 7f;
    [Header("W")] public float cageDPS = 40f; public float cageDuration = 2.5f; public float wCooldown = 20f;
    [Header("E")] public float remixDamage = 80f; public float eCooldown = 16f;
    [Header("R")] public float broadcastDamage = 200f; public float rCooldown = 130f;
    private List<Vector3> resonanceZones = new List<Vector3>();
    private float qTimer, wTimer, eTimer, rTimer;

    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 970f; currentHP.Value = 970f; maxMP.Value = 510f; currentMP.Value = 510f; } moveSpeed = 5.5f; }
    void Update() { if (!IsServer) return; TickCooldowns(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQServerRpc(t); break; case 1: CastWServerRpc(t); break; case 2: CastEServerRpc(t); break; case 3: CastRServerRpc(); break; } }

    public void CastQServerRpc(Vector3 target) { if (qTimer > 0 || currentMP.Value < 40f) return; qTimer = qCooldown; currentMP.Value -= 40f; Collider[] h = Physics.OverlapSphere(target, 8f); foreach (var c in h) { BaseHero e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, ApplyBonus(dropDamage)); break; } } resonanceZones.Add(target); if (resonanceZones.Count > 4) resonanceZones.RemoveAt(0); StartCoroutine(ZoneExpiry(target)); }
    public void CastWServerRpc(Vector3 center) { if (wTimer > 0 || currentMP.Value < 70f) return; wTimer = wCooldown; currentMP.Value -= 70f; resonanceZones.Add(center); StartCoroutine(FrequencyCage(center)); StartCoroutine(ZoneExpiry(center)); }
    public void CastEServerRpc(Vector3 target) { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; if (resonanceZones.Count >= 2) { Vector3 z1 = resonanceZones[resonanceZones.Count - 2]; Vector3 z2 = resonanceZones[resonanceZones.Count - 1]; Collider[] h1 = Physics.OverlapSphere(z1, 2f); foreach (var c in h1) { BaseHero e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, ApplyBonus(remixDamage)); e.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Stun, 0.7f, 0f, OwnerClientId); } } StartCoroutine(MoveToZone(z2)); } }
    public void CastRServerRpc() { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; foreach (Vector3 zone in resonanceZones) { Collider[] h = Physics.OverlapSphere(zone, 4f); foreach (var c in h) { BaseHero e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, ApplyBonus(broadcastDamage)); } } resonanceZones.Clear(); buffManager?.AddBuff("Broadcast_Speed", BuffType.MoveSpeedBonus, 0.5f, 4f); }

    private IEnumerator FrequencyCage(Vector3 center) { float elapsed = 0f; while (elapsed < cageDuration) { Collider[] h = Physics.OverlapSphere(center, 3.5f); foreach (var c in h) { BaseHero e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, cageDPS * Time.deltaTime); e.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Silence, 0.1f, 0f, OwnerClientId); } } elapsed += Time.deltaTime; yield return null; } }
    private IEnumerator ZoneExpiry(Vector3 zone) { yield return new WaitForSeconds(4f); resonanceZones.Remove(zone); }
    private IEnumerator MoveToZone(Vector3 target) { Vector3 dir = (target - transform.position).normalized; CharacterController cc = GetComponent<CharacterController>(); float e = 0f; while (e < 0.25f) { cc?.Move(dir * 6f * Time.deltaTime / 0.25f); e += Time.deltaTime; yield return null; } }
    private float ApplyBonus(float b) => b * (buffManager != null ? buffManager.GetDamageMultiplier() : 1f);
    private void TickCooldowns() { if (qTimer > 0) qTimer -= CooldownDelta; if (wTimer > 0) wTimer -= CooldownDelta; if (eTimer > 0) eTimer -= CooldownDelta; if (rTimer > 0) rTimer -= CooldownDelta; }

    // HUD cooldown sweep (0 = ready, 1 = just used)
    public override float GetCooldownRatio(int slot)
    {
        switch (slot)
        {
            case 0: return qCooldown > 0f ? Mathf.Clamp01(qTimer / qCooldown) : 0f;
            case 1: return wCooldown > 0f ? Mathf.Clamp01(wTimer / wCooldown) : 0f;
            case 2: return eCooldown > 0f ? Mathf.Clamp01(eTimer / eCooldown) : 0f;
            case 3: return rCooldown > 0f ? Mathf.Clamp01(rTimer / rCooldown) : 0f;
            default: return 0f;
        }
    }
}
