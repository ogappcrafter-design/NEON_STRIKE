using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 17. MERCY
public class MercyHero : BaseHero
{
    protected override float StartingAbilityPower => 60f; public float baseDamage = 65f;
    public float bedsideHPS = 50f;
    public float shotgunDamage = 100f; public float wCooldown = 10f;
    public float triageHeal = 70f; public float eCooldown = 22f;
    public float rDuration = 6f; public float rCooldown = 130f;
    private bool bedsideActive; private BaseHero healTarget;
    private float wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1100f; currentHP.Value = 1100f; maxMP.Value = 480f; currentMP.Value = 480f; } moveSpeed = 5.4f; }
    void Update() { if (!IsServer) return; if (wTimer > 0) wTimer -= CooldownDelta; if (eTimer > 0) eTimer -= CooldownDelta; if (rTimer > 0) rTimer -= CooldownDelta; if (bedsideActive && healTarget != null) healTarget.Heal(bedsideHPS * Time.deltaTime); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: ToggleBedside(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void ToggleBedside(Vector3 t) { if (bedsideActive) { bedsideActive = false; healTarget = null; } else { var h = Physics.OverlapSphere(t, 7f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && a != this && IsAlly(a)) { healTarget = a; bedsideActive = true; return; } } } }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 50f) return; wTimer = wCooldown; currentMP.Value -= 50f; var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, shotgunDamage); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 1f, 0f, OwnerClientId); Vector3 dir = (e.transform.position - transform.position).normalized; e.GetComponent<CharacterController>().Real()?.Move(dir * 3f); } } }
    void CastE(Vector3 c) { if (eTimer > 0 || currentMP.Value < 60f) return; eTimer = eCooldown; currentMP.Value -= 60f; StartCoroutine(TriageField(c)); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 110f) return; rTimer = rCooldown; currentMP.Value -= 110f; buffManager?.AddBuff("NLAnotherOne_Speed", BuffType.MoveSpeedBonus, 0.4f, rDuration); buffManager?.AddBuff("NLAnotherOne_Heal", BuffType.HealingBonus, 0.6f, rDuration); }
    IEnumerator TriageField(Vector3 c) { float e = 0f; while (e < 5f) { var h = Physics.OverlapSphere(c, 3f); foreach (var col in h) { var u = col.GetComponent<BaseHero>(); if (u == null) continue; if (IsAlly(u)) u.Heal(triageHeal * Time.deltaTime * 0.5f); else u.TakeDamageFrom(this, 25f * Time.deltaTime); } e += Time.deltaTime; yield return null; } }

    // HUD cooldown sweep (0 = ready, 1 = just used)
    public override float GetCooldownRatio(int slot)
    {
        switch (slot)
        {
            case 1: return wCooldown > 0f ? Mathf.Clamp01(wTimer / wCooldown) : 0f;
            case 2: return eCooldown > 0f ? Mathf.Clamp01(eTimer / eCooldown) : 0f;
            case 3: return rCooldown > 0f ? Mathf.Clamp01(rTimer / rCooldown) : 0f;
            default: return 0f;
        }
    }
}
