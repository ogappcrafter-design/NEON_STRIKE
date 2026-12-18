using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 42. WRAITH
public class WraithHero : BaseHero
{
    public float baseDamage = 75f;
    public float breachDamage = 85f; public float qCooldown = 10f;
    public float engageDamage = 75f; public float wCooldown = 12f;
    public float eCooldown = 16f;
    public float extractDamage = 360f; public float rCooldown = 130f;
    private int lastAbility = -1; private int seqCount;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1200f; currentHP.Value = 1200f; maxMP.Value = 440f; currentMP.Value = 440f; } moveSpeed = 5.7f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { bool inSeq = (slot == lastAbility + 1); if (!inSeq) seqCount = 0; lastAbility = slot; seqCount++; float bonus = inSeq ? 0.2f : 0f; switch (slot) { case 0: CastQ(t, bonus); break; case 1: CastW(t, bonus); break; case 2: CastE(t, bonus); break; case 3: CastR(t); break; } }
    void CastQ(Vector3 t, float bonus) { if (qTimer > 0 || currentMP.Value < 50f) return; qTimer = qCooldown; currentMP.Value -= 50f; StartCoroutine(Breach(t, bonus)); }
    void CastW(Vector3 t, float bonus) { if (wTimer > 0 || currentMP.Value < 55f) return; wTimer = wCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 2.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { for (int i = 0; i < 3; i++) e.TakeDamageFrom(this, D(engageDamage * (1f + bonus) / 3f)); if (bonus > 0) e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 0.8f, 0f, OwnerClientId); return; } } }
    void CastE(Vector3 t, float bonus) { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; float silDur = bonus > 0 ? 3f : 2f; var h = Physics.OverlapSphere(t, 7f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, silDur, 0f, OwnerClientId); if (bonus > 0) buffManager?.AddBuff("Suppress_Speed", BuffType.MoveSpeedBonus, 0.3f, 2f); return; } } }
    void CastR(Vector3 t) { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; bool fullSeq = seqCount >= 4; StartCoroutine(Extract(t, fullSeq)); }
    IEnumerator Breach(Vector3 t, float bonus) { yield return StartCoroutine(Dash(t, 0.15f, 6f)); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(breachDamage * (1f + bonus))); e.GetComponent<CharacterController>().Real()?.Move((e.transform.position - transform.position).normalized * 2f); break; } } }
    IEnumerator Extract(Vector3 t, bool fullSeq) { yield return StartCoroutine(Dash(t, 0.2f, 8f)); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { float mult = fullSeq ? 1.5f : 1f; e.TakeDamageFrom(this, D(extractDamage * mult)); if (fullSeq) yield return new WaitForSeconds(0.3f); e.TakeDamageFrom(this, D(extractDamage * mult * 0.5f)); break; } } yield return StartCoroutine(Dash(transform.position + transform.right * 5f, 0.15f, 5f)); seqCount = 0; lastAbility = -1; }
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
