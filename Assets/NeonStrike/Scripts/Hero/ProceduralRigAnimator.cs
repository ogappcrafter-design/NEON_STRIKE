// Assets/NeonStrike/Scripts/Hero/ProceduralRigAnimator.cs
// ─────────────────────────────────────────────────────────────────────────────
//  Animates an AutoRigger skeleton entirely in code: idle breathing, a run
//  cycle with PLANTED feet (each foot is locked to the ground while it carries
//  the body and the legs reach it with two-bone IK, so nobody skates or slides),
//  basic-attack swings, ability casts, ultimates, hit flinches and a death fall. Runs on every client from things
//  every client already sees (position, HP, the VisualAction ClientRpc), so it
//  costs zero extra network traffic.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;

public class ProceduralRigAnimator : MonoBehaviour
{
    [Tooltip("Filled by AutoRigger, in AutoRigger.BoneNames order")]
    public Transform[] bones;
    public Transform modelRoot;

    [Header("Feel")]
    [Tooltip("Metres per full two-step cycle, as a multiple of leg length")]
    public float strideLegs = 2.7f;
    [Tooltip("Share of the cycle each foot spends on the ground (under 0.5 = a run with a moment in the air)")]
    [Range(0.3f, 0.7f)] public float duty = 0.4f;
    [Tooltip("How high a stepping foot lifts, as a share of leg length")]
    public float stepLift = 0.22f;
    public float runSpeedForFullCycle = BaseHero.ChampionMoveSpeed;   // a hero at normal walking speed gets the full run
    [Tooltip("Set by AutoRigger when the hero wears a dress/robe/long coat (its hem swings with the legs)")]
    public bool skirt;
    public float armHang = 72f;           // degrees down from the T-pose
    [Tooltip("False when the model was made with arms already hanging down")]
    public bool modelInTPose = true;

    const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4,
              UpperArmR = 5, ForearmR = 6, HandR = 7, UpperArmL = 8, ForearmL = 9, HandL = 10,
              ThighR = 11, ShinR = 12, FootR = 13, ThighL = 14, ShinL = 15, FootL = 16;

    BaseHero hero;
    Vector3 lastPos, hipsRest, rootRest;
    float speed, phase, idleT;
    Vector3 vel;                                   // smoothed ground velocity (world)

    // Planted-foot gait
    struct Foot { public bool down, ready; public Vector3 plant, lift; }
    Foot footR, footL;
    float gait;                                    // 0..1 through the step cycle
    float legLen = 1f, ankleH = 0.1f, l1R, l2R, l1L, l2L, ikW;
    float footSideR, footSideL;                    // feet's sideways offset from the hero's centre (metres)
    bool legsReady;

    // One-shot actions
    float actionT = -1f, actionDur, actionKind;   // kind: -1 attack, 0-2 ability, 3 ultimate
    float flinchT = -1f, deathBlend;
    Quaternion aimYaw = Quaternion.identity;
    float lastHP = -1f;

    [Range(0.1f, 1.5f)] public float limbScale = 1f;

    [Tooltip("Direction each arm points in the model's rest pose (filled by AutoRigger)")]
    public Vector3 armDirR = Vector3.right, armDirL = Vector3.left;

    public void Setup(Transform[] b, Transform root, bool tPose = true, float limbs = 1f, Vector3? dirR = null, Vector3? dirL = null, bool hasSkirt = false)
    {
        bones = b; modelRoot = root; modelInTPose = tPose; limbScale = limbs; skirt = hasSkirt;
        if (dirR.HasValue) armDirR = dirR.Value;
        if (dirL.HasValue) armDirL = dirL.Value;
    }

    // Natural hanging direction, a little away from the body
    static readonly Vector3 RestR = new Vector3(0.31f, -0.95f, 0f), RestL = new Vector3(-0.31f, -0.95f, 0f);

