using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;


// ─────────────────────────────────────────────────────────────────────────────
//  LULLABY'S CORNER — Once-per-game performance buff
// ─────────────────────────────────────────────────────────────────────────────

public class LullabyCorner : NetworkBehaviour
{
    [Header("Performance Settings")]
    public float performanceWindowStart = 720f;   // 12:00
    public float performanceWindowEnd   = 1080f;  // 18:00
    public float performanceDuration    = 30f;
    public float buffRadius             = 600f;
    public float buffDamageBonus        = 0.10f;
    public float buffHealingBonus       = 0.10f;
    public float buffDuration           = 300f;   // 5 minutes

    public NetworkVariable<bool> performanceActive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> used = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        StartCoroutine(WaitForPerformance());
    }

    private IEnumerator WaitForPerformance()
    {
        // Wait for random time in window
        yield return new WaitUntil(() => GameManager.Instance != null && GameManager.Instance.gameTime.Value >= performanceWindowStart);

        float randomDelay = Random.Range(0f, performanceWindowEnd - performanceWindowStart);
        yield return new WaitForSeconds(randomDelay);

        if (used.Value) yield break;

        performanceActive.Value = true;
        PerformanceBeginClientRpc();

        yield return new WaitForSeconds(performanceDuration);

        performanceActive.Value = false;
        used.Value              = true;

        // Grant buff to both teams if in range
        GrantBuffToNearbyHeroes();
    }

    private void GrantBuffToNearbyHeroes()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, buffRadius);
        HashSet<NeonTeam> teamsPresent = new HashSet<NeonTeam>();

        foreach (var col in hits)
        {
            BaseHero hero = col.GetComponent<BaseHero>();
            if (hero == null) continue;
            NeonTeam team = TeamManager.Instance?.GetTeamForClient(hero.OwnerClientId) ?? NeonTeam.None;
            if (team != NeonTeam.None) teamsPresent.Add(team);
        }

        foreach (NeonTeam team in teamsPresent)
            GrantPerformanceBuffClientRpc((int)team);
    }

    [ClientRpc] private void PerformanceBeginClientRpc()
    {
        // Trigger Lullaby NPC performance animation, soft neon lighting shift
        Debug.Log("Lullaby performs. The Strip remembers what it's fighting for.");
    }

    [ClientRpc] private void GrantPerformanceBuffClientRpc(int teamIndex)
    {
        NeonTeam myTeam = TeamManager.Instance?.GetTeamForClient(NetworkManager.Singleton.LocalClientId) ?? NeonTeam.None;
        if ((int)myTeam != teamIndex) return;
        Debug.Log($"THE PERFORMANCE BUFF: +10% damage, +10% healing for {buffDuration}s. You were there.");
    }
}
