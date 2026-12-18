using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 40. FATHER
public class FatherHero : BaseHero
{
    protected override float StartingAbilityPower => 65f;
    public float teacherWallDPS = 25f; public float qCooldown = 12f;
    public float goldFracturesDamage = 95f; public float wCooldown = 18f;
    public float rememberHeal = 110f; public float eCooldown = 25f;
    public float fiveOfThemDamage = 310f; public float rCooldown = 150f;
    public bool hasChildOnTeam;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1450f; currentHP.Value = 1450f; maxMP.Value = 430f; currentMP.Value = 430f; } moveSpeed = 4.9f; }
    void Update() { if (!IsServer) return; Tick(); var h = Physics.OverlapSphere(transform.position, 6f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && a != this && IsAlly(a)) a.buffManager?.AddPermanentBuff("ClassPhoto", BuffType.ArmorBonus, hasChildOnTeam ? 0.0025f : 0.0012f); } }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(); break; case 1: CastW(); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ() { if (qTimer > 0 || currentMP.Value < 55f) return; qTimer = qCooldown; currentMP.Value -= 55f; StartCoroutine(TeachersWall()); }
    void CastW() { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; float rootDur = hasChildOnTeam ? 2f : 1.2f; var h = Physics.OverlapSphere(transform.position, 4f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(goldFracturesDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Root, rootDur, 0f, OwnerClientId); } } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 65f) return; eTimer = eCooldown; currentMP.Value -= 65f; var h = Physics.OverlapSphere(t, 9f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.Heal(rememberHeal * (hasChildOnTeam ? 3f : 1f)); a.buffManager?.AddBuff("IRemember_Armor", BuffType.ArmorBonus, 0.3f, 5f); return; } } }
    void CastR() { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var u = c.GetComponent<BaseHero>(); if (u == null) continue; if (IsEnemy(u)) { u.TakeDamageFrom(this, D(fiveOfThemDamage)); u.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 2f, 0f, OwnerClientId); } else u.Heal(u.maxHP.Value * 0.25f); } }
    IEnumerator TeachersWall() { float e = 0f; while (e < 3f) { var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.TakeDamageFrom(this, teacherWallDPS * Time.deltaTime); } e += Time.deltaTime; yield return null; } }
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
