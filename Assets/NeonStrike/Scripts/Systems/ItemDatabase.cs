// Assets/NeonStrike/Scripts/Systems/ItemDatabase.cs
// Neon Strike — Black Market item catalog
//
// Put ONE ItemDatabase in the match scene (the setup tool does this for you).
// If its list is empty it fills itself with the starter catalog below, so the
// shop works on day one. Edit any item in the Inspector to rebalance — no code.
//
// Every item that carries Corruption Debt is a deal with consequences:
// buy enough of them and The Break hits you mid-fight.

using System.Collections.Generic;
using UnityEngine;

public enum ItemCategory { Starter, Offense, Defense, Utility, Jungle, Corrupted }

[System.Serializable]
public class ItemStats
{
    public float maxHP;
    public float maxMP;
    public float attackDamage;
    public float abilityPower;
    public float armor;
    public float magicResist;
    [Tooltip("Flat move speed (units/sec)")] public float moveSpeed;
    [Tooltip("0.1 = +10% move speed")]       public float moveSpeedPct;
    [Tooltip("0.1 = +10% healing received")]  public float healingBonus;
    [Tooltip("0.1 = +10% Neon income")]       public float neonGenBonus;
    [Tooltip("0.1 = 10% cooldown reduction")] public float cooldownReduction;
}

[System.Serializable]
public class ItemDefinition
{
    public string       itemId;
    public string       displayName;
    [TextArea] public string description;
    public ItemCategory category;
    public float        cost;
    public float        sellValue;
    [Tooltip("Requires owning a Jungle item first")]
    public bool         jungleOnly;
    [Tooltip("Corruption Debt added on purchase. Debt at 100 triggers The Break.")]
    public float        corruptionOnPurchase;
    public ItemStats    stats = new ItemStats();
    public Sprite       icon;
}

public class ItemDatabase : MonoBehaviour
{
    public static ItemDatabase Instance { get; private set; }

    [Tooltip("Leave empty to auto-load the starter Black Market catalog")]
    public List<ItemDefinition> items = new List<ItemDefinition>();

