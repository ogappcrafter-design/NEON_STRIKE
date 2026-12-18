using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 41. SIREN
public class SirenHero : BaseHero
{
    protected override float StartingAbilityPower => 75f;
    public float singDPS = 25f; public float qCooldown = 6f;
    public float theVoiceDamage = 95f; public float wCooldown = 14f;
    public float pullThemDamage = 75f; public float eCooldown = 20f;
    public float shesStillDPS = 55f; public float shesStillHPS = 35f; public float rCooldown = 140f;
    public NetworkVariable<int> resonance = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private bool singing; private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1100f; currentHP.Value = 1100f; maxMP.Value = 490f; currentMP.Value = 490f; } moveSpeed = 4.8f; }
    void Update() { if (!IsServer) return; Tick(); if (singing) { if (Time.frameCount % 30 == 0 && resonance.Value < 6) resonance.Value++; var h = Physics.OverlapSphere(transform.position, 6f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, singDPS * resonance.Value * Time.deltaTime); } } }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: ToggleSing(); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void ToggleSing() { if (singing) { var h = Physics.OverlapSphere(transform.position, 6f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, D(40f * resonance.Value)); } resonance.Value = 0; singing = false; } else { singing = true; qTimer = qCooldown; } }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; var h = Physics.OverlapSphere(t, 9f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(theVoiceDamage)); if (resonance.Value >= 3) e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 1f, 0f, OwnerClientId); else e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Silence, 2f, 0f, OwnerClientId); return; } } }
    void CastE(Vector3 c) { if (eTimer > 0 || currentMP.Value < 65f) return; eTimer = eCooldown; currentMP.Value -= 65f; var h = Physics.OverlapSphere(c, 7f); foreach (var col in h) { var e = col.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(pullThemDamage)); e.GetComponent<CharacterController>().Real()?.Move((c - e.transform.position).normalized * 2f); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 2f, 0.4f, OwnerClientId); } } }
    void CastR() { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; StartCoroutine(ShesStillThere()); }
    IEnumerator ShesStillThere() { float e = 0f; while (e < 5f) { var h = Physics.OverlapSphere(transform.position, 10f); foreach (var c in h) { var u = c.GetComponent<BaseHero>(); if (u == null) continue; if (IsEnemy(u)) u.TakeDamageFrom(this, shesStillDPS * Time.deltaTime); else u.Heal(shesStillHPS * Time.deltaTime); } e += Time.deltaTime; yield return null; } }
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
