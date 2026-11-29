using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 35. LITTLE DOVE
public class LittleDoveHero : BaseHero
{
    protected override float StartingAbilityPower => 60f;
    public float gentleHeal = 80f; public float qCooldown = 8f;
    public float findHomeShield = 120f; public float wCooldown = 22f;
    public float eCooldown = 25f;
    public float pleaseFind = 200f; public float rCooldown = 160f;
    private float qTimer, wTimer, eTimer, rTimer, markTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 900f; currentHP.Value = 900f; maxMP.Value = 490f; currentMP.Value = 490f; } moveSpeed = 5.2f; }
    void Update() { if (!IsServer) return; Tick(); markTimer += Time.deltaTime; if (markTimer >= 45f) markTimer = 0f; }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 35f) return; qTimer = qCooldown; currentMP.Value -= 35f; var h = Physics.OverlapSphere(t, 6f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.Heal(gentleHeal); return; } } Heal(gentleHeal); }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 55f) return; wTimer = wCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 2f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.buffManager?.AddBuff("FindHome_Speed", BuffType.MoveSpeedBonus, 0.3f, 3f); a.buffManager?.AddBuff("FindHome_Shield", BuffType.HealingBonus, 0.25f, 3f); return; } } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 70f) return; eTimer = eCooldown; currentMP.Value -= 70f; }
    void CastR() { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; var h = Physics.OverlapSphere(transform.position, 15f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.buffManager?.AddBuff("PleaseFind_Speed", BuffType.MoveSpeedBonus, 0.25f, 5f); a.buffManager?.AddBuff("PleaseFind_Shield", BuffType.HealingBonus, 0.3f, 5f); } } }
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