    void Awake()
    {
        // Phones default to blending 2 bones per vertex; the auto-rig (and the skirt blend) needs up to 4,
        // otherwise cloth between the legs snaps to one side and tears.
        if (QualitySettings.skinWeights != SkinWeights.FourBones) QualitySettings.skinWeights = SkinWeights.FourBones;
        hero = GetComponent<BaseHero>();
        lastPos = transform.position;
        if (bones != null && bones.Length > Hips && bones[Hips] != null) hipsRest = bones[Hips].localPosition;
        if (modelRoot != null) rootRest = modelRoot.localPosition;
    }

    /// <summary>Leg lengths and foot spacing, read once from the rest pose (scale included).</summary>
    void InitLegs()
    {
        legsReady = true;
        l1R = bones[ShinR].localPosition.magnitude; l2R = bones[FootR].localPosition.magnitude;
        l1L = bones[ShinL].localPosition.magnitude; l2L = bones[FootL].localPosition.magnitude;
        legLen = Mathf.Max(0.2f, Vector3.Distance(bones[ThighR].position, bones[FootR].position));
        ankleH = Mathf.Max(0.02f, bones[FootR].position.y - modelRoot.position.y);
        footSideR = transform.InverseTransformPoint(bones[FootR].position).x;
        footSideL = transform.InverseTransformPoint(bones[FootL].position).x;
    }

    void OnEnable()  { if (hero != null) hero.VisualAction += OnAction; }
    void OnDisable() { if (hero != null) hero.VisualAction -= OnAction; }

    void OnAction(int slot, Vector3 target)
    {
        actionKind = slot;
        actionDur = slot < 0 ? 0.35f : slot == 3 ? 0.7f : 0.45f;
        actionT = 0f;
        Vector3 to = target - transform.position; to.y = 0;
        aimYaw = to.sqrMagnitude > 0.01f
            ? Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(to.normalized)
            : Quaternion.identity;
    }

