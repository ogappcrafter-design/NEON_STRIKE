using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SERVER ONLY. Runs the STRIKE "Forbidden Protocols" doses (ItemDefinition.dose, Kayla's sheet, Dec 20) on one hero.
///
///   • Gains last spec.seconds: ATK, AP, armor + resist, bonus HP, lifesteal, cooldown reduction, move speed,
///     CC / slow immunity, no cooldowns.
///   • Drains (flat HP/sec or % of current HP/sec) run while the power lasts, or until the hero's next kill or
///     assist for Crushed Grace. A drain never takes the last point of HP: STRIKE leaves you nothing, it doesn't
///     finish you. Whoever does gets the kill.
///   • "Until death" costs (max HP, base HP regen) are paid back the moment the hero dies, so they respawn whole.
///     The minimap blur is drawn on the owner's phone and lifts on death too (MinimapUI).
///   • Taking the same dose again refreshes its power instead of stacking it. The price is paid every time.
///
/// Added to the hero the first time they take a dose. BaseHero (cooldowns, lifesteal on hero hits), Targeting
/// (lifesteal on minions, monsters and structures) and StatusEffectSystem (immunities) read its flags.
/// </summary>
[DisallowMultipleComponent]
public class StrikeDose : MonoBehaviour
{
    const float DrainTick = 0.5f;      // drains land twice a second
    const float HealFlush = 0.25f;     // lifesteal lands four times a second (one number, not one per tick)

    class Running
    {
        public string id;
        public StrikeDoseSpec spec;
        public float until;
        public bool gainsOn;
        public bool drainOn;
        public float nextDrain;
    }

    BaseHero hero;
    readonly List<Running> running = new List<Running>();
    float lostMaxHP, lostRegen;        // until-death costs, given back on death
    float pendingHeal, nextFlush;

    /// <summary>Fraction of physical damage dealt that heals this hero.</summary>
    public float Lifesteal { get; private set; }
    /// <summary>Stuns, roots, silences, charms, blinds, slows and knockbacks don't land.</summary>
    public bool CCImmune { get; private set; }
    /// <summary>Slows don't land.</summary>
    public bool SlowImmune { get; private set; }
    /// <summary>Ability cooldowns finish instantly.</summary>
    public bool NoCooldowns { get; private set; }
    /// <summary>True while any power or drain is still running.</summary>
    public bool Active => running.Count > 0;

    // ── Entry points ────────────────────────────────────────────────────────

    /// <summary>Server: this hero just took a dose. baseRegen = the hero's HP regen without items.</summary>
    public static void Take(BaseHero hero, ItemDefinition item, float baseRegen)
    {
        if (hero == null || item == null || item.dose == null || item.dose.seconds <= 0f) return;
        if (!hero.IsServer || hero.IsDead) return;
        var d = hero.strikeDose;
        if (d == null)
        {
            d = hero.gameObject.AddComponent<StrikeDose>();
            hero.strikeDose = d;
        }
        d.Begin(item.itemId, item.dose, baseRegen);
    }

    /// <summary>Server: a hero dealt damage (after armor, shields and dodges). Feeds STRIKE lifesteal.</summary>
    public static void Dealt(BaseHero source, float dealt, DamageType type)
    {
        if (source == null || source.strikeDose == null || dealt <= 0f || type != DamageType.Physical) return;
        var d = source.strikeDose;
        if (d.Lifesteal > 0f && !source.IsDead) d.pendingHeal += dealt * d.Lifesteal;
    }

    // ── Lifecycle ───────────────────────────────────────────────────────────

    void Awake()
    {
        hero = GetComponent<BaseHero>();
        if (hero != null) hero.ServerDied += OnDied;
        NeonCurrency.HeroTakedown += OnTakedown;
    }

    void OnDestroy()
    {
        if (hero != null) hero.ServerDied -= OnDied;
        NeonCurrency.HeroTakedown -= OnTakedown;
        if (hero != null && hero.strikeDose == this) hero.strikeDose = null;
    }

    void Begin(string id, StrikeDoseSpec s, float baseRegen)
    {
        // Same dose again: its power restarts rather than doubling up
        for (int i = running.Count - 1; i >= 0; i--)
        {
            if (running[i].id != id) continue;
            if (running[i].gainsOn) EndGains(running[i]);
            running.RemoveAt(i);
        }

        var r = new Running
        {
            id = id, spec = s, until = Time.time + s.seconds, gainsOn = true,
            drainOn = s.drainPerSec > 0f || s.drainCurrentPct > 0f,
            nextDrain = Time.time + DrainTick
        };
        running.Add(r);

        // ── Gains ──
        hero.baseAttackDamage  += s.attackDamage;
        hero.bonusAbilityPower += s.abilityPower;
        hero.armor             += s.armorAndResist;
        hero.magicResist       += s.armorAndResist;
        if (s.bonusHP > 0f) ChangeMaxHP(s.bonusHP, true);
        var buffs = hero.GetComponent<BuffManager>();
        if (buffs != null)
        {
            if (s.cooldownReduction > 0f) buffs.AddBuff(BuffId(id, "CDR"), BuffType.CooldownReduction, s.cooldownReduction, s.seconds);
            if (s.moveSpeedPct > 0f)      buffs.AddBuff(BuffId(id, "Speed"), BuffType.MoveSpeedBonus, s.moveSpeedPct, s.seconds);
            if (s.healingCut > 0f)        buffs.AddBuff(BuffId(id, "Heal"), BuffType.HealingBonus, -s.healingCut, s.seconds);
        }
        var status = hero.GetComponent<StatusEffectSystem>();
        if (status != null)
        {
            if (s.ccImmune) status.Cleanse(false);            // breaks out of whatever is holding you; burns stay
            else if (s.slowImmune) status.ClearSlows();
        }

        // ── Costs that stay until death (each dose pays again) ──
        if (s.maxHPLossPct > 0f)
        {
            float loss = Mathf.Min(hero.maxHP.Value * s.maxHPLossPct, hero.maxHP.Value - 100f);
            if (loss > 0f) { ChangeMaxHP(-loss, false); lostMaxHP += loss; }
        }
        if (s.regenLossPct > 0f)
        {
            float loss = Mathf.Max(0f, baseRegen) * s.regenLossPct;
            hero.hpRegen -= loss;
            lostRegen    += loss;
        }
        RefreshFlags();
    }

    void Update()
    {
        if (hero == null || !hero.IsServer) return;
        float now = Time.time;

        for (int i = running.Count - 1; i >= 0; i--)
        {
            var r = running[i];
            if (r.gainsOn && now >= r.until)
            {
                EndGains(r);
                if (!r.spec.drainUntilTakedown) r.drainOn = false;
            }
            if (r.drainOn && now >= r.nextDrain)
            {
                r.nextDrain += DrainTick;
                Drain(r.spec);
            }
            if (!r.gainsOn && !r.drainOn) running.RemoveAt(i);
        }
        RefreshFlags();

        if (now >= nextFlush)
        {
            nextFlush = now + HealFlush;
            if (pendingHeal >= 1f) { hero.Heal(pendingHeal); pendingHeal = 0f; }
        }
    }

    // ── Effects ─────────────────────────────────────────────────────────────

    void Drain(StrikeDoseSpec s)
    {
        if (hero.IsDead) return;
        float hp = hero.currentHP.Value;
        float amount = (s.drainPerSec + hp * s.drainCurrentPct) * DrainTick;
        amount = Mathf.Min(amount, hp - 1f);
        if (amount <= 0f) return;
        hero.currentHP.Value = hp - amount;
        DamageNumbers.Report(hero, hero.transform.position, amount, null, DamageType.True);
    }

    void EndGains(Running r)
    {
        r.gainsOn = false;
        var s = r.spec;
        hero.baseAttackDamage  -= s.attackDamage;
        hero.bonusAbilityPower -= s.abilityPower;
        hero.armor             -= s.armorAndResist;
        hero.magicResist       -= s.armorAndResist;
        if (s.bonusHP > 0f) ChangeMaxHP(-s.bonusHP, false);
        var buffs = hero.GetComponent<BuffManager>();
        if (buffs != null)
        {
            if (s.cooldownReduction > 0f) buffs.RemoveBuff(BuffId(r.id, "CDR"));
            if (s.moveSpeedPct > 0f)      buffs.RemoveBuff(BuffId(r.id, "Speed"));
            if (s.healingCut > 0f)        buffs.RemoveBuff(BuffId(r.id, "Heal"));
        }
    }

    /// <summary>Changes max HP. A gain can also fill current HP; a dead hero's HP is never touched.</summary>
    void ChangeMaxHP(float delta, bool fillCurrent)
    {
        float max = Mathf.Max(100f, hero.maxHP.Value + delta);
        hero.maxHP.Value = max;
        if (hero.IsDead) return;
        float cur = hero.currentHP.Value + (fillCurrent && delta > 0f ? delta : 0f);
        hero.currentHP.Value = Mathf.Clamp(cur, 1f, max);
    }

    void RefreshFlags()
    {
        float steal = 0f; bool cc = false, slow = false, cd = false;
        foreach (var r in running)
        {
            if (!r.gainsOn) continue;
            steal += r.spec.lifesteal;
            cc   |= r.spec.ccImmune;
            slow |= r.spec.slowImmune || r.spec.ccImmune;
            cd   |= r.spec.noCooldowns;
        }
        Lifesteal = steal; CCImmune = cc; SlowImmune = slow; NoCooldowns = cd;
    }

    static string BuffId(string itemId, string what) => "Strike_" + itemId + "_" + what;

    // ── Events ──────────────────────────────────────────────────────────────

    /// <summary>Death ends every dose and gives back what STRIKE took, so the respawn is whole.</summary>
    void OnDied(BaseHero killer)
    {
        foreach (var r in running) if (r.gainsOn) EndGains(r);
        running.Clear();
        if (lostMaxHP > 0f) hero.maxHP.Value += lostMaxHP;
        hero.hpRegen += lostRegen;
        lostMaxHP = lostRegen = pendingHeal = 0f;
        RefreshFlags();
    }

    /// <summary>A kill or assist ends Crushed Grace's hunger.</summary>
    void OnTakedown(NeonCurrency who)
    {
        if (who == null || who.gameObject != gameObject) return;
        foreach (var r in running) if (r.spec.drainUntilTakedown) r.drainOn = false;
    }
}
