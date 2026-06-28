// Assets/Scripts/Items/ItemData.cs
// Neon Strike — ITEM DATA
// ScriptableObject describing a shop item. Items grant flat combat stats
// (applied via BaseHero's item layer) and/or percentage stats (applied via
// BuffManager channels). Shop tabs mirror the UI/UX spec: ACQUISITION (core
// stat items) and THE MARKET (situational / legendary).
using UnityEngine;

public enum ShopTab { Acquisition, TheMarket }

[CreateAssetMenu(fileName = "ItemData", menuName = "NEON STRIKE/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    public string itemID;
    public string displayName;
    [TextArea(2, 5)] public string description;
    public Sprite icon;
    public ShopTab tab = ShopTab.Acquisition;

    [Header("Economy")]
    public int cost = 500;
    [Range(0f, 1f)] public float sellRefund = 0.7f;
    [Tooltip("Component item IDs this builds from (their cost is credited).")]
    public string[] buildsFrom;

    [Header("Flat Stats")]
    public float bonusHP;
    public float bonusMana;
    public float bonusAD;
    public float bonusAP;
    public float bonusArmor;
    public float bonusMagicResist;

    [Header("Percent Stats (routed through BuffManager)")]
    [Range(-0.5f, 1f)] public float damageBonus;        // % outgoing damage
    [Range(-0.5f, 1f)] public float healingBonus;       // % healing
    [Range(-0.5f, 1f)] public float moveSpeedBonus;     // % move speed
    [Range(-0.6f, 0.6f)] public float cooldownReduction;// % CDR
    [Range(-0.5f, 1f)] public float neonGenerationBonus;// % gold income

    public int SellValue => Mathf.RoundToInt(cost * sellRefund);
}
