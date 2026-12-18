using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 44. IRON PASTORAL
public class IronPastoralHero : BaseHero
{
    public float baseDamage = 65f;
    public float harvestDamage = 90f; public float qCooldown = 8f;
    public float wCooldown = 18f;
    public float patientReflect = 0.4f; public float eCooldown = 22f;
    public float itGrowsDamage = 310f; public float rCooldown = 140f;
    private float qTimer, wTimer, eTimer, rTimer, patientAbsorbed;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1400f; currentHP.Value = 1400f; maxMP.Value = 420f; currentMP.Value = 420f; } moveSpeed = 4.9f; buffManager?.AddPermanentBuff("GardenArmor", BuffType.ArmorBonus, 0.15f); }
    void Update() { if (!IsServer) return; Tick(); if (Time.frameCount % 480 == 0) Heal(maxHP.Value * 0.02f); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(); break; case 1: CastW(); break; case 2: CastE(); break; case 3: CastR(); break; } }
    void CastQ() { if (qTimer > 0 || currentMP.Value < 45f) return; qTimer = qCooldown; currentMP.Value -= 45f; var h = Physics.OverlapSphere(transform.position, 3f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(harvestDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 2f, 0.25f, OwnerClientId); Heal(harvestDamage * 0.2f); } } }
    void CastW() { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; StartCoroutine(TakeRoot()); }
    void CastE() { if (eTimer > 0 || currentMP.Value < 65f) return; eTimer = eCooldown; currentMP.Value -= 65f; StartCoroutine(Patient()); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(itGrowsDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Root, 2f, 0f, OwnerClientId); } } StartCoroutine(GrowthField()); }
    IEnumerator TakeRoot() { GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Root, 3f, 0f, OwnerClientId); buffManager?.AddBuff("TakeRoot_Armor", BuffType.ArmorBonus, 0.4f, 3f); float e = 0f; while (e < 3f) { Heal(maxHP.Value * 0.04f * Time.deltaTime); var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, 30f * Time.deltaTime); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 0.1f, 0.3f, OwnerClientId); } } e += Time.deltaTime; yield return null; } }
    IEnumerator Patient() { patientAbsorbed = 0f; float e = 0f; while (e < 2f) { e += Time.deltaTime; yield return null; } var h = Physics.OverlapSphere(transform.position, 4f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) en.TakeDamageFrom(this, D(patientAbsorbed + 100f)); } }
    IEnumerator GrowthField() { float e = 0f; while (e < 8f) { var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var u = c.GetComponent<BaseHero>(); if (u == null) continue; if (IsAlly(u)) u.Heal(u.maxHP.Value * 0.03f * Time.deltaTime); else u.TakeDamageFrom(this, 30f * Time.deltaTime); } e += Time.deltaTime; yield return null; } }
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
