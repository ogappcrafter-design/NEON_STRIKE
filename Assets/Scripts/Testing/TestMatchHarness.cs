// Assets/Scripts/Testing/TestMatchHarness.cs
// Neon Strike — TEST MATCH HARNESS
// Zero-wiring local playtest driver. Drop this on a GameObject in the game scene,
// assign the hero prefabs + fountain transforms, press Play, and use the on-screen
// IMGUI menu to Host (solo + bots) or Join. Spawns your chosen hero, fills both
// teams with HeroBot-driven heroes, and starts the match.
//
// Use EITHER this OR NeonNetworkManager in a scene — not both (they both spawn
// player objects). This one is for local testing without the backend.
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using System.Collections;
using System.Collections.Generic;

public class TestMatchHarness : MonoBehaviour
{
    [System.Serializable] public class HeroEntry { public string name; public GameObject prefab; }

    [Header("Roster")]
    public HeroEntry[] heroes;

    [Header("Spawns (fountains)")]
    public Transform[] stripSpawns;
    public Transform[] architectureSpawns;

    [Header("Match")]
    [Range(0, 4)] public int botsPerTeam = 4;
    public NeonTeam humanTeam = NeonTeam.Strip;
    public string joinAddress = "127.0.0.1";
    public ushort port = 7777;

    private int sel;
    private int stripCount, archCount;
    private readonly System.Random rng = new System.Random();

