// Assets/NeonStrike/Scripts/Hero/HeroFX.cs
// ─────────────────────────────────────────────────────────────────────────────
//  HeroFX — which of Kayla's effects each hero's moves use, and where.
//
//  Runs on every client from things every client already sees (the cast and
//  basic-attack ClientRpcs, status flags, HP, level), so it adds no network
//  traffic. Placement follows what each move does (HeroKits / hero scripts):
//    shots      → muzzle flash at the hand, hit flash where it lands
//    zones      → a circle on the ground, sized and timed like the real zone
//    dashes     → dust where they left, impact where they arrive
//    buffs/heals→ on the body
//    ultimates  → the biggest effect + a burst on the caster
//  Status markers: burning (fire at the feet), stunned (sparks over the head),
//  rooted (electric ring on the floor), charmed (a pink heart).
//  Heroes without a hand-picked recipe get a sensible default per slot.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;

public class HeroFX : MonoBehaviour
{
    enum At { Caster, Target, CasterGround, TargetGround, Body, Beam }   // Beam: stretched from the caster's hand to the target

    struct S
    {
        public string fx; public At at; public float size, life, delay, spin, height; public Color tint;
        public S(string fx, At at, float size = 0f, Color? tint = null, float life = 0f, float delay = 0f, float spin = 0f, float height = 0f)
        { this.fx = fx; this.at = at; this.size = size; this.tint = tint ?? Color.white; this.life = life; this.delay = delay; this.spin = spin; this.height = height; }
    }

    // Theme colours
    static readonly Color Silver = new Color(0.85f, 0.9f, 1f), Violet = new Color(0.78f, 0.55f, 1f), Toxic = new Color(0.45f, 1f, 0.35f),
                          Gold = new Color(1f, 0.82f, 0.4f), Blood = new Color(1f, 0.4f, 0.32f), Cyan = new Color(0.45f, 0.95f, 1f),
                          Venom = new Color(0.72f, 1f, 0.3f), Pink = new Color(1f, 0.45f, 0.8f), Time_ = new Color(0.55f, 0.75f, 1f);

