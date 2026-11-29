// Assets/Scripts/Objectives/MinorObjectives.cs
// Neon Strike — Minor Objectives
// DataNode, SupplyDrop, LullabyCorner, ChefKuros, NanaBlocks
// All in one file to keep the package clean.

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
            client.PlayerObject?.GetComponent<NeonCurrency>()?.AwardNeon(neonBurst);

        NodeCapturedClientRpc(team);
    }

    [ClientRpc]
    private void NodeCapturedClientRpc(int team)
    {
        Debug.Log($"Data Node captured by team {(NeonTeam)team}. Vision granted: {visionRadius} units.");
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  SUPPLY DROP — Periodic resource crash-land
// ─────────────────────────────────────────────────────────────────────────────

public class SupplyDrop : NetworkBehaviour
{
    [Header("Supply Drop")]
    public float healAmount     = 0.25f;  // 25% max HP
    public float neonBonus      = 80f;
    public float spawnInterval  = 120f;   // every 2 minutes

    public NetworkVariable<bool> isAvailable = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        StartCoroutine(DropCycle());
    }

    private IEnumerator DropCycle()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);
            isAvailable.Value = true;
            DropArrivedClientRpc();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsServer || !isAvailable.Value) return;

        BaseHero hero = other.GetComponent<BaseHero>();
        if (hero == null) return;

        isAvailable.Value    = false;
        float heal           = hero.maxHP.Value * healAmount;
        hero.currentHP.Value = Mathf.Min(hero.currentHP.Value + heal, hero.maxHP.Value);
        hero.GetComponent<NeonCurrency>()?.AwardNeon(neonBonus);

        SupplyClaimedClientRpc(hero.OwnerClientId);
    }

    [ClientRpc] private void DropArrivedClientRpc()    { Debug.Log("Supply Drop has landed. Move."); }
    [ClientRpc] private void SupplyClaimedClientRpc(ulong claimant) { Debug.Log($"Supply Drop claimed by {claimant}."); }
}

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
