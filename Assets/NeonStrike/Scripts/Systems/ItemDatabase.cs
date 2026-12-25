// Assets/NeonStrike/Scripts/Systems/ItemDatabase.cs
// We Who Remain — Black Market item catalog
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

/// <summary>One STRIKE "Forbidden Protocols" dose (Kayla's sheet, Dec 20). Gains last <see cref="seconds"/>;
/// drains run while the power lasts (or until your next kill or assist); "until death" costs are paid back when you die.</summary>
[System.Serializable]
public class StrikeDoseSpec
{
    [Tooltip("How long the power lasts, in seconds")] public float seconds;
    [Tooltip("Short name for the HUD countdown chip")] public string label;
    [Header("Gains")]
    public float attackDamage;
    public float abilityPower;
    [Tooltip("Added to both armor and magic resist")] public float armorAndResist;
    [Tooltip("Extra max HP (and HP) while the power lasts")] public float bonusHP;
    [Tooltip("0.3 = heal 30% of the physical damage you deal")] public float lifesteal;
    [Tooltip("0.25 = 25% cooldown reduction (the 40% cap still applies)")] public float cooldownReduction;
    [Tooltip("0.7 = +70% move speed. STRIKE is the one thing besides boots that makes you faster")] public float moveSpeedPct;
    [Tooltip("Stuns, roots, silences, charms, blinds and slows can't land")] public bool ccImmune;
    [Tooltip("Slows can't land")] public bool slowImmune;
    [Tooltip("Ability cooldowns finish instantly (mana still applies)")] public bool noCooldowns;
    [Header("Costs")]
    [Tooltip("Flat HP lost every second while the power lasts")] public float drainPerSec;
    [Tooltip("0.05 = lose 5% of your current HP every second")] public float drainCurrentPct;
    [Tooltip("The drain keeps going after the power ends, until your next kill or assist")] public bool drainUntilTakedown;
    [Tooltip("0.5 = healing on you is halved while the power lasts")] public float healingCut;
    [Header("Until death")]
    [Tooltip("0.25 = max HP 25% lower until you die")] public float maxHPLossPct;
    [Tooltip("0.25 = base HP regen 25% lower until you die")] public float regenLossPct;
    [Tooltip("Your minimap stays blurred until you die")] public bool blurMinimap;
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
    [Tooltip("STRIKE consumable dose: what it gives and takes (run by StrikeDose on the server)")]
    public StrikeDoseSpec dose;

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

