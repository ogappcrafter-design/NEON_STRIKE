using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// 02. BISCUIT — Tank / Disruptor
// ─────────────────────────────────────────────────────────────────────────────
public class BiscuitHero : BaseHero
{
    protected override float StartingAbilityPower => 50f;
    [Header("Biscuit Stats")]

    [Header("Q — Sugar Rush")]
    public float sugarRushAttackBonus = 15f;
    public float qCooldown = 10f;

    [Header("W — BunBun Slam")]
    public float slamDamage = 80f;
    public float slamRadius = 3.5f;
    public float slamKnockback = 200f;
    public float wCooldown = 13f;

    [Header("E — Cookie Trail")]
    public float cookieCharmDuration = 0.6f;
    public float cookieHealPerCookie = 20f;
    public float eCooldown = 20f;

    [Header("R — Full Tantrum")]
    public float tantrumDamagePerHit = 100f;
    public float tantrumTrueDamage = 200f;
    public float rCooldown = 120f;

    public NetworkVariable<float> bunBunAbsorbedDamage = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float bunBunThreshold = 200f;
    private float qTimer, wTimer, eTimer, rTimer;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer) { maxHP.Value = 1200f; currentHP.Value = 1200f; maxMP.Value = 400f; currentMP.Value = 400f; }
        moveSpeed = 5.2f; attackRange = 2f;
    }

    void Update() { if (!IsServer) return; Tick(); }

    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastQServer(); break;
            case 1: CastWServer(targetPos); break;
            case 2: CastEServer(targetPos); break;
            case 3: CastRServer(); break;
        }
    }

    public void CastQServer()
    {
        if (qTimer > 0 || currentMP.Value < 40f) return;
        qTimer = qCooldown; currentMP.Value -= 40f;
        StartCoroutine(SugarRush());
    }

    public void CastWServer(Vector3 center)
    {
        if (wTimer > 0 || currentMP.Value < 60f) return;
        wTimer = wCooldown; currentMP.Value -= 60f;
        var hits = Physics.OverlapSphere(center, slamRadius);
        foreach (var col in hits)
        {
            var enemy = col.GetComponent<BaseHero>();
            if (enemy != null && IsEnemy(enemy))
            {
                enemy.TakeDamageFrom(this, D(slamDamage));
                Vector3 dir = (col.transform.position - center).normalized;
                col.GetComponent<CharacterController>().Real()?.Move(dir * slamKnockback * 0.01f);
            }
        }
    }

    // FIX: was checking eCooldown (constant) instead of eTimer
    public void CastEServer(Vector3 targetPos)
    {
        if (eTimer > 0 || currentMP.Value < 50f) return;
        eTimer = eCooldown; currentMP.Value -= 50f;
        StartCoroutine(CookieTrail(targetPos));
    }

    public void CastRServer()
    {
        if (rTimer > 0 || currentMP.Value < 100f) return;
        rTimer = rCooldown; currentMP.Value -= 100f;
        StartCoroutine(FullTantrum());
    }

    IEnumerator SugarRush()
    {
        buffManager?.AddBuff("SugarRush_AttackSpeed", BuffType.DamageBonus, 0.4f, 3f);
        yield return new WaitForSeconds(3f);
        buffManager?.AddBuff("SugarCrash_Speed", BuffType.MoveSpeedBonus, -0.15f, 1f);
    }

    IEnumerator CookieTrail(Vector3 start)
    {
        Vector3 dir = (start - transform.position).normalized;
        for (int i = 0; i < 3; i++)
        {
            Vector3 cookiePos = transform.position + dir * (i + 1) * 2f;
            yield return new WaitForSeconds(0.15f);
            var hits = Physics.OverlapSphere(cookiePos, 1.5f);
            foreach (var col in hits)
            {
                var e = col.GetComponent<BaseHero>();
                if (e != null && IsEnemy(e))
                {
                    e.GetComponent<StatusEffectSystem>().Real()?.ApplyCharmWithSource(
                        cookieCharmDuration, transform);
                    Heal(cookieHealPerCookie);
                }
            }
        }
    }

    IEnumerator FullTantrum()
    {
        buffManager?.AddBuff("Tantrum_Unstoppable", BuffType.ArmorBonus, 999f, 2.5f);
        for (int i = 0; i < 5; i++)
        {
            var hits = Physics.OverlapSphere(transform.position, 5f);
            foreach (var col in hits)
            {
                var e = col.GetComponent<BaseHero>();
                if (e != null && IsEnemy(e))
                    e.TakeDamageFrom(this, D(tantrumDamagePerHit));
            }
            yield return new WaitForSeconds(0.45f);
        }
        // Final true damage hit
        var finalHits = Physics.OverlapSphere(transform.position, 5f);
        foreach (var col in finalHits)
        {
            var e = col.GetComponent<BaseHero>();
            if (e != null && IsEnemy(e))
                e.TakeDamageFrom(this, tantrumTrueDamage); // True damage — no D() multiplier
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
