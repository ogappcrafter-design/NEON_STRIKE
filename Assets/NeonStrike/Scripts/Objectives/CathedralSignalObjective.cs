// Assets/Scripts/Objectives/CathedralSignalObjective.cs
// We Who Remain — The Cathedral Signal (Central Objective)
// Dragon/Baron equivalent. Stage 5 entity anchored at map center.
// First spawn: 5:00. Respawn: 6 min.
// Upgrades to FULL CATHEDRAL at 20:00.
// Killing team gets: +20% damage, +15% move speed for 3 minutes (stacking duration).

using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public class CathedralSignalObjective : NetworkBehaviour, ITargetable
{
    [Header("Spawn Timing")]
    public float firstSpawnTime    = 300f;    // 5:00
    public float respawnDelay      = 360f;    // 6 minutes
    public float fullCathedralTime = 1200f;   // 20:00

    [Header("Stats — Cathedral Signal (Early)")]
    public float signalHP          = 8000f;
    public float signalDamage      = 80f;
    public float signalAttackRate  = 2f;
    public float signalRange       = 6f;

    [Header("Stats — Full Cathedral (Late)")]
    public float fullCathedralHP       = 20000f;
    public float fullCathedralDamage   = 150f;

    [Header("Buff Settings — Cathedral Empowerment")]
    public float buffDamageBonus        = 0.20f;   // +20%
    public float buffMoveSpeedBonus     = 1.5f;    // +15% approx
    public float buffBaseDuration       = 180f;    // 3 minutes
    public float buffStackDuration      = 30f;     // +30s per stack

    [Header("Full Cathedral Buff")]
    public float fullBuffDamageBonus    = 0.35f;
    public float fullBuffMoveBonus      = 2.0f;
    public float fullBuffDuration       = 150f;
    public bool  fullBuffMakesTowersInvulnerable = true;

    // ── Networked State ──────────────────────────────────────────────────────

    public NetworkVariable<float> currentHP = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isAlive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isFullCathedral = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Internal ─────────────────────────────────────────────────────────────

    private float nextAttackTime;
    private int   killCount;
    // Track buff stacks per team
    private Dictionary<NeonTeam, int>   buffStacks   = new Dictionary<NeonTeam, int>();
    private Dictionary<NeonTeam, float> buffTimers   = new Dictionary<NeonTeam, float>();

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        buffStacks[NeonTeam.Architecture] = 0;
        buffStacks[NeonTeam.TheStrip]     = 0;
        buffTimers[NeonTeam.Architecture] = 0f;
        buffTimers[NeonTeam.TheStrip]     = 0f;
        StartCoroutine(SpawnSequence());
    }

    void Update()
    {
        if (!IsServer) return;
        if (!isAlive.Value) return;

        AttackNearbyHeroes();
        TickBuffTimers();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  SPAWN SEQUENCE
    // ─────────────────────────────────────────────────────────────────────────

    private IEnumerator SpawnSequence()
    {
        yield return new WaitForSeconds(firstSpawnTime);
        Spawn();

        while (true)
        {
            // Wait until killed or respawn time passes
            yield return new WaitUntil(() => !isAlive.Value);

            // Check for Full Cathedral upgrade at 20:00
            if (Time.time >= fullCathedralTime && !isFullCathedral.Value)
            {
                isFullCathedral.Value = true;
                FullCathedralArrivalClientRpc();
            }

            yield return new WaitForSeconds(respawnDelay);
            Spawn();
        }
    }

    private void Spawn()
    {
        float hp     = isFullCathedral.Value ? fullCathedralHP : signalHP;
        currentHP.Value = hp;
        isAlive.Value   = true;
        SpawnAnnounceClientRpc(isFullCathedral.Value);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  COMBAT
    // ─────────────────────────────────────────────────────────────────────────

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float amount, ulong attackerClientId) => ServerTakeDamage(amount, attackerClientId);

    /// <summary>Server-side damage entry point.</summary>
    public void ServerTakeDamage(float amount, ulong attackerClientId)
    {
        if (!IsServer || !isAlive.Value) return;

        currentHP.Value = Mathf.Max(0f, currentHP.Value - amount);

        if (currentHP.Value <= 0f)
        {
            isAlive.Value = false;
            killCount++;
            OnKilled(attackerClientId);
        }
    }

    private void AttackNearbyHeroes()
    {
        if (Time.time < nextAttackTime) return;

        float dmg   = isFullCathedral.Value ? fullCathedralDamage : signalDamage;
        Collider[] hits = Physics.OverlapSphere(transform.position, signalRange);

        foreach (var col in hits)
        {
            BaseHero hero = col.GetComponent<BaseHero>();
            if (hero != null)
            {
                hero.ApplyDamage(dmg);
                nextAttackTime = Time.time + signalAttackRate;
                break; // one target per tick
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  BUFF ON KILL
    // ─────────────────────────────────────────────────────────────────────────

    private void OnKilled(ulong killerClientId)
    {
        NeonTeam winningTeam = TeamManager.Instance != null
            ? TeamManager.Instance.GetTeamForClient(killerClientId)
            : NeonTeam.None;

        if (winningTeam == NeonTeam.None) return;

        // Apply Neon award
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(killerClientId, out var client))
            client.PlayerObject?.GetComponent<NeonCurrency>().Real()?.OnCathedralSignalKill();

        // Stack buff duration
        if (!buffStacks.ContainsKey(winningTeam)) buffStacks[winningTeam] = 0;
        buffStacks[winningTeam]++;
        float duration = isFullCathedral.Value ? fullBuffDuration
            : buffBaseDuration + (buffStacks[winningTeam] - 1) * buffStackDuration;
        buffTimers[winningTeam] = duration;

        float dmgBonus   = isFullCathedral.Value ? fullBuffDamageBonus : buffDamageBonus;
        float speedBonus = isFullCathedral.Value ? fullBuffMoveBonus   : buffMoveSpeedBonus;

        ApplyCathedralBuffToTeamClientRpc((int)winningTeam, dmgBonus, speedBonus, duration, isFullCathedral.Value);

        // Full Cathedral also makes friendly towers invulnerable
        if (isFullCathedral.Value && fullBuffMakesTowersInvulnerable)
            MakeFriendlyTowersInvulnerableClientRpc((int)winningTeam, fullBuffDuration);
    }

    private void TickBuffTimers()
    {
        foreach (NeonTeam team in new[] { NeonTeam.Architecture, NeonTeam.TheStrip })
        {
            if (buffTimers[team] > 0f)
            {
                buffTimers[team] -= Time.deltaTime;
                if (buffTimers[team] <= 0f)
                    RemoveCathedralBuffClientRpc((int)team);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT RPCS
    // ─────────────────────────────────────────────────────────────────────────

    [ClientRpc]
    private void SpawnAnnounceClientRpc(bool isFull)
    {
        string msg = isFull ? "FULL CATHEDRAL AWAKENS." : "The Cathedral Signal stirs.";
        Debug.Log(msg);
    }

    [ClientRpc]
    private void FullCathedralArrivalClientRpc()
    {
        // Play map-wide audio event — the low resonance tone
        Debug.Log("FULL CATHEDRAL — The city holds its breath.");
    }

    [ClientRpc]
    private void ApplyCathedralBuffToTeamClientRpc(int teamIndex, float dmg, float speed, float duration, bool isFull)
    {
        NeonTeam myTeam = TeamManager.Instance != null
            ? TeamManager.Instance.GetTeamForClient(NetworkManager.Singleton.LocalClientId)
            : NeonTeam.None;

        if ((int)myTeam != teamIndex) return;

        // Apply to local hero — hook into HeroController for speed, CorruptionSystem for damage
        Debug.Log($"CATHEDRAL EMPOWERMENT: +{dmg * 100}% DMG | +{speed} speed | {duration}s");
    }

    [ClientRpc]
    private void RemoveCathedralBuffClientRpc(int teamIndex)
    {
        NeonTeam myTeam = TeamManager.Instance != null
            ? TeamManager.Instance.GetTeamForClient(NetworkManager.Singleton.LocalClientId)
            : NeonTeam.None;

        if ((int)myTeam != teamIndex) return;
        Debug.Log("Cathedral Empowerment expired.");
    }

    [ClientRpc]
    private void MakeFriendlyTowersInvulnerableClientRpc(int teamIndex, float duration)
    {
        Debug.Log($"Team {(NeonTeam)teamIndex} towers are INDESTRUCTIBLE for {duration}s.");
    }

    // ── ITargetable ──────────────────────────────────────────────────────────
    public NeonTeam   TargetTeam      => NeonTeam.None;
    public bool       IsTargetAlive   => IsSpawned && isAlive.Value;
    public Transform  TargetTransform => transform;
    public TargetKind Kind            => TargetKind.Objective;
    public float      TargetHealth    => currentHP.Value;
    public void ReceiveHit(float amount, BaseHero sourceHero, DamageType type)
        => ServerTakeDamage(amount, sourceHero != null ? sourceHero.OwnerClientId : ulong.MaxValue);
}
