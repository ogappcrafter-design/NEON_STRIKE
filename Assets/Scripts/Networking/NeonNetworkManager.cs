// Assets/Scripts/Networking/NeonNetworkManager.cs
// Neon Strike — NETWORK BOOTSTRAP
// Thin wrapper around NGO's NetworkManager that owns connection approval and
// the hero-spawn flow. The backend (LobbyCreator) produces a session descriptor
// with team + hero assignments; the dedicated server feeds it here so each
// connecting client is spawned as the right hero on the right team.
//
// Wire in the Editor: assign NetworkManager + the hero prefab table, then call
// LoadSession() with the descriptor handed off from champion select.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class NeonNetworkManager : MonoBehaviour
{
    public static NeonNetworkManager Instance { get; private set; }

    [System.Serializable] public class HeroPrefab { public string heroName; public GameObject prefab; }

    [Header("Spawning")]
    public NetworkManager networkManager;
    public HeroPrefab[] heroPrefabs;
    public Transform[] stripSpawns;          // fountain spawn points
    public Transform[] architectureSpawns;

    // clientId -> assignment, populated from the session descriptor before clients connect.
    private readonly Dictionary<ulong, (NeonTeam team, string hero)> assignments = new();
    private readonly Dictionary<string, GameObject> prefabByName = new();
    private int stripCount, archCount;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        foreach (var hp in heroPrefabs)
            if (hp != null && hp.prefab != null) prefabByName[hp.heroName] = hp.prefab;
    }

    void OnEnable()
    {
        if (networkManager == null) networkManager = NetworkManager.Singleton;
        if (networkManager != null)
        {
            networkManager.ConnectionApprovalCallback += ApproveConnection;
            networkManager.OnClientConnectedCallback += OnClientConnected;
        }
    }

    void OnDisable()
    {
        if (networkManager != null)
        {
            networkManager.ConnectionApprovalCallback -= ApproveConnection;
            networkManager.OnClientConnectedCallback -= OnClientConnected;
        }
    }

    /// <summary>Pre-register a client's team + hero (call before they connect).</summary>
    public void AssignClient(ulong clientId, NeonTeam team, string hero)
        => assignments[clientId] = (team, hero);

    private void ApproveConnection(NetworkManager.ConnectionApprovalRequest req,
                                   NetworkManager.ConnectionApprovalResponse resp)
    {
        // We spawn the player object ourselves (per-hero prefab), not the default one.
        resp.Approved = true;
        resp.CreatePlayerObject = false;
        resp.Pending = false;
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!networkManager.IsServer) return;
        SpawnHeroFor(clientId);
    }

    private void SpawnHeroFor(ulong clientId)
    {
        if (!assignments.TryGetValue(clientId, out var a)) return;
        if (!prefabByName.TryGetValue(a.hero, out var prefab) || prefab == null) return;

        Transform spawn = NextSpawn(a.team);
        var go = Instantiate(prefab, spawn.position, spawn.rotation);

        var hero = go.GetComponent<BaseHero>();
        var no = go.GetComponent<NetworkObject>();
        no.SpawnAsPlayerObject(clientId, true);

        if (hero != null)
        {
            hero.teamId.Value = (int)a.team;
            hero.spawnPoint = spawn.position;
            TeamManager.Instance?.AssignTeam(clientId, a.team);
            TeamManager.Instance?.RegisterHero(hero);
        }
    }

    private Transform NextSpawn(NeonTeam team)
    {
        if (team == NeonTeam.Strip)
            return stripSpawns[(stripCount++) % Mathf.Max(1, stripSpawns.Length)];
        return architectureSpawns[(archCount++) % Mathf.Max(1, architectureSpawns.Length)];
    }

    /// <summary>Feed the matchmaking session descriptor (team + hero picks).</summary>
    public void LoadSession(IEnumerable<(ulong clientId, NeonTeam team, string hero)> roster)
    {
        foreach (var r in roster) AssignClient(r.clientId, r.team, r.hero);
    }
}
