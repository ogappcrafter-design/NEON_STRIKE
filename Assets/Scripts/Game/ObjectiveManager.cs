// Assets/Scripts/Game/ObjectiveManager.cs
// Neon Strike — OBJECTIVE MANAGER
// Spawns and tracks the neutral map objectives from MAP DESIGN (THE STRIP):
//   - Cathedral Signal   : spawns 5:00, 6 min respawn — team buff on kill
//   - Distribution Point : spawns 3:30, 3 min respawn — gold/wave push
//   - Extraction Point   : spawns 8:00, ONE-TIME — major team reward
//   - Full Cathedral      : spawns 20:00 — game-ending power objective
// Each objective is a neutral creature with health; the team that lands the
// killing blow claims the reward.
using UnityEngine;
using Unity.Netcode;
using System;
using System.Collections.Generic;

public enum ObjectiveKind { CathedralSignal, DistributionPoint, ExtractionPoint, FullCathedral }

public class ObjectiveManager : NetworkBehaviour
{
    public static ObjectiveManager Instance { get; private set; }

    [Serializable]
    public class ObjectiveDef
    {
        public ObjectiveKind kind;
        public GameObject prefab;
        public Transform spawnPoint;
        public float firstSpawnTime;     // seconds
        public float respawnTime;        // seconds; 0 == one-time
        [HideInInspector] public bool spawnedOnce;
        [HideInInspector] public float nextSpawnAt;
        [HideInInspector] public NeutralObjective live;
    }

    public ObjectiveDef[] objectives;

    [Header("Cathedral Migration")]
    [Tooltip("Alternate spawn points the Full Cathedral relocates between when a " +
             "Cathedral Migration event fires. Leave empty to disable migration.")]
    public Transform[] fullCathedralMigrationPoints;

    private int migrationIndex = -1;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer || objectives == null) return;
        foreach (var o in objectives) o.nextSpawnAt = o.firstSpawnTime;
    }

    void Update()
    {
        if (!IsServer || GameManager.Instance == null || GameManager.Instance.State != GameState.InGame) return;
        float t = GameManager.Instance.gameTime.Value;

        foreach (var o in objectives)
        {
            if (o.live != null) continue;                 // already up
            if (o.spawnedOnce && o.respawnTime <= 0f) continue; // one-time, consumed
            if (t >= o.nextSpawnAt) SpawnObjective(o);
        }
    }

    private void SpawnObjective(ObjectiveDef o)
    {
        if (o.prefab == null || o.spawnPoint == null) return;
        var go = Instantiate(o.prefab, o.spawnPoint.position, o.spawnPoint.rotation);
        var no = go.GetComponent<NetworkObject>();
        if (no != null) no.Spawn(true);
        o.live = go.GetComponent<NeutralObjective>();
        if (o.live != null) o.live.Initialize(o.kind, this);
        o.spawnedOnce = true;
        AnnounceClientRpc((int)o.kind, true);
    }

    /// <summary>
    /// Cathedral Migration event: the Full Cathedral moves to its next site.
    /// If it is currently alive it is physically relocated (teams must re-path
    /// to it mid-contest); if it has not spawned yet, the next spawn simply
    /// happens at the new site. Health/damage state is preserved either way —
    /// migration repositions the fight, it does not reset it.
    /// </summary>
    public void RelocateFullCathedral()
    {
        if (!IsServer) return;
        if (fullCathedralMigrationPoints == null || fullCathedralMigrationPoints.Length == 0) return;

        var def = Array.Find(objectives, x => x.kind == ObjectiveKind.FullCathedral);
        if (def == null) return;

        // Advance to the next site, skipping any unassigned slots.
        for (int i = 0; i < fullCathedralMigrationPoints.Length; i++)
        {
            migrationIndex = (migrationIndex + 1) % fullCathedralMigrationPoints.Length;
            if (fullCathedralMigrationPoints[migrationIndex] != null) break;
        }
        var site = fullCathedralMigrationPoints[migrationIndex];
        if (site == null) return;

        def.spawnPoint = site;                       // future spawns use the new site
        if (def.live != null)                        // and move it now if it's up
            def.live.transform.SetPositionAndRotation(site.position, site.rotation);

        MigrationClientRpc(site.position);
    }

    [ClientRpc] private void MigrationClientRpc(Vector3 newSite) { /* minimap ping + banner */ }

    /// <summary>Called by a NeutralObjective when it dies.</summary>
    public void OnObjectiveClaimed(ObjectiveKind kind, NeonTeam claimingTeam)
    {
        if (!IsServer) return;
        var def = Array.Find(objectives, x => x.kind == kind);
        if (def != null)
        {
            def.live = null;
            def.nextSpawnAt = GameManager.Instance.gameTime.Value + def.respawnTime;
        }
        GrantReward(kind, claimingTeam);
        AnnounceClientRpc((int)kind, false);
    }

    private void GrantReward(ObjectiveKind kind, NeonTeam team)
    {
        var heroes = TeamManager.Instance?.GetHeroes(team);
        if (heroes == null) return;
        foreach (var h in heroes)
        {
            switch (kind)
            {
                case ObjectiveKind.CathedralSignal:
                    h.buffManager?.AddBuff("CathedralSignal", BuffType.DamageBonus, 0.12f, 120f);
                    h.GetComponent<CorruptionSystem>()?.AddCorruption(20f);
                    break;
                case ObjectiveKind.DistributionPoint:
                    h.neonCurrency?.AwardNeon(150);
                    break;
                case ObjectiveKind.ExtractionPoint:
                    h.neonCurrency?.AwardNeon(400);
                    h.buffManager?.AddBuff("Extraction", BuffType.NeonGenerationBonus, 0.15f, 90f);
                    break;
                case ObjectiveKind.FullCathedral:
                    h.buffManager?.AddBuff("FullCathedral", BuffType.DamageBonus, 0.25f, 180f);
                    h.buffManager?.AddBuff("FullCathedral_Move", BuffType.MoveSpeedBonus, 0.15f, 180f);
                    h.GetComponent<CorruptionSystem>()?.AddCorruption(50f);
                    break;
            }
        }
    }

    [ClientRpc] private void AnnounceClientRpc(int kind, bool spawned) { /* banner + minimap ping */ }
}
