using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 27. BISHOP
public class BishopHero : BaseHero
{
    public float baseDamage = 70f;
    public float comboDamage = 60f; public float qCooldown = 7f;
    public float wCooldown = 18f;
    public float chargedBurst = 90f; public float eCooldown = 16f;
    public float weightDamage = 220f; public float rCooldown = 120f;
    public NetworkVariable<int> faithStacks = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1250f; currentHP.Value = 1250f; maxMP.Value = 430f; currentMP.Value = 430f; } moveSpeed = 5.4f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 40f) return; qTimer = qCooldown; currentMP.Value -= 40f; StartCoroutine(Combination(t)); }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 55f) return; wTimer = wCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 2f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && a != this && IsAlly(a)) { a.buffManager?.AddBuff("ProtHands", BuffType.HealingBonus, 0.2f, 2.5f); return; } } }
    void CastE() { if (eTimer > 0 || currentMP.Value < 50f) return; eTimer = eCooldown; currentMP.Value -= 50f; StartCoroutine(ChargedStance()); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 100f) return; rTimer = rCooldown; currentMP.Value -= 100f; float bonus = faithStacks.Value * 45f; var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(weightDamage + bonus)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 1.5f, 0f, OwnerClientId); } } faithStacks.Value = 0; }
    IEnumerator Combination(Vector3 t) { Vector3 dir = (t - transform.position).normalized; for (int i = 0; i < 3; i++) { GetComponent<CharacterController>().Real()?.Move(dir * 0.3f); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { float faith = 1f + faithStacks.Value * 0.08f; e.TakeDamageFrom(this, D(comboDamage * faith)); if (i == 1) e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 0.4f, 0f, OwnerClientId); } } yield return new WaitForSeconds(0.15f); } }
    IEnumerator ChargedStance() { yield return new WaitForSeconds(3f); var h = Physics.OverlapSphere(transform.position, 3f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, D(chargedBurst)); } }
    public void AddFaithStack() { if (faithStacks.Value < 10) faithStacks.Value++; }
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
