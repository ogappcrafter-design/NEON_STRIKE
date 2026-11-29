using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;


// ─────────────────────────────────────────────────────────────────────────────
//  CHEF KURO'S RESTAURANT — Vision + enemy cast bar reveal
// ─────────────────────────────────────────────────────────────────────────────

public class ChefKuros : NetworkBehaviour
{
    [Header("Kuro's Settings")]
    public float controlRadius   = 400f;
    public float controlTime     = 30f;     // cumulative seconds to flip
    public float buffDuration    = 120f;
    public float visionBonus     = 150f;

    private float archControlTime;
    private float stripControlTime;
    private int   controllingTeam = 0;

    void Update()
    {
        if (!IsServer) return;

        Collider[] hits = Physics.OverlapSphere(transform.position, controlRadius);
        int archCount = 0, stripCount = 0;

        foreach (var col in hits)
        {
            BaseHero hero = col.GetComponent<BaseHero>();
            if (hero == null) continue;
            NeonTeam team = TeamManager.Instance?.GetTeamForClient(hero.OwnerClientId) ?? NeonTeam.None;
            if (team == NeonTeam.Architecture) archCount++;
            else if (team == NeonTeam.TheStrip)  stripCount++;
        }

        if (archCount > stripCount) archControlTime += Time.deltaTime;
        else if (stripCount > archCount) stripControlTime += Time.deltaTime;

        if (archControlTime >= controlTime && controllingTeam != (int)NeonTeam.Architecture)
        {
            controllingTeam  = (int)NeonTeam.Architecture;
            archControlTime  = 0f;
            stripControlTime = 0f;
            GrantMenuBonusClientRpc(controllingTeam);
        }
        else if (stripControlTime >= controlTime && controllingTeam != (int)NeonTeam.TheStrip)
        {
            controllingTeam  = (int)NeonTeam.TheStrip;
            archControlTime  = 0f;
            stripControlTime = 0f;
            GrantMenuBonusClientRpc(controllingTeam);
        }
    }

    [ClientRpc]
    private void GrantMenuBonusClientRpc(int team)
    {
        NeonTeam myTeam = TeamManager.Instance?.GetTeamForClient(NetworkManager.Singleton.LocalClientId) ?? NeonTeam.None;
        if ((int)myTeam != team) return;
        Debug.Log("MENU BONUS: +150 vision range, enemy cast bars visible for 2 minutes. Chef Kuro nods.");
    }
}
