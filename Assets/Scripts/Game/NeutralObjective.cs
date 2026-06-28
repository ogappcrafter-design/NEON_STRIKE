// Assets/Scripts/Game/NeutralObjective.cs
// Neon Strike — NEUTRAL OBJECTIVE
// The damageable neutral creature that represents a map objective (Cathedral
// Signal, Distribution/Extraction Point, Full Cathedral). Whoever lands the
// killing blow claims the reward via ObjectiveManager.
using UnityEngine;
using Unity.Netcode;

public class NeutralObjective : NetworkBehaviour, IDamageable
{
    [Header("Neutral Objective")]
    public float maxHealth = 4000f;
    public float armor = 30f;
    public float magicResist = 30f;

    public NetworkVariable<float> currentHealth = new NetworkVariable<float>(
        4000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private ObjectiveKind kind;
    private ObjectiveManager manager;

    // IDamageable — neutral, belongs to no team.
    public NeonTeam Team => NeonTeam.None;
    public bool IsAlive => currentHealth.Value > 0f;
    public Transform Transform => transform;

    public void Initialize(ObjectiveKind k, ObjectiveManager mgr)
    {
        kind = k; manager = mgr;
        if (IsServer) currentHealth.Value = maxHealth;
    }

    public void ApplyDamage(float amount, DamageType type, ulong sourceClientId)
    {
        if (!IsServer || !IsAlive) return;
        float mitigated = DamageCalculator.Mitigate(amount, type, armor, magicResist);
        currentHealth.Value = Mathf.Max(0f, currentHealth.Value - mitigated);
        if (currentHealth.Value <= 0f) Claim(sourceClientId);
    }

    private void Claim(ulong killerClientId)
    {
        NeonTeam claimer = NeonTeam.None;
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(killerClientId, out var c))
        {
            var hero = c.PlayerObject != null ? c.PlayerObject.GetComponent<BaseHero>() : null;
            if (hero != null) claimer = hero.Team;
        }
        manager?.OnObjectiveClaimed(kind, claimer);
        if (NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        else Destroy(gameObject);
    }

    public float HealthPercent => maxHealth > 0 ? currentHealth.Value / maxHealth : 0f;
}
