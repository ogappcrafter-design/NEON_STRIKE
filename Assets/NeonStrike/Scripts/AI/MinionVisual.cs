// Assets/NeonStrike/Scripts/AI/MinionVisual.cs
// We Who Remain — how a minion moves on screen (every player, host included).
//
// The minion's root is moved by the server and synced by NetworkTransform; this only animates
// the child "Rig" that holds the model, so it never fights the network.
// With Kayla's animated models it plays their clips (move / idle / attack1 / attack2 / death);
// any clip a model lacks falls back to the hand-made motion below:
//   • walking:  a quick bouncy hop with a little side-to-side waddle, breathing when idle
//   • melee:    a short lunge at the target
//   • ranged:   a recoil and a neon bolt flying to the target
//   • siege:    a heavy lunge, slower
//   • death:    topples over, sinks into the floor and shrinks away (the server removes it after)

using UnityEngine;

public class MinionVisual : MonoBehaviour
{
    public Color teamColor = Color.white;

    Transform rig;
    float height = 0.95f;
    MinionType type;
    Material boltMaterial;

    Vector3 lastPos;
    float walkPhase, moveBlend, seed;
    float attackT = -1f;
    bool dead;
    float deathT;
    float fallSide = 1f;

    LineRenderer bolt;
    Vector3 boltFrom, boltTo;
    float boltT = -1f;
    float boltDelay = -1f;
    Vector3 pendingBoltTarget;

    // Clips from the model (legacy Animation)
    Animation anim;
    string playingAttack;
    int attackFlip;
    bool deathClip;

    const float AttackTime = 0.3f;
    const float DeathTime  = 1.1f;

    public void Setup(Transform rigTransform, float visualHeight, MinionType minionType, Material boltMat)
    {
        rig = rigTransform;
        height = Mathf.Max(0.3f, visualHeight);
        type = minionType;
        boltMaterial = boltMat;
        lastPos = transform.position;
        seed = Random.value * 10f;
        fallSide = Random.value < 0.5f ? -1f : 1f;
    }

    /// <summary>The team model now showing (its Animation component, if any, drives the body).</summary>
    public void SetModel(GameObject model)
    {
        anim = model != null ? model.GetComponent<Animation>() : null;
        if (anim != null && anim.GetClipCount() == 0) anim = null;
        if (anim != null)
        {
            string loop = Has("idle") ? "idle" : "move";
            if (Has(loop)) anim.Play(loop);
        }
    }

    bool Has(string clip) => anim != null && anim.GetClip(clip) != null;

    public void PlayAttack(Vector3 targetPos)
    {
        if (dead) return;
        bool ranged = type == MinionType.Ranged || type == MinionType.Siege;
        HitFx(targetPos, ranged);

        string pick = null;
        if (anim != null)
        {
            attackFlip ^= 1;
            pick = attackFlip == 0 && Has("attack2") ? "attack2" : Has("attack1") ? "attack1" : Has("attack2") ? "attack2" : null;
        }
        if (pick != null)
        {
            var state = anim[pick];
            float fit = type == MinionType.Siege ? 1.1f : 0.85f;        // the swing fits inside the attack cooldown
            state.speed = Mathf.Max(1f, state.length / fit);
            anim.Rewind(pick);
            anim.CrossFade(pick, 0.06f);
            playingAttack = pick;
            if (ranged) { pendingBoltTarget = targetPos; boltDelay = fit * 0.35f; }   // release mid-swing
        }
        else
        {
            attackT = 0f;
            if (ranged) FireBolt(targetPos);
        }
    }

    public void PlayDeath()
    {
        if (dead) return;
        dead = true;
        deathT = 0f;
        boltDelay = -1f;
        if (bolt != null) bolt.enabled = false;
        deathClip = Has("death");
        if (deathClip) { anim.Rewind("death"); anim.CrossFade("death", 0.08f); }
        Sfx.At("gen_impact_magic", transform.position, 0.35f, 1.6f);
        // A team-coloured cartoon poof as the body goes down (Kayla's smoke puff)
        NeonFX.Play("SmokePuff", transform.position, Mathf.Max(1.2f, height * 1.9f),
                    new Color(teamColor.r * 2f, teamColor.g * 2f, teamColor.b * 2f, 1f), delay: 0.45f);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        UpdateBolt(dt);
        if (boltDelay >= 0f)
        {
            boltDelay -= dt;
            if (boltDelay < 0f && !dead) FireBolt(pendingBoltTarget);
        }
        if (rig == null) return;

        if (dead) { AnimateDeath(dt); return; }

        // How fast the root is moving (works on every client, since NetworkTransform moves it)
        Vector3 delta = transform.position - lastPos; delta.y = 0f;
        lastPos = transform.position;
        float speed = dt > 0.0001f ? delta.magnitude / dt : 0f;
        moveBlend = Mathf.MoveTowards(moveBlend, Mathf.Clamp01(speed / 2.5f), dt * 6f);

        if (anim != null) { AnimateClips(); return; }

        float stepRate = type == MinionType.Siege ? 7f : 11f;
        walkPhase += dt * stepRate * Mathf.Lerp(0.3f, 1f, moveBlend);

        float hop    = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.09f * height * moveBlend;
        float waddle = Mathf.Sin(walkPhase) * 7f * moveBlend;
        float lean   = 6f * moveBlend;                                     // leans into the walk
        float breathe = 1f + Mathf.Sin(Time.time * 2.4f + seed) * 0.025f * (1f - moveBlend);

        // Attack: melee lunges forward, ranged/siege kick back
        float forward = 0f, pitch = 0f, squash = 1f;
        if (attackT >= 0f)
        {
            float len = type == MinionType.Siege ? AttackTime * 1.5f : AttackTime;
            attackT += dt;
            float k = attackT / len;
            if (k >= 1f) attackT = -1f;
            else
            {
                float p = Mathf.Sin(k * Mathf.PI);
                if (type == MinionType.Melee) { forward = p * 0.32f * height; pitch = p * 16f; }
                else if (type == MinionType.Ranged) { forward = -p * 0.12f * height; pitch = -p * 10f; }
                else { forward = p * 0.22f * height; pitch = p * 10f; squash = 1f - p * 0.12f; }
            }
        }

        rig.localPosition = new Vector3(0f, hop, forward);
        rig.localRotation = Quaternion.Euler(lean + pitch, 0f, waddle);
        rig.localScale = new Vector3(1f / Mathf.Sqrt(squash), breathe * squash, 1f / Mathf.Sqrt(squash));
    }

