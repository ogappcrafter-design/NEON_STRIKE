// Assets/NeonStrike/Scripts/UI/HeroKits.cs
// Neon Strike — what each hero does, in player words, for the hero select kit popup.
// Written from each hero's script (the numbers and cooldowns are the ones the game uses).
// Keyed like FrontEnd.Norm: upper case, letters and digits only ("DR. ROT" → "DRROT").
// When a new hero gets a 3D model, add their entry here so their popup isn't blank.

using System.Collections.Generic;

public static class HeroKits
{
    public class Ability
    {
        public string key, name, cooldown, desc;
        public Ability(string key, string name, string cooldown, string desc) { this.key = key; this.name = name; this.cooldown = cooldown; this.desc = desc; }
    }

    public class Kit
    {
        public string role, faction, stage, playstyle;
        public int difficulty;            // 1 easy · 2 medium · 3 hard
        public Ability[] abilities;       // passive, Q, W, E, R
    }

    static Ability P(string name, string desc) => new Ability("P", name, "PASSIVE", desc);
    static Ability A(string key, string name, string cd, string desc) => new Ability(key, name, cd, desc);

    public static readonly Dictionary<string, Kit> All = new Dictionary<string, Kit>
    {
        { "CATHEDRAL", new Kit {
            role = "Juggernaut / Boss", faction = "The Cathedral", stage = "Stage 5", difficulty = 1,
            playstyle = "A 5,000 HP walking objective. Wade in, drag enemies together and lock them down.",
            abilities = new[] {
                P("Architectural Presence", "Enemies near you are slowed, more the longer they stay. Fighting builds Signal Resonance (up to 10), which powers up your Q and W. Kills leave a child's drawing behind."),
                A("Q", "The Signal", "15s", "A pulse that pulls nearby enemies toward you and damages them. Wider and stronger with Resonance; at 8+ it also stuns."),
                A("W", "Architecture", "20s", "Drive a spike into one close enemy: huge damage and a stun that lasts longer with Resonance. Bonus damage if The Signal just pulled them."),
                A("E", "Something Trying", "45s", "Reach out and heal the nearest ally. If no one is close, you heal yourself."),
                A("R", "Full Cathedral", "ONCE PER MATCH", "6s of total damage immunity, and nearby allies get +100% damage and +50% move speed. Afterward you're badly weakened for 8s."),
            } } },

        { "CHEFKURO", new Kit {
            role = "Skirmisher / Duelist", faction = "The Lost", stage = "Stage 1", difficulty = 2,
            playstyle = "Precise blade combos. Open every fight with your best move, then keep chaining.",
            abilities = new[] {
                P("Mise en Place", "Your first ability in a fight deals +25% damage, and each one after adds +5% more (up to +40%). Resets after 4s out of combat."),
                A("Q", "Knife Work", "6s", "Two fast slashes; the second makes them bleed. With your prep bonus up, both hits also shred armor."),
                A("W", "Contaminated Supply", "14s", "Throw a tainted ingredient: damage plus poison for 5s. If a poisoned enemy dies, your whole team gets bonus Neon."),
                A("E", "Restaurant Rules", "30s", "Claim a zone for 10s. Inside: no faction bonuses, enemies are revealed, and allies heal 2% max HP every second."),
                A("R", "Service", "115s", "Up to 5 dashes in 5s, each hitting everyone you pass through: bleed, then poison, slow, armor shred, and finally silence."),
            } } },

        { "DRROT", new Kit {
            role = "Mage / Poisoner", faction = "The Architecture (Rogue)", stage = "Stage 3", difficulty = 2,
            playstyle = "Stack poison on everyone, then cash it all in at once. Gets scarier the longer the match goes.",
            abilities = new[] {
                P("For Research", "Every enemy your poison kills gives a Compound stack (max 20): more ability power and longer poisons. Stacks never reset."),
                A("Q", "Inject", "6s", "Damage plus 5s of poison. Inject the same target again to MUTATE it: all their remaining poison damage doubles."),
                A("W", "Contamination Cloud", "18s", "A toxic cloud for 5s that keeps re-poisoning enemies inside. Leaving doesn't stop the ticks right away."),
                A("E", "Experiment", "22s", "Inject yourself: for 4s your poisons spread to a nearby enemy, you move 25% faster and you heal a little. He laughs."),
                A("R", "Full Formula", "140s", "Detonate every poison stack on every enemy in range. 3+ stacks also roots them, then everyone gets poisoned again."),
            } } },

        { "NANABLESSED", new Kit {
            role = "Support / Controller", faction = "The Lost", stage = "Immune", difficulty = 1,
            playstyle = "Protect your people and tell the enemy to sit down. Seventy years of practice.",
            abilities = new[] {
                P("Not Leaving", "Completely immune to STRIKE corruption effects. Enemies near you get 20% longer cooldowns on their corruption abilities."),
                A("Q", "You Sit Down Now", "10s", "Root and silence one enemy, plus damage. Stage 3+ corrupted enemies stay rooted even longer."),
                A("W", "Church Hat", "18s", "Shield an ally for 4s and make them immune to corruption effects while the hat is on."),
                A("E", "I've Seen Worse", "22s", "Every enemy around you is feared away and slowed, and takes damage."),
                A("R", "My Two Blocks", "140s", "Claim an area for 8s. Allies inside get +40% healing and no STRIKE effects; enemies take damage and are rooted when it ends."),
            } } },

        { "NAUGHT", new Kit {
            role = "Assassin / Controller", faction = "The Fractured", stage = "Stage 3", difficulty = 3,
            playstyle = "Blink in, freeze a target in time, and rewind out before anyone can react.",
            abilities = new[] {
                P("Micro-Stutter", "Gain a Stutter charge every 8s (max 2). Every 12s you flicker, and attacks have a 30% chance to pass right through you. You can always see NON."),
                A("Q", "Stutter", "8s", "Blink to an enemy for damage and a brief stun. Charges add damage; with 2, you blink on to a second enemy too."),
                A("W", "Rewind", "20s", "Snap back to where you were 2s ago, damaging enemies there. Below 30% HP it also heals you. It's your only escape."),
                A("E", "Fragment Zone", "16s", "A time-warp zone for 3s: damages, slows and stops enemies inside from casting. Up to 3 at once."),
                A("R", "The Space Between Seconds", "130s", "Freeze one enemy in time for 3s, then hit them hard (harder if they were moving fast). If they die frozen, all your cooldowns reset."),
            } } },

        { "NINE", new Kit {
            role = "Skirmisher / Trickster", faction = "The Lost", stage = "Stage 2", difficulty = 2,
            playstyle = "Luck is a resource. Build Lucky stacks and everything you do gets better.",
            abilities = new[] {
                P("Probability Field", "Gain Lucky stacks (max 3) every few seconds and on takedowns; more stacks, better rolls. Once per life, a killing blow leaves you at 1 HP with full stacks."),
                A("Q", "Lucky Shot", "7s", "A bolt that always hits, then chains to one more enemy per Lucky stack at half damage. At max stacks it also stuns."),
                A("W", "Roll the Dice", "18s", "Hit an enemy with a random stun, root, slow, or nothing (still damage). Stacks tip the odds; at 3 it's always a stun."),
                A("E", "Scatter Dash", "14s", "Dash roughly where you aim, damaging anyone you pass, then get a speed boost. At 3 stacks you land exactly and stun."),
                A("R", "Eleven Years", "120s", "Max out your luck, blast nearby enemies and heal nearby allies. For 11s every ability works as if you're at max stacks."),
            } } },

        { "ORACLE", new Kit {
            role = "Controller / Mage", faction = "The Syndicate", stage = "Stage 3", difficulty = 3,
            playstyle = "She aims where enemies WILL be. Read how they move and they can't get away.",
            abilities = new[] {
                P("She Already Knows", "Your abilities aim where enemies will be in 1.5s: full effect if they move as predicted, 25% less if they juke. Enemies you've watched for 30s take 10% more damage from you."),
                A("Q", "Silver Gaze", "8s", "A bolt to an enemy's predicted spot. Called it: full damage and a slow. Missed the read: 75% damage."),
                A("W", "Ancestral Call", "18s", "A hidden trap where an enemy is heading. If they step in: rooted 1.5s, damaged, and visible to your team for 5s."),
                A("E", "Already Written", "20s", "Teleport to where an enemy is about to be, damaging and silencing them. Bonus damage if you called it perfectly."),
                A("R", "The Knowing", "140s", "For 5s your team sees every enemy on the map (even NON) and their cooldowns. Then everyone you saw takes damage."),
            } } },

        { "PRISM", new Kit {
            role = "Mage / Support", faction = "Cathedral Watch", stage = "Stage 2", difficulty = 2,
            playstyle = "Stronger with friends around. Pierce whole lines, wall off fights, and hunt.",
            abilities = new[] {
                P("Refracted", "+8% ability power per nearby ally (up to +32%). Alone you deal 25% more damage but slowly lose health. Always deals bonus damage to Widow Eight."),
                A("Q", "Light Lance", "7s", "A beam that pierces every enemy in a line: damage, reveals them for 3s, and a short blind."),
                A("W", "Prism Wall", "20s", "A light wall for 3s that blocks movement and projectiles. Allies passing through get a shield; enemies are hurt and slowed."),
                A("E", "Scatter Light", "16s", "A burst that disorients enemies so they stumble randomly, and cuts 1s off your allies' crowd control."),
                A("R", "Find Her", "140s", "Reveal every enemy for 3s, then blast the most-debuffed one for big damage and a 2s root. Your team tracks them for 8s."),
            } } },

        { "WIDOWEIGHT", new Kit {
            role = "Assassin / Controller", faction = "The Fractured", stage = "Stage 4", difficulty = 3,
            playstyle = "Pile debuffs on one target, then tear them apart.",
            abilities = new[] {
                P("Full Clarity", "+15% damage for every debuff on your target. Your crystal limbs deflect 8% of incoming physical damage."),
                A("Q", "Eight Strike", "8s", "Eight rapid hits, each adding Venom. At 8 Venom the target is poisoned."),
                A("W", "Web Line", "16s", "Tether an enemy for 3s. If they run too far, they're yanked back, stunned and damaged."),
                A("E", "Crystallize", "18s", "A crystal zone for 3s that slows 50% and damages, then shatters for big damage."),
                A("R", "Chose to Stay", "120s", "Transform for 6s: ranged attacks, +30% ability damage, 20% deflection, and anyone who comes close gets webbed."),
            } } },
    };

    public static Kit Get(string normName)
    {
        Kit k;
        return normName != null && All.TryGetValue(normName, out k) ? k : null;
    }
}
