// Assets/Scripts/UI/StrikeSurgeHUD.cs
// Neon Strike — STRIKE SURGE HUD
//
// Surfaces the mid-match live event. A telegraphed map-wide event is only fair
// if the player can see it coming, so this shows three states:
//
//   IDLE     "SURGE 4:12"                 — countdown to the next flood
//   WARNING  "THE CHANNEL IS RISING 0:14" — inside the warning window, pulsing
//   ACTIVE   "STRIKE SURGE 0:18"          — flood running, time left
//
// It also calls out the stake for THIS player: a Stage-0 (clean) hero is taking
// damage everywhere during a surge, so the readout turns hostile pink and says
// so, while a corrupted hero sees the "riding the surge" colour instead. That
// one detail is what teaches the corruption ladder without a tutorial.
//
// Pure presentation — reads server-owned NetworkVariables, never writes.
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class StrikeSurgeHUD : MonoBehaviour
{
    [Header("Refs")]
    public TMP_Text label;
    public Image background;
    [Tooltip("Optional icon tinted with the state colour.")]
    public Image icon;
    [Tooltip("Root to hide entirely before the first surge timer exists.")]
    public GameObject root;

    [Header("Feel")]
    [Tooltip("Pulse speed while a surge is imminent or running.")]
    public float pulseSpeed = 3.5f;
    [Range(0f, 1f)] public float pulseDepth = 0.35f;

    private MapEventManager events;

    void Update()
    {
        if (events == null)
        {
            events = MapEventManager.Instance;
            if (events == null) { SetVisible(false); return; }
        }

        bool active = events.IsStrikeSurgeActive();
        float next = events.nextSurgeIn.Value;
        float left = events.surgeTimeRemaining.Value;

        // Nothing meaningful to show before the first countdown starts.
        if (!active && next <= 0f) { SetVisible(false); return; }
        SetVisible(true);

        bool clean = IsLocalHeroClean();
        bool warning = !active && next <= events.surgeWarningTime;

        Color c;
        string text;

        if (active)
        {
            // During the flood the clean/corrupted split is the whole story.
            c = clean ? NeonPalette.NeonPink : NeonPalette.AcidGreen;
            text = clean
                ? $"STRIKE SURGE  {Clock(left)}  —  YOU ARE EXPOSED"
                : $"STRIKE SURGE  {Clock(left)}";
        }
        else if (warning)
        {
            c = NeonPalette.Orange;
            text = clean
                ? $"THE CHANNEL IS RISING  {Clock(next)}  —  GET THE GIFT"
                : $"THE CHANNEL IS RISING  {Clock(next)}";
        }
        else
        {
            c = NeonPalette.NeonBlue;
            text = $"SURGE  {Clock(next)}";
        }

        // Pulse only when it matters, so the idle timer stays quiet.
        if (active || warning)
        {
            float p = 1f - pulseDepth * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed));
            c = new Color(c.r * p, c.g * p, c.b * p, c.a);
        }

        if (label != null) { label.text = text; label.color = c; }
        if (icon != null) icon.color = c;
        if (background != null)
            background.color = new Color(c.r, c.g, c.b, (active || warning) ? 0.22f : 0.10f);
    }

    private static bool IsLocalHeroClean()
    {
        var h = HUDUtil.LocalHero();
        if (h == null) return false;
        var corruption = h.GetComponent<CorruptionSystem>();
        // "Clean" == Stage 0 == not immune to liquid STRIKE.
        return corruption == null || !corruption.IsImmuneToChannel();
    }

    private void SetVisible(bool on)
    {
        if (root != null) root.SetActive(on);
        else if (label != null) label.enabled = on;
    }

    private static string Clock(float seconds)
    {
        seconds = Mathf.Max(0f, seconds);
        int m = Mathf.FloorToInt(seconds / 60f);
        int s = Mathf.FloorToInt(seconds % 60f);
        return $"{m}:{s:00}";
    }
}
