using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 30. ECHO NULL
public class EchoNullHero : BaseHero
{
    public float baseDamage = 80f;
    public float unseenDuration = 8f; public float qCooldown = 20f;
    public float signalJamDamage = 65f; public float wCooldown = 18f;
    public float ghostWalkDamage = 85f; public float eCooldown = 16f;
    public float theListDamage = 420f; public float rCooldown = 150f;
    private bool deepStealth; private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1040f; currentHP.Value = 1040f; maxMP.Value = 470f; currentMP.Value = 470f; } moveSpeed = 5.8f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(t); break; } }
    void CastQ() { if (qTimer > 0 || currentMP.Value < 60f) return; qTimer = qCooldown; currentMP.Value -= 60f; StartCoroutine(Unseen()); }
    void CastW(Vector3 c) { if (wTimer > 0 || currentMP.Value < 65f) return; wTimer = wCooldown; currentMP.Value -= 65f; var h = Physics.OverlapSphere(c, 3f); foreach (var col in h) { var e = col.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(signalJamDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, 2f, 0f, OwnerClientId); } } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 50f) return; eTimer = eCooldown; currentMP.Value -= 50f; StartCoroutine(GhostWalk(t)); }
    void CastR(Vector3 t) { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; StartCoroutine(TheList(t)); }
    IEnumerator Unseen() { deepStealth = true; yield return new WaitForSeconds(unseenDuration); deepStealth = false; }
    IEnumerator GhostWalk(Vector3 t) { Vector3 dir = (t - transform.position).normalized; var cc = GetComponent<CharacterController>(); float e = 0f; while (e < 0.8f) { cc?.Move(dir * 7.5f * Time.deltaTime); e += Time.deltaTime; yield return null; } var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { en.TakeDamageFrom(this, D(ghostWalkDamage)); break; } } }
    IEnumerator TheList(Vector3 t) { deepStealth = true; yield return new WaitForSeconds(2f); deepStealth = false; var h = Physics.OverlapSphere(t, 2f); foreach (var c in h) { var en = c.GetComponent<BaseHero>(); if (en != null && IsEnemy(en)) { bool alone = Physics.OverlapSphere(en.transform.position, 6f).Length <= 1; en.TakeDamageFrom(this, D(alone ? en.currentHP.Value : theListDamage)); yield break; } } }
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
