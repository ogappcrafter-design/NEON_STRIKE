// Assets/NeonStrike/Scripts/UI/NeonLauncher.cs
// Neon Strike — pre-match panel: pick a hero, then Solo vs Bots / Host / Join.
// Local-network play works today (same Wi-Fi). Internet play needs Unity Relay —
// see LAPTOP_DAY.md, step "Go online".

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

public class NeonLauncher : MonoBehaviour
{
    [Header("Panel")]
    public GameObject launcherPanel;
    public GameObject hudRoot;

    [Header("Hero picker")]
    public TMP_Text heroNameText;
    public Button   prevHeroButton;
    public Button   nextHeroButton;

    [Header("Start buttons")]
    public Button   soloButton;
    public Button   hostButton;
    public Button   joinButton;
    public TMP_InputField ipInput;
    public TMP_Text statusText;

    [Header("Network")]
    public ushort port = 7777;

    private int heroIndex;

    void Start()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        if (hudRoot != null) hudRoot.SetActive(false);
        prevHeroButton?.onClick.AddListener(() => Cycle(-1));
        nextHeroButton?.onClick.AddListener(() => Cycle(+1));
        soloButton?.onClick.AddListener(() => StartMatch(host: true,  bots: true));
        hostButton?.onClick.AddListener(() => StartMatch(host: true,  bots: false));
        joinButton?.onClick.AddListener(() => StartMatch(host: false, bots: false));
        heroIndex = PlayerPrefs.GetInt("ns_last_hero", 0);
        Cycle(0);
    }

    void Cycle(int dir)
    {
        var spawner = FindObjectOfType<MatchSpawner>();
        int count = spawner != null ? spawner.heroPrefabs.Count : 0;
        if (count == 0) { if (heroNameText != null) heroNameText.text = "NO HEROES REGISTERED"; return; }
        heroIndex = (heroIndex + dir + count) % count;
        var prefab = spawner.heroPrefabs[heroIndex];
        var hero = prefab != null ? prefab.GetComponent<BaseHero>() : null;
        if (heroNameText != null) heroNameText.text = hero != null ? hero.heroDisplayName.ToUpper() : "???";
    }

    void StartMatch(bool host, bool bots)
    {
        MatchSpawner.SelectedHeroIndex = heroIndex;
        MatchSpawner.FillWithBots      = bots;
        PlayerPrefs.SetInt("ns_last_hero", heroIndex);

        var nm = NetworkManager.Singleton;
        if (nm == null) { SetStatus("No NetworkManager in scene — run NEON STRIKE ▸ Build Everything"); return; }
        var transport = nm.GetComponent<UnityTransport>();

        bool ok;
        if (host)
        {
            if (transport != null) transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            ok = nm.StartHost();
        }
        else
        {
            string ip = ipInput != null && !string.IsNullOrWhiteSpace(ipInput.text) ? ipInput.text.Trim() : "127.0.0.1";
            if (transport != null) transport.SetConnectionData(ip, port);
            ok = nm.StartClient();
        }

        if (!ok) { SetStatus("Couldn't start. Check the IP / port."); return; }
        if (launcherPanel != null) launcherPanel.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(true);
    }

    void SetStatus(string s) { if (statusText != null) statusText.text = s; Debug.Log("[Launcher] " + s); }
}
