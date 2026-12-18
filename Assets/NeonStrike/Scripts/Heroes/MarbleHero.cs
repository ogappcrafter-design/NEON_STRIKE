using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// 05. MARBLE — Trickster / Mage
// ─────────────────────────────────────────────────────────────────────────────
public class MarbleHero : BaseHero
{
    protected override float StartingAbilityPower => 65f;
    [Header("Marble Stats")]

    [Header("Q — Trick Shot")]
    public float trickShotDamage = 65f;
    public float qCooldown = 7f;

    [Header("W — Levitate")]
    public float levitateDamage = 50f;
    public float wCooldown = 16f;

    [Header("E — Scatter")]
    public float scatterDamage = 40f;
    public float eCooldown = 14f;

    [Header("R — The Big Trick")]
    public float bigTrickDamage = 200f;
    public float rCooldown = 125f;

    private int abilityCount;
    private float qTimer, wTimer, eTimer, rTimer;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer) { maxHP.Value = 950f; currentHP.Value = 950f; maxMP.Value = 490f; currentMP.Value = 490f; }
        moveSpeed = 5.6f;
    }

    void Update() { if (!IsServer) return; Tick(); }

    public override void CastAbility(int slot, Vector3 t)
    {
        abilityCount++;
        bool wildMagic = abilityCount % 4 == 0;
        switch (slot)
        {
            case 0: CastQ(t, wildMagic); break;
            case 1: CastW(t, wildMagic); break;
            case 2: CastE(t, wildMagic); break;
            case 3: CastR(wildMagic); break;
        }
    }

    void CastQ(Vector3 t, bool wild)
    {
        if (qTimer > 0 || currentMP.Value < 40f) return;
        qTimer = qCooldown; currentMP.Value -= 40f;
        StartCoroutine(TrickShot(t, wild));
    }

    void CastW(Vector3 t, bool wild)
    {
        if (wTimer > 0 || currentMP.Value < 55f) return;
        wTimer = wCooldown; currentMP.Value -= 55f;
        var hits = Physics.OverlapSphere(t, 3f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && IsEnemy(e))
            {
                e.TakeDamageFrom(this, D(levitateDamage));
                e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
                    StatusEffectType.Stun, 1.2f, 0f, OwnerClientId);
                if (wild) e.TakeDamageFrom(this, D(levitateDamage)); // Double hit on wild magic
            }
        }
    }

    void CastE(Vector3 t, bool wild)
    {
        if (eTimer > 0 || currentMP.Value < 45f) return;
        eTimer = eCooldown; currentMP.Value -= 45f;
        StartCoroutine(Scatter(t, wild));
    }

    void CastR(bool wild)
    {
        if (rTimer > 0 || currentMP.Value < 120f) return;
        rTimer = rCooldown; currentMP.Value -= 120f;
        StartCoroutine(TheBigTrick(wild));
    }

    IEnumerator TrickShot(Vector3 t, bool wild)
    {
        // Bouncing orb hitting up to 3 enemies
        var targets = new List<BaseHero>();
        var all = Physics.OverlapSphere(t, 8f);
        float dmg = trickShotDamage;
        foreach (var c in all)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && IsEnemy(e) && targets.Count < 3)
            {
                e.TakeDamageFrom(this, D(dmg));
                dmg *= 1.2f; // Each bounce +20%
                targets.Add(e);
                if (targets.Count == 2 && wild)
                    e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
                        StatusEffectType.Stun, 0.5f, 0f, OwnerClientId);
            }
        }
        yield return null;
    }

    IEnumerator Scatter(Vector3 t, bool wild)
    {
        Vector3 dir = (t - transform.position).normalized;
        var cc = GetComponent<CharacterController>();
        float elapsed = 0f;
        while (elapsed < 0.15f) { cc?.Move(dir * 6f * Time.deltaTime); elapsed += Time.deltaTime; yield return null; }
        var hits = Physics.OverlapSphere(transform.position, 2f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && IsEnemy(e))
            {
                e.TakeDamageFrom(this, D(scatterDamage));
                if (wild) e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
                    StatusEffectType.Root, 1f, 0f, OwnerClientId);
                break;
            }
        }
    }

    IEnumerator TheBigTrick(bool wild)
    {
        yield return new WaitForSeconds(1f); // Channel
        var hits = Physics.OverlapSphere(transform.position, 10f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && IsEnemy(e))
            {
                e.TakeDamageFrom(this, D(bigTrickDamage));
                Vector3 rnd = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)).normalized;
                e.GetComponent<CharacterController>().Real()?.Move(rnd * (wild ? 8f : 5f));
                e.GetComponent<StatusEffectSystem>().Real()?.ApplyEffect(
                    StatusEffectType.Stun, 1.5f, 0f, OwnerClientId);
            }
        }
    }

    float D(float b) => b * (buffManager?.GetDamageMultiplier() ?? 1f);
    void Tick()
    {
        if (qTimer > 0) qTimer -= CooldownDelta;
        if (wTimer > 0) wTimer -= CooldownDelta;
        if (eTimer > 0) eTimer -= CooldownDelta;
        if (rTimer > 0) rTimer -= CooldownDelta;
    }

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
