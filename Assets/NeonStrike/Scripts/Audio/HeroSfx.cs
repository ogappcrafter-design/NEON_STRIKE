// Assets/NeonStrike/Scripts/Audio/HeroSfx.cs
// We Who Remain — every hero's sounds: basic attack, Q/W/E/R, getting hurt, dying, healing,
// being stunned or rooted, and your own level-ups.
//
// It listens to things every client already gets (the cast/attack ClientRpc and the synced HP,
// level and status flags), so it adds no network traffic. BaseHero adds it on spawn.
//
// Each slot lists sound names, best first. The hero's own sound (from the full sound sheet) is
// tried first; if that file isn't in Resources/Audio/Sfx yet, the shared Starter Pack sound plays,
// shifted by the hero's pitch so two heroes sharing a sound still sound different.
// Drop in "kuro_q_knife_work.ogg" later and Chef Kuro's Q switches to it on the next build.

using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class HeroSfx : MonoBehaviour
{
    class Kit
    {
        public string attack, q, w, e, r, hurt, death;
        public float pitch = 1f;           // applied to shared fallback sounds only
    }

    static readonly Dictionary<string, Kit> Kits = new Dictionary<string, Kit>
    {
        { "CathedralHero", new Kit {
            attack = "cathedral_attack|gen_attack_boss",
            q      = "cathedral_q_signal|gen_shockwave",
            w      = "cathedral_w_architecture|gen_attack_boss",
            e      = "cathedral_e_something_trying|heal",
            r      = "cathedral_r_activate|gen_ult_cast",
            hurt   = "",
            death  = "cathedral_death|gen_death_boss" } },

        { "ChefKuroHero", new Kit {
            attack = "kuro_attack|gen_attack_blade_m",
            q      = "kuro_q_knife_work|gen_attack_blade_m",
            w      = "kuro_w_throw|gen_projectile|kuro_w_splat",
            e      = "kuro_e_restaurant_rules",
            r      = "kuro_r_service|gen_ult_cast",
            hurt   = "gen_hurt_m",
            death  = "kuro_death|gen_death_m",
            pitch  = 0.94f } },

        { "DrRotHero", new Kit {
            attack = "rot_attack|gen_attack_mage_m",
            q      = "rot_q_inject|gen_poison",
            w      = "rot_w_cloud|gen_gas",
            e      = "rot_laugh",                       // "The laugh plays. Always."
            r      = "rot_r_full_formula|gen_explosion",
            hurt   = "gen_hurt_m",
            death  = "rot_death|gen_death_m" } },

        { "NanaBlessedHero", new Kit {
            attack = "nana_attack|gen_attack_melee_f|gen_attack_mage_f",
            q      = "nana_q_sit_down|status_root",
            w      = "nana_w_church_hat|shield_up",
            e      = "nana_e_seen_worse|gen_shockwave",
            r      = "nana_r_two_blocks|gen_ult_cast",
            hurt   = "gen_hurt_f",
            death  = "nana_death|gen_death_f",
            pitch  = 0.88f } },

        { "NaughtHero", new Kit {
            attack = "naught_attack|gen_attack_blade_m",
            q      = "naught_q_stutter|gen_impact_magic",
            w      = "naught_w_rewind",
            e      = "naught_e_fragment|status_stun",
            r      = "naught_r_freeze|gen_ult_cast",
            hurt   = "gen_hurt_m",
            death  = "naught_death|gen_death_m",
            pitch  = 1.12f } },

        { "NineHero", new Kit {
            attack = "nine_attack|gen_attack_punch_m",
            q      = "nine_q_lucky_shot",
            w      = "nine_w_roll",
            e      = "nine_e_dash|gen_dash",
            r      = "nine_r_eleven_years|gen_ult_cast",
            hurt   = "gen_hurt_m",
            death  = "nine_death|gen_death_m",
            pitch  = 1.06f } },

        { "OracleHero", new Kit {
            attack = "oracle_attack|gen_attack_mage_f",
            q      = "oracle_q_gaze|gen_projectile|gen_beam|gen_impact_magic",
            w      = "oracle_w_trap|status_root",
            e      = "oracle_e_reposition|gen_dash",
            r      = "oracle_r_knowing|gen_ult_cast",
            hurt   = "gen_hurt_f",
            death  = "oracle_death|gen_death_f",
            pitch  = 0.95f } },

        { "PrismHero", new Kit {
            attack = "prism_attack|gen_attack_mage_f",
            q      = "prism_q_lance|gen_beam|gen_impact_magic",
            w      = "prism_w_wall|gen_crystal_form|shield_up",
            e      = "prism_e_scatter|gen_impact_magic",
            r      = "prism_r_search|gen_ult_cast",
            hurt   = "gen_hurt_f",
            death  = "prism_death|gen_crystal_shatter|gen_death_f",
            pitch  = 1.1f } },

        { "WidowEightHero", new Kit {
            attack = "widow_attack|gen_attack_melee_f",
            q      = "widow_q_eight_strike|widow_attack",
            w      = "widow_w_web|gen_tether|status_root",
            e      = "widow_e_crystallize|gen_crystal_form|gen_impact_magic",
            r      = "widow_r_chose_to_stay|gen_ult_cast",
            hurt   = "gen_hurt_f",
            death  = "widow_death|gen_death_f" } },
    };

    // Heroes not listed above still get the shared sounds
    static readonly Kit Default = new Kit {
        attack = "gen_attack_punch_m", q = "gen_impact_magic", w = "gen_impact_magic", e = "gen_impact_magic",
        r = "gen_ult_cast", hurt = "", death = "" };

    BaseHero hero;
    StatusEffectSystem status;
    Kit kit;
    float lastHurt = -9f, lastHeal = -9f;
    float nextHurt, hurtPile;
    static float lastAnyHurt = -10f;

    void Awake()
    {
        hero   = GetComponent<BaseHero>();
        status = GetComponent<StatusEffectSystem>();
        if (hero == null || !Kits.TryGetValue(hero.GetType().Name, out kit)) kit = Default;
    }

    void OnEnable()
    {
        if (hero != null)
        {
            hero.VisualAction += OnAction;
            hero.currentHP.OnValueChanged += OnHpChanged;
            hero.level.OnValueChanged     += OnLevelChanged;
        }
        if (status != null)
        {
            status.isStunned.OnValueChanged += OnStunned;
            status.isRooted.OnValueChanged  += OnRooted;
            status.isBurning.OnValueChanged += OnBurning;
        }
    }

    void OnDisable()
    {
        if (hero != null)
        {
            hero.VisualAction -= OnAction;
            hero.currentHP.OnValueChanged -= OnHpChanged;
            hero.level.OnValueChanged     -= OnLevelChanged;
        }
        if (status != null)
        {
            status.isStunned.OnValueChanged -= OnStunned;
            status.isRooted.OnValueChanged  -= OnRooted;
            status.isBurning.OnValueChanged -= OnBurning;
        }
    }

    // slot -1 = basic attack, 0..3 = Q W E R
    void OnAction(int slot, Vector3 target)
    {
        switch (slot)
        {
            case -1: PlayFrom(kit.attack, 0.85f, Random.Range(0.97f, 1.03f)); break;
            case 0:  PlayFrom(kit.q, 1f); break;
            case 1:  PlayFrom(kit.w, 1f); break;
            case 2:  PlayFrom(kit.e, 1f); break;
            case 3:  PlayFrom(kit.r, 1f); break;
        }
    }

    void OnHpChanged(float previous, float current)
    {
        if (hero == null) return;
        float max = Mathf.Max(1f, hero.maxHP.Value);

        if (current <= 0f && previous > 0f) { PlayFrom(kit.death, 1f); return; }

        // Getting hurt, League-style: a grunt now and then, not on every hit (Kayla, Dec 19: "way way too annoying").
        // Each hero grunts at most every 4-7 s, only for a big hit (8% of max HP) or once enough has piled up
        // (25% since the last one), and the whole match never has two grunts within 1.2 s of each other.
        // Dropping under a quarter HP always gets one, so you still hear when someone is in real trouble.
        if (current < previous && current > 0f)
        {
            float hit = previous - current;
            hurtPile += hit;
            bool big = hit >= max * 0.08f || hurtPile >= max * 0.25f;
            bool critical = previous > max * 0.25f && current <= max * 0.25f;
            if ((big && Time.time >= nextHurt) || (critical && Time.time - lastHurt > 1.5f))
            {
                if (Time.time - lastAnyHurt >= 1.2f)
                {
                    lastHurt = lastAnyHurt = Time.time;
                    nextHurt = Time.time + Random.Range(4f, 7f);
                    hurtPile = 0f;
                    PlayFrom(kit.hurt, 0.6f, Random.Range(0.96f, 1.04f));
                }
            }
        }
        // A real heal (not regen, not the respawn refill)
        else if (current > previous && previous > 0f && current - previous >= max * 0.06f && Time.time - lastHeal > 0.8f)
        {
            lastHeal = Time.time;
            Sfx.At("heal", transform.position, 0.6f);
        }
    }

    void OnLevelChanged(int previous, int current)
    {
        if (hero != null && hero.IsOwner && !hero.isBot && current > previous)
            Sfx.UI("level_up", 0.8f);
    }

    void OnStunned(bool was, bool now) { if (now && !was) Sfx.At("status_stun", transform.position, 0.6f); }
    void OnRooted(bool was, bool now)  { if (now && !was) Sfx.At("status_root", transform.position, 0.55f); }
    void OnBurning(bool was, bool now) { if (now && !was) Sfx.At("status_burn", transform.position, 0.55f); }

    /// <summary>Plays the first sound in the list whose file exists. Shared fallbacks get the hero's pitch.</summary>
    void PlayFrom(string options, float volume, float pitchJitter = 1f)
    {
        if (string.IsNullOrEmpty(options)) return;
        string[] names = options.Split('|');
        for (int i = 0; i < names.Length; i++)
        {
            if (!Sfx.Has(names[i])) continue;
            float pitch = (IsShared(names[i]) ? kit.pitch : 1f) * pitchJitter;
            Sfx.At(names[i], transform.position, volume, pitch);
            return;
        }
    }

    /// <summary>Starter Pack sounds several heroes use (they get each hero's pitch); a hero's own sound plays as made.</summary>
    static bool IsShared(string name)
    {
        return name.StartsWith("gen_") || name.StartsWith("status_") || name == "heal" || name == "shield_up";
    }
}
