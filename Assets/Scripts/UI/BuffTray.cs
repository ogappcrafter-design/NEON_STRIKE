// Assets/Scripts/UI/BuffTray.cs
// Neon Strike — BUFF TRAY
// Shows the local hero's notable status states (stun/root/silence/slow + key
// objective buffs). Lightweight: reads the StatusEffectSystem networked flags.
using UnityEngine;
using UnityEngine.UI;

public class BuffTray : MonoBehaviour
{
    [Header("CC indicators")]
    public Image stunIcon;
    public Image rootIcon;
    public Image silenceIcon;

    private BaseHero hero;
    private StatusEffectSystem fx;

    public void Bind(BaseHero h)
    {
        hero = h;
        fx = h != null ? h.GetComponent<StatusEffectSystem>() : null;
    }

    void Update()
    {
        if (fx == null) return;
        if (stunIcon)    stunIcon.enabled    = fx.isStunned.Value;
        if (rootIcon)    rootIcon.enabled    = fx.isRooted.Value;
        if (silenceIcon) silenceIcon.enabled = fx.isSilenced.Value;
    }
}
