using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 31. RUIN
public class RuinHero : BaseHero
{
    protected override float StartingAbilityPower => 70f;
    public float pullDamage = 75f; public float qCooldown = 10f;
    public float gravSlamDamage = 105f; public float wCooldown = 14f;
    public float anchorDPS = 28f; public float eCooldown = 20f;
    public float memoryDamage = 310f; public float rCooldown = 130f;
    public NetworkVariable<int> fragments = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float qTimer, wTimer, eTimer, rTimer, gameStart;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1150f; currentHP.Value = 1150f; maxMP.Value = 450f; currentMP.Value = 450f; } moveSpeed = 5.4f; gameStart = Time.time; }
    void Update() { if (!IsServer) return; Tick(); fragments.Value = Mathf.Min(Mathf.FloorToInt((Time.time - gameStart) / 300f), 4); if (fragments.Value >= 3) buffManager?.AddPermanentBuff("Fragment3", BuffType.DamageBonus, 0.15f); }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(); break; case 1: CastW(); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ() { if (qTimer > 0 || currentMP.Value < 55f) return; qTimer = qCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(transform.position, 5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(pullDamage)); e.GetComponent<CharacterController>().Real()?.Move((transform.position - e.transform.position).normalized * 2f); } } }
    void CastW() { if (wTimer > 0 || currentMP.Value < 60f) return; wTimer = wCooldown; currentMP.Value -= 60f; var h = Physics.OverlapSphere(transform.position, 3f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(gravSlamDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Slow, 3f, 0.4f, OwnerClientId); } } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 65f) return; eTimer = eCooldown; currentMP.Value -= 65f; var h = Physics.OverlapSphere(t, 1.5f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { StartCoroutine(GravAnchor(e)); return; } } }
    void CastR() { if (rTimer > 0 || currentMP.Value < 120f) return; rTimer = rCooldown; currentMP.Value -= 120f; var h = Physics.OverlapSphere(transform.position, 7f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.TakeDamageFrom(this, D(memoryDamage)); e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Stun, 2f, 0f, OwnerClientId); } } if (fragments.Value >= 4) StartCoroutine(SecondPulse()); }
    IEnumerator GravAnchor(BaseHero t) { float e = 0f; while (e < 3f) { if (t == null) yield break; t.TakeDamageFrom(this, anchorDPS * Time.deltaTime); if (Vector3.Distance(transform.position, t.transform.position) > 5f) t.GetComponent<CharacterController>().Real()?.Move((transform.position - t.transform.position).normalized * 2f * Time.deltaTime); e += Time.deltaTime; yield return null; } }
    IEnumerator SecondPulse() { yield return new WaitForSeconds(1f); var h = Physics.OverlapSphere(transform.position, 7f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) e.TakeDamageFrom(this, D(memoryDamage)); } }
    float D(float b) => b * (1f + fragments.Value * 0.05f) * (buffManager?.GetDamageMultiplier() ?? 1f);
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