    void LateUpdate()
    {
        if (bones == null || bones.Length < 17 || modelRoot == null) return;
        float dt = Mathf.Max(1e-4f, Time.deltaTime);

        // ── Movement speed from what this client actually sees ──
        if (!legsReady) InitLegs();
        Vector3 delta = transform.position - lastPos; delta.y = 0;
        lastPos = transform.position;
        bool teleported = delta.magnitude / dt > 25f;                 // recall, respawn, blink
        Vector3 instVel = teleported ? Vector3.zero : delta / dt;
        vel = Vector3.Lerp(vel, instVel, 1f - Mathf.Exp(-dt * 10f));
        speed = vel.magnitude;
        float run = Mathf.Clamp01(speed / runSpeedForFullCycle);
        float stride = strideLegs * legLen;                            // metres per two steps
        float cycle = stride / Mathf.Max(speed, 0.5f);                 // seconds per two steps
        if (speed > 0.25f) gait += dt / cycle;
        gait -= Mathf.Floor(gait);
        phase = gait * Mathf.PI * 2f;
        if (teleported) { footR.ready = footL.ready = false; }
        idleT += dt;

        // ── HP: flinch on damage, fall on death ──
        if (hero != null)
        {
            float hp = hero.currentHP.Value;
            if (lastHP >= 0f && hp < lastHP - 0.5f && hp > 0f) flinchT = 0f;
            lastHP = hp;
            deathBlend = Mathf.MoveTowards(deathBlend, hero.IsDead ? 1f : 0f, dt * (hero.IsDead ? 2.5f : 6f));
        }

        float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
        float breathe = Mathf.Sin(idleT * 1.7f);

        // ── One-shot action curve: snap out, ease back ──
        float act = 0f;
        if (actionT >= 0f)
        {
            actionT += dt;
            float k = actionT / actionDur;
            act = k < 0.25f ? Mathf.SmoothStep(0, 1, k / 0.25f) : Mathf.SmoothStep(1, 0, (k - 0.25f) / 0.75f);
            if (k >= 1f) { actionT = -1f; act = 0f; }
        }
        float flinch = 0f;
        if (flinchT >= 0f) { flinchT += dt; flinch = Mathf.Sin(Mathf.Clamp01(flinchT / 0.22f) * Mathf.PI); if (flinchT > 0.22f) flinchT = -1f; }

        bool attack = actionKind < 0 && act > 0f;
        bool ult    = actionKind >= 3 && act > 0f;
        bool cast   = actionKind >= 0 && actionKind < 3 && act > 0f;

        // ── Torso ──
        // Which foot is forward (+1) or back (-1), from the gait: drives hip twist, chest counter-twist and arm swing
        float fwR = StepForward(gait), fwL = StepForward(gait + 0.5f);
        // Body drops as a foot lands and rises as it pushes off (twice per cycle); twist follows the legs
        // Runners bend their knees: dropping the hips a little keeps each planted foot reachable for the whole
        // stance, so feet stop dragging at the end of a step (simulated foot slide 12% -> 7%)
        Transform hipParent = bones[Hips].parent;
        float crouch = 0.08f * legLen * run * ikW / Mathf.Max(1e-4f, hipParent != null ? hipParent.lossyScale.y : 1f);
        bones[Hips].localPosition = hipsRest + Vector3.up * ((-Mathf.Cos(phase * 2f) * 0.035f - 0.015f) * run - crouch)
                                             + Vector3.forward * (attack ? 0.12f * act : 0f);
        bones[Hips].localRotation = Quaternion.Euler(0, -fwR * 8f * run, fwR * 3f * run);
        bones[Spine].localRotation = Quaternion.Euler(10f * run + (cast ? -6f * act : 0f), attack ? -22f * act * (2f - limbScale) : 0f, 0);
        bones[Chest].localRotation = Quaternion.Euler(breathe * 1.5f * (1 - run) - 12f * flinch - (ult ? 10f * act : 0f), fwR * 13f * run, -fwR * 3f * run);
        bones[Neck].localRotation  = Quaternion.Euler(-4f * run, 0, 0);
        bones[Head].localRotation  = Quaternion.Euler(breathe * 1f, attack ? 12f * act : 0f, 0);

        // ── Arms (hang from T-pose, then swing) ──
        float L = limbScale;
        // Each arm swings back while the same-side foot is forward (like people do)
        float rUp = fwR * 34f * run * L + ((attack ? -95f * act : 0f) + (cast ? -70f * act : 0f) + (ult ? -150f * act : 0f)) * L;
        float lUp = fwL * 34f * run * L + ((cast ? -70f * act : 0f) + (ult ? -150f * act : 0f) + (attack ? 20f * act : 0f)) * L;
        float idleSway = breathe * 2f * (1 - run);
        // Rotate each arm from however it was modelled (T-pose, A-pose, down) to hanging, then swing it
        float hangR = Vector3.SignedAngle(new Vector3(armDirR.x, armDirR.y, 0), RestR, Vector3.forward);
        float hangL = Vector3.SignedAngle(new Vector3(armDirL.x, armDirL.y, 0), RestL, Vector3.forward);
        float ultLift = ult ? act * 0.6f : 0f;
        bones[UpperArmR].localRotation = Quaternion.AngleAxis(rUp, Vector3.right) * Quaternion.AngleAxis((hangR - idleSway) * (1 - ultLift), Vector3.forward);
        bones[UpperArmL].localRotation = Quaternion.AngleAxis(lUp, Vector3.right) * Quaternion.AngleAxis((hangL + idleSway) * (1 - ultLift), Vector3.forward);
        float elbow = (18f + 35f * run) * L;
        Vector3 bendR = Vector3.Cross(armDirR, Vector3.forward).normalized, bendL = Vector3.Cross(armDirL, Vector3.forward).normalized;
        bones[ForearmR].localRotation = Quaternion.AngleAxis(elbow - (attack ? 15f * act : 0f), bendR);
        bones[ForearmL].localRotation = Quaternion.AngleAxis(elbow, bendL);
        bones[HandR].localRotation = Quaternion.identity;
        bones[HandL].localRotation = Quaternion.identity;

        // ── Whole body (first, so the leg IK works in this frame's pose): face the target during actions, fall over on death ──
        float aimBlend = act > 0f ? 1f : 0f;
        Quaternion yaw = Quaternion.Slerp(Quaternion.identity, aimYaw, aimBlend);
        modelRoot.localRotation = yaw * Quaternion.Euler(-85f * Smooth(deathBlend), 0, 0);
        modelRoot.localPosition = rootRest + Vector3.down * 0.15f * deathBlend;

        // ── Legs: planted feet + two-bone IK ──
        // Moving: each foot locks to the ground while it carries the body, then steps in an arc to the next spot
        // ahead. Standing, dying or casting in place: the IK fades out and the legs settle straight.
        float target = speed > 0.6f && deathBlend < 0.01f ? 1f : 0f;
        ikW = Mathf.MoveTowards(ikW, target, dt * (target > ikW ? 4f : 6f));
        Vector3 moveDir = speed > 0.05f ? vel / speed : transform.forward;
        float stance = stride * duty;                                   // ground the body covers per foot plant
        Leg(ref footR, gait,        ThighR, ShinR, FootR, l1R, l2R, footSideR, moveDir, stance, cycle);
        Leg(ref footL, gait + 0.5f, ThighL, ShinL, FootL, l1L, l2L, footSideL, moveDir, stance, cycle);
    }

