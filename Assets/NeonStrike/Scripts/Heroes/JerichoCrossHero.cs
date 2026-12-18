using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 26. JERICHO CROSS
public class JerichoCrossHero : BaseHero
{
    protected override float StartingAbilityPower => 60f;
    public float heatWallDamage = 85f; public float qCooldown = 18f;
    public float flashpointDamage = 95f; public float wCooldown = 14f;
    public float eCooldown = 22f;
    public float fourBlocksDamage = 260f; public float igniteDPS = 35f; public float rCooldown = 130f;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1350f; currentHP.Value = 1350f; maxMP.Value = 420f; currentMP.Value = 420f; } moveSpeed = 5.1f; }
    void Update() { if (!IsServer) return; Tick(); var h = Physics.OverlapSphere(transform.position, 2.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, 8f * Time.deltaTime); } }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(); break; case 3: CastR(t); break; } }
    void CastQ(Vector3 c) { if (qTimer > 0 || currentMP.Value < 60f) return; qTimer = qCooldown; currentMP.Value -= 60f; var h = Physics.OverlapSphere(c, 5f); foreach (var col in h) { var e = col.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(heatWallDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 2f, 0.4f, OwnerClientId); } } }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 50f) return; wTimer = wCooldown; currentMP.Value -= 50f; var h = Physics.OverlapSphere(t, 1.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(flashpointDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 0.8f, 0f, OwnerClientId); return; } } }
    void CastE() { if (eTimer > 0 || currentMP.Value < 70f) return; eTimer = eCooldown; currentMP.Value -= 70f; buffManager?.AddBuff("Contain_Shield", BuffType.HealingBonus, 0.2f, 4f); StartCoroutine(ContainAura()); }
    void CastR(Vector3 t) { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; StartCoroutine(FourBlocksNorth(t)); }
    IEnumerator ContainAura() { float e = 0f; while (e < 4f) { var h = Physics.OverlapSphere(transform.position, 4f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.TakeDamageFrom(this, 20f * Time.deltaTime); } e += Time.deltaTime; yield return null; } }
    IEnumerator FourBlocksNorth(Vector3 t) { Vector3 dir = (t - transform.position).normalized; var cc = GetComponent<CharacterController>(); float e = 0f; while (e < 0.4f) { cc?.Move(dir * 17.5f * Time.deltaTime); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, 100f); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Burn, 5f, igniteDPS, OwnerClientId); } } e += Time.deltaTime; yield return null; } var final = Physics.OverlapSphere(transform.position, 6f); foreach (var c in final) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.TakeDamageFrom(this, D(fourBlocksDamage)); } }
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
