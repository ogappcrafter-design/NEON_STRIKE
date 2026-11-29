using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// 07. VANTA — Assassin / Manipulator
// ─────────────────────────────────────────────────────────────────────────────
public class VantaHero : BaseHero
{
    [Header("Vanta Stats")] public float abilityPower = 65f;
    [Header("Q")] public float shadowStepDamage = 60f; public float qCooldown = 9f;
    [Header("W")] public float persuadeDuration = 1.5f; public float wCooldown = 18f;
    [Header("E")] public float smokeRadius = 4f; public float eCooldown = 22f;
    [Header("R")] public float turnThemDamage = 150f; public float turnThemDuration = 2f; public float rCooldown = 130f;
    private float qTimer, wTimer, eTimer, rTimer;

    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 980f; currentHP.Value = 980f; maxMP.Value = 500f; currentMP.Value = 500f; } moveSpeed = 6.0f; }
    void Update() { if (!IsServer) return; TickCooldowns(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQServerRpc(t); break; case 1: CastWServerRpc(t); break; case 2: CastEServerRpc(t); break; case 3: CastRServerRpc(t); break; } }

    public void CastQServerRpc(Vector3 target) { if (qTimer > 0 || currentMP.Value < 45f) return; qTimer = qCooldown; currentMP.Value -= 45f; StartCoroutine(ShadowStep(target)); }
    public void CastWServerRpc(Vector3 target) { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; Collider[] h = Physics.OverlapSphere(target, 1.5f); foreach (var c in h) { BaseHero e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.GetComponent<StatusEffectSystem>()?.ApplyCharmWithSource(persuadeDuration, transform); e.TakeDamageFrom(this, ApplyBonus(40f)); return; } } }
    public void CastEServerRpc(Vector3 target) { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; StartCoroutine(SmokeAndMirrors(target)); }
    public void CastRServerRpc(Vector3 center) { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; Collider[] h = Physics.OverlapSphere(center, 7f); foreach (var c in h) { BaseHero e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, ApplyBonus(turnThemDamage)); e.GetComponent<StatusEffectSystem>()?.ApplyCharmWithSource(turnThemDuration, transform); } } }

    private IEnumerator ShadowStep(Vector3 target) { Vector3 dir = (target - transform.position).normalized; CharacterController cc = GetComponent<CharacterController>(); float e = 0f; while (e < 0.15f) { cc?.Move(dir * 7f * Time.deltaTime / 0.15f); e += Time.deltaTime; yield return null; } Collider[] hits = Physics.OverlapSphere(transform.position, 2f); foreach (var c in hits) { BaseHero en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, ApplyBonus(shadowStepDamage)); break; } } }
    private IEnumerator SmokeAndMirrors(Vector3 center) { float elapsed = 0f; while (elapsed < 4f) { Collider[] hits = Physics.OverlapSphere(center, smokeRadius); foreach (var c in hits) { BaseHero en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.GetComponent<StatusEffectSystem>()?.ApplyEffect(StatusEffectType.Slow, 0.5f, 0.25f, OwnerClientId); } elapsed += Time.deltaTime; yield return null; } }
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
