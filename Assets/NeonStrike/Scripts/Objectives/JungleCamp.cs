// Assets/Scripts/Objectives/JungleCamp.cs
// Neon Strike — Jungle Camp
// Handles both jungle sides: The Maintenance Level (Architecture) and The Dead Zone (Strip).
// Certain camps grant STRIKE exposure stacks to the killer.

using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public enum CampDifficulty { Weak, Standard, Hard }
public enum CampBuff       { None, ArchitectureBuff, StripBuff }

public class JungleCamp : NetworkBehaviour, ITargetable
{
    [Header("Camp Identity")]
    public string      campName;
    public NeonTeam    associatedTeam;
    public CampDifficulty difficulty;
    public float       respawnTime;

    [Header("Rewards")]
    public float       neonRewardMin   = 80f;
    public float       neonRewardMax   = 120f;
    public float       xpReward        = 60f;
    public CampBuff    buffOnKill      = CampBuff.None;
    public bool        grantStrikeExposure = false;
    public float       corruptionPointsOnKill = 30f;

    [Header("Buff Durations")]
    public float architectureBuffDuration = 90f;  // +15% dmg reduction, +10 armor
    public float stripBuffDuration        = 90f;  // +15% ability power, +10% healing

    // ── Networked State ──────────────────────────────────────────────────────

    public NetworkVariable<bool> isAlive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> campHP = new NetworkVariable<float>(
        500f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> campMaxHP = new NetworkVariable<float>(
        500f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Private ──────────────────────────────────────────────────────────────

    private float attackTimer;

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    public override void OnNetworkSpawn()
    {
        WorldBars.Track(transform, WorldBars.Style.Monster, () => campHP.Value, () => campMaxHP.Value, () => NeonTeam.None,
                        () => IsSpawned && isAlive.Value);
        if (!IsServer) return;

        // Set camp HP based on difficulty
        float hp = difficulty == CampDifficulty.Weak   ? 300f :
                   difficulty == CampDifficulty.Standard? 600f : 1200f;
        campMaxHP.Value = hp;
        campHP.Value    = hp;
        isAlive.Value   = true;
    }

    void Update()
    {
        if (!IsServer || !isAlive.Value) return;
        AttackNearbyHeroes();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DAMAGE
    // ─────────────────────────────────────────────────────────────────────────

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float amount, ulong attackerClientId) => ServerTakeDamage(amount, attackerClientId);

    /// <summary>Server-side damage entry point.</summary>
    public void ServerTakeDamage(float amount, ulong attackerClientId)
    {
        if (!IsServer || !isAlive.Value) return;

        campHP.Value = Mathf.Max(0f, campHP.Value - amount);
        if (campHP.Value <= 0f) OnCampKilled(attackerClientId);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  KILL LOGIC
    // ─────────────────────────────────────────────────────────────────────────

    private void OnCampKilled(ulong killerClientId)
    {
        isAlive.Value = false;

        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(killerClientId, out var client))
        {
            GameObject playerObj = client.PlayerObject?.gameObject;
            if (playerObj != null)
            {
                // Award Neon
                float neon = Random.Range(neonRewardMin, neonRewardMax);
                playerObj.GetComponent<NeonCurrency>()?.AwardNeon(neon);

                // Award corruption points
                playerObj.GetComponent<CorruptionSystem>()?.AddCorruptionPoints(corruptionPointsOnKill);

                // STRIKE exposure stack on specific camps
                if (grantStrikeExposure)
                {
                    playerObj.GetComponent<CorruptionSystem>()?.AddCorruptionPoints(25f);
                    Debug.Log($"{playerObj.name} absorbed STRIKE exposure from {campName}.");
                }
            }
        }

        // Grant buff if applicable
        if (buffOnKill != CampBuff.None)
            GrantBuffToKillerTeam(killerClientId);

        StartCoroutine(RespawnCamp());
    }

    private void GrantBuffToKillerTeam(ulong killerClientId)
    {
        NeonTeam killerTeam = TeamManager.Instance != null
            ? TeamManager.Instance.GetTeamForClient(killerClientId)
            : NeonTeam.None;

        if (killerTeam == NeonTeam.None) return;

        float duration = buffOnKill == CampBuff.ArchitectureBuff
            ? architectureBuffDuration
            : stripBuffDuration;

        GrantBuffClientRpc((int)killerTeam, (int)buffOnKill, duration);
    }

    private IEnumerator RespawnCamp()
    {
        yield return new WaitForSeconds(respawnTime);
        campHP.Value  = campMaxHP.Value;
        isAlive.Value = true;
        RespawnVFXClientRpc();
    }

    private void AttackNearbyHeroes()
    {
        attackTimer += Time.deltaTime;
        if (attackTimer < 1.5f) return;
        attackTimer = 0f;

        float dmg = difficulty == CampDifficulty.Weak ? 15f :
                    difficulty == CampDifficulty.Standard ? 30f : 55f;
        float range = 3f;

        Collider[] hits = Physics.OverlapSphere(transform.position, range);
        foreach (var col in hits)
        {
            BaseHero hero = col.GetComponent<BaseHero>();
            if (hero != null)
            {
                hero.ApplyDamage(dmg);
                break;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT RPCS
    // ─────────────────────────────────────────────────────────────────────────

    [ClientRpc]
    private void GrantBuffClientRpc(int teamIndex, int buffType, float duration)
    {
        NeonTeam myTeam = TeamManager.Instance != null
            ? TeamManager.Instance.GetTeamForClient(NetworkManager.Singleton.LocalClientId)
            : NeonTeam.None;

        if ((int)myTeam != teamIndex) return;

        CampBuff buff = (CampBuff)buffType;
        if (buff == CampBuff.ArchitectureBuff)
            Debug.Log($"ARCHITECTURE BUFF: +15% dmg reduction, +10 armor/resist for {duration}s");
        else
            Debug.Log($"STRIP BUFF: +15% ability power, +10% healing for {duration}s");
    }

    [ClientRpc]
    private void RespawnVFXClientRpc()
    {
        Debug.Log($"{campName} has respawned.");
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 3f);
    }

    // ── ITargetable ──────────────────────────────────────────────────────────
    public NeonTeam   TargetTeam      => NeonTeam.None;
    public bool       IsTargetAlive   => IsSpawned && isAlive.Value;
    public Transform  TargetTransform => transform;
    public TargetKind Kind            => TargetKind.Monster;
    public float      TargetHealth    => campHP.Value;
    public void ReceiveHit(float amount, BaseHero sourceHero, DamageType type)
        => ServerTakeDamage(amount, sourceHero != null ? sourceHero.OwnerClientId : ulong.MaxValue);
}
