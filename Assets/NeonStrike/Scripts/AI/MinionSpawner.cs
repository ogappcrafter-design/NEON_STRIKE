// Assets/NeonStrike/Scripts/AI/MinionSpawner.cs
// We Who Remain — sends minion waves down Top (The Elevated), Mid (Grid 9) and Bot (The Strip Floor).
//
// One spawner per team. Waypoints run FROM this team's base TO the enemy base.
// First wave at 0:30, then every 30s: 2 melee in front, 1 ranged behind, and every 3rd wave a Siege minion.
// Waves grow stronger over time and when enemy Structural Nodes fall (Empowerment).

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public class MinionSpawner : NetworkBehaviour
{
    [System.Serializable]
    public class Lane
    {
        public LaneID     lane;
        public Transform  spawnPoint;
        [Tooltip("Ordered from this base toward the enemy Nexus")]
        public Transform[] waypoints;
    }

    [Header("Team")]
    public NeonTeam team = NeonTeam.Architecture;

    [Header("Prefabs (NetworkObject + Minion)")]
    public GameObject meleePrefab;
    public GameObject rangedPrefab;
    public GameObject siegePrefab;

    [Header("Lanes")]
    public List<Lane> lanes = new List<Lane>();

    [Header("Timing")]
    public float firstWaveTime  = 30f;
    public float waveInterval   = 30f;
    public int   meleePerWave   = 2;
    public int   rangedPerWave  = 1;
    public int   siegeEveryNth  = 3;
    public float spawnSpacing   = 0.8f;

    [Header("Scaling")]
    [Tooltip("HP added to every minion per minute of game time")]
    public float hpPerMinute     = 12f;
    [Tooltip("Damage added per minute")]
    public float damagePerMinute = 0.8f;

    // Empowerment earned by destroying enemy Structural Nodes, per lane
    private readonly Dictionary<LaneID, Vector2> laneEmpower = new Dictionary<LaneID, Vector2>();
    private int waveNumber;

    public override void OnNetworkSpawn()
    {
        if (IsServer) StartCoroutine(WaveLoop());
    }

    /// <summary>Server: called when an ENEMY Structural Node in this lane dies.</summary>
    public void AddLaneEmpowerment(LaneID lane, float hp, float dmg)
    {
        laneEmpower.TryGetValue(lane, out var v);
        laneEmpower[lane] = new Vector2(v.x + hp, v.y + dmg);
    }

    IEnumerator WaveLoop()
    {
        while (GameManager.Instance == null || GameManager.Instance.gameTime.Value < firstWaveTime) yield return null;
        while (true)
        {
            if (GameManager.Instance != null && !GameManager.Instance.gameActive.Value) yield break;
            waveNumber++;
            foreach (var lane in lanes) StartCoroutine(SpawnWave(lane));
            yield return new WaitForSeconds(waveInterval);
        }
    }

    IEnumerator SpawnWave(Lane lane)
    {
        float minutes = GameManager.Instance != null ? GameManager.Instance.gameTime.Value / 60f : 0f;
        laneEmpower.TryGetValue(lane.lane, out var emp);
        float hpBonus  = hpPerMinute * minutes + emp.x;
        float dmgBonus = damagePerMinute * minutes + emp.y;

        for (int i = 0; i < meleePerWave; i++)  { Spawn(meleePrefab, lane, hpBonus, dmgBonus);  yield return new WaitForSeconds(spawnSpacing); }
        if (siegePrefab != null && siegeEveryNth > 0 && waveNumber % siegeEveryNth == 0)
                                                 { Spawn(siegePrefab, lane, hpBonus, dmgBonus);  yield return new WaitForSeconds(spawnSpacing); }
        for (int i = 0; i < rangedPerWave; i++) { Spawn(rangedPrefab, lane, hpBonus, dmgBonus); yield return new WaitForSeconds(spawnSpacing); }
    }

    void Spawn(GameObject prefab, Lane lane, float hpBonus, float dmgBonus)
    {
        if (prefab == null || lane.spawnPoint == null) return;
        GameObject go = Instantiate(prefab, lane.spawnPoint.position, lane.spawnPoint.rotation);
        var minion = go.GetComponent<Minion>();
        if (minion != null) minion.Init(team, lane.waypoints, hpBonus, dmgBonus);
        go.GetComponent<NetworkObject>().Spawn(true);
    }
}
