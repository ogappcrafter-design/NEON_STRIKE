using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 38. GLORY
public class GloryHero : BaseHero
{
    protected override float StartingAbilityPower => 65f;
    public float rallySpeed = 0.3f; public float qCooldown = 12f;
    public float holdLineDPS = 45f; public float wCooldown = 22f;
    public float captainCallDamage = 55f; public float eCooldown = 25f;
    public float somebodyHasDamage = 210f; public float rCooldown = 130f;
    public NetworkVariable<int> momentum = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1100f; currentHP.Value = 1100f; maxMP.Value = 450f; currentMP.Value = 450f; } moveSpeed = 5.5f; }
    void Update() { if (!IsServer) return; Tick(); if (momentum.Value > 0) Heal(momentum.Value * 5f * Time.deltaTime); if (momentum.Value >= 10) buffManager?.AddBuff("MaxMomentum_Damage", BuffType.DamageBonus, 0.1f, 0.5f); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(); break; case 1: CastW(); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ() { if (qTimer > 0 || currentMP.Value < 50f) return; qTimer = qCooldown; currentMP.Value -= 50f; var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) a.buffManager?.AddBuff("Rally_Speed", BuffType.MoveSpeedBonus, rallySpeed, 2.5f); } AddMomentum(3); }
    void CastW() { if (wTimer > 0 || currentMP.Value < 65f) return; wTimer = wCooldown; currentMP.Value -= 65f; StartCoroutine(HoldLine()); }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 70f) return; eTimer = eCooldown; currentMP.Value -= 70f; AddMomentum(2); var h = Physics.OverlapSphere(t, 5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, captainCallDamage); break; } } }
    void CastR() { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; momentum.Value = 10; var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(somebodyHasDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 2f, 0f, OwnerClientId); } } var allies = Physics.OverlapSphere(transform.position, 15f); foreach (var c in allies) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.buffManager?.AddBuff("SomebodyHas_Damage", BuffType.DamageBonus, 0.2f, 8f); } } }
    IEnumerator HoldLine() { float e = 0f; while (e < 4f) { var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var u = c.GetComponent<BaseHero>(); if (u == null) continue; if (IsEnemy(u)) u.TakeDamageFrom(this, holdLineDPS * Time.deltaTime); } e += Time.deltaTime; yield return null; } }
    public void AddMomentum(int n) { momentum.Value = Mathf.Min(momentum.Value + n, 10); }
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
