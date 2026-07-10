// Assets/Scripts/Core/BaseHero.cs
// Neon Strike — BASE HERO
// Authoritative networked base class for all 50 heroes.
//
// Every hero kit (BaddieBrattyHero, LumenHero, NonHero, …) inherits from this.
// The server owns all gameplay state; clients read NetworkVariables and play VFX.
//
// Responsibilities:
//   - Core networked stats (HP / MP / level / team)
//   - Damage intake with armor / magic-resist / true mitigation
//   - Healing (scaled by BuffManager healing multipliers)
//   - Death / respawn lifecycle
//   - Friend-or-foe checks used by every ability's overlap queries
//   - Convenience handles to BuffManager / StatusEffectSystem / NeonCurrency
//
// Hero scripts override CastAbility() and (optionally) OnLevelUp() / OnNetworkSpawn().
using UnityEngine;
using Unity.Netcode;
using System.Collections;

[RequireComponent(typeof(BuffManager))]
[RequireComponent(typeof(StatusEffectSystem))]
public abstract class BaseHero : NetworkBehaviour, IDamageable
{
    // ── Networked vital stats ────────────────────────────────────────────────
    public NetworkVariable<float> currentHP = new NetworkVariable<float>(
        1000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> maxHP = new NetworkVariable<float>(
        1000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> currentMP = new NetworkVariable<float>(
        450f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> maxMP = new NetworkVariable<float>(
        450f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<int> level = new NetworkVariable<int>(
        1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<int> currentXP = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Cast to NeonTeam. Set by GameManager / spawn flow.</summary>
    public NetworkVariable<int> teamId = new NetworkVariable<int>(
        (int)NeonTeam.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isDead = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Non-networked combat stats (server-authoritative, set per hero) ──────
    [Header("Base Hero — Combat Stats")]
    public float moveSpeed = 5.0f;
    public float attackRange = 2.0f;
    public float armor = 20f;
    public float magicResist = 20f;
    public float baseAttackDamage = 60f;
    public float abilityPower = 0f;
    [Tooltip("Auto-attacks per second.")]
    public float attackSpeed = 0.8f;

    // Item-granted flat bonuses (managed by ItemInventory). Kept separate so they
    // survive per-level stat recomputation in hero kits. Honored by mitigation
    // and the Effective* getters; % stats route through BuffManager instead.
    [HideInInspector] public float itemArmor;
    [HideInInspector] public float itemMagicResist;
    [HideInInspector] public float itemAD;
    [HideInInspector] public float itemAP;

    [Header("Respawn")]
    public float baseRespawnTime = 6f;
    public Vector3 spawnPoint;

    // ── Component handles (resolved in Awake) ────────────────────────────────
    public BuffManager buffManager { get; private set; }
    public StatusEffectSystem statusEffects { get; private set; }
    public NeonCurrency neonCurrency { get; private set; }
    protected CorruptionSystem corruption;

    // ─────────────────────────────────────────────────────────────────────────
    // LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    protected virtual void Awake()
    {
        buffManager   = GetComponent<BuffManager>();
        statusEffects = GetComponent<StatusEffectSystem>();
        neonCurrency  = GetComponent<NeonCurrency>();
        corruption    = GetComponent<CorruptionSystem>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer && spawnPoint == Vector3.zero)
            spawnPoint = transform.position;
    }

    /// <summary>Hero kits override this to route Q/W/E/R (slots 0-3).</summary>
    public virtual void CastAbility(int slot, Vector3 targetPosition) { }

    // Uniform cooldown surface for the HUD. Resolves each kit's existing
    // GetQ/W/E/RCooldownRatio() (or ...Percent()) once via reflection and caches
    // the delegates, so the ability bar shows real cooldowns for every hero
    // without editing the 21 kits. Missing slots (fewer abilities) read 0.
    private System.Func<float>[] _cdGetters;
    public virtual float GetCooldownRatio(int slot)
    {
        if (_cdGetters == null) BuildCooldownGetters();
        return (slot >= 0 && slot < 4 && _cdGetters[slot] != null)
            ? Mathf.Clamp01(_cdGetters[slot]()) : 0f;
    }
    private void BuildCooldownGetters()
    {
        _cdGetters = new System.Func<float>[4];
        string[] s = { "Q", "W", "E", "R" };
        var t = GetType();
        for (int i = 0; i < 4; i++)
        {
            var m = t.GetMethod($"Get{s[i]}CooldownRatio") ?? t.GetMethod($"Get{s[i]}CooldownPercent");
            if (m != null && m.ReturnType == typeof(float) && m.GetParameters().Length == 0)
                _cdGetters[i] = (System.Func<float>)System.Delegate.CreateDelegate(typeof(System.Func<float>), this, m);
        }
    }

    /// <summary>Display name for HUD/scoreboard (defaults to the type name).</summary>
    public virtual string HeroName => GetType().Name.Replace("Hero", "");

    // ─────────────────────────────────────────────────────────────────────────
    // DAMAGE
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc(RequireOwnership = false)]
    public virtual void TakeDamageServerRpc(float amount, DamageType type = DamageType.Physical)
    {
        if (!IsServer || isDead.Value || amount <= 0f) return;

        float mitigated = ApplyMitigation(amount, type);
        currentHP.Value = Mathf.Max(0f, currentHP.Value - mitigated);

        if (currentHP.Value <= 0f)
            Die();
    }

    private float ApplyMitigation(float raw, DamageType type)
    {
        // 1) Armor / magic-resist mitigation (physical vs magic; true damage passes through).
        float afterResist = DamageCalculator.Mitigate(
            raw, type, armor + itemArmor, magicResist + itemMagicResist);
        // 2) Flat % damage-reduction / shred layer from buffs (DR ults, shields, armor
        //    shred, phase-invuln). Applies to ALL damage types by design.
        float dr = buffManager != null ? buffManager.GetDamageReduction() : 0f;
        return afterResist * (1f - dr);
    }

    /// <summary>Attack damage including item bonuses (for auto-attacks / item-aware kits).</summary>
    public float EffectiveAD => baseAttackDamage + itemAD;
    /// <summary>Ability power including item bonuses.</summary>
    public float EffectiveAP => abilityPower + itemAP;

    // ─────────────────────────────────────────────────────────────────────────
    // HEALING
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>Server-side heal, scaled by the target's healing multipliers.</summary>
    public virtual void Heal(float amount)
    {
        if (!IsServer || isDead.Value || amount <= 0f) return;
        float mult = buffManager != null ? buffManager.GetHealingMultiplier() : 1f;
        currentHP.Value = Mathf.Min(maxHP.Value, currentHP.Value + amount * mult);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DEATH / RESPAWN
    // ─────────────────────────────────────────────────────────────────────────
    protected virtual void Die()
    {
        if (!IsServer) return;
        isDead.Value = true;
        currentHP.Value = 0f;
        GameManager.Instance?.OnHeroKilled(this, lastDamageSource);
        DieClientRpc();
        StartCoroutine(RespawnAfter(GetRespawnTime()));
    }

    protected virtual float GetRespawnTime() => baseRespawnTime + level.Value * 1.5f;

    private IEnumerator RespawnAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        Respawn();
    }

    protected virtual void Respawn()
    {
        if (!IsServer) return;
        isDead.Value = false;
        currentHP.Value = maxHP.Value;
        currentMP.Value = maxMP.Value;
        transform.position = spawnPoint;
        RespawnClientRpc();
    }

    [ClientRpc] protected virtual void DieClientRpc() { /* death VFX / ragdoll */ }
    [ClientRpc] protected virtual void RespawnClientRpc() { /* spawn VFX */ }

    // ─────────────────────────────────────────────────────────────────────────
    // LEVELING
    // ─────────────────────────────────────────────────────────────────────────
    public void GrantXP(int xp)
    {
        if (!IsServer) return;
        currentXP.Value += xp;
        while (currentXP.Value >= XPForNextLevel() && level.Value < 18)
        {
            currentXP.Value -= XPForNextLevel();
            level.Value++;
            OnLevelUp();
        }
    }

    protected virtual int XPForNextLevel() => 100 + (level.Value - 1) * 40;

    /// <summary>Hero kits override to rescale AD/AP per level. Base bumps vitals.</summary>
    protected virtual void OnLevelUp()
    {
        maxHP.Value += 90f;
        maxMP.Value += 35f;
        currentHP.Value += 90f;
        currentMP.Value += 35f;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // FRIEND-OR-FOE  (used by every ability's overlap queries)
    // ─────────────────────────────────────────────────────────────────────────
    public NeonTeam Team => (NeonTeam)teamId.Value;

    // ── IDamageable (lets towers/minions target heroes uniformly) ────────────
    public bool IsAlive => !isDead.Value;
    public Transform Transform => transform;
    private ulong lastDamageSource;
    public void ApplyDamage(float amount, DamageType type, ulong sourceClientId)
    {
        lastDamageSource = sourceClientId;   // attribute the kill (towers, minions, structures)
        TakeDamageServerRpc(amount, type);
    }

    public bool IsEnemy(BaseHero other)
    {
        if (other == null || other == this) return false;
        return other.teamId.Value != teamId.Value;
    }

    public bool IsAlly(BaseHero other)
    {
        if (other == null || other == this) return false;
        return other.teamId.Value == teamId.Value;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DAMAGE / HEAL MULTIPLIER PASS-THROUGHS
    // Hero kits call these bare (e.g. `dmg * GetDamageMultiplier()`).
    // ─────────────────────────────────────────────────────────────────────────
    public float GetDamageMultiplier()  => buffManager != null ? buffManager.GetDamageMultiplier()  : 1f;
    public float GetHealingMultiplier() => buffManager != null ? buffManager.GetHealingMultiplier() : 1f;

    /// <summary>Effective movement speed after buff/slow modifiers.</summary>
    public float GetEffectiveMoveSpeed()
        => moveSpeed * (buffManager != null ? buffManager.GetMoveSpeedMultiplier() : 1f)
                     * (statusEffects != null ? statusEffects.GetMoveSpeedFactor() : 1f);

    // HUD convenience
    public float HPPercent => maxHP.Value > 0 ? currentHP.Value / maxHP.Value : 0f;
    public float MPPercent => maxMP.Value > 0 ? currentMP.Value / maxMP.Value : 0f;
}
