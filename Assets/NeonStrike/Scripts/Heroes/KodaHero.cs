using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 25. KODA
public class KodaHero : BaseHero
{
    public float baseDamage = 65f;
    public float immovableDPS = 35f; public float qCooldown = 14f;
    public float wCooldown = 20f;
    public float groundPoundDamage = 95f; public float eCooldown = 16f;
    public float findHerDamage = 290f; public float rCooldown = 120f;
    public NetworkVariable<int> plantedStacks = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1400f; currentHP.Value = 1400f; maxMP.Value = 400f; currentMP.Value = 400f; } moveSpeed = 5.0f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(); break; case 1: CastW(t); break; case 2: CastE(); break; case 3: CastR(t); break; } }
    void CastQ() { if (qTimer > 0 || currentMP.Value < 50f) return; qTimer = qCooldown; currentMP.Value -= 50f; StartCoroutine(Immovable()); }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; var h = Physics.OverlapSphere(t, 5f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && a != this && IsAlly(a)) { a.buffManager?.AddBuff("CarryWeight_Speed", BuffType.MoveSpeedBonus, 0.25f, 4f); return; } } }
    void CastE() { if (eTimer > 0 || currentMP.Value < 60f) return; eTimer = eCooldown; currentMP.Value -= 60f; var h = Physics.OverlapSphere(transform.position, 4f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(groundPoundDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Root, 1f, 0f, OwnerClientId); } } }
    void CastR(Vector3 t) { if (rTimer > 0 || currentMP.Value < 100f) return; rTimer = rCooldown; currentMP.Value -= 100f; StartCoroutine(FindHerCharge(t)); }
    IEnumerator Immovable() { buffManager?.AddBuff("Immovable_Armor", BuffType.ArmorBonus, 0.4f, 3f); GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Root, 3f, 0f, OwnerClientId); float e = 0f; while (e < 3f) { var h = Physics.OverlapSphere(transform.position, 4f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, immovableDPS * Time.deltaTime); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 0.1f, 0.35f, OwnerClientId); } } e += Time.deltaTime; yield return null; } }
    IEnumerator FindHerCharge(Vector3 t) { Vector3 dir = (t - transform.position).normalized; var cc = GetComponent<CharacterController>(); var collected = new List<BaseHero>(); float e = 0f; while (e < 0.5f) { cc?.Move(dir * 18f * Time.deltaTime); var h = Physics.OverlapSphere(transform.position, 2.5f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en) && !collected.Contains(en)) collected.Add(en); } e += Time.deltaTime; yield return null; } foreach (var en in collected) { en.TakeDamageFrom(this, D(findHerDamage)); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 2f, 0f, OwnerClientId); } }
    float D(float b) => b * (1f + plantedStacks.Value * 0.05f) * (buffManager?.GetDamageMultiplier() ?? 1f);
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