    private readonly Dictionary<string, ItemDefinition> lookup = new Dictionary<string, ItemDefinition>();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (items == null || items.Count == 0) items = BuildStarterCatalog();
        lookup.Clear();
        foreach (var item in items)
            if (item != null && !string.IsNullOrEmpty(item.itemId)) lookup[item.itemId] = item;
    }

    public ItemDefinition GetItem(string itemId)
        => itemId != null && lookup.TryGetValue(itemId, out var item) ? item : null;

    public IReadOnlyList<ItemDefinition> AllItems => items;

    // ─────────────────────────────────────────────────────────────────────────
    //  STARTER CATALOG — balanced as a first pass; tune in the Inspector
    // ─────────────────────────────────────────────────────────────────────────

    public static List<ItemDefinition> BuildStarterCatalog()
    {
        var list = new List<ItemDefinition>();
        ItemDefinition Add(string id, string name, ItemCategory cat, float cost, string desc, float debt = 0f, bool jungle = false)
        {
            var d = new ItemDefinition { itemId = id, displayName = name, category = cat, cost = cost,
                sellValue = Mathf.Round(cost * 0.6f), description = desc, corruptionOnPurchase = debt, jungleOnly = jungle };
            list.Add(d);
            return d;
        }

        // STARTER — cheap, first-back buys
        Add("street_wraps",  "Street Wraps",        ItemCategory.Starter, 350,  "Taped knuckles. +60 HP, +8 attack.").stats = new ItemStats { maxHP = 60, attackDamage = 8 };
        Add("glow_vial",     "Glow Vial",           ItemCategory.Starter, 350,  "Diluted STRIKE. +80 MP, +10 ability power.").stats = new ItemStats { maxMP = 80, abilityPower = 10 };
        Add("thrift_jacket", "Thrift Store Jacket", ItemCategory.Starter, 400,  "Somebody's old varsity jacket. +12 armor, +12 resist.").stats = new ItemStats { armor = 12, magicResist = 12 };
        Add("jungle_machete","Maintenance Machete", ItemCategory.Jungle,  400,  "Required to buy Jungle items. +15 attack.").stats = new ItemStats { attackDamage = 15 };

        // OFFENSE
        Add("neon_knuckles", "Neon Knuckles",       ItemCategory.Offense, 1100, "Brass with a pulse. +35 attack.").stats = new ItemStats { attackDamage = 35 };
        Add("broadcast_rig", "Pirate Broadcast Rig",ItemCategory.Offense, 1250, "Signal amplifier. +55 ability power, +10% CDR.").stats = new ItemStats { abilityPower = 55, cooldownReduction = 0.10f };
        Add("chrome_edge",   "Chrome Edge",         ItemCategory.Offense, 2900, "Corporate-grade blade, street-modified. +70 attack, +10% CDR.").stats = new ItemStats { attackDamage = 70, cooldownReduction = 0.10f };
        Add("choir_coil",    "Choir Coil",          ItemCategory.Offense, 3000, "It hums in harmony with the Channel. +95 ability power, +300 MP.").stats = new ItemStats { abilityPower = 95, maxMP = 300 };

        // DEFENSE
        Add("riot_plate",    "Recovered Riot Plate",ItemCategory.Defense, 1000, "Architecture issue. +40 armor.").stats = new ItemStats { armor = 40 };
        Add("static_veil",   "Static Veil",         ItemCategory.Defense, 1000, "Scrambles incoming signals. +40 resist.").stats = new ItemStats { magicResist = 40 };
        Add("clinic_kit",    "Clinic Kit",          ItemCategory.Defense, 1400, "From Sunday's clinic. +350 HP, +15% healing received.").stats = new ItemStats { maxHP = 350, healingBonus = 0.15f };
        Add("block_wall",    "Block Wall",          ItemCategory.Defense, 2800, "+600 HP, +45 armor, +25 resist.").stats = new ItemStats { maxHP = 600, armor = 45, magicResist = 25 };

        // UTILITY
        Add("strip_sneakers","Strip Sneakers",      ItemCategory.Utility, 600,  "+0.6 move speed.").stats = new ItemStats { moveSpeed = 0.6f };
        Add("courier_kicks", "Courier Kicks",       ItemCategory.Utility, 1100, "+0.9 move speed, +15% CDR.").stats = new ItemStats { moveSpeed = 0.9f, cooldownReduction = 0.15f };
        Add("hustle_ledger", "Hustle Ledger",       ItemCategory.Utility, 900,  "+15% Neon income. Pays for itself, eventually.").stats = new ItemStats { neonGenBonus = 0.15f };

        // JUNGLE
        Add("dead_zone_fang","Dead Zone Fang",      ItemCategory.Jungle,  1800, "+40 attack, +250 HP.", jungle: true).stats = new ItemStats { attackDamage = 40, maxHP = 250 };
        Add("archive_lens",  "Archive Lens",        ItemCategory.Jungle,  1800, "+45 ability power, +20 resist.", jungle: true).stats = new ItemStats { abilityPower = 45, magicResist = 20 };

        // CORRUPTED — huge power, adds Corruption Debt
        Add("pure_strike",   "Pure STRIKE",         ItemCategory.Corrupted, 1500, "Uncut. +120 ability power. Adds 45 Corruption Debt.", debt: 45f).stats = new ItemStats { abilityPower = 120 };
        Add("cathedral_shard","Cathedral Shard",    ItemCategory.Corrupted, 1600, "It was part of something. +100 attack, +10% speed. Adds 50 Corruption Debt.", debt: 50f).stats = new ItemStats { attackDamage = 100, moveSpeedPct = 0.10f };
        Add("second_skin",   "Second Skin",         ItemCategory.Corrupted, 1700, "Grows over the first. +900 HP. Adds 40 Corruption Debt.", debt: 40f).stats = new ItemStats { maxHP = 900 };

        return list;
    }
}
