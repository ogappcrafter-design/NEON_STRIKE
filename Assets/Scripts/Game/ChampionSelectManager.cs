// Assets/Scripts/Game/ChampionSelectManager.cs
// Neon Strike — CHAMPION SELECT (NGO, host-authoritative)
// In-client pre-game hero picking over Netcode — no backend socket needed.
// Players connect, pick a hero (no mirror picks per team), lock in; empty slots
// fill with bots that auto-pick + lock. When everyone's locked (or the timer
// expires) the server spawns all heroes and starts the match.
//
// Put this on a NetworkObject in the champion-select/game scene. Networking
// (host/client) is started elsewhere (menu Play, lobby, or a launcher). Use this
// OR TestMatchHarness — not both.
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Collections;
using UnityEngine;

public struct HeroPick : INetworkSerializable, IEquatable<HeroPick>
{
    public ulong clientId;
    public int team;                 // 0 Architecture, 1 Strip
    public FixedString64Bytes hero;
    public bool locked;
    public bool isBot;

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref clientId);
        s.SerializeValue(ref team);
        s.SerializeValue(ref hero);
        s.SerializeValue(ref locked);
        s.SerializeValue(ref isBot);
    }
    public bool Equals(HeroPick o) => clientId == o.clientId && isBot == o.isBot && team == o.team;
}

public class ChampionSelectManager : NetworkBehaviour
{
    [Serializable] public class Entry { public string heroName; public GameObject prefab; }

    [Header("Roster & spawns")]
    public Entry[] roster;
    public Transform[] stripSpawns;
    public Transform[] architectureSpawns;

    [Header("Rules")]
    public int teamSize = 5;
    public float selectDuration = 30f;
    public bool fillWithBots = true;

    public NetworkVariable<float> timeLeft = new NetworkVariable<float>(0f);
    public NetworkVariable<bool> complete = new NetworkVariable<bool>(false);
    public NetworkList<HeroPick> picks;

    private bool finalized;
    private int stripCount, archCount;
    private ulong nextBotId = 100000;   // synthetic ids for bot picks
    private readonly System.Random rng = new System.Random();

    void Awake() { picks = new NetworkList<HeroPick>(); }

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        timeLeft.Value = selectDuration;

        // Seat everyone already connected (host + any joined clients).
        foreach (var id in NetworkManager.ConnectedClientsIds) AddHuman(id);
        NetworkManager.OnClientConnectedCallback += AddHuman;

