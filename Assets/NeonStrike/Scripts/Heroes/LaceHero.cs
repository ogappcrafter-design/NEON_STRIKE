using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// 08. LACE — Duelist / Assassin
// ─────────────────────────────────────────────────────────────────────────────
public class LaceHero : BaseHero
{
    [Header("Lace Stats")] public float baseDamage = 65f;
    [Header("Q")] public float silkCutDamage = 85f; public float bleedDPS = 15f; public float qCooldown = 8f;
    [Header("W")] public float wireDamage = 60f; public float wCooldown = 16f;
    [Header("E")] public float veilShield = 80f; public float eCooldown = 20f;
    [Header("R")] public float elevenDamage = 300f; public float rCooldown = 120f;
    public NetworkVariable<ulong> targetListEnemy = new NetworkVariable<ulong>(ulong.MaxValue,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float qTimer, wTimer, eTimer, rTimer;

    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1020f; currentHP.Value = 1020f; maxMP.Value = 480f; currentMP.Value = 480f; } moveSpeed = 6.1f; }
    void Update() { if (!IsServer) return; TickCooldowns(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQServerRpc(t); break; case 1: CastWServerRpc(t); break; case 2: CastEServerRpc(); break; case 3: CastRServerRpc(t); break; } }

    public void CastQServerRpc(Vector3 target) { if (qTimer > 0 || currentMP.Value < 40f) return; qTimer = qCooldown; currentMP.Value -= 40f; StartCoroutine(SilkCut(target)); }
    public void CastWServerRpc(Vector3 pos) { if (wTimer > 0 || currentMP.Value < 50f) return; wTimer = wCooldown; currentMP.Value -= 50f; StartCoroutine(WireTrap(pos)); }
    public void CastEServerRpc() { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; buffManager?.AddBuff("CrimsonVeil", BuffType.MoveSpeedBonus, 0.2f, 2f); StartCoroutine(ShieldAndReflect()); }
    public void CastRServerRpc(Vector3 target) { if (rTimer > 0 || currentMP.Value < 100f) return; rTimer = rCooldown; currentMP.Value -= 100f; StartCoroutine(Eleven(target)); }

    private IEnumerator SilkCut(Vector3 target) { Vector3 dir = (target - transform.position).normalized; CharacterController cc = GetComponent<CharacterController>(); float e = 0f; while (e < 0.15f) { cc?.Move(dir * 6f * Time.deltaTime / 0.15f); e += Time.deltaTime; yield return null; } Collider[] hits = Physics.OverlapSphere(transform.position, 2f); foreach (var c in hits) { BaseHero en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, ApplyBonus(silkCutDamage)); en.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Burn, 3f, bleedDPS, OwnerClientId); break; } } }
    private IEnumerator WireTrap(Vector3 pos) { yield return new WaitForSeconds(0.1f); Collider[] hits = Physics.OverlapSphere(pos, 1f); foreach (var c in hits) { BaseHero en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, ApplyBonus(wireDamage)); en.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Root, 1.5f, 0f, OwnerClientId); if (en.OwnerClientId == targetListEnemy.Value) en.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Silence, 1f, 0f, OwnerClientId); break; } } }
    private IEnumerator ShieldAndReflect() { float shield = veilShield; float elapsed = 0f; while (elapsed < 2f && shield > 0) { elapsed += Time.deltaTime; yield return null; } }
    private IEnumerator Eleven(Vector3 target) { Vector3 dir = (target - transform.position).normalized; CharacterController cc = GetComponent<CharacterController>(); float e = 0f; while (e < 0.2f) { cc?.Move(dir * 8f * Time.deltaTime / 0.2f); e += Time.deltaTime; yield return null; } Collider[] hits = Physics.OverlapSphere(transform.position, 2f); foreach (var c in hits) { BaseHero en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { float dmg = elevenDamage; if (en.OwnerClientId == targetListEnemy.Value) dmg += en.currentHP.Value * 0.5f; en.TakeDamageFrom(this, ApplyBonus(dmg)); break; } } }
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
