// Assets/NeonStrike/Scripts/UI/ScreenEffects.cs
// We Who Remain — full-screen feedback for the LOCAL player (blind, damage flash, corruption tint).
// Put this on a full-screen UI Image (raycastTarget off) at the top of the HUD canvas.

using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class ScreenEffects : MonoBehaviour
{
    private static ScreenEffects instance;

    [Header("Blind")]
    public Color blindColor = new Color(0.03f, 0.03f, 0.06f, 0.88f);
    public float fadeSpeed  = 6f;

    [Header("Damage flash")]
    public Color damageColor = new Color(1f, 0.18f, 0.47f, 0.35f);   // #FF2D78

    private Image overlay;
    private bool  blind;
    private float flash;

    void Awake()
    {
        instance = this;
        overlay  = GetComponent<Image>();
        overlay.raycastTarget = false;
        overlay.color = Color.clear;
    }

    public static void SetBlind(bool on) { if (instance != null) instance.blind = on; }
    public static void DamageFlash(float strength = 1f) { if (instance != null) instance.flash = Mathf.Clamp01(strength); }

    void Update()
    {
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3f);
        Color target = blind ? blindColor : Color.Lerp(Color.clear, damageColor, flash);
        overlay.color = Color.Lerp(overlay.color, target, Time.deltaTime * fadeSpeed);
    }
}
