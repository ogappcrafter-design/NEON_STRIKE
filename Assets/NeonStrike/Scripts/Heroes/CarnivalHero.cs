using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 22. CARNIVAL
public class CarnivalHero : BaseHero
{
    protected override float StartingAbilityPower => 80f;
    public float distortionDamage = 75f; public float qCooldown = 7f;
    public float gravWellDPS = 55f; public float wCooldown = 20f;
    public float phaseDamage = 90f; public float eCooldown = 18f;
    public float experimentDamage = 260f; public float rCooldown = 140f;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 950f; currentHP.Value = 950f; maxMP.Value = 500f; currentMP.Value = 500f; } moveSpeed = 5.6f; }
    void Update() { if (!IsServer) return; Tick(); if (Random.value < 0.12f * Time.deltaTime) { var h = Physics.OverlapSphere(transform.position, 6f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { Vector3 a = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)); e.GetComponent<CharacterController>().Real()?.Move(a); } } } }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(t); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 40f) return; qTimer = qCooldown; currentMP.Value -= 40f; var h = Physics.OverlapSphere(t, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(distortionDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 1f, 0f, OwnerClientId); return; } } }
    void CastW(Vector3 c) { if (wTimer > 0 || currentMP.Value < 65f) return; wTimer = wCooldown; currentMP.Value -= 65f; StartCoroutine(GravWell(c)); }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; StartCoroutine(PhaseStep(t)); }
    void CastR(Vector3 c) { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; StartCoroutine(TheExperiment(c)); }
    IEnumerator GravWell(Vector3 c) { float e = 0f; while (e < 3f) { var h = Physics.OverlapSphere(c, 3.5f); foreach (var col in h) { var en = col.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, gravWellDPS * Time.deltaTime); en.GetComponent<CharacterController>().Real()?.Move((c - en.transform.position).normalized * 0.8f * Time.deltaTime); } } e += Time.deltaTime; yield return null; } }
    IEnumerator PhaseStep(Vector3 t) { var cc = GetComponent<CharacterController>(); Vector3 dir = (t - transform.position).normalized; float e = 0f; while (e < 1.5f) { cc?.Move(dir * 7f * Time.deltaTime); e += Time.deltaTime; yield return null; } var h = Physics.OverlapSphere(transform.position, 3f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.TakeDamageFrom(this, D(phaseDamage)); } }
    IEnumerator TheExperiment(Vector3 c) { yield return new WaitForSeconds(5f); var h = Physics.OverlapSphere(c, 10f); foreach (var col in h) { var e = col.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(experimentDamage)); Vector3 rnd = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)).normalized; e.GetComponent<CharacterController>().Real()?.Move(rnd * 6f); } } }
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
