// Assets/Scripts/Vision/WardSystem.cs
// Neon Strike — WARD
// A placed vision source with a lifetime. Registers with VisionManager so the
// owning team can see through fog in its radius. Destructible by enemies.
using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class WardSystem : NetworkBehaviour, IDamageable
{
    [Header("Ward")]
    public NeonTeam team = NeonTeam.None;
    public float lifetime = 90f;
    public float maxHealth = 3f;          // a couple of hits to clear
    public float visionRadius = 18f;

    public NetworkVariable<float> health = new NetworkVariable<float>(
        3f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NeonTeam Team => team;
    public bool IsAlive => health.Value > 0f;
    public Transform Transform => transform;

    public void Initialize(NeonTeam t, float life)
    {
        team = t; lifetime = life;
        if (IsServer) { health.Value = maxHealth; StartCoroutine(Expire()); }
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            health.Value = maxHealth;
            VisionManager.Instance?.RegisterWard(this);
        }
    }

    public override void OnNetworkDespawn()
    {
        VisionManager.Instance?.UnregisterWard(this);
    }

    private IEnumerator Expire()
    {
        yield return new WaitForSeconds(lifetime);
        Kill();
    }

    public void ApplyDamage(float amount, DamageType type, ulong sourceClientId)
    {
        if (!IsServer || !IsAlive) return;
        health.Value -= 1f;               // wards take hits, not raw damage
        if (health.Value <= 0f) Kill();
    }

    private void Kill()
    {
        if (NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        else Destroy(gameObject);
    }
}