    static float Smooth(float x) => x * x * (3f - 2f * x);

    /// <summary>+1 = this foot is all the way forward (just landed), -1 = all the way back (about to lift).</summary>
    float StepForward(float g)
    {
        g -= Mathf.Floor(g);
        if (g < duty) return 1f - 2f * (g / duty);
        return -1f + 2f * Smooth((g - duty) / (1f - duty));
    }

    void Leg(ref Foot f, float g, int thigh, int shin, int foot, float l1, float l2, float side, Vector3 moveDir, float stance, float cycle)
    {
        g -= Mathf.Floor(g);
        bool down = g < duty;
        Vector3 right = Vector3.Cross(Vector3.up, moveDir).normalized;
        float groundY = modelRoot.position.y;
        Vector3 hipGround = new Vector3(transform.position.x, groundY, transform.position.z) + right * side;

        // Where this foot should land next: half a stance ahead of where the hips will be at touchdown
        float tToLand = down ? 0f : (1f - g) * cycle;
        Vector3 landing = hipGround + vel * tToLand + moveDir * (stance * 0.5f);
        landing.y = groundY + ankleH;

        if (!f.ready || ikW <= 0f)
        {
            f.ready = true; f.down = down;
            f.plant = landing; f.lift = landing;
        }
        if (down && !f.down) f.plant = landing;                     // touchdown: lock it here
        if (!down && f.down) f.lift = f.plant;                      // lift-off from where it stood
        f.down = down;
        // A foot left too far behind (sharp turn, sudden stop) takes its next step early
        if (down && Vector3.Distance(f.plant, hipGround) > legLen * 1.25f) f.plant = landing;

        Vector3 tgt;
        if (down) tgt = f.plant;
        else
        {
            float u = (g - duty) / (1f - duty), e = Smooth(u);
            tgt = Vector3.Lerp(f.lift, landing, e) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * stepLift * legLen);
        }

        // Two-bone IK in the hips' frame (thigh's parent): forward = +Z, up = +Y
        Vector3 d = bones[Hips].InverseTransformVector(tgt - bones[thigh].position);
        float dz = d.z, dy = d.y;
        float dist = Mathf.Clamp(Mathf.Sqrt(dz * dz + dy * dy), 1e-4f, (l1 + l2) * 0.999f);
        float knee = Mathf.PI - Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - dist * dist) / (2f * l1 * l2), -1f, 1f));
        float a = Mathf.Atan2(dz, -dy);
        float b = Mathf.Acos(Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f));
        float thighDeg = (a + b) * Mathf.Rad2Deg, kneeDeg = knee * Mathf.Rad2Deg;
        bones[thigh].localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-thighDeg, 0, 0), ikW);   // -X swings forward
        bones[shin].localRotation  = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(kneeDeg, 0, 0), ikW);    // knee bends forward
        bones[foot].localRotation  = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(thighDeg - kneeDeg, 0, 0), ikW);   // sole stays flat
    }
}
