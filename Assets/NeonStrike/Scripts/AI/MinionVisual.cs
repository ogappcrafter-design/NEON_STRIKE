// Assets/NeonStrike/Scripts/AI/MinionVisual.cs
// Neon Strike — how a minion moves on screen (every player, host included).
//
// The minion's root is moved by the server and synced by NetworkTransform; this only animates
// the child "Rig" that holds the model, so it never fights the network:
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

    public void PlayAttack(Vector3 targetPos)
    {
        if (dead) return;
        attackT = 0f;
        if (type == MinionType.Ranged || type == MinionType.Siege) FireBolt(targetPos);
    }

    public void PlayDeath()
    {
        if (dead) return;
        dead = true;
        deathT = 0f;
        if (bolt != null) bolt.enabled = false;
        Sfx.At("gen_impact_magic", transform.position, 0.35f, 1.6f);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        UpdateBolt(dt);
        if (rig == null) return;

        if (dead) { AnimateDeath(dt); return; }

        // How fast the root is moving (works on every client, since NetworkTransform moves it)
        Vector3 delta = transform.position - lastPos; delta.y = 0f;
        lastPos = transform.position;
        float speed = dt > 0.0001f ? delta.magnitude / dt : 0f;
        moveBlend = Mathf.MoveTowards(moveBlend, Mathf.Clamp01(speed / 2.5f), dt * 6f);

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

    void AnimateDeath(float dt)
    {
        deathT += dt;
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
        float w = type == MinionType.Siege ? 0.22f : 0.12f;
        bolt.widthMultiplier = w;
        bolt.startColor = new Color(teamColor.r, teamColor.g, teamColor.b, 0.2f);
        bolt.endColor = new Color(1f, 1f, 1f, 1f);
    }
}
