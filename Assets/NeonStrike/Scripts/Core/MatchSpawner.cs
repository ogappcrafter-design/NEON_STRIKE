// Assets/NeonStrike/Scripts/Core/MatchSpawner.cs
// We Who Remain — hero select → spawn, and bot fill.
//
// Flow:
//   1. FrontEnd stores the hero you picked (SelectedHeroIndex) and starts Host/Client.
//   2. When your client connects it calls RequestSpawnServerRpc(heroIndex).
//   3. The server spawns that hero as YOUR player object at your team's fountain.
//   4. If bots are enabled, the server fills both teams up to TeamSize with bot heroes
//      (3v3 until there are 10 operatives with models, then 5v5).
//      Code matches (play a friend): the bots wait until the friend has joined, so you each
//      get your own team: you + bots vs them + bots.
//
// NetworkManager → Player Prefab must be EMPTY (this script spawns players).
// Every hero prefab must be in NetworkManager's Network Prefabs list (setup tool does it).

using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public class MatchSpawner : NetworkBehaviour
{
    public static MatchSpawner Instance { get; private set; }

    /// <summary>Set by the launcher / hero select before connecting.</summary>
    public static int  SelectedHeroIndex = 0;
    /// <summary>The store skin to spawn in ("" = original look).</summary>
    public static string SelectedSkin   = "";
    /// <summary>Set by the launcher: true = fill empty slots with bots.</summary>
    public static bool FillWithBots      = true;
    /// <summary>Set by the launcher for code matches: hold the bot fill until a second player is in.</summary>
    public static bool WaitForOpponent   = false;

    [Header("Roster (index = hero id)")]
    public List<GameObject> heroPrefabs = new List<GameObject>();

    /// <summary>A store skin: the same hero (same script, same kit) wearing another model.</summary>
    [System.Serializable]
    public struct SkinPrefab { public string id; public int heroIndex; public GameObject prefab; }
    public List<SkinPrefab> skins = new List<SkinPrefab>();

    /// <summary>The prefab for a hero in a skin; the original when the skin isn't in this build or isn't theirs.</summary>
    public GameObject PrefabFor(int heroIndex, string skin)
    {
        if (!string.IsNullOrEmpty(skin))
            foreach (var s in skins) if (s.id == skin && s.heroIndex == heroIndex && s.prefab != null) return s.prefab;
        return heroPrefabs[heroIndex];
    }

    [Header("Match")]
    public int   teamSize          = 5;

    /// <summary>Players per team this match: 3v3 until there are 10 operatives (enough for a 5v5 with no
    /// repeats), then the full teamSize. Grows on its own as new hero models are added.</summary>
    public int TeamSize
    {
        get
        {
            int ready = 0;
            foreach (var p in heroPrefabs) if (p != null) ready++;
            return ready >= teamSize * 2 ? teamSize : Mathf.Min(teamSize, 3);
        }
    }
    public float botFillDelay      = 4f;

    private readonly HashSet<ulong> spawnedClients = new HashSet<ulong>();
    private readonly Dictionary<ulong, BaseHero> humanHeroes = new Dictionary<ulong, BaseHero>();
    private readonly List<int>      takenHeroes    = new List<int>();
    private bool botsFilled;

    void Awake() { Instance = this; }

    public override void OnNetworkSpawn()
    {
        // Every client (including the host) asks for its hero once connected
        if (IsClient) RequestSpawnServerRpc(SelectedHeroIndex, SelectedSkin ?? "");
        if (IsServer && FillWithBots && !WaitForOpponent) Invoke(nameof(FillBots), botFillDelay);
        if (IsServer) NetworkManager.Singleton.OnClientDisconnectCallback += OnClientLeft;
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager.Singleton != null) NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientLeft;
    }

    /// <summary>A player quit, went AFK or dropped mid-match: their hero stays and a bot takes the controls,
    /// so their team isn't left a player short (and they stop counting in surrender votes).</summary>
    void OnClientLeft(ulong clientId)
    {
        if (!IsServer || clientId == NetworkManager.ServerClientId) return;
        BaseHero hero;
        if (!humanHeroes.TryGetValue(clientId, out hero)) return;
        humanHeroes.Remove(clientId);
        if (hero == null || !hero.IsSpawned) return;
        hero.isBot = true;
        var brain = hero.GetComponent<BotBrain>();
        if (brain == null) brain = hero.gameObject.AddComponent<BotBrain>();
        brain.Init(hero, LaneID.Mid);
        hero.ServerAutoRank();
        PlayerLeftClientRpc(hero.heroDisplayName);
    }

    [ClientRpc]
    void PlayerLeftClientRpc(string heroName)
    {
        HUDManager.PostToast($"{heroName.ToUpperInvariant()} LEFT THE MATCH. A BOT TOOK OVER.", 3.5f);
    }

    [ServerRpc(RequireOwnership = false)]
    public void RequestSpawnServerRpc(int heroIndex, string skin, ServerRpcParams rpc = default)
    {
        ulong clientId = rpc.Receive.SenderClientId;
        if (spawnedClients.Contains(clientId)) return;
        if (heroIndex < 0 || heroIndex >= heroPrefabs.Count || heroPrefabs[heroIndex] == null) heroIndex = FirstFreeHero();
        if (heroIndex < 0) return;

        NeonTeam team = TeamManager.Instance != null ? TeamManager.Instance.GetTeamForClient(clientId) : NeonTeam.None;
        if (team == NeonTeam.None && TeamManager.Instance != null)
        {
            team = TeamManager.Instance.NextBalancedTeam();
            TeamManager.Instance.ServerAssignTeam(clientId, team);
        }

        GameObject go = Instantiate(PrefabFor(heroIndex, skin), SpawnPos(team), Quaternion.identity);
        var netObj = go.GetComponent<NetworkObject>();
        netObj.DontDestroyWithOwner = true;                  // if they leave, the hero stays for a bot
        netObj.SpawnAsPlayerObject(clientId, true);
        go.GetComponent<BaseHero>().ServerSetTeam(team);
        humanHeroes[clientId] = go.GetComponent<BaseHero>();

        spawnedClients.Add(clientId);
        takenHeroes.Add(heroIndex);

        // Code match: the friend is in (host + 1), so the teams are you vs them; bots fill both sides now
        if (FillWithBots && WaitForOpponent && spawnedClients.Count >= 2) Invoke(nameof(FillBots), 1.5f);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  BOTS
    // ─────────────────────────────────────────────────────────────────────────

    void FillBots()
    {
        if (!IsServer || botsFilled) return;
        botsFilled = true;
        int arch = 0, strip = 0;
        foreach (var h in FindObjectsOfType<BaseHero>())
        {
            if (h.Team == NeonTeam.Architecture) arch++;
            else if (h.Team == NeonTeam.TheStrip) strip++;
        }
        int size = TeamSize;
        for (int i = arch;  i < size; i++) SpawnBot(NeonTeam.Architecture, i);
        for (int i = strip; i < size; i++) SpawnBot(NeonTeam.TheStrip, i);
    }

    void SpawnBot(NeonTeam team, int slot)
    {
        int idx = RandomFreeHero();
        if (idx < 0) return;
        takenHeroes.Add(idx);

        GameObject go = Instantiate(heroPrefabs[idx], SpawnPos(team, slot), Quaternion.identity);
        var hero = go.GetComponent<BaseHero>();
        hero.isBot = true;                                     // before Spawn: no camera, no joystick
        if (go.GetComponent<BotBrain>() == null) go.AddComponent<BotBrain>();
        go.GetComponent<NetworkObject>().Spawn(true);           // server-owned
        hero.ServerSetTeam(team);                               // after Spawn: overrides owner-based team
        go.GetComponent<BotBrain>().Init(hero, (LaneID)(slot % 3));
    }

    int FirstFreeHero()
    {
        for (int i = 0; i < heroPrefabs.Count; i++) if (heroPrefabs[i] != null && !takenHeroes.Contains(i)) return i;
        return heroPrefabs.Count > 0 ? 0 : -1;
    }

    int RandomFreeHero()
    {
        var free = new List<int>();
        for (int i = 0; i < heroPrefabs.Count; i++) if (heroPrefabs[i] != null && !takenHeroes.Contains(i)) free.Add(i);
        if (free.Count == 0) return heroPrefabs.Count > 0 ? Random.Range(0, heroPrefabs.Count) : -1;
        return free[Random.Range(0, free.Count)];
    }

    Vector3 SpawnPos(NeonTeam team, int slot = 0)
    {
        Transform t = TeamManager.Instance != null ? TeamManager.Instance.GetSpawnPoint(team, slot) : null;
        Vector3 jitter = new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
        return (t != null ? t.position : Vector3.zero) + jitter;
    }
}
