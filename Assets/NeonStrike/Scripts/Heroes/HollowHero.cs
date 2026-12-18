using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 43. HOLLOW
public class HollowHero : BaseHero
{
    public float baseDamage = 70f;
    public float fadeDamage = 90f; public float qCooldown = 12f;
    public float threeSentencesDamage = 60f; public float wCooldown = 18f;
    public float eraseDPS = 35f; public float eCooldown = 20f;
    public float alreadyGoneDamage = 260f; public float rCooldown = 130f;
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1010f; currentHP.Value = 1010f; maxMP.Value = 460f; currentMP.Value = 460f; } moveSpeed = 5.8f; }
    void Update() { if (!IsServer) return; Tick(); float hpPct = currentHP.Value / maxHP.Value; if (hpPct < 0.6f) buffManager?.AddPermanentBuff("Translucent_Evasion", BuffType.MoveSpeedBonus, hpPct < 0.3f ? 0.1f : 0.05f); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 45f) return; qTimer = qCooldown; currentMP.Value -= 45f; StartCoroutine(Fade(t)); }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 55f) return; wTimer = wCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 6f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(threeSentencesDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, 2.5f, 0f, OwnerClientId); e.maxHP.Value *= 0.88f; return; } } }
    void CastE(Vector3 c) { if (eTimer > 0 || currentMP.Value < 60f) return; eTimer = eCooldown; currentMP.Value -= 60f; StartCoroutine(Erase(c)); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; StartCoroutine(AlreadyGone()); }
    IEnumerator Fade(Vector3 t) { buffManager?.AddBuff("Fade_Speed", BuffType.MoveSpeedBonus, 0.25f, 3f); yield return StartCoroutine(Dash(t, 0.15f, 5f)); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(fadeDamage)); break; } } }
    IEnumerator Erase(Vector3 c) { float e = 0f; while (e < 5f) { var h = Physics.OverlapSphere(c, 3.5f); foreach (var col in h) { var en = col.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, eraseDPS * Time.deltaTime); en.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 0.1f, 0.25f, OwnerClientId); } } e += Time.deltaTime; yield return null; } }
    IEnumerator AlreadyGone() { buffManager?.AddBuff("AlreadyGone_Speed", BuffType.MoveSpeedBonus, 0.5f, 4f); List<BaseHero> passed = new List<BaseHero>(); var cc = GetComponent<CharacterController>(); float e = 0f; while (e < 4f) { var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en) && !passed.Contains(en)) passed.Add(en); } e += Time.deltaTime; yield return null; } foreach (var en in passed) en.TakeDamageFrom(this, D(alreadyGoneDamage)); }
    IEnumerator Dash(Vector3 t, float dur, float spd) { Vector3 dir = (t - transform.position).normalized; var cc = GetComponent<CharacterController>(); float e = 0f; while (e < dur) { cc?.Move(dir * spd * Time.deltaTime); e += Time.deltaTime; yield return null; } }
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
