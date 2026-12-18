using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// 32. THE SHEPHERD
public class TheShepherdHero : BaseHero
{
    protected override float StartingAbilityPower => 65f;
    public float qCooldown = 25f;
    public float crookDamage = 75f; public float wCooldown = 16f;
    public float safePassageShield = 130f; public float eCooldown = 20f;
    public float rCooldown = 160f;
    private Dictionary<ulong, float> filed = new Dictionary<ulong, float>();
    private float qTimer, wTimer, eTimer, rTimer;
    public override void OnNetworkSpawn() { base.OnNetworkSpawn(); if (IsServer) { maxHP.Value = 1050f; currentHP.Value = 1050f; maxMP.Value = 490f; currentMP.Value = 490f; } moveSpeed = 5.2f; }
    void Update() { if (!IsServer) return; Tick(); var h = Physics.OverlapSphere(transform.position, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { if (!filed.ContainsKey(e.OwnerClientId)) filed[e.OwnerClientId] = 0f; filed[e.OwnerClientId] += Time.deltaTime; } } }
    public override void CastAbility(int slot, Vector3 t) { switch (slot) { case 0: CastQ(t); break; case 1: CastW(t); break; case 2: CastE(t); break; case 3: CastR(); break; } }
    void CastQ(Vector3 t)
    {
        if (qTimer > 0 || currentMP.Value < 60f) return;
        qTimer = qCooldown; currentMP.Value -= 60f;
        // FIND: Long-range reveal + pull on first enemy found.
        // Extended root duration if enemy has been tracked (filed) for 10+ seconds.
        StartCoroutine(Find(t));
    }
    IEnumerator Find(Vector3 t)
    {
        // Scan the target area for 0.5s then resolve
        yield return new WaitForSeconds(0.5f);
        var hits = Physics.OverlapSphere(t, 10f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || IsAlly(e)) continue;
            bool tracked = filed.ContainsKey(e.OwnerClientId) && filed[e.OwnerClientId] >= 10f;
            // Pull toward Shepherd
            Vector3 pullDir = (transform.position - e.transform.position).normalized;
            e.GetComponent<CharacterController>().Real()?.Move(pullDir * 4f);
            e.TakeDamageFrom(this, D(55f));
            e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
                StatusEffectType.Root, tracked ? 2.5f : 1.5f, 0f, OwnerClientId);
            // Shepherd marks revealed enemies — they remain visible for 4s
            e.buffManager?.AddBuff("Shepherd_Marked", BuffType.DamageBonus, 0f, 4f);
            yield break;
        }
    }
    void CastW(Vector3 t) { if (wTimer > 0 || currentMP.Value < 50f) return; wTimer = wCooldown; currentMP.Value -= 50f; var h = Physics.OverlapSphere(t, 8f); foreach (var c in h) { var e = c.GetComponent<BaseHero>(); if (e != null && IsEnemy(e)) { e.GetComponent<CharacterController>().Real()?.Move((transform.position - e.transform.position).normalized * 3f); e.TakeDamageFrom(this, D(crookDamage)); bool f = filed.ContainsKey(e.OwnerClientId) && filed[e.OwnerClientId] >= 10f; e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(StatusEffectType.Root, f ? 2.5f : 1.5f, 0f, OwnerClientId); return; } } }
    void CastE(Vector3 t) { if (eTimer > 0 || currentMP.Value < 55f) return; eTimer = eCooldown; currentMP.Value -= 55f; var h = Physics.OverlapSphere(t, 2f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) { a.buffManager?.AddBuff("SafePassage_Speed", BuffType.MoveSpeedBonus, 0.4f, 3f); a.buffManager?.AddBuff("SafePassage_Shield", BuffType.HealingBonus, 0.25f, 3f); return; } } }
    void CastR() { if (rTimer > 0 || currentMP.Value < 130f) return; rTimer = rCooldown; currentMP.Value -= 130f; var h = Physics.OverlapSphere(transform.position, 15f); foreach (var c in h) { var a = c.GetComponent<BaseHero>(); if (a != null && IsAlly(a)) a.buffManager?.AddBuff("NonLeftBehind_Speed", BuffType.MoveSpeedBonus, 0.3f, 4f); } }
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
