// Assets/Scripts/UI/ResourceBars.cs
// Neon Strike — RESOURCE BARS
// HP / MP / XP fills for the local hero. Bars are driven from NetworkVariables
// so they always reflect the server's authoritative values.
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ResourceBars : MonoBehaviour
{
    [Header("Health")]
    public Image healthFill;
    public TMP_Text healthText;
    [Header("Mana / Neon resource")]
    public Image manaFill;
    public TMP_Text manaText;
    [Header("XP")]
    public Image xpFill;

    private BaseHero hero;

    public void Bind(BaseHero h) => hero = h;

    void Update()
    {
        if (hero == null) return;

        float hp = hero.HPPercent;
        if (healthFill) { healthFill.fillAmount = hp; healthFill.color = NeonPalette.HealthColor(hp); }
        if (healthText) healthText.text = $"{Mathf.CeilToInt(hero.currentHP.Value)} / {Mathf.CeilToInt(hero.maxHP.Value)}";

        if (manaFill) { manaFill.fillAmount = hero.MPPercent; manaFill.color = NeonPalette.NeonBlue; }
        if (manaText) manaText.text = $"{Mathf.CeilToInt(hero.currentMP.Value)} / {Mathf.CeilToInt(hero.maxMP.Value)}";

        if (xpFill) xpFill.fillAmount = Mathf.Clamp01(hero.currentXP.Value / 100f);
    }
}
