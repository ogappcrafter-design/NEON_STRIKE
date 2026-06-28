// Assets/Scripts/Minions/MinionSpawner.cs
// Neon Strike — MINION SPAWNER
// Server-side wave manager. Spawns a wave per lane per team every interval,
// composes the wave (melee/caster, periodic siege), and tracks per-lane
// "empowered" state set by Inhibitor destruction.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class MinionSpawner : NetworkBehaviour
{
    public static MinionSpawner Instance { get; private set; }

    [System.Serializable]
    public class LaneRoute
    {
        public int lane;
        public Transform stripSpawn;          // Strip team origin
        public Transform architectureSpawn;   // Architecture team origin
        public Transform[] stripWaypoints;     // path toward Architecture nexus
        public Transform[] architectureWaypoints;
    }

    [Header("Prefabs")]
    public GameObject meleeMinionPrefab;
    public GameObject casterMinionPrefab;
    public GameObject siegeMinionPrefab;

    [Header("Waves")]
    public LaneRoute[] lanes;
    public float firstWaveDelay = 30f;     // first wave at 0:30
    public float waveInterval = 30f;       // a wave every 30s
    public int meleePerWave = 3;
    public int casterPerWave = 3;
    public int siegeEveryNWaves = 3;       // siege minion every 3rd wave

    private float timer;
    private int waveCount;
    // team → lane → empowered
    private readonly Dictionary<(NeonTeam, int), bool> empowered = new Dictionary<(NeonTeam, int), bool>();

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
        if (IsServer) timer = firstWaveDelay;
    }

    void Update()
    {
        if (!IsServer) return;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.InGame) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnAllWaves();
            timer = waveInterval;
        }
    }

    public void SetLaneEmpowered(NeonTeam towerTeam, int lane, bool value)
    {
        // Destroying `towerTeam`'s inhibitor empowers the OPPOSING team's minions in that lane.
        NeonTeam beneficiary = towerTeam == NeonTeam.Strip ? NeonTeam.Architecture : NeonTeam.Strip;
        empowered[(beneficiary, lane)] = value;
    }

    private bool IsEmpowered(NeonTeam team, int lane)
        => empowered.TryGetValue((team, lane), out var v) && v;

    private void SpawnAllWaves()
    {
        waveCount++;
        bool siegeWave = (waveCount % siegeEveryNWaves) == 0;
        if (lanes == null) return;

        foreach (var route in lanes)
        {
            SpawnWaveForTeam(NeonTeam.Strip, route, siegeWave);
            SpawnWaveForTeam(NeonTeam.Architecture, route, siegeWave);
        }
    }

    private void SpawnWaveForTeam(NeonTeam team, LaneRoute route, bool siegeWave)
    {
        Vector3 origin = (team == NeonTeam.Strip ? route.stripSpawn : route.architectureSpawn)?.position ?? transform.position;
        Vector3[] path = BuildPath(team == NeonTeam.Strip ? route.stripWaypoints : route.architectureWaypoints);
        bool emp = IsEmpowered(team, route.lane);

        for (int i = 0; i < meleePerWave; i++)
            Spawn(meleeMinionPrefab, MinionType.Melee, team, route.lane, origin, path, emp, i * 0.4f);
        for (int i = 0; i < casterPerWave; i++)
            Spawn(casterMinionPrefab, MinionType.Caster, team, route.lane, origin, path, emp, (meleePerWave + i) * 0.4f);
        if (siegeWave)
            Spawn(siegeMinionPrefab, MinionType.Siege, team, route.lane, origin, path, emp, 2.6f);
    }

    private Vector3[] BuildPath(Transform[] wps)
    {
        if (wps == null) return new Vector3[0];
        var p = new Vector3[wps.Length];
        for (int i = 0; i < wps.Length; i++) p[i] = wps[i] != null ? wps[i].position : Vector3.zero;
        return p;
    }

    private void Spawn(GameObject prefab, MinionType type, NeonTeam team, int lane,
                       Vector3 origin, Vector3[] path, bool empoweredLane, float jitter)
    {
        if (prefab == null) return;
        Vector3 pos = origin + Random.insideUnitSphere * 1.2f; pos.y = origin.y;
        var go = Instantiate(prefab, pos, Quaternion.identity);
        var no = go.GetComponent<NetworkObject>();
        if (no != null) no.Spawn(true);
        var minion = go.GetComponent<Minion>();
        if (minion != null) { minion.type = type; minion.Initialize(team, lane, path, empoweredLane); }
    }
}
