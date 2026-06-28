// Assets/Scripts/UI/NeonPalette.cs
// Neon Strike — UI PALETTE
// Canonical colors from the UI/UX spec. Reference these everywhere so the HUD,
// shop, and menus stay on-brand instead of drifting to ad-hoc hex values.
using UnityEngine;

public static class NeonPalette
{
    public static readonly Color PrimaryDark = Hex("080810");
    public static readonly Color Panel       = Hex("0D0D1A");
    public static readonly Color NeonBlue     = Hex("00F0FF");
    public static readonly Color NeonPink     = Hex("FF2D78");
    public static readonly Color AcidGreen    = Hex("39FF14");
    public static readonly Color Gold         = Hex("FFD700");
    public static readonly Color Purple       = Hex("BF00FF");
    public static readonly Color Orange       = Hex("FF6A00");

    /// <summary>Team accent: Strip = pink, Architecture = blue.</summary>
    public static Color TeamColor(NeonTeam team)
        => team == NeonTeam.Strip ? NeonPink : NeonBlue;

    /// <summary>HP bar color ramp by fraction (green → gold → pink at low HP).</summary>
    public static Color HealthColor(float frac)
        => frac > 0.5f ? Color.Lerp(Gold, AcidGreen, (frac - 0.5f) * 2f)
                       : Color.Lerp(NeonPink, Gold, frac * 2f);

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        c.a = 1f;
        return c;
    }
}