    // Recipes: [Q, W, E, R], each a list of effects. Keys match HeroKits (upper case, letters and digits).
    static readonly Dictionary<string, S[][]> Recipes = new Dictionary<string, S[][]>
    {
        { "CATHEDRAL", new[] {
            new[] { new S("Vortex", At.CasterGround, 9f, Silver), new S("StarHit", At.Body, 2.2f, Silver) },                                   // The Signal: pull pulse
            new[] { new S("Lightning", At.Target, 4.5f, Gold), new S("BigHit", At.Target, 2.6f, Gold, delay: 0.08f) },                         // Architecture: spike + stun
            new[] { new S("HealBuff", At.Body, 2.6f, Gold), new S("Shine", At.Body, 2.2f, Gold, height: 1.2f) },                               // Something Trying: heal
            new[] { new S("SummonCircle", At.CasterGround, 10f, Gold, life: 6f, spin: 30f), new S("StarLight", At.Body, 4f, Gold, height: 1.5f), new S("Shine", At.Body, 3f, Color.white, life: 0.8f, height: 1.2f) },
        } },
        { "CHEFKURO", new[] {
            new[] { new S("Scratch", At.Target, 1.6f, Blood), new S("Scratch", At.Target, 1.6f, Blood, delay: 0.18f), new S("BloodImpact", At.Target, 1.4f, delay: 0.18f) },
            new[] { new S("ShotDrop", At.Target, 1.2f, Toxic), new S("Cloud", At.Target, 2.4f, Toxic, delay: 0.2f) },                          // Contaminated Supply: thrown, poison
            new[] { new S("SummonCircle", At.TargetGround, 8f, Gold, life: 10f, spin: 20f), new S("Shine", At.Target, 2f, Gold) },              // Restaurant Rules: zone 10 s
            new[] { new S("WhipHit", At.Body, 2.6f, Blood, spin: -540f), new S("Scratch", At.Target, 2f, Blood), new S("Cloud", At.Caster, 2.2f, new Color(0.9f, 0.9f, 0.9f, 0.8f)) },   // Service: dashes
        } },
        { "DRROT", new[] {
            new[] { new S("ShotHit", At.Target, 1.2f, Toxic), new S("Drain", At.Target, 1.6f, Toxic, life: 0.8f) },                             // Inject
            new[] { new S("Cloud", At.Target, 6f, Toxic, life: 5f), new S("WispySmoke", At.Target, 4f, Toxic) },                                // Contamination Cloud 5 s
            new[] { new S("HealBuff", At.Body, 2.4f, Toxic), new S("Charged", At.Body, 2f, Toxic) },                                           // Experiment: self buff
            new[] { new S("BigHit", At.Caster, 7f, Toxic), new S("PurpleWave", At.CasterGround, 9f, Toxic, life: 0.9f), new S("WispySmoke", At.Caster, 6f, Toxic, delay: 0.15f) },   // Full Formula
        } },
        { "NANABLESSED", new[] {
            new[] { new S("ElectricDrain", At.TargetGround, 2.2f, Gold, life: 1.6f), new S("StarHit", At.Target, 1.6f, Gold) },                  // You Sit Down Now: root
            new[] { new S("Shine", At.Target, 2.4f, Gold), new S("HealBuff", At.Target, 2.2f, Gold) },                                         // Church Hat: shield
            new[] { new S("PurpleWave", At.Caster, 5f, Violet, life: 0.9f), new S("SmokeCloud", At.Caster, 5f, new Color(0.8f, 0.75f, 1f)) },     // I've Seen Worse: fear
            new[] { new S("SummonCircle", At.TargetGround, 12f, Gold, life: 8f, spin: 18f), new S("StarLight", At.Target, 4f, Gold, height: 1.5f) },   // My Two Blocks 8 s
        } },
        { "NAUGHT", new[] {
            new[] { new S("SmokePuff", At.Caster, 1.5f, Time_), new S("SparkCloud", At.Target, 2.2f, Time_, delay: 0.05f), new S("WhiteImpact", At.Target, 1.8f, delay: 0.05f) },   // Stutter: blink + stun
            new[] { new S("Portal", At.Caster, 2.2f, Time_), new S("WispySmoke", At.Target, 2.4f, Time_) },                                       // Rewind: a tear in time
            new[] { new S("ElectricDrain", At.TargetGround, 6f, Time_, life: 3f), new S("Vortex", At.TargetGround, 6f, Time_) },                  // Fragment Zone 3 s
            new[] { new S("Vortex", At.Target, 3.2f, Cyan, life: 1.2f), new S("BigHit", At.Target, 3.4f, Cyan, delay: 2.9f) },                    // Space Between Seconds: freeze then hit
        } },
        { "NINE", new[] {
            new[] { new S("FireLaser", At.Beam, 1.8f, Color.white, life: 0.55f), new S("StarHit", At.Target, 1.6f, Gold, delay: 0.25f) },          // Lucky Shot: fire laser
            new[] { new S("Charged", At.Target, 2.2f, Gold), new S("SparkCloud", At.Target, 1.6f, Gold, delay: 0.25f) },                           // Roll the Dice
            new[] { new S("SmokePuff", At.Caster, 1.4f, new Color(1f, 0.95f, 0.85f)), new S("WhiteImpact", At.Target, 2f, Gold, delay: 0.2f) },   // Scatter Dash
            new[] { new S("BigHit", At.Caster, 6f, Gold), new S("HealBuff", At.Body, 2.6f, Gold, delay: 0.2f), new S("StarLight", At.Body, 4f, Gold, height: 1.4f) },   // Eleven Years
        } },
        { "ORACLE", new[] {
            new[] { new S("Muzzle", At.Caster, 0.9f, Silver, height: 1.3f), new S("StarHit", At.Target, 1.8f, Violet, delay: 0.12f) },             // Silver Gaze
            new[] { new S("SummonCircle", At.TargetGround, 2.6f, Violet, life: 2f, spin: 90f) },                                                   // Ancestral Call: trap
            new[] { new S("SmokePuff", At.Caster, 1.4f, Violet), new S("Portal", At.Target, 2.2f, Violet), new S("StarHit", At.Target, 1.6f, Silver, delay: 0.35f) },   // Already Written: teleport
            new[] { new S("SummonCircle", At.CasterGround, 9f, Violet, life: 5f, spin: 25f), new S("StarLight", At.Body, 4.5f, Silver, height: 1.6f), new S("Shine", At.Body, 3f, Violet) },   // The Knowing
        } },
        { "PRISM", new[] {
            new[] { new S("Flare", At.Caster, 1.6f, Cyan, height: 1.2f), new S("CartoonBolt", At.Target, 2.2f, Cyan, life: 0.5f), new S("WhiteImpact", At.Target, 2f, Cyan, delay: 0.08f) },   // Light Lance
            new[] { new S("Shine", At.Target, 3f, Cyan, life: 0.8f), new S("ElectricDrain", At.TargetGround, 4f, Cyan, life: 3f) },                  // Prism Wall 3 s
            new[] { new S("StarLight", At.Body, 4f, Color.white, height: 1.2f), new S("Charged", At.Body, 3f, Cyan) },                               // Scatter Light
            new[] { new S("StarLight", At.Body, 3f, Cyan, height: 1.5f), new S("BigHit", At.Target, 4f, Cyan, delay: 0.3f), new S("ElectricDrain", At.TargetGround, 2.4f, Cyan, life: 2f, delay: 0.3f) },   // Find Her
        } },
        { "WIDOWEIGHT", new[] {
            new[] { new S("Scratch", At.Target, 1.6f, Venom), new S("Scratch", At.Target, 1.4f, Venom, delay: 0.15f), new S("BloodImpact", At.Target, 1.3f, Venom, delay: 0.3f) },   // Eight Strike
            new[] { new S("ElectricArc", At.Beam, 1.0f, Color.white, life: 0.6f), new S("WhipHit", At.Target, 2.2f, Venom, spin: 360f), new S("SparkCloud", At.Target, 1.4f, Venom) },   // Web Line: crackling tether
            new[] { new S("ElectricDrain", At.TargetGround, 5f, Cyan, life: 3f), new S("WhiteImpact", At.Target, 3f, Cyan, delay: 3f) },           // Crystallize: zone, then shatter
            new[] { new S("Charged", At.Body, 3f, Venom), new S("PurpleWave", At.Caster, 3f, Violet, life: 1f), new S("Drain", At.Body, 2.4f, Venom, life: 6f) },   // Chose to Stay 6 s
        } },
    };

