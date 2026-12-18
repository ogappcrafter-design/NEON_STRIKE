using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 37. WHISPER
public class WhisperHero : BaseHero
{
    public float baseDamage = 72f;
    public float silentStepDamage = 80f; public float qCooldown = 9f;
    public float coordinateSlow = 0.2f; public float wCooldown = 20f;
    public float deadAirDPS = 35f; public float eCooldown = 22f;
    public float listDoneDamage = 210f; public float rCooldown = 140f;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 980f; currentHP.Value = 980f; maxMP.Value = 460f; currentMP.Value = 460f; } moveSpeed = 5.8f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 40f) return; qTimer = qCooldown; currentMP.Value -= 40f; StartCoroutine(SilentStep(t)); }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 55f) return; wTimer = wCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 9f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 8f, coordinateSlow, OwnerClientId); return; } } }
    void CastE(Vector3 c) { if (eTimer > 0 || currentMP.Value < 65f) return; eTimer = eCooldown; currentMP.Value -= 65f; StartCoroutine(DeadAir(c)); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; var h = Physics.OverlapSphere(transform.position, 10f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(listDoneDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, 6f, 0f, OwnerClientId); } } }
    IEnumerator SilentStep(Vector3 t) { yield return StartCoroutine(Dash(t, 0.15f, 5f)); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(silentStepDamage)); break; } } }
    IEnumerator DeadAir(Vector3 c) { float e = 0f; while (e < 5f) { var h = Physics.OverlapSphere(c, 4f); foreach (var col in h) { var en = col.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, deadAirDPS * Time.deltaTime); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, 0.1f, 0f, OwnerClientId); } } e += Time.deltaTime; yield return null; } }
    IEnumerator Dash(Vector3 t, float dur, float spd) { Vector3 dir = (t - transform.position).normalized; var cc = GetComponent<CharacterController>(); float e = 0f; while (e < dur) { cc?.Move(dir * spd * Time.deltaTime); e += Time.deltaTime; yield return null; } }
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
