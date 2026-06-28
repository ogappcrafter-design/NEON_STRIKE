// Assets/Scripts/Items/ItemInventory.cs
// Neon Strike — ITEM INVENTORY
// Per-hero owned items (6 slots). Server-authoritative. Applies flat stats to
// the hero's item layer (BaseHero.itemArmor/itemAD/...) and percentage stats as
// item-keyed permanent buffs in BuffManager, so equipping/selling is fully
// reversible and survives per-level stat recomputation in hero kits.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

[RequireComponent(typeof(BaseHero))]
public class ItemInventory : NetworkBehaviour
{
    public const int MAX_SLOTS = 6;

    private BaseHero hero;
    private readonly List<string> owned = new List<string>(); // item IDs, server-side

    void Awake() => hero = GetComponent<BaseHero>();

    public int Count => owned.Count;
    public bool IsFull => owned.Count >= MAX_SLOTS;
    public IReadOnlyList<string> Owned => owned;

    /// <summary>Try to add an item by ID. Returns false if full or unknown.</summary>
    public bool TryAdd(string itemID)
    {
        if (!IsServer || IsFull) return false;
        var data = ItemDatabase.Instance != null ? ItemDatabase.Instance.Get(itemID) : null;
        if (data == null) return false;
        owned.Add(itemID);
        ApplyStats(data, +1);
        return true;
    }

    /// <summary>Remove an item by ID and reverse its stats. Returns sell value or 0.</summary>
    public int Remove(string itemID)
    {
        if (!IsServer || !owned.Contains(itemID)) return 0;
        var data = ItemDatabase.Instance.Get(itemID);
        owned.Remove(itemID);
        if (data != null) { ApplyStats(data, -1); return data.SellValue; }
        return 0;
    }

    public bool Has(string itemID) => owned.Contains(itemID);

    private void ApplyStats(ItemData d, int sign)
    {
        // Flat stats → hero item layer
        hero.itemArmor       += sign * d.bonusArmor;
        hero.itemMagicResist += sign * d.bonusMagicResist;
        hero.itemAD          += sign * d.bonusAD;
        hero.itemAP          += sign * d.bonusAP;

        if (d.bonusHP != 0f)
        {
            hero.maxHP.Value = Mathf.Max(1f, hero.maxHP.Value + sign * d.bonusHP);
            if (sign > 0) hero.currentHP.Value += d.bonusHP;                  // grant on buy
            else hero.currentHP.Value = Mathf.Min(hero.currentHP.Value, hero.maxHP.Value);
        }
        if (d.bonusMana != 0f)
        {
            hero.maxMP.Value = Mathf.Max(1f, hero.maxMP.Value + sign * d.bonusMana);
            if (sign > 0) hero.currentMP.Value += d.bonusMana;
            else hero.currentMP.Value = Mathf.Min(hero.currentMP.Value, hero.maxMP.Value);
        }

        // Percent stats → BuffManager channels, keyed per item so they aggregate & reverse
        string key = "item_" + d.itemID;
        if (sign > 0)
        {
            if (d.damageBonus != 0f)         hero.buffManager.AddPermanentBuff(key + "_dmg",  BuffType.DamageBonus, d.damageBonus);
            if (d.healingBonus != 0f)        hero.buffManager.AddPermanentBuff(key + "_heal", BuffType.HealingBonus, d.healingBonus);
            if (d.moveSpeedBonus != 0f)      hero.buffManager.AddPermanentBuff(key + "_ms",   BuffType.MoveSpeedBonus, d.moveSpeedBonus);
            if (d.cooldownReduction != 0f)   hero.buffManager.AddPermanentBuff(key + "_cdr",  BuffType.CooldownReduction, d.cooldownReduction);
            if (d.neonGenerationBonus != 0f) hero.buffManager.AddPermanentBuff(key + "_neon", BuffType.NeonGenerationBonus, d.neonGenerationBonus);
        }
        else
        {
            hero.buffManager.RemoveBuff(key + "_dmg");
            hero.buffManager.RemoveBuff(key + "_heal");
            hero.buffManager.RemoveBuff(key + "_ms");
            hero.buffManager.RemoveBuff(key + "_cdr");
            hero.buffManager.RemoveBuff(key + "_neon");
        }
    }
}
