using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 29. CASIMIR
public class CasimirHero : BaseHero
{
    public float baseDamage = 68f;
    public float longCoatDamage = 85f; public float qCooldown = 9f;
    public float whatIKeptDamage = 75f; public float wCooldown = 25f;
    public float decoyDamage = 85f; public float eCooldown = 20f;
    public float fullTruthDamage = 260f; public float rCooldown = 130f;
    private Dictionary<ulong, int> langStacks = new Dictionary<ulong, int>();
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1080f; currentHP.Value = 1080f; maxMP.Value = 460f; currentMP.Value = 460f; } moveSpeed = 5.7f; }
    void Update() { if (!IsServer) return; Tick(); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 45f) return; qTimer = qCooldown; currentMP.Value -= 45f; StartCoroutine(LongCoat(t)); }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 70f) return; wTimer = wCooldown; currentMP.Value -= 70f; var h = Physics.OverlapSphere(t, 1.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(whatIKeptDamage)); e.maxHP.Value *= 0.88f; Stack(e.OwnerClientId); return; } } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; StartCoroutine(PlausibleDeniability(t)); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; var h = Physics.OverlapSphere(transform.position, 9f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { int s = langStacks.ContainsKey(e.OwnerClientId) ? langStacks[e.OwnerClientId] : 0; e.TakeDamageFrom(this, D(fullTruthDamage + s * 55f)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, 1.5f, 0f, OwnerClientId); } } }
    IEnumerator LongCoat(Vector3 t) { yield return StartCoroutine(Dash(t, 0.15f, 5.5f)); var h = Physics.OverlapSphere(transform.position, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(longCoatDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 1.5f, 0f, OwnerClientId); Stack(e.OwnerClientId); break; } } }
    IEnumerator PlausibleDeniability(Vector3 t) { Vector3 origin = transform.position; yield return StartCoroutine(Dash(t, 0.15f, 4f)); yield return new WaitForSeconds(3f); var h = Physics.OverlapSphere(origin, 2f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, D(decoyDamage)); } }
    IEnumerator Dash(Vector3 t, float dur, float spd) { Vector3 dir = (t - transform.position).normalized; var cc = GetComponent<CharacterController>(); float e = 0f; while (e < dur) { cc?.Move(dir * spd * Time.deltaTime); e += Time.deltaTime; yield return null; } }
    void Stack(ulong id) { if (!langStacks.ContainsKey(id)) langStacks[id] = 0; if (langStacks[id] < 4) langStacks[id]++; }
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
