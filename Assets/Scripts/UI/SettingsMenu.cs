// Assets/Scripts/UI/SettingsMenu.cs
// Neon Strike — SETTINGS MENU
// Binds UI controls to SettingsService: live-applies and persists audio volumes,
// quality level, and fullscreen. Reflects saved values into the controls on open.
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsMenu : MonoBehaviour
{
    [Header("Audio")]
    public Slider masterSlider;
    public Slider sfxSlider;
    public Slider musicSlider;

    [Header("Video")]
    public TMP_Dropdown qualityDropdown;
    public Toggle fullscreenToggle;

    [Header("Nav")]
    public Button backButton;
    public GameObject panel;

    void OnEnable()
    {
        SettingsService.Load();
        if (masterSlider) masterSlider.SetValueWithoutNotify(SettingsService.Master);
        if (sfxSlider)    sfxSlider.SetValueWithoutNotify(SettingsService.Sfx);
        if (musicSlider)  musicSlider.SetValueWithoutNotify(SettingsService.Music);
        if (qualityDropdown)
        {
            qualityDropdown.ClearOptions();
            qualityDropdown.AddOptions(new System.Collections.Generic.List<string>(QualitySettings.names));
            qualityDropdown.SetValueWithoutNotify(SettingsService.Quality);
        }
        if (fullscreenToggle) fullscreenToggle.SetIsOnWithoutNotify(SettingsService.Fullscreen);
    }

    void Awake()
    {
        if (masterSlider) masterSlider.onValueChanged.AddListener(v => { SettingsService.Master = v; Commit(); });
        if (sfxSlider)    sfxSlider.onValueChanged.AddListener(v => { SettingsService.Sfx = v; Commit(); });
        if (musicSlider)  musicSlider.onValueChanged.AddListener(v => { SettingsService.Music = v; Commit(); });
        if (qualityDropdown) qualityDropdown.onValueChanged.AddListener(v => { SettingsService.Quality = v; Commit(); });
        if (fullscreenToggle) fullscreenToggle.onValueChanged.AddListener(v => { SettingsService.Fullscreen = v; Commit(); });
        if (backButton) backButton.onClick.AddListener(() => { if (panel) panel.SetActive(false); });
    }

    void Commit()
    {
        SettingsService.Apply();
        SettingsService.Save();
    }
}