    /// <summary>Model with clips: loop move/idle, let an attack finish first.</summary>
    void AnimateClips()
    {
        rig.localPosition = Vector3.zero;
        rig.localRotation = Quaternion.identity;
        rig.localScale = Vector3.one;

        if (playingAttack != null && anim.IsPlaying(playingAttack)) return;
        playingAttack = null;

        bool moving = moveBlend > 0.25f;
        string loop = moving || !Has("idle") ? "move" : "idle";
        if (!Has(loop)) return;
        var state = anim[loop];
        // A model with no idle clip hovers in place on a slowed move loop
        state.speed = loop == "move" ? (moving ? Mathf.Lerp(0.8f, 1.25f, moveBlend) : 0.45f) : 1f;
        if (!anim.IsPlaying(loop)) anim.CrossFade(loop, 0.18f);
    }

    void AnimateDeath(float dt)
    {
        deathT += dt;
        if (deathClip)
        {
            // Its own death animation plays first, then it sinks away
            float sinkK = Mathf.Clamp01((deathT - 0.55f) / 0.55f);
            rig.localPosition = new Vector3(0f, -sinkK * 0.6f * height, 0f);
            float sc = 1f - sinkK * 0.85f;
            rig.localScale = new Vector3(sc, sc, sc);
            if (deathT >= DeathTime) rig.gameObject.SetActive(false);
            return;
        }
        float k = Mathf.Clamp01(deathT / DeathTime);
        float fall = Mathf.Clamp01(k / 0.45f);                 // topple in the first half
        fall = 1f - (1f - fall) * (1f - fall);
        float sink = Mathf.Clamp01((k - 0.45f) / 0.55f);       // then sink and shrink
        rig.localRotation = Quaternion.Euler(0f, 0f, 88f * fall * fallSide);
        rig.localPosition = new Vector3(0.25f * height * fall * -fallSide, -sink * 0.6f * height, 0f);
        float s = 1f - sink * 0.85f;
        rig.localScale = new Vector3(s, s, s);
        if (k >= 1f) rig.gameObject.SetActive(false);
    }

    /// <summary>A hit you can see from the game camera: a team-coloured slash on the target for melee,
    /// a flash where the bolt lands for ranged, a big blast for siege.</summary>
    void HitFx(Vector3 targetPos, bool ranged)
    {
        Color c = new Color(teamColor.r * 1.5f, teamColor.g * 1.5f, teamColor.b * 1.5f, 1f);
        Vector3 at = new Vector3(targetPos.x, transform.position.y + 0.9f, targetPos.z);
        if (type == MinionType.Siege) NeonFX.Play("BigHit", at, 2.2f, c, delay: 0.42f);
        else if (ranged) NeonFX.Play("ShotHit", at, 1.5f, c, delay: 0.32f);
        else NeonFX.Play("Scratch", at, 1.5f, c, delay: 0.22f);
    }

    // ── ranged bolt ─────────────────────────────────────────────────────────

    void FireBolt(Vector3 targetPos)
    {
        if (boltMaterial == null) return;
        if (bolt == null)
        {
            var go = new GameObject("Bolt");
            go.transform.SetParent(transform, false);
            bolt = go.AddComponent<LineRenderer>();
            bolt.sharedMaterial = boltMaterial;
            bolt.positionCount = 2;
            bolt.useWorldSpace = true;
            bolt.numCapVertices = 3;
            bolt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bolt.receiveShadows = false;
        }
        boltFrom = transform.position + Vector3.up * (height * 0.7f) + transform.forward * (height * 0.25f);
        boltTo = targetPos + Vector3.up * 0.6f;
        boltT = 0f;
        bolt.enabled = true;
        if (type == MinionType.Siege) Sfx.AtFirst("siege_shot|gen_projectile", boltFrom, 0.38f, Random.Range(0.92f, 1.04f));
        else Sfx.AtFirst("minion_shot|gen_projectile", boltFrom, 0.28f, Random.Range(0.94f, 1.1f));
    }

    void UpdateBolt(float dt)
    {
        if (bolt == null || boltT < 0f) return;
        float travel = type == MinionType.Siege ? 0.3f : 0.18f;
        boltT += dt;
        float k = boltT / travel;
        if (k >= 1f) { bolt.enabled = false; boltT = -1f; return; }
        float tail = Mathf.Max(0f, k - 0.35f);
        bolt.SetPosition(0, Vector3.Lerp(boltFrom, boltTo, tail));
        bolt.SetPosition(1, Vector3.Lerp(boltFrom, boltTo, k));
        float w = type == MinionType.Siege ? 0.34f : 0.2f;
        bolt.widthMultiplier = w;
        bolt.startColor = new Color(teamColor.r, teamColor.g, teamColor.b, 0.2f);
        bolt.endColor = new Color(1f, 1f, 1f, 1f);
    }
}
