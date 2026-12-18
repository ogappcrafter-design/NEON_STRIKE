using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;


// ─────────────────────────────────────────────────────────────────────────────
//  DATA NODE — Vision + Neon burst on capture
// ─────────────────────────────────────────────────────────────────────────────

public class DataNode : NetworkBehaviour
{
    [Header("Data Node Settings")]
    public float captureTime    = 8f;
    public float neonBurst      = 60f;
    public float visionRadius   = 200f;  // units of vision granted

    public NetworkVariable<int> controllingTeam = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private float captureTimer;
    private ulong capturingClientId;
    private bool  beingCaptured;

    void OnTriggerStay(Collider other)
    {
        if (!IsServer) return;

        BaseHero hero = other.GetComponent<BaseHero>();
        if (hero == null) return;

        NeonTeam heroTeam = TeamManager.Instance != null
            ? TeamManager.Instance.GetTeamForClient(hero.OwnerClientId)
            : NeonTeam.None;

        if ((int)heroTeam == controllingTeam.Value) return;

        captureTimer += Time.deltaTime;
        capturingClientId = hero.OwnerClientId;

        if (captureTimer >= captureTime)
        {
            CaptureNode((int)heroTeam, capturingClientId);
            captureTimer = 0f;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!IsServer) return;
        captureTimer = 0f;
    }

    private void CaptureNode(int team, ulong capturer)
    {
        controllingTeam.Value = team;

        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(capturer, out var client))
            client.PlayerObject?.GetComponent<NeonCurrency>().Real()?.AwardNeon(neonBurst);

        NodeCapturedClientRpc(team);
    }

    [ClientRpc]
    private void NodeCapturedClientRpc(int team)
    {
        Debug.Log($"Data Node captured by team {(NeonTeam)team}. Vision granted: {visionRadius} units.");
    }
}
