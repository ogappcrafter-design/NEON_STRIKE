// Assets/Scripts/Structures/Structure.cs
// Neon Strike — STRUCTURE (base)
// Server-authoritative destructible building: towers, inhibitors, the Nexus.
// Implements IDamageable so heroes/minions damage it through the same path
// they use against each other.
using UnityEngine;
using Unity.Netcode;

public class Structure : NetworkBehaviour, IDamageable
{
    [Header("Structure")]
    public NeonTeam team = NeonTeam.None;
    public float maxHealth = 5000f;
    [Tooltip("Flat physical/magic mitigation. Towers are tanky.")]
    public float armor = 40f;
    public float magicResist = 40f;

    public NetworkVariable<float> currentHealth = new NetworkVariable<float>(
        5000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<bool> destroyed = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // IDamageable
    public NeonTeam Team => team;
    public bool IsAlive => !destroyed.Value;
    public Transform Transform => transform;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            currentHealth.Value = maxHealth;
            destroyed.Value = false;
        }
    }

    public virtual void ApplyDamage(float amount, DamageType type, ulong sourceClientId)
    {
        if (!IsServer || destroyed.Value || amount <= 0f) return;
        float mitigated = DamageCalculator.Mitigate(amount, type, armor, magicResist);
        currentHealth.Value = Mathf.Max(0f, currentHealth.Value - mitigated);
        if (currentHealth.Value <= 0f)
            OnDestroyed(sourceClientId);
    }

    protected virtual void OnDestroyed(ulong sourceClientId)
    {
        destroyed.Value = true;
        GameManager.Instance?.OnStructureDestroyed(this, sourceClientId);
        DestroyedClientRpc();
    }

    [ClientRpc] protected virtual void DestroyedClientRpc() { /* rubble VFX, collapse SFX */ }

    public float HealthPercent => maxHealth > 0 ? currentHealth.Value / maxHealth : 0f;
}
