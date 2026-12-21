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

public enum ItemCategory { Starter, Offense, Defense, Utility, Jungle, Corrupted, Consumable, Attack, Mage, Speed }

public enum ItemPassive
{
    None,
    [Tooltip("Blocks 60% of one enemy hero's hit, once every 10 seconds")] Deflect,
    [Tooltip("Reveals and breaks the stealth of enemies within 10 m")]     Detect,
    [Tooltip("Crowd control on you lasts 30% shorter")]                    Hardened,
}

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
    [Tooltip("0.1 = +10% attack speed")]      public float attackSpeedPct;
    [Tooltip("0.1 = 10% crit chance")]        public float critChance;
    [Tooltip("0.1 = +10% crit damage")]       public float critDamage;
    [Tooltip("0.1 = ignore 10% of armor")]    public float armorPen;
    [Tooltip("0.1 = +10% attack range")]      public float attackRangePct;
    [Tooltip("0.1 = +10% ability damage")]    public float abilityDamagePct;
    [Tooltip("0.1 = 10% chance to dodge basic attacks")] public float evasion;
    [Tooltip("HP regenerated per second")]    public float hpRegen;
    [Tooltip("0.1 = slows on you are 10% weaker")] public float slowResist;
}

[System.Serializable]
public class ItemDefinition
{
    public string       itemId;
    public string       displayName;
    [Tooltip("Card tag, e.g. WEAPON · ATTACK BUFF")] public string tag;
    [Tooltip("Stat line exactly as shown on the card")] public string statLine;
    [TextArea] public string description;
    public ItemCategory category;
    public float        cost;
    public float        sellValue;
    [Tooltip("Requires owning a Jungle item first")]
    public bool         jungleOnly;
    [Tooltip("Corruption Debt added on purchase. Debt at 100 triggers The Break.")]
    public float        corruptionOnPurchase;
    [Tooltip("Used instantly, never takes an inventory slot")]
    public bool         consumable;
    public float        restoreHP;
    public float        restoreMP;
    public ItemPassive  passive;
    public ItemStats    stats = new ItemStats();
    public Sprite       icon;

    [Header("STRIKE sacrifice (Dec 20)")]
    [Tooltip("STRIKE put into your body: buying opens the dark warning first; it can never be sold or undone")]
    public bool         sacrifice;
    [Tooltip("Corruption points injected on purchase (pushes you toward the next stage)")]
    public float        corruptionPoints;
    [Tooltip("Confirm word on the warning: INJECT, DRINK, GRAFT…")]
    public string       verb = "INJECT";
    [Tooltip("What it takes from you, shown in red on the warning")]
    public string       costLine;
    [Tooltip("The warning itself: what STRIKE will do to you"), TextArea(3, 8)]
    public string       warning;

    public string PassiveText
    {
        get
        {
            switch (passive)
            {
                case ItemPassive.Deflect:  return "DEFLECT — Blocks 60% of an enemy hero's hit. Recharges every 10s.";
                case ItemPassive.Detect:   return "DETECT — Reveals stealthed enemies within 10 m and knocks them out of stealth.";
                case ItemPassive.Hardened: return "HARDENED — Stuns, roots, silences and charms on you last 30% shorter.";
                default: return "";
            }
        }
    }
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

    // Move speed on the cards uses the classic MOBA scale (a hero walks ~340);
    // our heroes walk in metres, so +45 on the card = +45/340 = +13% here.
    const float MoveScale = 340f;

