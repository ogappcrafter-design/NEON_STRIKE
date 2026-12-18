using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 20. PATCHES
public class PatchesHero : BaseHero
{
    protected override float StartingAbilityPower => 65f;
    public float qCooldown = 10f;
    public GameObject turretPrefab; public float turretDamage = 40f; public float wCooldown = 22f;
    public float stickerDamage = 65f; public float eCooldown = 14f;
    public float rDuration = 8f; public float rCooldown = 125f;
    private List<GameObject> turrets = new List<GameObject>();
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1000f; currentHP.Value = 1000f; maxMP.Value = 480f; currentMP.Value = 480f; } moveSpeed = 5.5f; }
    void Update() { if (!IsServer) return; Tick(); turrets.RemoveAll(t => t == null); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 35f) return; qTimer = qCooldown; currentMP.Value -= 35f; }
    void CastW(Vector3 p) { if (wTimer > 0 || currentMP.Value < 55f || turrets.Count >= 2) return; wTimer = wCooldown; currentMP.Value -= 55f; if (turretPrefab != null) { var t = Instantiate(turretPrefab, p, Quaternion.identity); t.GetComponent<NetworkObject>().Real()?.Spawn(); turrets.Add(t); } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 40f) return; eTimer = eCooldown; currentMP.Value -= 40f; var h = Physics.OverlapSphere(t, 1f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(stickerDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 2f, 0.6f, OwnerClientId); return; } } }
    void CastR() { if (rTimer > 0 || currentMP.Value < 100f) return; rTimer = rCooldown; currentMP.Value -= 100f; buffManager?.AddBuff("Frankenstein", BuffType.DamageBonus, 0.4f, rDuration); }
    float D(float b) => b * (buffManager?.GetDamageMultiplier() ?? 1f);
    void Tick() { if (qTimer > 0) qTimer -= CooldownDelta; if (wTimer > 0) wTimer -= CooldownDelta; if (eTimer > 0) eTimer -= CooldownDelta; if (rTimer > 0) rTimer -= CooldownDelta; }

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