        // ── STRIKE SECTOR · THE FORBIDDEN PROTOCOLS (Kayla's design sheet, Dec 20) ──────────────
        // Consumable doses: a burst of power, and a price paid in the body. Each one opens the warning first;
        // what it does lives in StrikeDose.cs. "Until death" costs wear off when you die and respawn.
        ItemDefinition Dose(string id, string name, string tag, string verb, float cost, string gain, string loss,
                            string quote, string warning, StrikeDoseSpec spec)
        {
            var d = Add(id, name, ItemCategory.Corrupted, tag, cost, gain, quote, null);
            d.sacrifice = true; d.consumable = true; d.sellValue = 0; d.verb = verb; d.costLine = loss;
            d.warning = quote + "\n\n" + warning;
            d.dose = spec;
            d.corruptionPoints = 20f;          // STRIKE in the blood pushes you toward the next stage...
            d.corruptionOnPurchase = 10f;      // ...and adds to the Debt The Break collects
            return d;
        }
        Dose("strike_heart_breaker", "STRIKE V.01: Heart-Breaker", "STRIKE CONSUMABLE · OVERDRIVE", "INJECT", 350,
            "+75 PHYSICAL ATK · +30% LIFESTEAL (60s)", "-25% MAX HP PERMANENTLY REDUCED UNTIL DEATH",
            "The pulse roars, the blood burns... but you can't remember her face anymore.",
            "STRIKE floods your heart until it can't keep up. For sixty seconds you hit like a riot and drink back every " +
            "wound. Until you die, a quarter of you is simply gone.",
            new StrikeDoseSpec { seconds = 60, label = "HEART-BREAKER", attackDamage = 75, lifesteal = 0.30f, maxHPLossPct = 0.25f });
        Dose("strike_echo_chamber", "Neural Burn: Echo Chamber", "STRIKE CONSUMABLE · MAGE BURST", "INJECT", 380,
            "+120 AP · NO ABILITY COOLDOWNS FOR 8s", "DRAINS 10 HP/SEC · PERMANENTLY BLURS MINIMAP",
            "You can hear every network, every signal... except your own thoughts.",
            "For eight seconds nothing in you needs to rest: every ability, again and again, while it eats you alive. " +
            "The map in your head never comes back into focus. Not until you die.",
            new StrikeDoseSpec { seconds = 8, label = "ECHO CHAMBER", abilityPower = 120, noCooldowns = true, drainPerSec = 10, blurMinimap = true });
        Dose("strike_blackout", "Cradle of Thorn: Blackout", "STRIKE CONSUMABLE · UNSTOPPABLE", "INJECT", 400,
            "IMMUNE TO ALL CC · +100 ARMOR & RES (12s)", "LOSE 5% CURRENT HP PER SECOND · REDUCED HEALING BY 50%",
            "Nothing hurts you. Nothing makes you feel at all.",
            "For twelve seconds nothing can stop you, hold you or put you down. It takes a little more of what's left of " +
            "you every second, and the healing barely finds you.",
            new StrikeDoseSpec { seconds = 12, label = "BLACKOUT", ccImmune = true, armorAndResist = 100, drainCurrentPct = 0.05f, healingCut = 0.5f });
        Dose("strike_last_memory", "The Last Memory", "STRIKE CONSUMABLE · ORAL CAPSULES", "SWALLOW", 350,
            "+80 AP · +25% COOLDOWN REDUCTION (90s)", "-15% MAX HP PERMANENTLY REDUCED UNTIL DEATH",
            "Tastes like lead and forgotten childhood summers. You can't remember your mother's name anymore.",
            "Ninety seconds of terrible clarity: more power, faster hands. You carry less of yourself until you die.",
            new StrikeDoseSpec { seconds = 90, label = "LAST MEMORY", abilityPower = 80, cooldownReduction = 0.25f, maxHPLossPct = 0.15f });
        Dose("strike_ozone_choke", "Ozone Choke: V.03", "STRIKE CONSUMABLE · INHALER", "INHALE", 320,
            "+70% MOVE SPEED · IMMUNE TO SLOWS (20s)", "DRAINS 15 HP/SEC · PERMANENT -25% BASE HP REGEN",
            "One breath of scorched thunder. You'll catch them, but you can't remember how to breathe on your own.",
            "Twenty seconds where nothing can slow you down, burning you the whole way. Your body forgets how to mend " +
            "itself, a little, until you die.",
            new StrikeDoseSpec { seconds = 20, label = "OZONE CHOKE", moveSpeedPct = 0.70f, slowImmune = true, drainPerSec = 15, regenLossPct = 0.25f });
        Dose("strike_crushed_grace", "Crushed Grace", "STRIKE CONSUMABLE · GLASS AMPOULE", "SNAP IT", 390,
            "+35% LIFESTEAL · +50 ATK · +150 HP (45s)", "LOSE 5% CURRENT HP/SEC UNTIL ASSIST OR KILL",
            "Snap the glass, let the sludge take over. Deep inside, something fragile finally breaks.",
            "It feeds on you every second, and it will not stop until someone else dies. Make it them.",
            new StrikeDoseSpec { seconds = 45, label = "CRUSHED GRACE", lifesteal = 0.35f, attackDamage = 50, bonusHP = 150,
                                 drainCurrentPct = 0.05f, drainUntilTakedown = true });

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