    // Everyone else (heroes whose models haven't landed yet): readable defaults per slot
    static readonly S[][] Default =
    {
        new[] { new S("Charged", At.Body, 1.8f, Cyan), new S("StarHit", At.Target, 1.6f, Cyan, delay: 0.12f) },
        new[] { new S("WhiteImpact", At.Target, 2f, Violet), new S("SparkCloud", At.Target, 1.4f, Violet) },
        new[] { new S("Cloud", At.Caster, 2.2f, new Color(0.9f, 0.9f, 0.95f, 0.8f)), new S("Shine", At.Body, 1.8f, Cyan) },
        new[] { new S("SummonCircle", At.CasterGround, 7f, Pink, life: 1.5f, spin: 60f), new S("BigHit", At.Target, 3.5f, Pink, delay: 0.2f) },
    };

    BaseHero hero;
    StatusEffectSystem status;
    S[][] recipe;
    Color theme = Color.white;
    bool wasDead;
    NeonFXInstance burnFx, stunFx, rootFx, charmFx;

    void Awake()
    {
        hero = GetComponent<BaseHero>();
        status = GetComponent<StatusEffectSystem>();
    }

    void OnEnable()
    {
        if (hero == null) return;
        hero.VisualAction += OnCast;
        hero.RecallCompleted += OnRecalled;
        hero.LeveledUp += OnLevelUp;
    }

    void OnDisable()
    {
        if (hero == null) return;
        hero.VisualAction -= OnCast;
        hero.RecallCompleted -= OnRecalled;
        hero.LeveledUp -= OnLevelUp;
        StopAll();
    }

    S[][] Recipe()
    {
        if (recipe != null) return recipe;
        string key = Key(hero.heroDisplayName);
        if (!Recipes.TryGetValue(key, out recipe)) recipe = Default;
        theme = recipe == Default ? Cyan : recipe[0][recipe[0].Length - 1].tint;
        return recipe;
    }

