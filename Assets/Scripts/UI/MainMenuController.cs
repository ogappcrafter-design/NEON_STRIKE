// Assets/Scripts/UI/MainMenuController.cs
// Neon Strike — MAIN MENU
// Drives the main-menu buttons. "Practice vs Bots" loads the game scene where
// TestMatchHarness hosts a bot match; "Play" is the ranked entry (wire to the
// backend matchmaking flow when the client socket bridge is in). Applies saved
// settings at boot.
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MainMenuController : MonoBehaviour
{
    [Header("Scenes")]
    public string gameSceneName = "Game";

    [Header("Buttons")]
    public Button playButton;
    public Button practiceButton;
    public Button settingsButton;
    public Button quitButton;

    [Header("Panels")]
    public GameObject settingsPanel;
    public TMP_Text versionText;

    void Awake()
    {
        SettingsService.Load();
        SettingsService.Apply();

        if (playButton)     playButton.onClick.AddListener(OnPlay);
        if (practiceButton) practiceButton.onClick.AddListener(OnPractice);
        if (settingsButton) settingsButton.onClick.AddListener(ToggleSettings);
        if (quitButton)     quitButton.onClick.AddListener(OnQuit);
        if (settingsPanel)  settingsPanel.SetActive(false);
        if (versionText)    versionText.text = $"NEON STRIKE • Season 1 • v{Application.version}";
    }

    void OnPlay()
    {
        // Ranked: hand off to matchmaking (backend). Until the client socket bridge
        // is wired, fall through to loading the game scene like Practice.
        SceneLoader.Load(gameSceneName);
    }

    void OnPractice() => SceneLoader.Load(gameSceneName);

    void ToggleSettings()
    {
        if (settingsPanel) settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    void OnQuit()
    {
        Application.Quit();   // no-ops in the Editor; exits a built player
        Debug.Log("[MainMenu] Quit requested.");
    }
}
