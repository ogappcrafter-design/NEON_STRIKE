using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;


// ─────────────────────────────────────────────────────────────────────────────
//  NANA'S TWO BLOCKS — Dual vision zones
// ─────────────────────────────────────────────────────────────────────────────

public class NanaBlock : NetworkBehaviour
{
    [Header("Nana's Block")]
    public NanaBlock   siblingBlock;           // The other block
    public float       captureTime    = 8f;
    public float       visionBonus    = 200f;
    public float       bothZoneVisionBonus = 400f;

    public NetworkVariable<int> controllingTeam = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private float captureTimer;

    void OnTriggerStay(Collider other)
    {
        if (!IsServer) return;
        BaseHero hero = other.GetComponent<BaseHero>();
        if (hero == null) return;

        NeonTeam heroTeam = TeamManager.Instance?.GetTeamForClient(hero.OwnerClientId) ?? NeonTeam.None;
        if ((int)heroTeam == controllingTeam.Value) return;

        captureTimer += Time.deltaTime;
        if (captureTimer >= captureTime)
        {
            captureTimer = 0f;
            controllingTeam.Value = (int)heroTeam;
            CheckBothBlocksControl(heroTeam);
            BlockCapturedClientRpc((int)heroTeam);
        }
    }

    void OnTriggerExit(Collider other) { if (IsServer) captureTimer = 0f; }

    private void CheckBothBlocksControl(NeonTeam team)
    {
        if (siblingBlock != null && siblingBlock.controllingTeam.Value == (int)team)
            BothBlocksControlledClientRpc((int)team);
    }

    [ClientRpc] private void BlockCapturedClientRpc(int team) { Debug.Log($"Nana's Block captured. She'd be proud."); }
    [ClientRpc] private void BothBlocksControlledClientRpc(int team)
    {
        NeonTeam myTeam = TeamManager.Instance?.GetTeamForClient(NetworkManager.Singleton.LocalClientId) ?? NeonTeam.None;
        if ((int)myTeam != team) return;
        Debug.Log("NANA'S BLESSING: Both blocks controlled. Jungle revealed. Her territory. Respect it.");
    }
}
