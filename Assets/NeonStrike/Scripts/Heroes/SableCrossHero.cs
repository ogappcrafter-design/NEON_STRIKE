using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 14. SABLE CROSS
public class SableCrossHero : BaseHero
{
    protected override float StartingAbilityPower => 70f;
    public float sanctifyHeal = 65f; public float qCooldown = 10f;
    public float vestmentShield = 150f; public float wCooldown = 15f;
    public float eCooldown = 20f;
    public float rCooldown = 200f;
    private float qTimer, wTimer, eTimer, rTimer, haloCd;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1000f; currentHP.Value = 1000f; maxMP.Value = 520f; currentMP.Value = 520f; } moveSpeed = 5.2f; }
    void Update() { if (!IsServer) return; Tick(); if (haloCd > 0) haloCd -= CooldownDelta; if (currentHP.Value < maxHP.Value * 0.4f && haloCd <= 0) StartCoroutine(CrackedHalo()); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 c) { if (qTimer > 0 || currentMP.Value < 40f) return; qTimer = qCooldown; currentMP.Value -= 40f; var h = Physics.OverlapSphere(c, 3f); foreach (var col in h) { var u = col.GetComponent<BaseHero>(); if (u == null) continue; if (IsAlly(u)) u.Heal(sanctifyHeal); else { u.TakeDamageFrom(this, 30f); u.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 1.5f, 0.2f, OwnerClientId); } } }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 50f) return; wTimer = wCooldown; currentMP.Value -= 50f; var h = Physics.OverlapSphere(t, 7f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.buffManager?.AddBuff("Vestment", BuffType.HealingBonus, 0.25f, 3f); return; } } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 6f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.buffManager?.AddBuff("SpiritInfect", BuffType.DamageBonus, -0.2f, 4f); return; } } }
    void CastR() { if (rTimer > 0 || currentMP.Value < 150f) return; rTimer = rCooldown; currentMP.Value -= 150f; var h = Physics.OverlapSphere(transform.position, 12f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) a.Heal(a.maxHP.Value * 0.35f); } }
    IEnumerator CrackedHalo() { haloCd = 45f; buffManager?.AddBuff("CrackedHalo", BuffType.DamageBonus, 0.25f, 8f); yield return new WaitForSeconds(8f); }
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
