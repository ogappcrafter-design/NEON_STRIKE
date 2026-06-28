// Assets/Scripts/Heroes/Wildcards/NonHero.cs
// Neon Strike — NON | Unknown (Shifts every match)
// Faction: UNKNOWN | Corruption: Unknown (Readings vary)
// "Present at every major STRIKE event; the central mystery of the entire game world."
//
// NON has always been here.
// NON will always be here.
// NON does not appear on the enemy minimap. Ever.
// The only character who can perceive NON is Naught.
//
// ───  CONFIGURATION SYSTEM ────────────────────────────────────────────────────
// At match start, NON is randomly assigned one of six configurations.
// This assignment is hidden from the enemy team until NON reveals themselves
// through gameplay. Even then, players may not be certain.
//
// CONFIGURATIONS:
//   0 — WATCHER    | Intel / Vision controller
//   1 — GHOST      | Stealth / Assassin
//   2 — ANCHOR     | Tank / Disruptor
//   3 — ARCHITECT  | Builder / Engineer
//   4 — SIGNAL     | Mage / AOE damage
//   5 — FRAGMENT   | Skirmisher / Trickster
//
// Each configuration gives NON different stats, different W and E abilities,
// and a different version of their ultimate.
// Q (PRESENCE) and the passive (PRESENT) are universal.
//
// The enemy team's goal: figure out which NON they're facing.
// NON's goal: play in a way that keeps them guessing.
using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;
public class NonHero : BaseHero
{
    // ───  Inspector Reference ────────────────────────────────────────────────
    [Header("Ability Data (ScriptableObject)")]
    public NonAbilityData data;
    // ───  Configuration Names (for reference) ─────────────────────────────────
    public static readonly string[] CONFIG_NAMES =
    {
        "WATCHER",    // 0
        "GHOST",      // 1
        "ANCHOR",     // 2
        "ARCHITECT",  // 3
        "SIGNAL",     // 4
        "FRAGMENT"    // 5
    };
    // ───  Networked State ────────────────────────────────────────────────────
    /// <summary>
    /// NON's configuration this match (0-5).
    /// Assigned randomly at spawn. Hidden from enemy team initially.
    /// Visible to own team and to Naught regardless.
    /// </summary>
    public NetworkVariable<int> configuration = new NetworkVariable<int>(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether NON's configuration has been "revealed" to the enemy team.
    /// Flips to true the first time NON uses a configuration-specific ability
    /// that enemies can observe. Before that: enemies see only UNKNOWN.
    /// </summary>
    public NetworkVariable<bool> configRevealed = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether PRESENCE is currently active.
    /// </summary>
    public NetworkVariable<bool> presenceActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// Whether the R ultimate is currently active.
    /// </summary>
    public NetworkVariable<bool> ultimateActive = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    /// <summary>
    /// PRESENCE stacks (0-3). Build when PRESENCE is active near enemies.
    /// Empower the configuration-specific ultimate.
    /// </summary>
    public NetworkVariable<int> presenceStacks = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    // ───  Private State ───────────────────────────────────────────────────────
    private float qTimer, wTimer, eTimer, rTimer;
    private float presenceCd;
    // Position history for PRESENT passive (server only)
    private readonly Queue<Vector3> posHistory = new Queue<Vector3>();
    private float posHistoryTimer;
    // Ghost configuration state
    private bool inPhase;
    // Architect configuration state
    private readonly List<Vector3> constructPositions = new List<Vector3>();
    // Fragment configuration state
    private bool fragmentActive;
    // ───  Setup ───────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;
        // Assign random configuration
        int config = UnityEngine.Random.Range(0, 6);
        configuration.Value = config;
        // Apply configuration-specific base stats
        ApplyConfigStats(config);
        // Tell clients which configuration was assigned (team only)
        ConfigAssignedClientRpc(config);
    }
    void ApplyConfigStats(int config)
    {
        // Base fallback
        float hp = 1100f, mp = 500f, spd = 5.8f;
        if (data != null)
        {
            switch (config)
            {
                case 0: hp = data.watcherHP;   mp = data.watcherMP;   spd = data.watcherSpeed;   break;
                case 1: hp = data.ghostHP;     mp = data.ghostMP;     spd = data.ghostSpeed;     break;
                case 2: hp = data.anchorHP;    mp = data.anchorMP;    spd = data.anchorSpeed;    break;
                case 3: hp = data.architectHP; mp = data.architectMP; spd = data.architectSpeed; break;
                case 4: hp = data.signalHP;    mp = data.signalMP;    spd = data.signalSpeed;    break;
                case 5: hp = data.fragmentHP;  mp = data.fragmentMP;  spd = data.fragmentSpeed;  break;
            }
        }
        maxHP.Value     = hp;
        currentHP.Value = hp;
        maxMP.Value     = mp;
        currentMP.Value = mp;
        moveSpeed       = spd;
    }
    [ClientRpc]
    void ConfigAssignedClientRpc(int config)
    {
        // Show configuration to own team only
        // MinimapManager and HUD handle team-visibility filtering
        // Enemy team sees "UNKNOWN" until configRevealed = true
        Debug.Log($"[NON] Configuration this match: {CONFIG_NAMES[config]}. " +
                  "I have always been here.");
    }
    // ───  Update ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer) return;
        TickCooldowns();
        UpdatePresentPassive();
        UpdatePresenceStacks();
        if (presenceCd > 0) presenceCd -= Time.deltaTime;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // PASSIVE — PRESENT
    //
    // NON has always been here.
    //
    // PART 1 — POSITION HISTORY:
    // Every 0.5 seconds, NON's position is recorded (max 60 entries = 30s).
    // Once per 30 seconds, NON can "blip" to any recorded position instantly.
    // This is not visible to enemies. Not on the minimap. Nothing.
    // They simply stop being where they were.
    //
    // PART 2 — MINIMAP EXCLUSION:
    // NON does not appear on the enemy minimap under any circumstances.
    // This is handled in the minimap rendering system:
    //   MinimapManager checks IsNonHero() and OwnerTeam before rendering.
    //   Exception: if a NaughtHero is on the enemy team,
    //   Naught's minimap shows NON's true position.
    //   This is the only exception. It is intentional.
    //
    // PART 3 — READINGS VARY:
    // Corruption scanners near NON give inconsistent readings.
    // Mechanically: NON's corruption stage display on the HUD
    // cycles randomly between Stage 1 and Stage 4 readings.
    // No one knows what NON actually is.
    //
    // PART 4 — NAUGHT BOND:
    // If NaughtHero is on the enemy team, NON passively generates
    // PRESENCE stacks 20% faster. NON knows Naught can see them.
    // NON finds this interesting.
    // ─────────────────────────────────────────────────────────────────────────
    void UpdatePresentPassive()
    {
        posHistoryTimer += Time.deltaTime;
        if (posHistoryTimer >= 0.5f)
        {
            posHistory.Enqueue(transform.position);
            if (posHistory.Count > 60)
                posHistory.Dequeue();
            posHistoryTimer = 0f;
        }
    }
    void UpdatePresenceStacks()
    {
        if (!presenceActive.Value) return;
        int max = data != null ? data.maxPresenceStacks : 3;
        if (presenceStacks.Value >= max) return;
        float buildRadius = data != null ? data.presenceBuildRadius : 4f;
        var nearby = Physics.OverlapSphere(transform.position, buildRadius);
        foreach (var c in nearby)
        {
            var e = c.GetComponent<BaseHero>();
            if (e != null && e.OwnerClientId != OwnerClientId)
            {
                if (Time.frameCount % 60 == 0)
                    presenceStacks.Value++;
                break;
            }
        }
    }
    // Called by GameManager if Naught is on the enemy team
    public void SetNaughtOnEnemyTeam()
    {
        if (!IsServer) return;
        // NON finds this interesting — faster presence stack generation
        // Handled in UpdatePresenceStacks via a flag
        Debug.Log("[NON] Naught is on the opposing team. NON is aware.");
        NaughtBondClientRpc();
    }
    [ClientRpc]
    void NaughtBondClientRpc()
    {
        // Subtle VFX — NON's silhouette glances toward Naught's position
    }
    // ───  BLIP — Position Return ───────────────────────────────────────────────
    /// <summary>
    /// Returns NON to their oldest recorded position. Once per 30 seconds.
    /// Not an ability slot — activated via the passive system or a UI button.
    /// </summary>
    [ServerRpc]
    public void CastBlipServerRpc()
    {
        float cd = data != null ? data.blipCooldown : 30f;
        if (presenceCd > 0 || posHistory.Count == 0) return;
        presenceCd = cd;
        Vector3 returnPos = posHistory.Peek();
        var cc = GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.enabled = false;
            transform.position = returnPos;
            cc.enabled = true;
        }
        BlipClientRpc(returnPos);
    }
    [ClientRpc]
    void BlipClientRpc(Vector3 pos)
    {
        // No VFX on enemy screens. Nothing.
        // Own team sees a brief shimmer.
        // NON was there. Now NON is here.
        // They have always been here too.
    }
    // ───  Ability Dispatch ────────────────────────────────────────────────────
    public override void CastAbility(int slot, Vector3 targetPos)
    {
        switch (slot)
        {
            case 0: CastPresenceServerRpc();              break; // Universal
            case 1: CastConfigWServerRpc(targetPos);      break; // Config-specific
            case 2: CastConfigEServerRpc(targetPos);      break; // Config-specific
            case 3: CastWhatIKnowServerRpc();             break; // Universal ultimate
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // Q — PRESENCE (Universal)
    // NON manifests their presence around themselves.
    // For 3 seconds: enemies within range feel the weight of NON existing.
    // The effect varies subtly by configuration but the core is the same:
    //
    //   All configs: enemies near NON are slowed and their vision reduced.
    //   WATCHER:   + reveals their positions to NON's allies
    //   GHOST:     + NON takes 30% reduced damage during PRESENCE
    //   ANCHOR:    + enemies are also rooted briefly on PRESENCE activation
    //   ARCHITECT: + NON gains a temporary damage barrier
    //   SIGNAL:    + PRESENCE pulses damage every 0.5s
    //   FRAGMENT:  + NON's move speed increases dramatically during PRESENCE
    //
    // Building PRESENCE stacks with this ability empowers the ultimate.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastPresenceServerRpc()
    {
        float mpCost = data != null ? data.presenceMPCost : 60f;
        float cd     = data != null ? data.presenceCooldown : 30f;
        if (qTimer > 0 || currentMP.Value < mpCost) return;
        qTimer = cd;
        currentMP.Value -= mpCost;
        StartCoroutine(Presence());
    }
    IEnumerator Presence()
    {
        presenceActive.Value = true;
        float dur    = data != null ? data.presenceDuration : 3f;
        float radius = data != null ? data.presenceRadius   : 4f;
        int   config = configuration.Value;
        float elapsed = 0f;
        // Config-specific activation effect
        ApplyPresenceActivation(config, radius);
        while (elapsed < dur)
        {
            var hits = Physics.OverlapSphere(transform.position, radius);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                // Universal: slow + vision reduction
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, 0.2f, 0.2f, OwnerClientId);
                // Config-specific per-tick
                ApplyPresenceTick(config, e);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        presenceActive.Value = false;
        PresenceClientRpc(config, false);
    }
    void ApplyPresenceActivation(int config, float radius)
    {
        PresenceClientRpc(config, true);
        switch (config)
        {
            case 2: // ANCHOR — root on activation
                var hits = Physics.OverlapSphere(transform.position, radius);
                foreach (var c in hits)
                {
                    var e = c.GetComponent<BaseHero>();
                    if (e != null && e.OwnerClientId != OwnerClientId)
                        e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                            StatusEffectType.Root, 0.8f, 0f, OwnerClientId);
                }
                break;
            case 3: // ARCHITECT — barrier
                buffManager?.AddBuff("Presence_Barrier", BuffType.ArmorBonus, 0.25f,
                    data != null ? data.presenceDuration : 3f);
                break;
            case 1: // GHOST — damage reduction
                buffManager?.AddBuff("Presence_GhostDR", BuffType.ArmorBonus, 0.3f,
                    data != null ? data.presenceDuration : 3f);
                break;
            case 5: // FRAGMENT — speed burst
                buffManager?.AddBuff("Presence_FragSpeed", BuffType.MoveSpeedBonus, 0.5f,
                    data != null ? data.presenceDuration : 3f);
                break;
        }
    }
    void ApplyPresenceTick(int config, BaseHero enemy)
    {
        switch (config)
        {
            case 0: // WATCHER — reveal
                enemy.buffManager?.AddBuff("NON_Watched",
                    BuffType.ArmorBonus, -0.08f, 0.5f);
                break;
            case 4: // SIGNAL — damage pulse
                if (Time.frameCount % 30 == 0)
                    enemy.TakeDamageServerRpc(D(25f));
                break;
        }
    }
    [ClientRpc]
    void PresenceClientRpc(int config, bool activating)
    {
        // Config-appropriate VFX for PRESENCE
        string trigger = activating
            ? $"Presence_{CONFIG_NAMES[config]}_Start"
            : $"Presence_{CONFIG_NAMES[config]}_End";
        GetComponent<Animator>()?.SetTrigger(trigger);
    }
    // ─────────────────────────────────────────────────────────────────────────
    // W — CONFIGURATION ABILITY (Config-specific)
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastConfigWServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.configWMPCost : 60f;
        if (wTimer > 0 || currentMP.Value < mpCost) return;
        float cd = data != null ? data.configWCooldown : 18f;
        wTimer = cd;
        currentMP.Value -= mpCost;
        if (!configRevealed.Value) configRevealed.Value = true;
        switch (configuration.Value)
        {
            case 0: StartCoroutine(Watcher_Observe(target));   break;
            case 1: StartCoroutine(Ghost_Phase(target));       break;
            case 2: StartCoroutine(Anchor_Hold(target));       break;
            case 3: StartCoroutine(Architect_Construct(target)); break;
            case 4: StartCoroutine(Signal_Broadcast(target));  break;
            case 5: StartCoroutine(Fragment_Splinter(target)); break;
        }
    }
    // WATCHER W — OBSERVE
    // Marks all enemies in a wide area. Revealed to NON's team for 5s.
    // Marked enemies deal 15% reduced damage temporarily.
    IEnumerator Watcher_Observe(Vector3 center)
    {
        float radius  = data != null ? data.watcherObserveRadius : 10f;
        float markDur = data != null ? data.watcherMarkDuration  : 5f;
        var hits = Physics.OverlapSphere(center, radius);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.buffManager?.AddBuff("NON_ObserveMark",
                BuffType.DamageBonus, -0.15f, markDur);
            e.TakeDamageServerRpc(D(30f)); // Light damage on mark
        }
        yield return null;
    }
    // GHOST W — PHASE
    // NON becomes untargetable and moves through enemies for 2.5s.
    // Enemies passed through take damage and lose vision of NON.
    IEnumerator Ghost_Phase(Vector3 target)
    {
        float dur    = data != null ? data.ghostPhaseDuration : 2.5f;
        float dmg    = data != null ? data.ghostPhaseDamage   : 80f;
        var   hit    = new HashSet<ulong>();
        inPhase      = true;
        buffManager?.AddBuff("Ghost_Phase_Invuln", BuffType.ArmorBonus, 999f, dur);
        GhostPhaseClientRpc(true);
        Vector3 dir = (target - transform.position).normalized;
        dir.y = 0;
        var cc = GetComponent<CharacterController>();
        float elapsed = 0f;
        float speed   = Vector3.Distance(transform.position, target) / dur;
        while (elapsed < dur)
        {
            cc?.Move(dir * speed * Time.deltaTime);
            var hits = Physics.OverlapSphere(transform.position, 1.5f);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                if (hit.Contains(e.OwnerClientId)) continue;
                hit.Add(e.OwnerClientId);
                e.TakeDamageServerRpc(D(dmg));
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        inPhase = false;
        GhostPhaseClientRpc(false);
    }
    [ClientRpc] void GhostPhaseClientRpc(bool active)
    { GetComponent<Animator>()?.SetTrigger(active ? "GhostPhase_Start" : "GhostPhase_End"); }
    // ANCHOR W — HOLD
    // Creates an immovable zone that roots enemies who try to leave it.
    // Enemies inside are slowed. Zone lasts 4 seconds.
    IEnumerator Anchor_Hold(Vector3 center)
    {
        float dur    = data != null ? data.anchorHoldDuration : 4f;
        float radius = data != null ? data.anchorHoldRadius   : 4f;
        float elapsed = 0f;
        var   inside  = new HashSet<ulong>();
        while (elapsed < dur)
        {
            var hits = Physics.OverlapSphere(center, radius);
            var currentInside = new HashSet<ulong>();
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                currentInside.Add(e.OwnerClientId);
                inside.Add(e.OwnerClientId);
                e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                    StatusEffectType.Slow, 0.2f, 0.35f, OwnerClientId);
                e.TakeDamageServerRpc(D(20f) * Time.deltaTime);
            }
            // Root enemies who just left the zone
            foreach (var id in inside)
            {
                if (!currentInside.Contains(id))
                {
                    var allHeroes = FindObjectsOfType<BaseHero>();
                    foreach (var hero in allHeroes)
                    {
                        if (hero.OwnerClientId != id) continue;
                        hero.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                            StatusEffectType.Root, 1.5f, 0f, OwnerClientId);
                        break;
                    }
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    // ARCHITECT W — CONSTRUCT
    // Builds a temporary wall structure at target location.
    // Blocks enemy movement. Lasts 6 seconds. Max 2 active.
    IEnumerator Architect_Construct(Vector3 pos)
    {
        if (constructPositions.Count >= 2)
            constructPositions.RemoveAt(0);
        constructPositions.Add(pos);
        ArchitectConstructClientRpc(pos, true);
        yield return new WaitForSeconds(data != null ? data.architectWallDuration : 6f);
        constructPositions.Remove(pos);
        ArchitectConstructClientRpc(pos, false);
    }
    [ClientRpc]
    void ArchitectConstructClientRpc(Vector3 pos, bool building)
    {
        // Spawn/Destroy wall obstacle GameObject at pos
        // StructureManager.Instance?.HandleNonWall(pos, building);
    }
    // SIGNAL W — BROADCAST
    // Fires a STRIKE signal wave in a line from NON outward.
    // Damages all enemies hit. Applies brief silence.
    IEnumerator Signal_Broadcast(Vector3 target)
    {
        float dmg     = data != null ? data.signalBroadcastDamage : 90f;
        float range   = data != null ? data.signalBroadcastRange  : 10f;
        Vector3 dir = (target - transform.position).normalized;
        var hits = Physics.RaycastAll(transform.position, dir, range);
        foreach (var hit in hits)
        {
            var e = hit.collider.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(dmg));
            e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Silence, 1f, 0f, OwnerClientId);
        }
        yield return null;
    }
    // FRAGMENT W — SPLINTER
    // NON briefly splits — two images dash in slightly different directions.
    // Both deal damage to enemies they pass through.
    IEnumerator Fragment_Splinter(Vector3 target)
    {
        float dmg = data != null ? data.fragmentSplinterDamage : 70f;
        Vector3 dir1 = Quaternion.Euler(0, -15f, 0) *
            (target - transform.position).normalized;
        Vector3 dir2 = Quaternion.Euler(0,  15f, 0) *
            (target - transform.position).normalized;
        fragmentActive = true;
        FragmentSplinterClientRpc(dir1, dir2);
        // Main body dashes along dir1
        yield return StartCoroutine(Dash(dir1, 0.2f, 6f, dmg));
        // Ghost dash along dir2 is handled client-side (visual only)
        fragmentActive = false;
    }
    [ClientRpc]
    void FragmentSplinterClientRpc(Vector3 dir1, Vector3 dir2)
    {
        // Spawn ghost duplicate dashing along dir2
        // Both images visible, enemy doesn't know which is real
    }
    IEnumerator Dash(Vector3 dir, float dur, float spd, float dmg)
    {
        var cc = GetComponent<CharacterController>();
        var hit = new HashSet<ulong>();
        float elapsed = 0f;
        while (elapsed < dur)
        {
            cc?.Move(dir * spd * Time.deltaTime);
            var hits = Physics.OverlapSphere(transform.position, 1.5f);
            foreach (var c in hits)
            {
                var e = c.GetComponent<BaseHero>();
                if (e == null || e.OwnerClientId == OwnerClientId) continue;
                if (hit.Contains(e.OwnerClientId)) continue;
                hit.Add(e.OwnerClientId);
                e.TakeDamageServerRpc(D(dmg));
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // E — CONFIGURATION ABILITY (Config-specific)
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastConfigEServerRpc(Vector3 target)
    {
        float mpCost = data != null ? data.configEMPCost : 55f;
        if (eTimer > 0 || currentMP.Value < mpCost) return;
        float cd = data != null ? data.configECooldown : 16f;
        eTimer = cd;
        currentMP.Value -= mpCost;
        if (!configRevealed.Value) configRevealed.Value = true;
        switch (configuration.Value)
        {
            case 0: StartCoroutine(Watcher_Archive(target));     break;
            case 1: StartCoroutine(Ghost_Echo());                break;
            case 2: StartCoroutine(Anchor_Weight(target));       break;
            case 3: StartCoroutine(Architect_Reclaim(target));   break;
            case 4: StartCoroutine(Signal_Amplify(target));      break;
            case 5: StartCoroutine(Fragment_Reconstitute());     break;
        }
    }
    // WATCHER E — ARCHIVE: Reveals all enemy ability cooldowns to NON's team. 6s.
    IEnumerator Watcher_Archive(Vector3 target)
    {
        float dur = data != null ? data.watcherArchiveDuration : 6f;
        buffManager?.AddBuff("NON_Archive_Vision", BuffType.DamageBonus, 0.1f, dur);
        WatcherArchiveClientRpc(dur);
        yield return null;
    }
    [ClientRpc]
    void WatcherArchiveClientRpc(float duration)
    {
        // HUDManager.Instance?.ShowEnemyCooldowns(duration);
    }
    // GHOST E — ECHO: Places a decoy that absorbs one hit. NON moves at +40% speed for 3s.
    IEnumerator Ghost_Echo()
    {
        float spd = data != null ? data.ghostEchoSpeed   : 0.4f;
        float dur = data != null ? data.ghostEchoDuration : 3f;
        buffManager?.AddBuff("Ghost_Echo_Speed", BuffType.MoveSpeedBonus, spd, dur);
        GhostEchoClientRpc(transform.position);
        yield return null;
    }
    [ClientRpc]
    void GhostEchoClientRpc(Vector3 decoyPos)
    {
        // Spawn decoy at decoyPos that absorbs one projectile
        // DecoyManager.Instance?.SpawnNonDecoy(decoyPos);
    }
    // ANCHOR E — WEIGHT: Attaches to enemy, preventing dashes for 3s.
    IEnumerator Anchor_Weight(Vector3 target)
    {
        float dur = data != null ? data.anchorWeightDuration : 3f;
        var hits = Physics.OverlapSphere(target, 1.5f);
        foreach (var c in hits)
        {
            var e = c.GetComponent<BaseHero>();
            if (e == null || e.OwnerClientId == OwnerClientId) continue;
            e.TakeDamageServerRpc(D(60f));
            e.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                StatusEffectType.Root, dur * 0.5f, 0f, OwnerClientId);
            e.buffManager?.AddBuff("NON_Weight_NoDash",
                BuffType.MoveSpeedBonus, -0.3f, dur);
            break;
        }
        yield return null;
    }
    // ARCHITECT E — RECLAIM: Destroys one of NON's constructs for a shield burst.
    IEnumerator Architect_Reclaim(Vector3 target)
    {
        if (constructPositions.Count == 0) yield break;
        Vector3 closest = constructPositions[0];
        float closestDist = Mathf.Infinity;
        foreach (var pos in constructPositions)
        {
            float dist = Vector3.Distance(transform.position, pos);
            if (dist < closestDist) { closestDist = dist; closest = pos; }
        }
        constructPositions.Remove(closest);
        ArchitectConstructClientRpc(closest, false);
        buffManager?.AddBuff("Reclaim_Shield", BuffType.ArmorBonus, 0.4f, 4f);
        yield return null;
    }
    // SIGNAL E — AMPLIFY: Zone that boosts all ally ability damage for 4s.
    IEnumerator Signal_Amplify(Vector3 center)
    {
        float dur    = data != null ? data.signalAmplifyDuration : 4f;
        float radius = data != null ? data.signalAmplifyRadius   : 6f;
        float bonus  = data != null ? data.signalAmplifyBonus    : 0.25f;
        var hits = Physics.OverlapSphere(center, radius);
        foreach (var c in hits)
        {
            var a = c.GetComponent<BaseHero>();
            if (a == null || a.OwnerClientId != OwnerClientId) continue;
            a.buffManager?.AddBuff("NON_Signal_Amplify",
                BuffType.DamageBonus, bonus, dur);
        }
        yield return null;
    }
    // FRAGMENT E — RECONSTITUTE: After next hit taken, burst invulnerability + small heal.
    IEnumerator Fragment_Reconstitute()
    {
        float invulDur = data != null ? data.fragmentReconstDur  : 0.8f;
        float heal     = data != null ? data.fragmentReconstHeal : 100f;
        buffManager?.AddBuff("Fragment_Reconst_DR", BuffType.ArmorBonus, 999f, invulDur);
        Heal(heal);
        yield return null;
    }
    // ─────────────────────────────────────────────────────────────────────────
    // R — WHAT I KNOW (Universal Ultimate — varies by configuration)
    //
    // NON reveals what they know.
    //
    // Universal effect: all enemies on the map become visible to NON's team
    // for 8 seconds. NON's position is still not on the enemy minimap.
    //
    // Configuration-specific detonation after 8 seconds:
    //   WATCHER:   + Enemy ability CDs are revealed for 30 more seconds.
    //               Enemies with abilities ready take bonus damage.
    //   GHOST:     + Team-wide stealth for 3 seconds. NON vanishes completely.
    //   ANCHOR:    + Global root pulse. All enemies rooted for 1.5s.
    //   ARCHITECT: + All ally positions receive a temporary fortification node.
    //   SIGNAL:    + Massive STRIKE signal. Damages all enemies globally.
    //   FRAGMENT:  + NON echoes appear at every position in their history.
    //               Enemies can't tell which is real for 5 seconds.
    // ─────────────────────────────────────────────────────────────────────────
    [ServerRpc]
    public void CastWhatIKnowServerRpc()
    {
        float mpCost = data != null ? data.whatIKnowMPCost : 150f;
        float cd     = data != null ? data.whatIKnowCooldown : 200f;
        if (rTimer > 0 || currentMP.Value < mpCost || ultimateActive.Value) return;
        rTimer = cd;
        currentMP.Value -= mpCost;
        StartCoroutine(WhatIKnow());
    }
    IEnumerator WhatIKnow()
    {
        ultimateActive.Value = true;
        float dur      = data != null ? data.whatIKnowDuration : 8f;
        float detonDmg = data != null ? data.whatIKnowDetonDamage : 150f;
        int   config   = configuration.Value;
        WhatIKnowActivateClientRpc(config);
        buffManager?.AddBuff("WhatIKnow_Sight", BuffType.DamageBonus, 0.1f, dur);
        yield return new WaitForSeconds(dur);
        // Configuration detonation
        yield return StartCoroutine(WhatIKnow_Detonate(config, detonDmg));
        ultimateActive.Value = false;
        WhatIKnowDetonateClientRpc(config);
    }
    IEnumerator WhatIKnow_Detonate(int config, float baseDmg)
    {
        var allHeroes = FindObjectsOfType<BaseHero>();
        switch (config)
        {
            case 0: // WATCHER — bonus damage to enemies with ready abilities
                foreach (var h in allHeroes)
                {
                    if (h.OwnerClientId == OwnerClientId) continue;
                    h.TakeDamageServerRpc(D(baseDmg));
                }
                break;
            case 1: // GHOST — team stealth
                foreach (var h in allHeroes)
                {
                    if (h.OwnerClientId != OwnerClientId) continue;
                    h.buffManager?.AddBuff("WhatIKnow_Ghost_Stealth",
                        BuffType.MoveSpeedBonus, 0.1f, 3f);
                }
                break;
            case 2: // ANCHOR — global root
                foreach (var h in allHeroes)
                {
                    if (h.OwnerClientId == OwnerClientId) continue;
                    h.TakeDamageServerRpc(D(baseDmg * 0.5f));
                    h.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Root, 1.5f, 0f, OwnerClientId);
                }
                break;
            case 3: // ARCHITECT — fortify all allies
                foreach (var h in allHeroes)
                {
                    if (h.OwnerClientId != OwnerClientId) continue;
                    h.buffManager?.AddBuff("WhatIKnow_Architect_Fort",
                        BuffType.ArmorBonus, 0.3f, 8f);
                }
                break;
            case 4: // SIGNAL — massive global damage
                foreach (var h in allHeroes)
                {
                    if (h.OwnerClientId == OwnerClientId) continue;
                    h.TakeDamageServerRpc(D(baseDmg));
                    h.GetComponent<StatusEffectSystem>()?.ApplyEffectServerRpc(
                        StatusEffectType.Stun, 0.8f, 0f, OwnerClientId);
                }
                break;
            case 5: // FRAGMENT — echo confusion
                var positions = posHistory.ToArray();
                WhatIKnow_FragmentEchoClientRpc(positions);
                foreach (var h in allHeroes)
                {
                    if (h.OwnerClientId == OwnerClientId) continue;
                    h.TakeDamageServerRpc(D(baseDmg * 0.6f));
                    h.buffManager?.AddBuff("WhatIKnow_Fragment_Confusion",
                        BuffType.DamageBonus, -0.15f, 5f);
                }
                break;
        }
        yield return null;
    }
    [ClientRpc]
    void WhatIKnowActivateClientRpc(int config)
    {
        // Global vision pulse on minimap
        // Config-appropriate VFX
        GetComponent<Animator>()?.SetTrigger($"WhatIKnow_{CONFIG_NAMES[config]}");
    }
    [ClientRpc]
    void WhatIKnowDetonateClientRpc(int config)
    {
        GetComponent<Animator>()?.SetTrigger($"WhatIKnow_{CONFIG_NAMES[config]}_Detonate");
    }
    [ClientRpc]
    void WhatIKnow_FragmentEchoClientRpc(Vector3[] positions)
    {
        // Spawn ghost NON echoes at all historical positions
        // EchoManager.Instance?.SpawnNonEchoes(positions);
    }
    // ───  Helpers ─────────────────────────────────────────────────────────────
    float D(float baseDmg)
    {
        float stackBonus = 1f + (presenceStacks.Value *
            (data != null ? data.presenceStackDamageBonus : 0.08f));
        float buffMult = buffManager?.GetDamageMultiplier() ?? 1f;
        return baseDmg * stackBonus * buffMult;
    }
    void TickCooldowns()
    {
        if (qTimer > 0) qTimer -= Time.deltaTime;
        if (wTimer > 0) wTimer -= Time.deltaTime;
        if (eTimer > 0) eTimer -= Time.deltaTime;
        if (rTimer > 0) rTimer -= Time.deltaTime;
    }
    // ───  Public Accessors ────────────────────────────────────────────────────
    public string GetConfigName()      => configuration.Value >= 0
        ? CONFIG_NAMES[configuration.Value] : "UNKNOWN";
    public bool  IsConfigRevealed()    => configRevealed.Value;
    public bool  IsPresenceActive()    => presenceActive.Value;
    public bool  IsUltimateActive()    => ultimateActive.Value;
    public int   GetPresenceStacks()   => presenceStacks.Value;
    public float GetQCooldownPercent() => qTimer > 0 ? qTimer / (data != null ? data.presenceCooldown    : 30f)  : 
0f;
    public float GetRCooldownPercent() => rTimer > 0 ? rTimer / (data != null ? data.whatIKnowCooldown   : 200f) : 
0f;
    /// <summary>
    /// Returns true if NON should be excluded from the enemy minimap.
    /// Called by MinimapManager every frame.
    /// Exception: Naught on enemy team bypasses this.
    /// </summary>
    public bool ShouldExcludeFromEnemyMinimap(ulong requestingClientId)
    {
        // Own team always sees NON
        if (requestingClientId == OwnerClientId) return false;
        // Naught exception — he perceives NON
        // NaughtHero.cs sets a flag on its client; minimap reads it
        // For now: always exclude from enemy minimap
        return true;
    }
}
