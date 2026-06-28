// Assets/Scripts/Map/TheChannel.cs
// Neon Strike — THE CHANNEL (liquid STRIKE river)
// The river of raw liquid STRIKE that splits THE STRIP. Clean (Stage 0) heroes
// who stand in it take corrosive damage; Stage 1+ heroes are immune (the Gift).
// Attach to a trigger volume covering the river bed.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

[RequireComponent(typeof(Collider))]
public class TheChannel : NetworkBehaviour
{
    [Header("The Channel")]
    [Tooltip("Damage per second to Stage-0 (clean) heroes standing in liquid STRIKE.")]
    public float damagePerSecond = 30f;
    [Tooltip("Heroes also build a little corruption while bathing in raw STRIKE.")]
    public float corruptionPerSecond = 3f;

    private readonly HashSet<BaseHero> inside = new HashSet<BaseHero>();

    void OnTriggerEnter(Collider other)
    {
        if (!IsServer) return;
        var h = other.GetComponentInParent<BaseHero>();
        if (h != null) inside.Add(h);
    }

    void OnTriggerExit(Collider other)
    {
        if (!IsServer) return;
        var h = other.GetComponentInParent<BaseHero>();
        if (h != null) inside.Remove(h);
    }

    void FixedUpdate()
    {
        if (!IsServer || inside.Count == 0) return;
        foreach (var h in inside)
        {
            if (h == null || !h.IsAlive) continue;
            var corruption = h.GetComponent<CorruptionSystem>();
            bool immune = corruption != null && corruption.IsImmuneToChannel();
            if (immune)
            {
                // Stage 1+ heroes metabolize it — a trickle of further corruption, no damage.
                corruption.AddCorruption(corruptionPerSecond * Time.fixedDeltaTime);
            }
            else
            {
                h.TakeDamageServerRpc(damagePerSecond * Time.fixedDeltaTime, DamageType.True);
            }
        }
    }
}
