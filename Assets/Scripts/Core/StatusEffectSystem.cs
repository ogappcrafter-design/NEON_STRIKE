// Assets/Scripts/Core/StatusEffectSystem.cs
// Neon Strike — STATUS EFFECT SYSTEM
// Per-hero hard-CC and DoT container. Server-authoritative.
//
// Hero kits apply effects via:
//   ApplyEffectServerRpc(StatusEffectType type, float duration, float magnitude, ulong sourceClientId)
//     - Slow:  magnitude = slow fraction (0-1)
//     - Burn:  magnitude = damage-per-second (also models Bleed / Poison)
//     - Stun/Root/Silence/Blind: magnitude unused
//   ApplyCharmWithSource(float duration, Transform source)
//     - pulls the victim toward `source` for the duration (forced movement)
//
// Movement / casting code queries CanMove(), CanCast(), CanAutoAttack(),
// and GetMoveSpeedFactor() each frame.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class StatusEffectSystem : NetworkBehaviour
{
    private class Effect
    {
        public StatusEffectType type;
        public float remaining;
        public float magnitude;
        public ulong source;
        public Transform charmSource;   // Charm only
    }

    private readonly List<Effect> active = new List<Effect>();
    private BaseHero hero;

    // Networked CC flags so clients can show icons / freeze input prediction.
    public NetworkVariable<bool> isStunned = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<bool> isRooted = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<bool> isSilenced = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    void Awake() => hero = GetComponent<BaseHero>();

    // ─────────────────────────────────────────────────────────────────────────
    // APPLY
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc(RequireOwnership = false)]
    public void ApplyEffectServerRpc(StatusEffectType type, float duration, float magnitude, ulong sourceClientId)
    {
        if (!IsServer) return;
        // STRIKE-immune heroes (e.g. Nana) drop CC but still take Burn damage.
        if (IsStrikeImmune() && type != StatusEffectType.Burn) return;

        // Refresh longest-duration instance of the same type rather than stacking infinitely.
        var existing = active.Find(e => e.type == type);
        if (existing != null)
        {
            existing.remaining = Mathf.Max(existing.remaining, duration);
            existing.magnitude = Mathf.Max(existing.magnitude, magnitude);
            existing.source = sourceClientId;
        }
        else
        {
            active.Add(new Effect { type = type, remaining = duration, magnitude = magnitude, source = sourceClientId });
        }
        RecomputeFlags();
    }

    /// <summary>Charm: force the victim toward `source` for `duration` seconds.</summary>
    public void ApplyCharmWithSource(float duration, Transform source)
    {
        if (!IsServer || IsStrikeImmune()) return;
        var existing = active.Find(e => e.type == StatusEffectType.Charm);
        if (existing != null)
        {
            existing.remaining = Mathf.Max(existing.remaining, duration);
            existing.charmSource = source;
        }
        else
        {
            active.Add(new Effect
            {
                type = StatusEffectType.Charm, remaining = duration, magnitude = 0f, charmSource = source
            });
        }
        RecomputeFlags();
    }

    private bool IsStrikeImmune()
        => hero != null && hero.buffManager != null &&
           (hero.buffManager.HasBuff("NotLeaving_StrikeImmune") ||
            hero.buffManager.HasBuff("NanaBlessing_StrikeImmune") ||
            hero.buffManager.HasBuff("ChurchHat_StrikeImmune") ||
            hero.buffManager.HasBuff("TwoBlocks_StrikeNullify"));

    // ─────────────────────────────────────────────────────────────────────────
    // TICK
    // ─────────────────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer || active.Count == 0) return;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var e = active[i];
            e.remaining -= Time.deltaTime;

            switch (e.type)
            {
                case StatusEffectType.Burn:
                    hero?.TakeDamageServerRpc(e.magnitude * Time.deltaTime, DamageType.Magic);
                    break;
                case StatusEffectType.Charm:
                    if (e.charmSource != null)
                    {
                        Vector3 pull = (e.charmSource.position - transform.position).normalized;
                        pull.y = 0f;
                        GetComponent<CharacterController>()?.Move(pull * (hero != null ? hero.moveSpeed : 5f) * Time.deltaTime);
                    }
                    break;
            }

            if (e.remaining <= 0f)
                active.RemoveAt(i);
        }
        RecomputeFlags();
    }

    private void RecomputeFlags()
    {
        bool stun = false, root = false, silence = false;
        foreach (var e in active)
        {
            if (e.type == StatusEffectType.Stun) stun = true;
            if (e.type == StatusEffectType.Root) root = true;
            if (e.type == StatusEffectType.Silence) silence = true;
        }
        isStunned.Value = stun;
        isRooted.Value = root;
        isSilenced.Value = silence;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // QUERIES
    // ─────────────────────────────────────────────────────────────────────────
    public bool CanMove() => !isStunned.Value && !isRooted.Value && !IsCharmed();
    public bool CanCast() => !isStunned.Value && !isSilenced.Value;
    public bool CanAutoAttack() => !isStunned.Value && !HasEffect(StatusEffectType.Blind);
    public bool IsCharmed() => HasEffect(StatusEffectType.Charm);
    public bool HasEffect(StatusEffectType type) => active.Exists(e => e.type == type);

    /// <summary>Multiplicative slow factor (1.0 == unslowed). Largest slow wins.</summary>
    public float GetMoveSpeedFactor()
    {
        float worst = 0f;
        foreach (var e in active)
            if (e.type == StatusEffectType.Slow) worst = Mathf.Max(worst, e.magnitude);
        return Mathf.Clamp01(1f - worst);
    }
}