    public static string Key(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in (s ?? "").ToUpperInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }

    public static bool HasRecipe(string displayName) => Recipes.ContainsKey(Key(displayName));

    // ── Casts and basic attacks ──────────────────────────────────────────────
    void OnCast(int slot, Vector3 target)
    {
        if (hero == null) return;
        var r = Recipe();
        if (slot < 0) { BasicAttack(target); return; }
        if (slot >= r.Length) return;
        CastFlash(slot);
        foreach (var s in r[slot]) Play(s, target);
    }

    void BasicAttack(Vector3 target)
    {
        Vector3 from = transform.position;
        Vector3 dir = target - from; dir.y = 0f;
        float dist = dir.magnitude;
        bool ranged = hero.attackRange > 4f;
        if (ranged)
        {
            Vector3 hand = from + (dist > 0.01f ? dir / dist : transform.forward) * 0.7f + Vector3.up * 0.4f;
            NeonFX.Play("Muzzle", hand, 1.3f, Boost(theme));
            NeonFX.Play("ShotHit", Ground(target) + Vector3.up * 0.9f, 1.8f, Boost(theme), delay: Mathf.Clamp(dist / 24f, 0.04f, 0.4f));
        }
        else
        {
            NeonFX.Play("WhipHit", transform.position + Vector3.up * 0.2f, 2.8f, Boost(theme), spin: -720f, life: 0.3f);
            NeonFX.Play("Scratch", Ground(target) + Vector3.up * 1f, 2.1f, Boost(theme), delay: 0.08f);
        }
    }

    // From the game camera, effects sized like the hero (1.5–2.5 m) read as specks. Bursts play this much bigger;
    // ground zones stay close to their real size because they show where the ability actually works.
    const float BurstScale = 1.7f, ZoneScale = 1.1f, Bright = 1.45f;

    /// <summary>Hotter colour: the flipbook tint is HDR, so >1 makes the glow read on a bright map.</summary>
    static Color Boost(Color c, float k = Bright) => new Color(c.r * k, c.g * k, c.b * k, Mathf.Min(1f, c.a * 1.15f));

    void Play(S s, Vector3 target)
    {
        Vector3 caster = Ground(transform.position), tgt = Ground(target);
        float burst = s.size * BurstScale, zone = s.size * ZoneScale;
        Color tint = Boost(s.tint);
        switch (s.at)
        {
            case At.Caster:       NeonFX.Play(s.fx, caster + Vector3.up * (1f + s.height * 0.5f), burst, tint, s.life, delay: s.delay, spin: s.spin); break;
            case At.Target:       NeonFX.Play(s.fx, tgt + Vector3.up * 1f, burst, tint, s.life, delay: s.delay, spin: s.spin); break;
            case At.CasterGround: NeonFX.Play(s.fx, caster, zone, tint, s.life, ground: true, spin: s.spin, delay: s.delay); break;
            case At.TargetGround: NeonFX.Play(s.fx, tgt, zone, tint, s.life, ground: true, spin: s.spin, delay: s.delay); break;
            case At.Beam:
            {
                Vector3 flat = tgt - caster; flat.y = 0f;
                Vector3 fwd = flat.sqrMagnitude > 0.01f ? flat.normalized : transform.forward;
                Vector3 hand = caster + Vector3.up * 1.1f + fwd * 0.6f;
                NeonFX.PlayBeam(s.fx, hand, tgt + Vector3.up * 1.0f, s.size, tint, s.life, delay: s.delay);
                break;
            }
            case At.Body:
                var d = NeonFX.Get(s.fx);
                Vector3 off = d != null && d.anchor == "bottom" ? Vector3.down * 0.95f : Vector3.up * (0.2f + s.height * 0.5f);   // flames rise from the feet
                NeonFX.Play(s.fx, transform, off, burst, tint, s.life, spin: s.spin, delay: s.delay); break;
        }
    }

