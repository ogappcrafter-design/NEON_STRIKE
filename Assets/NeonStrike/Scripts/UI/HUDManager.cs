// Assets/Scripts/UI/HUDManager_Updated.cs
// Neon Strike — HUD Manager (Updated)
// Displays: HP bar, MP bar, Neon currency, Corruption stage,
// Corruption Debt bar, respawn timer, game clock, ability cooldowns.
// Uses TextMeshPro instead of legacy UI.Text.
// Replace original HUDManager.cs with this file.

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

public class HUDManager : MonoBehaviour
{
    [Header("Health / Mana")]
    public Image  hpBar;
    public Image  mpBar;
    public TMP_Text hpText;
    public TMP_Text mpText;

    [Header("Neon Currency")]
    public TMP_Text neonText;

    [Header("Corruption")]
    public Image    corruptionBar;        // fill = corruption points toward next stage
    public Image    corruptionDebtBar;    // fill = debt / breakThreshold
    public TMP_Text corruptionStageText;
    public Image    breakIndicator;       // lights up red during The Break

    [Header("Respawn")]
    public GameObject respawnPanel;
    public TMP_Text   respawnTimerText;

    [Header("Game Clock")]
    public TMP_Text gameTimerText;

    [Header("Ability Cooldown Icons (Q W E R)")]
    public Image    qIcon;
    public Image    wIcon;
    public Image    eIcon;
    public Image    rIcon;
    public TMP_Text qCDText;
    public TMP_Text wCDText;
    public TMP_Text eCDText;
    public TMP_Text rCDText;

    [Header("Team Banner")]
    public TMP_Text teamNameText;
    public Image    teamColorBand;
    public Color    architectureColor = new Color(0.6f, 0.85f, 1f);
    public Color    stripColor        = new Color(1f, 0.3f, 0.75f);

    // ── Private ──────────────────────────────────────────────────────────────

    private BaseHero        localHero;
    private CorruptionSystem corruptionSystem;
    private NeonCurrency    neonCurrency;
    private RespawnSystem   respawnSystem;
    [Header("Kill Feed / Toasts")]
    public TMP_Text killFeedText;
    public TMP_Text toastText;
    private static HUDManager instance;
    private readonly System.Collections.Generic.Queue<string> killFeed = new System.Collections.Generic.Queue<string>();
    private float toastHideTime;

    void Awake() { instance = this; }

    public static HUDManager Instance => instance;

    /// <summary>Instance form used by heroes and the shop.</summary>
    public void ShowSystemMessage(string message) => PostToast(message);

    /// <summary>Called from BaseHero on every client when a hero dies.</summary>
    public static void PostKillFeed(string killer, string victim)
    {
        if (instance == null || instance.killFeedText == null) return;
        instance.killFeed.Enqueue($"<color=#FF2D78>{killer}</color> killed <color=#00F0FF>{victim}</color>");
        while (instance.killFeed.Count > 4) instance.killFeed.Dequeue();
        instance.killFeedText.text = string.Join("\n", instance.killFeed);
    }

