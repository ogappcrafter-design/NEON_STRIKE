using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 36. REX
public class RexHero : BaseHero
{
    public float baseDamage = 68f;
    public float boneDensityDamage = 95f; public float qCooldown = 8f;
    public float laundroHPS = 35f; public float wCooldown = 30f;
    public float angerDamage = 85f; public float eCooldown = 16f;
    public float theyreMine = 110f; public float finalSlam = 260f; public float rCooldown = 120f;
    public NetworkVariable<int> furyStacks = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1280f; currentHP.Value = 1280f; maxMP.Value = 410f; currentMP.Value = 410f; } moveSpeed = 5.3f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 40f) return; qTimer = qCooldown; currentMP.Value -= 40f; var h = Physics.OverlapSphere(t, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { float dmg = furyStacks.Value >= 8 ? boneDensityDamage * 1.25f : boneDensityDamage; e.TakeDamageFrom(this, D(dmg)); if (furyStacks.Value >= 8) e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 0.8f, 0f, OwnerClientId); return; } } }
    void CastW(Vector3 c) { if (wTimer > 0 || currentMP.Value < 70f) return; wTimer = wCooldown; currentMP.Value -= 70f; StartCoroutine(LaundroZone(c)); }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 50f) return; eTimer = eCooldown; currentMP.Value -= 50f; furyStacks.Value = Mathf.Min(furyStacks.Value + 3, 8); StartCoroutine(AngerCharge(t)); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 100f) return; rTimer = rCooldown; currentMP.Value -= 100f; furyStacks.Value = 8; StartCoroutine(TheyReMine()); }
    IEnumerator LaundroZone(Vector3 c) { float e = 0f; while (e < 6f) { var h = Physics.OverlapSphere(c, 3.5f); foreach (var col in h) { var u = col.GetComponent<BaseHero>(); if (u == null) continue; if (IsAlly(u)) u.Heal(laundroHPS * Time.deltaTime); else u.TakeDamageFrom(this, 40f * Time.deltaTime); } e += Time.deltaTime; yield return null; } }
    IEnumerator AngerCharge(Vector3 t) { Vector3 dir = (t - transform.position).normalized; var cc = GetComponent<CharacterController>(); float e = 0f; while (e < 0.25f) { cc?.Move(dir * 7f * Time.deltaTime); e += Time.deltaTime; yield return null; } var h = Physics.OverlapSphere(transform.position, 2.5f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, D(angerDamage)); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 1f, 0f, OwnerClientId); break; } } }
    IEnumerator TheyReMine() { float e = 0f; while (e < 6f) { var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, theyreMine * Time.deltaTime); en.GetComponent<StatusEffectSystem>().Real()?.ApplyCharmWithSource(1.5f, transform); } } e += Time.deltaTime; yield return null; } var final = Physics.OverlapSphere(transform.position, 3f); foreach (var c in final) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.TakeDamageFrom(this, D(finalSlam)); } }
    float D(float b) => b * (1f + furyStacks.Value * 0.05f) * (buffManager?.GetDamageMultiplier() ?? 1f);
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
