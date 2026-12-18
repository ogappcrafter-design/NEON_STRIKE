using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 21. THE ARCHIVIST
public class TheArchivistHero : BaseHero
{
    protected override float StartingAbilityPower => 75f;
    public float crossRefDamage = 70f; public float qCooldown = 8f;
    public float redactedDamage = 55f; public float wCooldown = 20f;
    public float filingDamage = 45f; public float eCooldown = 18f;
    public float fullDocDamage = 210f; public float rCooldown = 160f;
    private Dictionary<ulong, float> files = new Dictionary<ulong, float>();
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 930f; currentHP.Value = 930f; maxMP.Value = 530f; currentMP.Value = 530f; } moveSpeed = 5.0f; }
    void Update() { if (!IsServer) return; Tick(); var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { if (!files.ContainsKey(e.OwnerClientId)) files[e.OwnerClientId] = 0f; files[e.OwnerClientId] += Time.deltaTime; } } }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    bool Filed(ulong id) => files.ContainsKey(id) && files[id] >= 30f;
    void CastQ(Vector3 t) { if (qTimer > 0 || currentMP.Value < 45f) return; qTimer = qCooldown; currentMP.Value -= 45f; var h = Physics.OverlapSphere(t, 7.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(crossRefDamage * (Filed(e.OwnerClientId) ? 1.3f : 1f))); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 2f, 0.35f, OwnerClientId); return; } } }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 55f) return; wTimer = wCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 6.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(redactedDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, 2f, 0f, OwnerClientId); return; } } }
    void CastE(Vector3 p) { if (eTimer > 0 || currentMP.Value < 50f) return; eTimer = eCooldown; currentMP.Value -= 50f; StartCoroutine(FilingNode(p)); }
    void CastR() { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; var h = Physics.OverlapSphere(transform.position, 15f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, D(fullDocDamage * (Filed(e.OwnerClientId) ? 1.15f : 1f))); } }
    IEnumerator FilingNode(Vector3 p) { float elapsed = 0f; while (elapsed < 60f) { var h = Physics.OverlapSphere(p, 1f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, filingDamage); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 2f, 0f, OwnerClientId); } } elapsed++; yield return new WaitForSeconds(1f); } }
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
