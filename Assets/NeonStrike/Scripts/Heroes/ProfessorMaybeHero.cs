using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 48. PROFESSOR MAYBE
public class ProfessorMaybeHero : BaseHero
{
    protected override float StartingAbilityPower => 75f;
    public float theoreticalDamage = 80f; public float qCooldown = 8f;
    public float peerReviewDamage = 65f; public float wCooldown = 20f;
    public float fieldEqDPS = 30f; public float fieldEqHPS = 40f; public float eCooldown = 22f;
    public float thePaperDamage = 210f; public float rCooldown = 150f;
    private Dictionary<int, int> abilityUseCounts = new Dictionary<int, int>();
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 950f; currentHP.Value = 950f; maxMP.Value = 530f; currentMP.Value = 530f; } moveSpeed = 5.1f; for (int i = 0; i < 4; i++) abilityUseCounts[i] = 0; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { abilityUseCounts[slot] = Mathf.Min(abilityUseCounts[slot] + 1, 4); float theory = 1f + abilityUseCounts[slot] * 0.05f; switch (slot) { case 0: CastQ(t, theory); break; case 1: CastW(t, theory); break; case 2: CastE(t, theory); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t, float theory) { if (qTimer > 0 || currentMP.Value < 45f) return; qTimer = qCooldown; currentMP.Value -= 45f; var h = Physics.OverlapSphere(t, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(theoreticalDamage * theory)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 2f, 0.25f, OwnerClientId); return; } } }
    void CastW(Vector3 t, float theory) { if (wTimer > 0 || currentMP.Value < 55f) return; wTimer = wCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 6.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(peerReviewDamage * theory)); return; } } }
    void CastE(Vector3 c, float theory) { if (eTimer > 0 || currentMP.Value < 60f) return; eTimer = eCooldown; currentMP.Value -= 60f; StartCoroutine(FieldEquations(c, theory)); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; StartCoroutine(ThePaper()); }
    IEnumerator FieldEquations(Vector3 c, float t) { float e = 0f; while (e < 5f) { var h = Physics.OverlapSphere(c, 3.5f); foreach (var col in h) { var u = col.GetComponent<BaseHero>(); if (u == null) continue; if (IsAlly(u)) u.Heal(fieldEqHPS * t * Time.deltaTime); else u.TakeDamageFrom(this, fieldEqDPS * Time.deltaTime); } e += Time.deltaTime; yield return null; } }
    IEnumerator ThePaper() { buffManager?.AddBuff("ThePaper_Dodge", BuffType.DamageBonus, 0.15f, 7f); yield return new WaitForSeconds(7f); var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, D(thePaperDamage)); } }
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