    /// <summary>Short centered message: level ups, objective alerts, shop errors.</summary>
    public static void PostToast(string message, float seconds = 2.5f)
    {
        if (instance == null || instance.toastText == null) return;
        instance.toastText.text = message;
        instance.toastText.gameObject.SetActive(true);
        instance.toastHideTime = Time.time + seconds;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UPDATE
    // ─────────────────────────────────────────────────────────────────────────

    void Update()
    {
        TryFindLocalHero();
        if (localHero == null) return;

        UpdateHealthMana();
        UpdateNeon();
        UpdateCorruption();
        UpdateRespawn();
        UpdateGameClock();
        UpdateAbilityCooldowns();
        if (toastText != null && toastText.gameObject.activeSelf && Time.time > toastHideTime)
            toastText.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  FIND LOCAL HERO
    // ─────────────────────────────────────────────────────────────────────────

    private void TryFindLocalHero()
    {
        if (localHero != null) return;

        if (NetworkManager.Singleton == null ||
            NetworkManager.Singleton.LocalClient == null ||
            NetworkManager.Singleton.LocalClient.PlayerObject == null)
            return;

        GameObject playerObj = NetworkManager.Singleton.LocalClient.PlayerObject.gameObject;
        localHero        = playerObj.GetComponent<BaseHero>();
        corruptionSystem = playerObj.GetComponent<CorruptionSystem>();
        neonCurrency     = playerObj.GetComponent<NeonCurrency>();
        respawnSystem    = playerObj.GetComponent<RespawnSystem>();

        // Set team color
        NeonTeam team = TeamManager.Instance != null
            ? TeamManager.Instance.GetTeamForClient(NetworkManager.Singleton.LocalClientId)
            : NeonTeam.None;

        if (teamColorBand != null)
            teamColorBand.color = team == NeonTeam.Architecture ? architectureColor : stripColor;
        if (teamNameText != null)
            teamNameText.text = team == NeonTeam.Architecture ? "THE ARCHITECTURE" : "THE STRIP";
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UI UPDATE METHODS
    // ─────────────────────────────────────────────────────────────────────────

    private void UpdateHealthMana()
    {
        if (hpBar != null && localHero.maxHP.Value > 0)
            hpBar.fillAmount = localHero.currentHP.Value / localHero.maxHP.Value;

        if (hpText != null)
            hpText.text = $"{Mathf.CeilToInt(localHero.currentHP.Value)} / {Mathf.CeilToInt(localHero.maxHP.Value)}";

        if (mpBar != null && localHero.maxMP.Value > 0)
            mpBar.fillAmount = localHero.currentMP.Value / localHero.maxMP.Value;

        if (mpText != null)
            mpText.text = $"{Mathf.CeilToInt(localHero.currentMP.Value)} / {Mathf.CeilToInt(localHero.maxMP.Value)}";
    }

    private void UpdateNeon()
    {
        if (neonText == null || neonCurrency == null) return;
        neonText.text = $"NEON {Mathf.FloorToInt(neonCurrency.neon.Value)}";
    }

    private void UpdateCorruption()
    {
        if (corruptionSystem == null) return;

        CorruptionStageData current = corruptionSystem.GetCurrentStageData();
        int stageIdx = corruptionSystem.currentStageIndex.Value;

        // Stage name
        if (corruptionStageText != null)
            corruptionStageText.text = current.stageName.ToUpper();

        // Corruption progress bar toward next stage
        if (corruptionBar != null)
        {
            bool isMaxStage = stageIdx >= corruptionSystem.stages.Length - 1;
            if (isMaxStage)
            {
                corruptionBar.fillAmount = 1f;
            }
            else
            {
                float currentReq = current.corruptionPointsRequired;
                float nextReq    = corruptionSystem.stages[stageIdx + 1].corruptionPointsRequired;
                float progress   = (corruptionSystem.corruptionPoints.Value - currentReq) / (nextReq - currentReq);
                corruptionBar.fillAmount = Mathf.Clamp01(progress);
            }
        }

        // Debt bar
        if (corruptionDebtBar != null)
        {
            float debtRatio = corruptionSystem.corruptionDebt.Value / corruptionSystem.breakThreshold;
            corruptionDebtBar.fillAmount = Mathf.Clamp01(debtRatio);
            corruptionDebtBar.color = Color.Lerp(Color.yellow, Color.red, debtRatio);
        }

        // Break indicator
        if (breakIndicator != null)
        {
            breakIndicator.gameObject.SetActive(corruptionSystem.isInBreak.Value);
        }
    }

    private void UpdateRespawn()
    {
        if (respawnSystem == null || respawnPanel == null) return;

        bool dead = respawnSystem.isDead.Value;
        respawnPanel.SetActive(dead);

        if (dead && respawnTimerText != null)
        {
            float t = respawnSystem.respawnTimer.Value;
            respawnTimerText.text = $"RESPAWNING IN {Mathf.CeilToInt(t)}s";
        }
    }

    private void UpdateGameClock()
    {
        if (gameTimerText == null || GameManager.Instance == null) return;
        gameTimerText.text = GameManager.Instance.GetFormattedGameTime();
    }

    private void UpdateAbilityCooldowns()
    {
        SetCooldownUI(qIcon, qCDText, localHero.GetCooldownRatio(0));
        SetCooldownUI(wIcon, wCDText, localHero.GetCooldownRatio(1));
        SetCooldownUI(eIcon, eCDText, localHero.GetCooldownRatio(2));
        SetCooldownUI(rIcon, rCDText, localHero.GetCooldownRatio(3));
    }

    private void SetCooldownUI(Image icon, TMP_Text label, float ratio)
    {
        if (icon == null) return;
        bool onCD = ratio > 0.001f;
        icon.color = onCD ? new Color(0.3f, 0.3f, 0.35f) : Color.white;
        icon.fillAmount = 1f - Mathf.Clamp01(ratio);       // radial sweep if the Image is set to Filled
        if (label != null) label.text = onCD ? Mathf.CeilToInt(ratio * 100f) + "%" : "";
    }
}
