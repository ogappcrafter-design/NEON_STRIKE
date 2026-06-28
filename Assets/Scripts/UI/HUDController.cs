// Assets/Scripts/UI/HUDController.cs
// Neon Strike — HUD CONTROLLER
// Top-level in-game HUD. Resolves the local player's hero each frame (it may
// spawn a moment after the HUD) and feeds the sub-widgets: resource bars,
// ability bar, buff tray, score/clock header. Pure client-side; reads
// NetworkVariables that the server keeps authoritative.
using UnityEngine;
using TMPro;

public class HUDController : MonoBehaviour
{
    [Header("Sub-widgets")]
    public ResourceBars resourceBars;
    public AbilityBar abilityBar;
    public BuffTray buffTray;

    [Header("Header")]
    public TMP_Text clockText;
    public TMP_Text scoreText;
    public TMP_Text neonText;
    public TMP_Text levelText;
    public TMP_Text corruptionText;

    private BaseHero localHero;

    void Update()
    {
        if (localHero == null) { localHero = HUDUtil.LocalHero(); if (localHero == null) return; Bind(); }

        // Header
        if (GameManager.Instance != null)
        {
            if (clockText) clockText.text = GameManager.Instance.Clock();
            if (scoreText)
            {
                scoreText.text = $"{GameManager.Instance.killsArchitecture.Value} : {GameManager.Instance.killsStrip.Value}";
            }
        }
        if (neonText && localHero.neonCurrency != null) neonText.text = localHero.neonCurrency.neon.Value.ToString();
        if (levelText) levelText.text = $"Lv {localHero.level.Value}";

        var corruption = localHero.GetComponent<CorruptionSystem>();
        if (corruptionText && corruption != null)
            corruptionText.text = StageName(corruption.currentStage.Value);
    }

    private void Bind()
    {
        resourceBars?.Bind(localHero);
        abilityBar?.Bind(localHero);
        buffTray?.Bind(localHero);
    }

    public static string StageName(int stage) => stage switch
    {
        0 => "Clean", 1 => "Gift", 2 => "Hunger", 3 => "Unmaking",
        4 => "Architecture", 5 => "Cathedral", _ => "—"
    };
}
