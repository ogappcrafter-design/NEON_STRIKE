// Assets/NeonStrike/Scripts/Hero/StatusEffectSystem.cs
// We Who Remain — Status Effect System (CANONICAL)
//
// FIXES vs. previous versions:
//   • Overlapping CC no longer cancels early. Every effect tracks an expiry time;
//     a 2s stun applied during a 1s stun lasts the full 2s.
//   • ApplyEffect() is a plain server method — ability code calls it directly.
//     ApplyEffectServerRpc() still exists for clients/legacy code and forwards to it.
//   • Burn/poison ticks credit the attacker (kill credit + no friendly fire).
//   • Cleanse() for supports and respawn.

using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public enum StatusEffectType
{
    Slow,
    Root,
    Stun,
    Blind,
    Silence,
    Charm,
    Burn
}

[RequireComponent(typeof(BaseHero))]
public class StatusEffectSystem : NetworkBehaviour
{
    // ── Networked state (HUD + client visuals read these) ────────────────────
    public NetworkVariable<bool>  isRooted        = new NetworkVariable<bool>(false);
    public NetworkVariable<bool>  isStunned       = new NetworkVariable<bool>(false);
    public NetworkVariable<bool>  isBlinded       = new NetworkVariable<bool>(false);
    public NetworkVariable<bool>  isSilenced      = new NetworkVariable<bool>(false);
    public NetworkVariable<bool>  isCharmed       = new NetworkVariable<bool>(false);
    public NetworkVariable<float> totalSlowAmount = new NetworkVariable<float>(0f);
    public NetworkVariable<bool>  isBurning       = new NetworkVariable<bool>(false);

    [Header("Tuning")]
    [Tooltip("Maximum combined slow (0.8 = 80%)")]
    public float maxTotalSlow = 0.8f;
    [Tooltip("Strongest single slow allowed")]
    public float maxSingleSlow = 0.6f;
    [Tooltip("Slowest a hero can ever move while slowed (fraction of speed)")]
    public float minMoveFraction = 0.2f;

    // ── Server state ─────────────────────────────────────────────────────────
    private BaseHero hero;
    private float rootUntil, stunUntil, blindUntil, silenceUntil, charmUntil;
    private Transform charmSource;

    private struct SlowInstance { public float amount; public float until; }
    private readonly List<SlowInstance> slows = new List<SlowInstance>();

    private struct BurnInstance { public float dps; public float until; public float nextTick; public BaseHero source; }
    private readonly List<BurnInstance> burns = new List<BurnInstance>();

    void Awake() => hero = GetComponent<BaseHero>();

    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API (server)
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Apply any effect. Server only. magnitude = slow fraction or burn DPS.</summary>
    public void ApplyEffect(StatusEffectType type, float duration, float magnitude, ulong sourceClientId)
    {
        if (!IsServer || hero == null || hero.IsDead || duration <= 0f) return;
        // STRIKE doses: Blackout shrugs off all crowd control, Ozone Choke shrugs off slows
        var dose = hero.strikeDose;
        if (dose != null && type != StatusEffectType.Burn &&
            (dose.CCImmune || (type == StatusEffectType.Slow && dose.SlowImmune))) return;
        // Shop items: HARDENED shortens crowd control, slow resist weakens slows
        if (type == StatusEffectType.Root || type == StatusEffectType.Stun || type == StatusEffectType.Silence ||
            type == StatusEffectType.Charm || type == StatusEffectType.Blind)
            duration *= 1f - Mathf.Clamp(hero.tenacity, 0f, 0.6f);
        if (type == StatusEffectType.Slow) magnitude *= 1f - Mathf.Clamp(hero.slowResist, 0f, 0.8f);
        float until = Time.time + duration;

        switch (type)
        {
            case StatusEffectType.Root:    rootUntil    = Mathf.Max(rootUntil, until);    break;
            case StatusEffectType.Stun:    stunUntil    = Mathf.Max(stunUntil, until);    break;
            case StatusEffectType.Blind:
                if (blindUntil < Time.time) BlindVisualClientRpc(true);
                blindUntil = Mathf.Max(blindUntil, until);
                break;
            case StatusEffectType.Silence: silenceUntil = Mathf.Max(silenceUntil, until); break;
            case StatusEffectType.Charm:   charmUntil   = Mathf.Max(charmUntil, until);   break;
            case StatusEffectType.Slow:
                slows.Add(new SlowInstance { amount = Mathf.Clamp(magnitude, 0f, maxSingleSlow), until = until });
                break;
            case StatusEffectType.Burn:
                burns.Add(new BurnInstance { dps = magnitude, until = until, nextTick = Time.time + 1f, source = FindHeroByClient(sourceClientId) });
                break;
        }
        RefreshFlags();
    }

