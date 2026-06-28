// Assets/Scripts/Structures/Inhibitor.cs
// Neon Strike — INHIBITOR
// Destroying an enemy inhibitor unlocks Nexus vulnerability and (per Systems
// Design) empowers that lane's minion wave. Inhibitors respawn after a timer.
using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class Inhibitor : Structure
{
    [Header("Inhibitor")]
    public int lane = 0;                 // 0 = left, 1 = mid, 2 = right
    public float respawnTime = 300f;     // 5 minutes
    public bool empowersMinions = true;

    public NetworkVariable<float> respawnRemaining = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    protected override void OnDestroyed(ulong sourceClientId)
    {
        base.OnDestroyed(sourceClientId);
        if (empowersMinions)
            MinionSpawner.Instance?.SetLaneEmpowered(team, lane, true);
        StartCoroutine(RespawnAfter());
    }

    private IEnumerator RespawnAfter()
    {
        float t = respawnTime;
        while (t > 0f)
        {
            respawnRemaining.Value = t;
            t -= Time.deltaTime;
            yield return null;
        }
        respawnRemaining.Value = 0f;
        currentHealth.Value = maxHealth;
        destroyed.Value = false;
        if (empowersMinions)
            MinionSpawner.Instance?.SetLaneEmpowered(team, lane, false);
        RespawnedClientRpc();
    }

    [ClientRpc] private void RespawnedClientRpc() { /* rebuild VFX */ }
}