    // ── IMGUI menu (only before connecting) ──────────────────────────────────
    void OnGUI()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) { GUI.Box(new Rect(10, 10, 320, 40), "No NetworkManager in scene"); return; }
        if (nm.IsClient || nm.IsServer) return;

        GUILayout.BeginArea(new Rect(12, 12, 340, 260), GUI.skin.box);
        GUILayout.Label("<b>NEON STRIKE — Test Match</b>");

        string heroName = (heroes != null && heroes.Length > 0) ? heroes[sel].name : "(assign heroes)";
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("◀", GUILayout.Width(30)) && heroes != null && heroes.Length > 0)
            sel = (sel - 1 + heroes.Length) % heroes.Length;
        GUILayout.Label($"Hero: <b>{heroName}</b>", GUILayout.Width(220));
        if (GUILayout.Button("▶", GUILayout.Width(30)) && heroes != null && heroes.Length > 0)
            sel = (sel + 1) % heroes.Length;
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label($"Bots / team: {botsPerTeam}", GUILayout.Width(120));
        if (GUILayout.Button("-", GUILayout.Width(30))) botsPerTeam = Mathf.Max(0, botsPerTeam - 1);
        if (GUILayout.Button("+", GUILayout.Width(30))) botsPerTeam = Mathf.Min(4, botsPerTeam + 1);
        GUILayout.EndHorizontal();

        humanTeam = GUILayout.Toggle(humanTeam == NeonTeam.Strip, " Play on The Strip (else Architecture)")
            ? NeonTeam.Strip : NeonTeam.Architecture;

        GUILayout.Space(6);
        if (GUILayout.Button("▶  HOST  (solo + bots)")) StartHost();

        GUILayout.Space(4);
        joinAddress = GUILayout.TextField(joinAddress);
        if (GUILayout.Button("Join as Client")) StartClient();

        GUILayout.EndArea();
    }

    // ── Host ─────────────────────────────────────────────────────────────────
    void StartHost()
    {
        var nm = NetworkManager.Singleton;
        Configure(nm, isServer: true);
        if (nm.StartHost()) StartCoroutine(HostSpawnFlow());
    }

    void StartClient()
    {
        var nm = NetworkManager.Singleton;
        Configure(nm, isServer: false);
        nm.StartClient();
        // Server-side, the host spawns a hero for any client that connects (see hook below).
    }

    void Configure(NetworkManager nm, bool isServer)
    {
        var utp = nm.GetComponent<UnityTransport>();
        if (utp != null) utp.SetConnectionData(isServer ? "0.0.0.0" : joinAddress, port);
        nm.OnClientConnectedCallback -= OnClientConnected;
        nm.OnClientConnectedCallback += OnClientConnected;
    }

    private IEnumerator HostSpawnFlow()
    {
        var nm = NetworkManager.Singleton;
        while (!nm.IsListening) yield return null;

        // Human host hero.
        SpawnHuman(nm.LocalClientId, humanTeam, heroes[sel].prefab);

        // Fill both teams with bots.
        for (int i = 0; i < botsPerTeam; i++) SpawnBot(humanTeam);
        NeonTeam enemy = humanTeam == NeonTeam.Strip ? NeonTeam.Architecture : NeonTeam.Strip;
        for (int i = 0; i < botsPerTeam + 1; i++) SpawnBot(enemy); // +1 so enemy team is full

        GameManager.Instance?.StartMatch();
    }

    // Late-joining clients get a random hero on the smaller team (host is server here).
    private void OnClientConnected(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (!nm.IsServer || clientId == nm.LocalClientId) return;
        NeonTeam team = BalancedTeam();
        SpawnHuman(clientId, team, RandomHeroPrefab());
    }

    // ── Spawning ─────────────────────────────────────────────────────────────
    void SpawnHuman(ulong clientId, NeonTeam team, GameObject prefab)
    {
        if (prefab == null) { Debug.LogError("[Harness] hero prefab missing"); return; }
        Transform s = NextSpawn(team);
        var go = Instantiate(prefab, s.position, s.rotation);
        var no = go.GetComponent<NetworkObject>();
        no.SpawnAsPlayerObject(clientId, true);
        InitHero(go.GetComponent<BaseHero>(), clientId, team, s.position);
    }

    void SpawnBot(NeonTeam team)
    {
        var prefab = RandomHeroPrefab();
        if (prefab == null) return;
        Transform s = NextSpawn(team);
        var go = Instantiate(prefab, s.position, s.rotation);
        var no = go.GetComponent<NetworkObject>();
        no.Spawn(true);
        var hero = go.GetComponent<BaseHero>();
        InitHero(hero, NetworkManager.ServerClientId, team, s.position);

        var bot = go.AddComponent<HeroBotController>();
        bot.homePoint = s.position;
        bot.pushTarget = EnemyBase(team);
    }

    void InitHero(BaseHero hero, ulong clientId, NeonTeam team, Vector3 spawn)
    {
        if (hero == null) return;
        hero.teamId.Value = (int)team;
        hero.spawnPoint = spawn;
        TeamManager.Instance?.AssignTeam(clientId, team);
        TeamManager.Instance?.RegisterHero(hero);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────
    GameObject RandomHeroPrefab()
        => (heroes != null && heroes.Length > 0) ? heroes[rng.Next(heroes.Length)].prefab : null;

    Transform NextSpawn(NeonTeam team)
    {
        Transform[] arr = team == NeonTeam.Strip ? stripSpawns : architectureSpawns;
        if (arr != null && arr.Length > 0)
            return arr[(team == NeonTeam.Strip ? stripCount++ : archCount++) % arr.Length];
        // Fallback: opposite corners of a flat greybox.
        var go = new GameObject("spawn");
        go.transform.position = team == NeonTeam.Strip ? new Vector3(-40, 0, -40) : new Vector3(40, 0, 40);
        return go.transform;
    }

    Vector3 EnemyBase(NeonTeam team)
    {
        Transform[] arr = team == NeonTeam.Strip ? architectureSpawns : stripSpawns;
        if (arr != null && arr.Length > 0 && arr[0] != null) return arr[0].position;
        return team == NeonTeam.Strip ? new Vector3(40, 0, 40) : new Vector3(-40, 0, -40);
    }

    NeonTeam BalancedTeam()
    {
        int strip = TeamManager.Instance?.GetHeroes(NeonTeam.Strip).Count ?? 0;
        int arch = TeamManager.Instance?.GetHeroes(NeonTeam.Architecture).Count ?? 0;
        return strip <= arch ? NeonTeam.Strip : NeonTeam.Architecture;
    }
}