        if (fillWithBots) FillBots();
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager != null)
            NetworkManager.OnClientConnectedCallback -= AddHuman;
    }

    // ── Seating ──────────────────────────────────────────────────────────────
    private void AddHuman(ulong clientId)
    {
        if (!IsServer || complete.Value) return;
        for (int i = 0; i < picks.Count; i++) if (picks[i].clientId == clientId && !picks[i].isBot) return;
        picks.Add(new HeroPick { clientId = clientId, team = BalancedTeam(), hero = "", locked = false, isBot = false });
    }

    private void FillBots()
    {
        int guard = 0;
        while (TotalSeats() < teamSize * 2 && guard++ < 32)
        {
            var pick = new HeroPick { clientId = nextBotId++, team = BalancedTeam(), isBot = true, locked = true };
            pick.hero = RandomHeroName();
            picks.Add(pick);
        }
    }

    private int TotalSeats() => picks.Count;

    private int BalancedTeam()
    {
        int strip = 0, arch = 0;
        for (int i = 0; i < picks.Count; i++) { if (picks[i].team == 1) strip++; else arch++; }
        // keep teams within size and balanced
        if (strip >= teamSize) return 0;
        if (arch >= teamSize) return 1;
        return strip <= arch ? 1 : 0;
    }

    // ── Client → server intent ───────────────────────────────────────────────
    [ServerRpc(RequireOwnership = false)]
    public void PickHeroServerRpc(FixedString64Bytes hero, ServerRpcParams p = default)
    {
        if (!IsServer || complete.Value) return;
        ulong sender = p.Receive.SenderClientId;
        int idx = IndexOfClient(sender);
        if (idx < 0 || picks[idx].locked) return;
        if (HeroTakenByTeam(hero, picks[idx].team, sender)) return;

        var pick = picks[idx]; pick.hero = hero; picks[idx] = pick;
    }

    [ServerRpc(RequireOwnership = false)]
    public void LockInServerRpc(ServerRpcParams p = default)
    {
        if (!IsServer || complete.Value) return;
        int idx = IndexOfClient(p.Receive.SenderClientId);
        if (idx < 0 || picks[idx].hero.Length == 0) return;
        var pick = picks[idx]; pick.locked = true; picks[idx] = pick;
    }

    private int IndexOfClient(ulong id)
    {
        for (int i = 0; i < picks.Count; i++) if (picks[i].clientId == id && !picks[i].isBot) return i;
        return -1;
    }

    private bool HeroTakenByTeam(FixedString64Bytes hero, int team, ulong exceptClient)
    {
        for (int i = 0; i < picks.Count; i++)
            if (picks[i].team == team && picks[i].clientId != exceptClient && picks[i].hero.Equals(hero))
                return true;
        return false;
    }

    // ── Server tick → finalize ───────────────────────────────────────────────
    void Update()
    {
        if (!IsServer || complete.Value) return;
        timeLeft.Value = Mathf.Max(0f, timeLeft.Value - Time.deltaTime);
        if (timeLeft.Value <= 0f || AllLocked()) Finalize();
    }

    private bool AllLocked()
    {
        if (picks.Count == 0) return false;
        for (int i = 0; i < picks.Count; i++) if (!picks[i].locked) return false;
        return true;
    }

    private void Finalize()
    {
        if (finalized) return;
        finalized = true;
        complete.Value = true;

        for (int i = 0; i < picks.Count; i++)
        {
            var pick = picks[i];
            var prefab = PrefabFor(pick.hero.ToString()) ?? RandomHeroPrefab();
            if (prefab == null) continue;
            NeonTeam team = pick.team == 1 ? NeonTeam.Strip : NeonTeam.Architecture;
            Transform s = NextSpawn(team);
            var go = Instantiate(prefab, s.position, s.rotation);
            var no = go.GetComponent<NetworkObject>();
            var hero = go.GetComponent<BaseHero>();

            if (pick.isBot)
            {
                no.Spawn(true);
                InitHero(hero, NetworkManager.ServerClientId, team, s.position);
                var bot = go.AddComponent<HeroBotController>();
                bot.homePoint = s.position;
                bot.pushTarget = EnemyBase(team);
            }
            else
            {
                no.SpawnAsPlayerObject(pick.clientId, true);
                InitHero(hero, pick.clientId, team, s.position);
            }
        }

        GameManager.Instance?.StartMatch();
    }

    private void InitHero(BaseHero hero, ulong clientId, NeonTeam team, Vector3 spawn)
    {
        if (hero == null) return;
        hero.teamId.Value = (int)team;
        hero.spawnPoint = spawn;
        TeamManager.Instance?.AssignTeam(clientId, team);
        TeamManager.Instance?.RegisterHero(hero);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────
    private GameObject PrefabFor(string name)
    {
        if (roster == null) return null;
        foreach (var e in roster) if (e != null && e.heroName == name) return e.prefab;
        return null;
    }
    private GameObject RandomHeroPrefab() => (roster != null && roster.Length > 0) ? roster[rng.Next(roster.Length)].prefab : null;
    private FixedString64Bytes RandomHeroName() => (roster != null && roster.Length > 0) ? roster[rng.Next(roster.Length)].heroName : "";

    private Transform NextSpawn(NeonTeam team)
    {
        var arr = team == NeonTeam.Strip ? stripSpawns : architectureSpawns;
        if (arr != null && arr.Length > 0)
            return arr[(team == NeonTeam.Strip ? stripCount++ : archCount++) % arr.Length];
        var go = new GameObject("spawn");
        go.transform.position = team == NeonTeam.Strip ? new Vector3(-40, 0, -40) : new Vector3(40, 0, 40);
        return go.transform;
    }
    private Vector3 EnemyBase(NeonTeam team)
    {
        var arr = team == NeonTeam.Strip ? architectureSpawns : stripSpawns;
        if (arr != null && arr.Length > 0 && arr[0] != null) return arr[0].position;
        return team == NeonTeam.Strip ? new Vector3(40, 0, 40) : new Vector3(-40, 0, -40);
    }

    // ── Minimal client picker (IMGUI) so it works with zero UI wiring ────────
    void OnGUI()
    {
        if (!IsClient || complete.Value || roster == null) return;
        GUILayout.BeginArea(new Rect(12, 12, 300, 520), GUI.skin.box);
        GUILayout.Label($"<b>CHAMPION SELECT</b>   {Mathf.CeilToInt(timeLeft.Value)}s");
        foreach (var e in roster)
        {
            if (e == null) continue;
            if (GUILayout.Button(e.heroName)) PickHeroServerRpc(e.heroName);
        }
        GUILayout.Space(6);
        if (GUILayout.Button("LOCK IN")) LockInServerRpc();
        GUILayout.EndArea();
    }
}
