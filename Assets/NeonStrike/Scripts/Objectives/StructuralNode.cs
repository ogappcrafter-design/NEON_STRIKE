// Assets/Scripts/Objectives/StructuralNode.cs
// We Who Remain — Structural Node
// Replaces standard towers. Each destroyed node releases STRIKE energy,
// empowers allied minions, and increases lane corruption.
// Lane chain: Tier1 → Tier2 → Inhibitor → Nexus becomes vulnerable.

using UnityEngine;
using UnityEngine.AI;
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

    [Header("Look")]
    [Tooltip("Vertex-coloured material for the shot beam (set by the setup script)")]
    public Material beamMaterial;

    public override void OnNetworkSpawn()
    {
        if (!All.Contains(this)) All.Add(this);
        WorldBars.Track(transform, WorldBars.Style.Structure, () => currentHP.Value, () => maxHP.Value, () => owningTeam,
                        () => IsSpawned && !isDestroyed.Value, () => IsProtected());
        isDestroyed.OnValueChanged += OnDestroyedChanged;
        if (isDestroyed.Value) Fall(true);                 // joined after it fell: show the ruin right away
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        isDestroyed.OnValueChanged -= OnDestroyedChanged;
    }

    void OnDestroyedChanged(bool was, bool now) { if (now && !was) Fall(false); }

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
            client.PlayerObject?.GetComponent<NeonCurrency>().Real()?.OnTowerDestroyed();
        }

        // Corruption points to killer
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(killerClientId, out var client2))
        {
            client2.PlayerObject?.GetComponent<CorruptionSystem>().Real()?.AddCorruptionPoints(80f);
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

        // 2. Keep shooting the minion it's already on until that one dies or walks out (focus fire, like League)
        if (lockedMinion != null && ((lockedMinion as Object) == null || !lockedMinion.IsTargetAlive
                                     || !InRange(lockedMinion.TargetTransform.position)))
            lockedMinion = null;
        if (lockedMinion != null) return lockedMinion;

        // 3. Otherwise protect the lane: minions first, champions only once no enemy minion is in range
        var t = Targeting.FindTarget(transform.position, range, owningTeam, this, TargetKind.Minion, TargetKind.Hero);
        if (t != null && t.Kind == TargetKind.Minion) lockedMinion = t;
        return t;
    }

    private ITargetable lockedMinion;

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
        ShowBeam(hitPoint);
    }

    // ── Shot beam: a neon bolt from the turret's top to whatever it hit ─────────

    private LineRenderer beam;
    private Coroutine beamFade;

    Color TeamColor => owningTeam == NeonTeam.Architecture ? new Color(0.35f, 0.85f, 1f) : new Color(1f, 0.25f, 0.85f);

    /// <summary>Highest point of the turret (its art when there is some), a little below the tip.</summary>
    Vector3 Top()
    {
        float top = transform.position.y;
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r != null && !(r is LineRenderer)) top = Mathf.Max(top, r.bounds.max.y);
        return new Vector3(transform.position.x, Mathf.Max(1.5f, top - 0.6f), transform.position.z);
    }

    void ShowBeam(Vector3 hitPoint)
    {
        if (beamMaterial == null) return;
        if (beam == null)
        {
            var go = new GameObject("Shot Beam");
            go.transform.SetParent(transform, false);
            beam = go.AddComponent<LineRenderer>();
            beam.sharedMaterial = beamMaterial;
            beam.positionCount = 2;
            beam.useWorldSpace = true;
            beam.numCapVertices = 4;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
        }
        beam.SetPosition(0, Top());
        beam.SetPosition(1, hitPoint);
        beam.enabled = true;
        if (beamFade != null) StopCoroutine(beamFade);
        beamFade = StartCoroutine(FadeBeam());
    }

    IEnumerator FadeBeam()
    {
        Color c = TeamColor;
        const float life = 0.22f;
        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            float k = 1f - t / life;
            beam.widthMultiplier = 0.35f * k + 0.05f;
            beam.startColor = new Color(1f, 1f, 1f, k);              // white-hot at the turret
            beam.endColor = new Color(c.r, c.g, c.b, k);
            yield return null;
        }
        beam.enabled = false;
        beamFade = null;
    }

    // ── Falling: when a turret is destroyed its model sinks and goes dark ───────

    private bool fallen;

    void Fall(bool instant)
    {
        if (fallen) return;
        fallen = true;
        if (beam != null) beam.enabled = false;
        // Heroes and minions can walk through the ruin
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        var obstacle = GetComponent<NavMeshObstacle>();
        if (obstacle != null) obstacle.enabled = false;
        StartCoroutine(Sink(instant ? 0f : 1.6f));
    }

    IEnumerator Sink(float duration)
    {
        var parts = new System.Collections.Generic.List<Transform>();
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r != null && r.enabled && !(r is LineRenderer)) parts.Add(r.transform);
        if (parts.Count == 0) yield break;

        var start = new Vector3[parts.Count];
        var startScale = new Vector3[parts.Count];
        float height = 0f;
        for (int i = 0; i < parts.Count; i++)
        {
            start[i] = parts[i].position;
            startScale[i] = parts[i].localScale;
            var r = parts[i].GetComponent<Renderer>();
            height = Mathf.Max(height, r.bounds.size.y);
        }

        // Dark, burnt-out look: no glow, dimmed colour
        var block = new MaterialPropertyBlock();
        foreach (var t in parts)
        {
            var r = t.GetComponent<Renderer>();
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", Color.black);
            block.SetColor("_Color", new Color(0.32f, 0.3f, 0.36f));
            block.SetColor("_BaseColor", new Color(0.32f, 0.3f, 0.36f));
            r.SetPropertyBlock(block);
        }

        float drop = height * 0.45f;                          // leaves a ~1.2 m broken stump
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float ease = k * k;                                         // slow start, then it gives way
            float shake = (1f - k) * 0.12f;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] == null) continue;
                Vector3 jitter = new Vector3(Random.Range(-shake, shake), 0f, Random.Range(-shake, shake));
                parts[i].position = start[i] + Vector3.down * (drop * ease) + jitter;
                parts[i].localScale = new Vector3(startScale[i].x, startScale[i].y * (1f - 0.3f * ease), startScale[i].z);
            }
            yield return null;
        }
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] == null) continue;
            parts[i].position = start[i] + Vector3.down * drop;
            parts[i].localScale = new Vector3(startScale[i].x, startScale[i].y * 0.7f, startScale[i].z);
        }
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
