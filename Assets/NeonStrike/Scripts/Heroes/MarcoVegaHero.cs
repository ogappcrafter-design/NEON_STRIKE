using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 24. MARCO VEGA
public class MarcoVegaHero : BaseHero
{
    public float baseDamage = 65f;
    public float holdItDamage = 65f; public float qCooldown = 12f;
    public float wCooldown = 18f;
    public float crowdControlDamage = 75f; public float eCooldown = 20f;
    public float jurisdictionDuration = 8f; public float rCooldown = 130f;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1180f; currentHP.Value = 1180f; maxMP.Value = 440f; currentMP.Value = 440f; } moveSpeed = 5.3f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(); break; case 3: CastR(t); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 50f) return; qTimer = qCooldown; currentMP.Value -= 50f; var h = Physics.OverlapSphere(t, 6.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(holdItDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Root, 1.5f, 0f, OwnerClientId); return; } } }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; var h = Physics.OverlapSphere(t, 2f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.buffManager?.AddBuff("ProtCustody", BuffType.HealingBonus, 0.25f, 3f); return; } } }
    void CastE() { if (eTimer > 0 || currentMP.Value < 65f) return; eTimer = eCooldown; currentMP.Value -= 65f; var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(crowdControlDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 1f, 0f, OwnerClientId); e.GetComponent<CharacterController>().Real()?.Move((e.transform.position - transform.position).normalized * 4f); } } }
    void CastR(Vector3 c) { if (rTimer > 0 || currentMP.Value < 110f) return; rTimer = rCooldown; currentMP.Value -= 110f; StartCoroutine(Jurisdiction(c)); }
    IEnumerator Jurisdiction(Vector3 c) { float e = 0f; while (e < jurisdictionDuration) { var h = Physics.OverlapSphere(c, 6f); foreach (var col in h) { var en = col.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 0.1f, 0.25f, OwnerClientId); } e += Time.deltaTime; yield return null; } }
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