    public static List<ItemDefinition> BuildStarterCatalog()
    {
        var list = new List<ItemDefinition>();
        ItemDefinition Add(string id, string name, ItemCategory cat, string tag, float cost, string statLine, string desc, ItemStats st, ItemPassive passive = ItemPassive.None)
        {
            var d = new ItemDefinition { itemId = id, displayName = name, category = cat, tag = tag, cost = cost,
                sellValue = Mathf.Round(cost * 0.6f), statLine = statLine, description = desc, stats = st ?? new ItemStats(), passive = passive };
            list.Add(d);
            return d;
        }

        // ── ONE-TIME CONSUMABLES ────────────────────────────────────────────
        var foam = Add("bio_foam_injector", "Bio-Foam Injector Mk.I", ItemCategory.Consumable, "CONSUMABLE · HP UP", 150, "+250 HP RECOVERY",
            "A metal-and-glass syringe of glowing crimson foam. Used the moment you buy it.", null);
        foam.consumable = true; foam.restoreHP = 250; foam.sellValue = 0;
        var cell = Add("overclock_cell", "Overclock Cell", ItemCategory.Consumable, "CONSUMABLE · MP UP", 150, "+200 MP RECOVERY",
            "A blue-and-gold canister crackling with charge. Used the moment you buy it.", null);
        cell.consumable = true; cell.restoreMP = 200; cell.sellValue = 0;

        // ── STRIKE: SACRIFICE ───────────────────────────────────────────────
        // Real power for a real piece of you. Never sold, never undone, and each one opens the warning first.
        ItemDefinition Strike(string id, string name, string verb, float cost, string gain, string loss, float debt,
                              float corruption, string desc, string warning, ItemStats st)
        {
            var d = Add(id, name, ItemCategory.Corrupted, "STRIKE · SACRIFICE", cost, gain, desc, st);
            d.sacrifice = true; d.sellValue = 0; d.verb = verb; d.costLine = loss;
            d.corruptionOnPurchase = debt; d.corruptionPoints = corruption; d.warning = warning;
            return d;
        }
        var vial = Strike("strike_vial", "STRIKE Vial", "DRINK", 300,
            "+40 CORRUPTION", "+15 DEBT", 15f, 40f,
            "A cracked glass vial of liquid STRIKE. It glows like it's breathing.",
            "It tastes like the night everything went wrong. Then it tastes like nothing at all.\n\n" +
            "The STRIKE goes straight to your blood and stays there. You will be stronger at the next stage, " +
            "and you will never again be who you were at this one.", null);
        vial.consumable = true;
        Strike("black_vein_injector", "Black-Vein Injector", "INJECT", 2400,
            "+70 ATK · +15% CRIT", "-350 MAX HP · +30 DEBT", 30f, 0f,
            "Industrial auto-injector. The fluid is black until it hits your veins. Then it's violet.",
            "It finds the veins first. Then it finds the memories, and burns them for fuel.\n\n" +
            "You will hit harder than you ever have, and there will be less of you left to take the hits back. " +
            "The marks up your arm never fade.",
            new ItemStats { attackDamage = 70, critChance = 0.15f, maxHP = -350 });
        Strike("glass_heart_graft", "Glass Heart Graft", "GRAFT", 2500,
            "+90 AP · +20% ABILITY DMG", "-35% HEALING · +30 DEBT", 30f, 0f,
            "A crystal heart cut from solid STRIKE, held in a surgical clamp. Still beating.",
            "They take the old one out while you watch. The new one doesn't love anybody.\n\n" +
            "Every spell you cast will burn brighter. Every wound will stay open longer. " +
            "Heals barely reach you now. Nothing does.",
            new ItemStats { abilityPower = 90, abilityDamagePct = 0.20f, healingBonus = -0.35f });
        Strike("strike_marrow", "STRIKE Marrow", "INJECT", 2600,
            "+900 HP · +50 ARMOR · +50 MR", "-15% ATK SPEED · +35 DEBT", 35f, 0f,
            "A spinal ampoule. STRIKE set into the bone, glowing at every joint.",
            "Your bones stop being yours. They get heavier. Harder. Colder.\n\n" +
            "Almost nothing will be able to kill you, and you will feel every step of it. " +
            "Your hands never move as fast again.",
            new ItemStats { maxHP = 900, armor = 50, magicResist = 50, attackSpeedPct = -0.15f });

        // ── ATTACK ──────────────────────────────────────────────────────────
        Add("arc_rail_gauntlet", "Arc-Rail Gauntlet", ItemCategory.Attack, "WEAPON · ATTACK BUFF", 2200, "+35 ATK · +15% ATK SPEED",
            "Heavy armored gauntlet with glowing orange coils.", new ItemStats { attackDamage = 35, attackSpeedPct = 0.15f });
        Add("vibro_nanite_blade", "Vibro-Nanite Blade", ItemCategory.Attack, "WEAPON · ATTACK BUFF", 2450, "+40 ATK · +12% CRIT RATE",
            "Tactical blade with an orange-gold edge that sheds sparks.", new ItemStats { attackDamage = 40, critChance = 0.12f });
        Add("targeting_reticula", "Targeting Reticula Mk.IV", ItemCategory.Attack, "ACCESSORY · ATTACK BUFF", 1850, "+25 ATK · +20% ARMOR PENETRATION",
            "Tactical headset projecting an orange crosshair.", new ItemStats { attackDamage = 25, armorPen = 0.20f });
        Add("thermal_plasma_cannon", "Thermal Plasma Cannon", ItemCategory.Attack, "WEAPON · ATTACK BUFF", 2750, "+50 ATK · +20% ATTACK RANGE",
            "Heavy cannon with a glowing plasma core.", new ItemStats { attackDamage = 50, attackRangePct = 0.20f });
        Add("neural_overdrive_visor", "Neural Overdrive Visor", ItemCategory.Attack, "ACCESSORY · ATTACK BUFF", 2150, "+30 ATK · +15% CRIT DAMAGE · DETECT",
            "Tactical headgear with an orange targeting optic.", new ItemStats { attackDamage = 30, critDamage = 0.15f }, ItemPassive.Detect);

        // ── MAGE ────────────────────────────────────────────────────────────
        Add("synapse_amplifier", "Synapse Amplifier", ItemCategory.Mage, "ACCESSORY · MAGE BUFF", 2400, "+45 AP · +150 MAX MP",
            "Neural crown pulsing with purple brainwave energy.", new ItemStats { abilityPower = 45, maxMP = 150 });
        Add("resonance_flux_core", "Resonance Flux Core", ItemCategory.Mage, "ACCESSORY · MAGE BUFF", 2600, "+55 AP · +15% COOLDOWN REDUCTION",
            "Containment vessel around a crackling purple-pink core.", new ItemStats { abilityPower = 55, cooldownReduction = 0.15f });
        Add("quantum_matrix_chip", "Quantum Matrix Chip", ItemCategory.Mage, "ACCESSORY · MAGE BUFF", 2550, "+60 AP · +10% ABILITY DAMAGE",
            "Processor chip glowing purple and magenta.", new ItemStats { abilityPower = 60, abilityDamagePct = 0.10f });

        // ── DEFENSE ─────────────────────────────────────────────────────────
        Add("sub_dermal_kevlar", "Sub-Dermal Kevlar Weave", ItemCategory.Defense, "ARMOR · DEFENSE BUFF", 2350, "+40 DEF · +30 RES · +250 HP",
            "Segmented tactical chest armor with cyan energy panels.", new ItemStats { armor = 40, magicResist = 30, maxHP = 250 });
        Add("kineti_deflector_shield", "Kineti-Deflector Shield", ItemCategory.Defense, "ARMOR · DEFENSE BUFF", 2500, "+45 DEF · +350 MAX HP · DEFLECT",
            "Heavy shield projecting a hexagonal cyan barrier.", new ItemStats { armor = 45, maxHP = 350 }, ItemPassive.Deflect);
        Add("holo_mesh_shroud", "Holo-Mesh Shroud", ItemCategory.Defense, "ARMOR · DEFENSE BUFF", 2100, "+35 DEF · +25 RES · +10% EVASION",
            "Hooded cloak glitching with holographic grid light.", new ItemStats { armor = 35, magicResist = 25, evasion = 0.10f });
        Add("aegis_exoshell", "Aegis Exoshell", ItemCategory.Defense, "ARMOR · DEFENSE BUFF", 2800, "+55 DEF · +400 MAX HP · HARDENED",
            "Full heavy exosuit plating with cyan accents.", new ItemStats { armor = 55, maxHP = 400 }, ItemPassive.Hardened);
        Add("reactive_nano_coat", "Reactive Nano-Coat", ItemCategory.Defense, "ARMOR · DEFENSE BUFF", 2250, "+35 DEF · +35 RES · +15 HP REGEN",
            "Armored jacket with cyan trim and shoulder plating.", new ItemStats { armor = 35, magicResist = 35, hpRegen = 3f });   // 15 per 5s

        // ── SPEED ───────────────────────────────────────────────────────────
        Add("kineti_step_thrusters", "Kineti-Step Thrusters", ItemCategory.Speed, "FOOTWEAR · SPEED BUFF", 1150, "+45 MOVE SPEED",
            "Tactical boots with cyan and orange thrusters.", new ItemStats { moveSpeedPct = 45f / MoveScale });
        Add("vector_speed_rig", "Vector Speed-Rig", ItemCategory.Speed, "ACCESSORY · SPEED BUFF", 1950, "+55 MOVE SPEED · +8% AGILITY",
            "Leg and hip thrusters with bright cyan jets. Agility = attack speed.", new ItemStats { moveSpeedPct = 55f / MoveScale, attackSpeedPct = 0.08f });
        Add("turbo_glide_greaves", "Turbo-Glide Greaves", ItemCategory.Speed, "FOOTWEAR · SPEED BUFF", 1400, "+50 MOVE SPEED · +10% SLOW RESIST",
            "Sleek armored boots with cyan speed vents.", new ItemStats { moveSpeedPct = 50f / MoveScale, slowResist = 0.10f });

        foreach (var d in list) d.icon = LoadIcon(d.itemId);
        return list;
    }

    public static Sprite LoadIcon(string id)
    {
        var tex = Resources.Load<Texture2D>("Items/" + id);
        return tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }
}
