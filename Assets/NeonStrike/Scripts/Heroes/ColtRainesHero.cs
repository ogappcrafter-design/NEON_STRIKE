using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 23. COLT RAINES
public class ColtRainesHero : BaseHero
{
    public float baseDamage = 70f;
    public float tacticalDamage = 90f; public float qCooldown = 10f;
    public float suppressDPS = 35f; public float wCooldown = 16f;
    public float eCooldown = 22f;
    public float lastManDamage = 210f; public float rCooldown = 120f;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1200f; currentHP.Value = 1200f; maxMP.Value = 420f; currentMP.Value = 420f; } moveSpeed = 5.5f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(); break; case 3: CastR(t); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 50f) return; qTimer = qCooldown; currentMP.Value -= 50f; StartCoroutine(TacticalAdvance(t)); }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; StartCoroutine(SuppressingFire(t)); }
    void CastE() { if (eTimer > 0 || currentMP.Value < 65f) return; eTimer = eCooldown; currentMP.Value -= 65f; buffManager?.AddBuff("DeadReckoning_Armor", BuffType.ArmorBonus, 0.25f, 3f); buffManager?.AddBuff("DeadReckoning_MR", BuffType.MagicResistBonus, 0.25f, 3f); }
    void CastR(Vector3 t) { if (rTimer > 0 || currentMP.Value < 100f) return; rTimer = rCooldown; currentMP.Value -= 100f; StartCoroutine(LastMan(t)); }
    IEnumerator TacticalAdvance(Vector3 t) { yield return StartCoroutine(Dash(t, 0.2f, 7f)); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(tacticalDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 1.5f, 0.3f, OwnerClientId); break; } } }
    IEnumerator SuppressingFire(Vector3 t) { float e = 0f; while (e < 2f) { var h = Physics.OverlapSphere(transform.position + (t - transform.position).normalized * 3.5f, 3f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, suppressDPS * 0.5f * Time.deltaTime); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 0.1f, 0.25f, OwnerClientId); } } e += Time.deltaTime; yield return null; } }
    IEnumerator LastMan(Vector3 t) { yield return StartCoroutine(Dash(t, 0.25f, 8f)); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(lastManDamage)); break; } } buffManager?.AddBuff("LastMan_TeamSpeed", BuffType.MoveSpeedBonus, 0.15f, 5f); }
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
