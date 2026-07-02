// Assets/Scripts/Editor/ItemSeeder.cs
// Neon Strike — ITEM SEEDER (Editor tool)
// Generates a full starter shop as real ItemData assets + an ItemDatabase, so
// the shop isn't empty. Run once: menu "NEON STRIKE ▸ Seed Starter Items".
// Re-running overwrites the generated assets in Assets/_Data/Items.
//
// NOTE: in-match shop items grant COMBAT stats (standard MOBA economy). This is
// separate from the cosmetics-only real-money monetization.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;

public static class ItemSeeder
{
    const string DIR = "Assets/_Data/Items";
    const string DB_PATH = "Assets/_Data/ItemDatabase.asset";

    [MenuItem("NEON STRIKE/Seed Starter Items")]
    public static void Seed()
    {
        Directory.CreateDirectory(DIR);
        var items = new List<ItemData>();

        // ── ACQUISITION (components / early buys) ────────────────────────────
        items.Add(Make("neon_shard",     "Neon Shard",      ShopTab.Acquisition, 400,  ap: 30));
        items.Add(Make("circuit_blade",  "Circuit Blade",   ShopTab.Acquisition, 400,  ad: 25));
        items.Add(Make("plated_casing",  "Plated Casing",   ShopTab.Acquisition, 400,  armor: 30));
        items.Add(Make("static_weave",   "Static Weave",    ShopTab.Acquisition, 400,  mr: 30));
        items.Add(Make("power_cell",     "Power Cell",      ShopTab.Acquisition, 400,  hp: 150));
        items.Add(Make("data_core",      "Data Core",       ShopTab.Acquisition, 500,  mana: 150, cdr: 0.10f));
        items.Add(Make("volt_boots",     "Volt Boots",      ShopTab.Acquisition, 300,  ms: 0.08f));

        // ── THE MARKET (legendaries) ─────────────────────────────────────────
        items.Add(Make("overclock_driver",   "Overclock Driver",       ShopTab.TheMarket, 2800, ap: 70, dmg: 0.15f));
        items.Add(Make("executioner",        "Executioner's Protocol", ShopTab.TheMarket, 2900, ad: 55, dmg: 0.20f));
        items.Add(Make("aegis_firewall",     "Aegis Firewall",         ShopTab.TheMarket, 2700, armor: 60, hp: 250));
        items.Add(Make("null_barrier",       "Null Barrier",           ShopTab.TheMarket, 2700, mr: 60, hp: 250));
        items.Add(Make("bloodline_cache",    "Bloodline Cache",        ShopTab.TheMarket, 3000, ad: 50, hp: 200, heal: 0.12f));
        items.Add(Make("velocity_engine",    "Velocity Engine",        ShopTab.TheMarket, 2600, ap: 40, ms: 0.15f, cdr: 0.10f));
        items.Add(Make("syndicate_ledger",   "Syndicate Ledger",       ShopTab.TheMarket, 2400, ap: 40, neon: 0.15f));
        items.Add(Make("cathedral_reactor",  "Cathedral Reactor",      ShopTab.TheMarket, 3400, ap: 90, cdr: 0.20f));
        items.Add(Make("wardens_mercy",      "Warden's Mercy",         ShopTab.TheMarket, 3200, hp: 300, armor: 40, mr: 40, heal: 0.15f));

        // ── Database ─────────────────────────────────────────────────────────
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DB_PATH);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(db, DB_PATH);
        }
        db.items = items;
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[ItemSeeder] Seeded {items.Count} items + ItemDatabase at {DB_PATH}. " +
                  "Assign the database to ShopManager and ShopUIController.");
        Selection.activeObject = db;
    }

    static ItemData Make(string id, string name, ShopTab tab, int cost,
        float ap = 0, float ad = 0, float armor = 0, float mr = 0, float hp = 0, float mana = 0,
        float dmg = 0, float heal = 0, float ms = 0, float cdr = 0, float neon = 0)
    {
        var it = ScriptableObject.CreateInstance<ItemData>();
        it.itemID = id; it.displayName = name; it.tab = tab; it.cost = cost;
        it.bonusAP = ap; it.bonusAD = ad; it.bonusArmor = armor; it.bonusMagicResist = mr;
        it.bonusHP = hp; it.bonusMana = mana;
        it.damageBonus = dmg; it.healingBonus = heal; it.moveSpeedBonus = ms;
        it.cooldownReduction = cdr; it.neonGenerationBonus = neon;
        it.description = BuildDesc(it);

        string path = $"{DIR}/{id}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (existing != null) { EditorUtility.CopySerialized(it, existing); return existing; }
        AssetDatabase.CreateAsset(it, path);
        return it;
    }

    static string BuildDesc(ItemData i)
    {
        var parts = new List<string>();
        if (i.bonusAD != 0) parts.Add($"+{i.bonusAD:0} AD");
        if (i.bonusAP != 0) parts.Add($"+{i.bonusAP:0} AP");
        if (i.bonusArmor != 0) parts.Add($"+{i.bonusArmor:0} Armor");
        if (i.bonusMagicResist != 0) parts.Add($"+{i.bonusMagicResist:0} MR");
        if (i.bonusHP != 0) parts.Add($"+{i.bonusHP:0} HP");
        if (i.bonusMana != 0) parts.Add($"+{i.bonusMana:0} Mana");
        if (i.damageBonus != 0) parts.Add($"+{i.damageBonus:P0} Damage");
        if (i.healingBonus != 0) parts.Add($"+{i.healingBonus:P0} Healing");
        if (i.moveSpeedBonus != 0) parts.Add($"+{i.moveSpeedBonus:P0} Move Speed");
        if (i.cooldownReduction != 0) parts.Add($"+{i.cooldownReduction:P0} CDR");
        if (i.neonGenerationBonus != 0) parts.Add($"+{i.neonGenerationBonus:P0} Neon");
        return string.Join("\n", parts);
    }
}
#endif
