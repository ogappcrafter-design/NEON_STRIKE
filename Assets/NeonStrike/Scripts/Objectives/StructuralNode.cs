// Assets/Scripts/Objectives/StructuralNode.cs
// Neon Strike — Structural Node
// Replaces standard towers. Each destroyed node releases STRIKE energy,
// empowers allied minions, and increases lane corruption.
// Lane chain: Tier1 → Tier2 → Inhibitor → Nexus becomes vulnerable.

using UnityEngine;
using Unity.Netcode;
using System.Collections;

public enum NodeType
{
    Tier1,      // Security Node / Corner Post
    Tier2,      // Enforcement Pillar / Block Wall
    Inhibitor,  // Containment Field / Checkpoint Gate
}

public enum LaneID { Top, Mid, Bot }

public class StructuralNode : NetworkBehaviour, ITargetable
{
    [Header("Identity")]
    public NeonTeam owningTeam;
    public NodeType nodeType;
    public LaneID   lane;
    public string   displayName;

    [Header("Stats")]
    public NetworkVariable<float> currentHP = new NetworkVariable<float>(
        2000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<float> maxHP = new NetworkVariable<float>(
        2000f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> isDestroyed = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Header("Attack Settings")]
    public float range          = 10f;
    public float attackRate     = 1.5f;
    public float damage         = 30f;
    public float projectileSpeed = 20f;
    public GameObject projectilePrefab;

    [Header("Empowerment on Destruction")]
    public float minionHPBonus      = 50f;
    public float minionDamageBonus  = 10f;

    // ── Internal ─────────────────────────────────────────────────────────────

    private float nextAttackTime;
    private BaseHero aggroHero;      // enemy hero who attacked one of our heroes under this tower

    /// <summary>Every tower on the map (both teams).</summary>
    public static readonly System.Collections.Generic.List<StructuralNode> All = new System.Collections.Generic.List<StructuralNode>();

    [Header("Damage")]
    [Tooltip("Tower shots hurt minions this much more (a wave can't tank a tower forever)")]
    public float minionDamageMult = 2f;

    public override void OnNetworkSpawn()
    {
        if (!All.Contains(this)) All.Add(this);
        WorldBars.Track(transform, WorldBars.Style.Structure, () => currentHP.Value, () => maxHP.Value, () => owningTeam,
                        () => IsSpawned && !isDestroyed.Value, () => IsProtected());
    }

    public override void OnNetworkDespawn() { All.Remove(this); }

    /// <summary>Like League: a lane's inner tower can't be damaged while the one in front of it stands.</summary>
    public bool IsProtected()
    {
        if (nodeType == NodeType.Tier1) return false;
        NodeType front = nodeType == NodeType.Tier2 ? NodeType.Tier1 : NodeType.Tier2;
        foreach (var n in All)
            if (n != null && n != this && n.owningTeam == owningTeam && n.lane == lane && n.nodeType == front && !n.isDestroyed.Value)
                return true;
        return false;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UPDATE — Attack Logic
    // ─────────────────────────────────────────────────────────────────────────

    void Update()
    {
        if (!IsServer || isDestroyed.Value) return;

        if (Time.time >= nextAttackTime)
        {
            ITargetable target = FindBestTargetT();
            if (target != null)
            {
                FireAt(target);
                nextAttackTime = Time.time + attackRate;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DAMAGE
    // ─────────────────────────────────────────────────────────────────────────

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float amount, ulong attackerClientId) => ServerTakeDamage(amount, attackerClientId);

    /// <summary>Server-side damage entry point.</summary>
    public void ServerTakeDamage(float amount, ulong attackerClientId)
    {
        if (!IsServer || isDestroyed.Value || IsProtected()) return;

        currentHP.Value = Mathf.Max(0f, currentHP.Value - amount);

        if (currentHP.Value <= 0f)
            DestroyNode(attackerClientId);
    }

    public void HealPercent(float percent)
    {
        if (!IsServer || isDestroyed.Value) return;
        currentHP.Value = Mathf.Min(currentHP.Value + (maxHP.Value * percent), maxHP.Value);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DESTRUCTION
    // ─────────────────────────────────────────────────────────────────────────

    private void DestroyNode(ulong killerClientId)
    {
        isDestroyed.Value = true;

        // Award Neon to killer
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(killerClientId, out var client))
        {
            client.PlayerObject?.GetComponent<NeonCurrency>()?.OnTowerDestroyed();
        }

        // Corruption points to killer
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(killerClientId, out var client2))
        {
            client2.PlayerObject?.GetComponent<CorruptionSystem>()?.AddCorruptionPoints(80f);
        }

        // Empower allied minions in this lane
        EmpowerMinionsInLane();

        // Check if Nexus should become vulnerable
        CheckNexusVulnerability();

        NodeDestroyedClientRpc();
        Debug.Log($"{displayName} ({lane} lane) destroyed by client {killerClientId}");
    }

    private void EmpowerMinionsInLane()
    {
        // The team that destroyed this node gets stronger waves in this lane from now on
        foreach (var spawner in FindObjectsOfType<MinionSpawner>())
            if (spawner.team != owningTeam) spawner.AddLaneEmpowerment(lane, minionHPBonus, minionDamageBonus);
        if (owningTeam == NeonTeam.Architecture && MapEvents.Instance != null) MapEvents.Instance.OnArchitectureTowerDestroyed();
    }

    private void CheckNexusVulnerability()
    {
        // Find all nodes in this lane on the same team
        StructuralNode[] allNodes = FindObjectsOfType<StructuralNode>();
        bool tier1Down    = false;
        bool tier2Down    = false;
        bool inhibitorDown = false;

        foreach (var node in allNodes)
        {
            if (node.owningTeam != owningTeam || node.lane != lane) continue;
            if (node.nodeType == NodeType.Tier1     && node.isDestroyed.Value) tier1Down     = true;
            if (node.nodeType == NodeType.Tier2     && node.isDestroyed.Value) tier2Down     = true;
            if (node.nodeType == NodeType.Inhibitor && node.isDestroyed.Value) inhibitorDown = true;
        }

        // Nexus becomes vulnerable once the inhibitor in any lane is down
        if (inhibitorDown)
        {
            NexusCore[] nexii = FindObjectsOfType<NexusCore>();
            foreach (var nexus in nexii)
            {
                if (nexus.owningTeam == owningTeam)
                    nexus.SetVulnerable(true);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ATTACK
    // ─────────────────────────────────────────────────────────────────────────

    private ITargetable FindBestTargetT()
    {
        // 1. Keep punishing a hero who attacked one of ours here, while they stay in range
        if (aggroHero != null && (aggroHero.IsDead || !InRange(aggroHero.transform.position))) aggroHero = null;
        if (aggroHero == null)
        {
            foreach (var ally in BaseHero.All)
            {
                if (ally == null || ally.IsDead || ally.Team != owningTeam || !InRange(ally.transform.position)) continue;
                var attacker = ally.RecentHeroAttacker;
                if (attacker != null && attacker.Team != owningTeam && InRange(attacker.transform.position)) { aggroHero = attacker; break; }
            }
        }
        if (aggroHero != null) return aggroHero;

        // 2. Otherwise protect the lane: minions first, then heroes
        return Targeting.FindTarget(transform.position, range, owningTeam, this, TargetKind.Minion, TargetKind.Hero);
    }

    bool InRange(Vector3 p)
    {
        Vector3 d = p - transform.position; d.y = 0f;
        return d.sqrMagnitude <= range * range;
    }

    private void FireAt(ITargetable target)
    {
        // Repeated tower shots on the same hero ramp up (+25% per shot) so tower diving is a real decision
        if (target.Kind == TargetKind.Hero && ReferenceEquals(target, lastHeroTarget)) heroShotStacks++;
        else heroShotStacks = 0;
        lastHeroTarget = target.Kind == TargetKind.Hero ? target : null;
        float dmg = damage * (1f + 0.25f * Mathf.Min(heroShotStacks, 4)) * (attackSpeedBuffActive ? 1.2f : 1f);
        if (target.Kind == TargetKind.Minion) dmg *= minionDamageMult;
        Targeting.Hit(target, dmg, null, DamageType.Physical);
        TowerShotClientRpc(target.TargetTransform.position + Vector3.up);
    }

    private ITargetable lastHeroTarget;
    private int heroShotStacks;
    [HideInInspector] public bool attackSpeedBuffActive;   // set by MapEvents during Corporate Lockdown

    [ClientRpc] private void TowerShotClientRpc(Vector3 hitPoint)
    {
        Sfx.At("tower_shot", transform.position, 0.8f);
        Sfx.At("gen_impact_magic", hitPoint, 0.6f, 0.8f);
        /* hook: neon beam from tower top to hitPoint */
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  VISUAL
    // ─────────────────────────────────────────────────────────────────────────

    void OnDrawGizmosSelected()
    {
        Gizmos.color = owningTeam == NeonTeam.Architecture ? Color.cyan : Color.magenta;
        Gizmos.DrawWireSphere(transform.position, range);
    }

    [ClientRpc]
    private void NodeDestroyedClientRpc()
    {
        // Trigger destruction VFX, audio, STRIKE energy burst particles
        Sfx.AtFirst("tower_destroyed|gen_explosion", transform.position);
        Debug.Log($"{displayName} destruction sequence — STRIKE energy released.");
    }

    // ── ITargetable ──────────────────────────────────────────────────────────
    public NeonTeam   TargetTeam      => owningTeam;
    public bool       IsTargetAlive   => IsSpawned && !isDestroyed.Value && !IsProtected();
    public Transform  TargetTransform => transform;
    public TargetKind Kind            => TargetKind.Structure;
    public float      TargetHealth    => currentHP.Value;
    public void ReceiveHit(float amount, BaseHero sourceHero, DamageType type)
        => ServerTakeDamage(amount, sourceHero != null ? sourceHero.OwnerClientId : ulong.MaxValue);
}