    /// <summary>Burn with an explicit attacker (preferred from ability code).</summary>
    public void ApplyBurn(BaseHero source, float dps, float duration)
    {
        if (!IsServer || hero == null || hero.IsDead) return;
        burns.Add(new BurnInstance { dps = dps, until = Time.time + duration, nextTick = Time.time + 1f, source = source });
    }

    /// <summary>Charm that pulls toward a specific transform (Vanta, Biscuit, Chompy).</summary>
    public void ApplyCharmWithSource(float duration, Transform source)
    {
        if (!IsServer || hero == null || hero.IsDead) return;
        if (hero.strikeDose != null && hero.strikeDose.CCImmune) return;
        charmSource = source;
        charmUntil  = Mathf.Max(charmUntil, Time.time + duration);
        RefreshFlags();
    }

    [ServerRpc(RequireOwnership = false)]
    public void ApplyEffectServerRpc(StatusEffectType type, float duration, float magnitude, ulong sourceClientId)
        => ApplyEffect(type, duration, magnitude, sourceClientId);

    /// <summary>Server: remove every slow (STRIKE Ozone Choke).</summary>
    public void ClearSlows()
    {
        if (!IsServer) return;
        slows.Clear();
        RefreshFlags();
    }

    /// <summary>Remove all crowd control (respawn, cleanse abilities).</summary>
    public bool Cleanse(bool includeDamageOverTime = true)
    {
        if (!IsServer) return false;
        bool hadCC = HasAnyCrowdControl();
        rootUntil = stunUntil = silenceUntil = charmUntil = 0f;
        if (blindUntil > Time.time) BlindVisualClientRpc(false);
        blindUntil = 0f;
        slows.Clear();
        if (includeDamageOverTime) burns.Clear();
        charmSource = null;
        RefreshFlags();
        return hadCC;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  QUERIES (anyone)
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>0 = can't move. Below 1 = slowed. 1 = normal.</summary>
    public float GetMoveSpeedMultiplier()
    {
        if (isRooted.Value || isStunned.Value) return 0f;
        return Mathf.Max(minMoveFraction, 1f - totalSlowAmount.Value);
    }

    /// <summary>True if any hard or soft CC is active (Prism, Sunday cleanse checks).</summary>
    public bool HasAnyCrowdControl() =>
        isRooted.Value || isStunned.Value || isSilenced.Value || isCharmed.Value || isBlinded.Value || totalSlowAmount.Value > 0f;

    /// <summary>False while stunned or silenced.</summary>
    public bool CanCastAbilities() => !isStunned.Value && !isSilenced.Value;

    /// <summary>Direction toward the charmer, or zero.</summary>
    public Vector3 GetCharmMoveDirection()
    {
        if (!isCharmed.Value || charmSource == null) return Vector3.zero;
        Vector3 d = charmSource.position - transform.position; d.y = 0f;
        return d.normalized;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  SERVER TICK
    // ─────────────────────────────────────────────────────────────────────────

    void Update()
    {
        if (!IsServer) return;
        float now = Time.time;

        for (int i = burns.Count - 1; i >= 0; i--)
        {
            var b = burns[i];
            if (now >= b.nextTick)
            {
                b.nextTick += 1f;
                if (hero != null)
                {
                    if (b.source != null) hero.TakeDamageFrom(b.source, b.dps);
                    else                  hero.ApplyDamage(b.dps);
                }
                burns[i] = b;
            }
            if (now >= b.until) burns.RemoveAt(i);
        }

        slows.RemoveAll(s => now >= s.until);
        if (blindUntil > 0f && now >= blindUntil) { blindUntil = 0f; BlindVisualClientRpc(false); }
        if (charmUntil > 0f && now >= charmUntil) { charmUntil = 0f; charmSource = null; }

        RefreshFlags();
    }

    private void RefreshFlags()
    {
        float now = Time.time;
        SetIfChanged(isRooted,   now < rootUntil);
        SetIfChanged(isStunned,  now < stunUntil);
        SetIfChanged(isBlinded,  now < blindUntil);
        SetIfChanged(isSilenced, now < silenceUntil);
        SetIfChanged(isCharmed,  now < charmUntil);

        float total = 0f;
        foreach (var s in slows) total += s.amount;
        total = Mathf.Min(total, maxTotalSlow);
        if (!Mathf.Approximately(totalSlowAmount.Value, total)) totalSlowAmount.Value = total;
        SetIfChanged(isBurning, burns.Count > 0);
    }

    private static void SetIfChanged(NetworkVariable<bool> v, bool value)
    {
        if (v.Value != value) v.Value = value;
    }

    private static BaseHero FindHeroByClient(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null) return null;
        return client.PlayerObject.GetComponent<BaseHero>();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT VISUALS
    // ─────────────────────────────────────────────────────────────────────────

    [ClientRpc]
    private void BlindVisualClientRpc(bool apply)
    {
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClientId != OwnerClientId) return;
        ScreenEffects.SetBlind(apply);
    }
}