    /// <summary>Every ability cast pops at the caster first (in the hero's colour), so you can tell who cast what;
    /// the ultimate adds a shock ring on the floor.</summary>
    void CastFlash(int slot)
    {
        NeonFX.Play("Shine", transform, Vector3.up * 0.5f, slot == 3 ? 4.6f : 3.2f, Boost(theme, 1.6f), 0.45f);
        if (slot == 3)
        {
            NeonFX.Play("PurpleWave", Ground(transform.position), 8f, Boost(theme), 0.9f, ground: true);
            NeonFX.Play("Charged", transform, Vector3.up * 0.4f, 4.4f, Boost(theme), 0.9f);
            NeonFX.Play("NovaBurst", transform, Vector3.up * 0.6f, 6.5f, Boost(theme, 1.2f));     // every ultimate erupts
            NeonFX.Play("Flare", transform, Vector3.up * 0.9f, 5f, Boost(Color.Lerp(theme, Color.white, 0.5f), 1.2f), 0.5f);
        }
    }

    Vector3 Ground(Vector3 p)
    {
        // Heroes' pivots sit at their middle (controller centre); the floor is about a metre below
        float floor = transform.position.y - 1f;
        return new Vector3(p.x, floor, p.z);
    }

    // ── Recall, level up, death, respawn ─────────────────────────────────────
    void OnRecalled(Vector3 from, Vector3 to)
    {
        NeonFX.Play("SmokePuff", Ground(from), 2.4f, new Color(0.8f, 0.85f, 1f));
        NeonFX.Play("Portal", Ground(to) + Vector3.up * 1.2f, 3.4f, Boost(Cyan, 1.2f));                  // steps out of a portal at base
        NeonFX.Play("SummonCircle", Ground(to), 3.2f, Cyan, 1.2f, ground: true, spin: 120f);
    }

    void OnLevelUp(int level)
    {
        NeonFX.Play("StarLight", transform, Vector3.up * 1.1f, 3f, Gold);
        NeonFX.Play("HealBuff", transform, Vector3.down * 0.95f, 2.4f, Gold);
        NeonFX.Play("Flare", transform, Vector3.up * 1.2f, 3.4f, Boost(Gold, 1.1f), 0.45f);
    }

    void Update()
    {
        if (hero == null) return;
        bool dead = hero.IsDead;
        if (dead && !wasDead)
        {
            NeonFX.Play("SmokePuff", Ground(transform.position), 3.4f, new Color(0.75f, 0.6f, 1f));          // poof
            NeonFX.Play("SmokeCloud", Ground(transform.position) + Vector3.up * 0.5f, 3f, new Color(0.6f, 0.55f, 0.7f));
            StopAll();
        }
        else if (!dead && wasDead)
        {
            NeonFX.Play("SummonCircle", Ground(transform.position), 3f, theme, 1.4f, ground: true, spin: 90f);
            NeonFX.Play("Portal", transform, Vector3.up * 0.3f, 3.2f, Boost(theme, 1.1f));                  // back through the portal
            NeonFX.Play("Shine", transform, Vector3.up * 0.4f, 3f, theme);
        }
        wasDead = dead;
        if (dead || status == null) return;

        Marker(ref burnFx,  status.isBurning.Value,  () => NeonFX.Play("Burn", transform, Vector3.down * 1f, 2.2f, Color.white, -1f));
        Marker(ref stunFx,  status.isStunned.Value,  () => NeonFX.Play("SparkCloud", transform, Vector3.up * 1.7f, 1.7f, new Color(1f, 0.95f, 0.6f), -1f, spin: 220f));
        Marker(ref rootFx,  status.isRooted.Value,   () => NeonFX.Play("ElectricDrain", transform, Vector3.down * 0.95f, 2.4f, Boost(Cyan), -1f, ground: true));
        Marker(ref charmFx, status.isCharmed.Value,  () => NeonFX.Play("Heart", transform, Vector3.up * 1.7f, 0.8f, Pink, -1f));
    }

    static void Marker(ref NeonFXInstance fx, bool on, System.Func<NeonFXInstance> make)
    {
        bool live = fx != null && fx.isActiveAndEnabled;
        if (on && !live) fx = make();
        else if (!on && live) { fx.Stop(); fx = null; }
    }

    void StopAll()
    {
        foreach (var f in new[] { burnFx, stunFx, rootFx, charmFx }) if (f != null && f.isActiveAndEnabled) f.Stop();
        burnFx = stunFx = rootFx = charmFx = null;
    }
}
