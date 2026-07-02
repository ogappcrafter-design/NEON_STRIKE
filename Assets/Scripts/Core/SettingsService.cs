// Assets/Scripts/Core/SettingsService.cs
// Neon Strike — SETTINGS SERVICE
// Persists player options (audio volumes, quality, fullscreen) via PlayerPrefs
// and applies them to AudioManager / QualitySettings / Screen. Call Load()+Apply()
// at boot (e.g. from the main menu) so preferences survive restarts.
using UnityEngine;

public static class SettingsService
{
    public static float Master = 1f, Sfx = 1f, Music = 0.7f;
    public static int Quality = 2;
    public static bool Fullscreen = true;

    const string K_MASTER = "opt_master", K_SFX = "opt_sfx", K_MUSIC = "opt_music",
                 K_QUALITY = "opt_quality", K_FS = "opt_fullscreen";

    public static void Load()
    {
        Master = PlayerPrefs.GetFloat(K_MASTER, 1f);
        Sfx    = PlayerPrefs.GetFloat(K_SFX, 1f);
        Music  = PlayerPrefs.GetFloat(K_MUSIC, 0.7f);
        Quality = PlayerPrefs.GetInt(K_QUALITY, QualitySettings.GetQualityLevel());
        Fullscreen = PlayerPrefs.GetInt(K_FS, Screen.fullScreen ? 1 : 0) == 1;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat(K_MASTER, Master);
        PlayerPrefs.SetFloat(K_SFX, Sfx);
        PlayerPrefs.SetFloat(K_MUSIC, Music);
        PlayerPrefs.SetInt(K_QUALITY, Quality);
        PlayerPrefs.SetInt(K_FS, Fullscreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void Apply()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.masterVolume = Master;
            AudioManager.Instance.sfxVolume = Sfx;
            AudioManager.Instance.musicVolume = Music;
        }
        Quality = Mathf.Clamp(Quality, 0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(Quality, true);
        Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
    }
}
