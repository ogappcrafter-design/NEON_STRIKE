// Assets/NeonStrike/Scripts/Hero/HeroClipAnimator.cs
// We Who Remain — plays a rigged hero's own animation clips (Kayla's exported rigs, e.g. Nana's 12 clips).
//
// Runs on every client from what it can already see: how fast the hero moves, the cast/attack visuals the server
// sends (BaseHero.VisualAction), HP going down, death and respawn. Nothing here touches gameplay.
//   idle / move   loop (move plays a little faster and leans the model into the run)
//   attacks       basic attacks take turns through these
//   casts[0..3]   Q W E R, each sped up to fit castSeconds so a long clip never outlasts the ability
//   hit           a flinch when a real chunk of HP goes, at most every 1.5 s, never over a cast
//   death         plays once and holds where she's down
//   spawn         on respawn (and the first appearance)
using UnityEngine;

public class HeroClipAnimator : MonoBehaviour
{
    public Animation anim;
    public Transform model;
    public string idle, move, spawn, death, hit;
    public string[] attacks;
    public string[] casts = new string[4];
    public float[] castSeconds = { 1.1f, 1.1f, 1.1f, 1.3f };
    public float attackSeconds = 0.8f;
    public float moveSpeedUp = 1.25f;
    public float maxLean = 8f;           // degrees forward at full speed
    [Range(0f, 1f)] public float deathHoldAt = 0.7f;   // where in the death clip she stays down

    BaseHero hero;
    Vector3 lastPos;
    float speed, lean, actionUntil, nextFlinch, lastHp = -1f;
    int attackTurn;
    bool wasDead, started;
    string deathPlaying;

    /// <summary>What's playing right now (for the playtest report).</summary>
    public string Current { get; private set; } = "";

    void Awake()
    {
        hero = GetComponent<BaseHero>();
        if (anim == null) anim = GetComponentInChildren<Animation>(true);
        if (model == null && anim != null) model = anim.transform;
    }

    void OnEnable()
    {
        if (hero != null) hero.VisualAction += OnAction;
        lastPos = transform.position;
        started = false;
    }

    void OnDisable()
    {
        if (hero != null) hero.VisualAction -= OnAction;
    }

    void OnAction(int slot, Vector3 target)
    {
        if (hero != null && hero.IsDead) return;
        if (slot < 0)
        {
            if (attacks == null || attacks.Length == 0) return;
            PlayAction(attacks[attackTurn++ % attacks.Length], attackSeconds);
        }
        else if (casts != null && slot < casts.Length)
            PlayAction(casts[slot], castSeconds != null && slot < castSeconds.Length ? castSeconds[slot] : 1.1f);
    }

    AnimationState State(string clip) => anim != null && !string.IsNullOrEmpty(clip) ? anim[clip] : null;

    void PlayAction(string clip, float seconds)
    {
        var st = State(clip);
        if (st == null) return;
        float sp = Mathf.Max(1f, st.length / Mathf.Max(0.2f, seconds));
        st.wrapMode = WrapMode.Once;
        st.speed = sp;
        st.time = 0f;
        anim.CrossFade(clip, 0.08f, PlayMode.StopAll);
        Current = clip;
        actionUntil = Time.time + st.length / sp - 0.12f;   // blend back out just before it ends
    }

    void Loop(string clip, float sp, float fade)
    {
        var st = State(clip);
        if (st == null) return;
        st.wrapMode = WrapMode.Loop;
        st.speed = sp;
        if (Current != clip || !anim.IsPlaying(clip)) { anim.CrossFade(clip, fade, PlayMode.StopAll); Current = clip; }
    }

    void Update()
    {
        if (anim == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        bool dead = hero != null && hero.IsDead;

        if (!started)
        {
            started = true;
            wasDead = dead;
            if (!dead) { if (State(spawn) != null) PlayAction(spawn, 1.6f); else Loop(idle, 1f, 0f); }
        }

        if (dead)
        {
            if (!wasDead && State(death) != null)
            {
                var st = State(death);
                st.wrapMode = WrapMode.ClampForever; st.speed = 1f; st.time = 0f;
                anim.CrossFade(death, 0.1f, PlayMode.StopAll);
                Current = deathPlaying = death;
            }
            var ds = State(deathPlaying);
            if (ds != null && ds.time >= ds.length * deathHoldAt) ds.speed = 0f;   // stays down
            wasDead = true;
            lastPos = transform.position;
            return;
        }
        if (wasDead)
        {
            wasDead = false; deathPlaying = null; lastHp = -1f;
            if (State(spawn) != null) PlayAction(spawn, 1.6f);
        }

        // HP chunks → a flinch (not over a cast, not every tick of a burn)
        if (hero != null)
        {
            float hp = hero.currentHP.Value;
            if (lastHp >= 0f && hp < lastHp - Mathf.Max(8f, hero.maxHP.Value * 0.03f) && Time.time >= nextFlinch && Time.time >= actionUntil)
            {
                PlayAction(hit, 0.45f);
                nextFlinch = Time.time + 1.5f;
            }
            lastHp = hp;
        }

        // Movement from position (works the same for the owner and everyone watching)
        Vector3 d = transform.position - lastPos; d.y = 0f;
        lastPos = transform.position;
        speed = Mathf.Lerp(speed, d.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
        bool moving = speed > 0.5f;
        if (model != null)
        {
            lean = Mathf.Lerp(lean, moving ? maxLean * Mathf.Clamp01(speed / BaseHero.ChampionMoveSpeed) : 0f, 1f - Mathf.Exp(-8f * dt));
            model.localRotation = Quaternion.Euler(lean, 0f, 0f);
        }

        if (Time.time < actionUntil) return;
        // moveSpeedUp was tuned at 5 m/s: keep the clip in step with how fast the hero actually goes, so feet don't skate
        if (moving && State(move) != null) Loop(move, moveSpeedUp * Mathf.Clamp(speed / 5f, 0.55f, 1.5f), 0.2f);
        else Loop(idle, 1f, 0.25f);
    }
}
