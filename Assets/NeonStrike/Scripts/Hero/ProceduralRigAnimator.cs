// Assets/NeonStrike/Scripts/Hero/ProceduralRigAnimator.cs
// ─────────────────────────────────────────────────────────────────────────────
//  Animates an AutoRigger skeleton entirely in code: idle breathing, a run
//  cycle that matches real movement speed, basic-attack swings, ability casts,
//  ultimates, hit flinches and a death fall. Runs on every client from things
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
    public float strideLength = 1.6f;     // metres per full step cycle
    public float runSpeedForFullCycle = 5f;
    public float armHang = 72f;           // degrees down from the T-pose
    [Tooltip("False when the model was made with arms already hanging down")]
    public bool modelInTPose = true;

    const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4,
              UpperArmR = 5, ForearmR = 6, HandR = 7, UpperArmL = 8, ForearmL = 9, HandL = 10,
              ThighR = 11, ShinR = 12, FootR = 13, ThighL = 14, ShinL = 15, FootL = 16;

    BaseHero hero;
    Vector3 lastPos, hipsRest, rootRest;
    float speed, phase, idleT;

    // One-shot actions
    float actionT = -1f, actionDur, actionKind;   // kind: -1 attack, 0-2 ability, 3 ultimate
    float flinchT = -1f, deathBlend;
    Quaternion aimYaw = Quaternion.identity;
    float lastHP = -1f;

    [Range(0.1f, 1.5f)] public float limbScale = 1f;

    [Tooltip("Direction each arm points in the model's rest pose (filled by AutoRigger)")]
    public Vector3 armDirR = Vector3.right, armDirL = Vector3.left;

    public void Setup(Transform[] b, Transform root, bool tPose = true, float limbs = 1f, Vector3? dirR = null, Vector3? dirL = null)
    {
        bones = b; modelRoot = root; modelInTPose = tPose; limbScale = limbs;
        if (dirR.HasValue) armDirR = dirR.Value;
        if (dirL.HasValue) armDirL = dirL.Value;
    }

    // Natural hanging direction, a little away from the body
    static readonly Vector3 RestR = new Vector3(0.31f, -0.95f, 0f), RestL = new Vector3(-0.31f, -0.95f, 0f);

    void Awake()
    {
        hero = GetComponent<BaseHero>();
        lastPos = transform.position;
        if (bones != null && bones.Length > Hips && bones[Hips] != null) hipsRest = bones[Hips].localPosition;
        if (modelRoot != null) rootRest = modelRoot.localPosition;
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
        Vector3 delta = transform.position - lastPos; delta.y = 0;
        lastPos = transform.position;
        float instSpeed = delta.magnitude / dt;
        if (instSpeed > 25f) instSpeed = 0f;   // teleports/respawns
        speed = Mathf.Lerp(speed, instSpeed, 1f - Mathf.Exp(-dt * 10f));
        float run = Mathf.Clamp01(speed / runSpeedForFullCycle);
        phase += (speed / strideLength) * Mathf.PI * 2f * dt;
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
        // Step bob + side-to-side sway read from the top-down camera even when a robe hides the legs
        bones[Hips].localPosition = hipsRest + Vector3.up * (Mathf.Abs(c) * 0.10f * run - 0.04f * run)
                                             + Vector3.forward * (attack ? 0.12f * act : 0f);
        bones[Hips].localRotation = Quaternion.Euler(0, s * 8f * run, -s * 5f * run);
        bones[Spine].localRotation = Quaternion.Euler(9f * run + (cast ? -6f * act : 0f), attack ? -22f * act * (2f - limbScale) : 0f, 0);
        bones[Chest].localRotation = Quaternion.Euler(breathe * 1.5f * (1 - run) - 12f * flinch - (ult ? 10f * act : 0f), -s * 12f * run, s * 4f * run);
        bones[Neck].localRotation  = Quaternion.Euler(-4f * run, 0, 0);
        bones[Head].localRotation  = Quaternion.Euler(breathe * 1f, attack ? 12f * act : 0f, 0);

        // ── Arms (hang from T-pose, then swing) ──
        float L = limbScale;
        float armSwing = s * 32f * run * L;
        float rUp = armSwing + ((attack ? -95f * act : 0f) + (cast ? -70f * act : 0f) + (ult ? -150f * act : 0f)) * L;
        float lUp = -armSwing + ((cast ? -70f * act : 0f) + (ult ? -150f * act : 0f) + (attack ? 20f * act : 0f)) * L;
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

        // ── Legs ──
        float legSwing = 34f * run * L;
        bones[ThighR].localRotation = Quaternion.Euler(-s * legSwing, 0, 0);
        bones[ThighL].localRotation = Quaternion.Euler( s * legSwing, 0, 0);
        bones[ShinR].localRotation  = Quaternion.Euler((0.5f + 0.5f * Mathf.Sin(phase - 1.3f)) * 55f * run * L, 0, 0);
        bones[ShinL].localRotation  = Quaternion.Euler((0.5f + 0.5f * Mathf.Sin(phase + Mathf.PI - 1.3f)) * 55f * run * L, 0, 0);
        bones[FootR].localRotation  = Quaternion.Euler(-s * 10f * run, 0, 0);
        bones[FootL].localRotation  = Quaternion.Euler( s * 10f * run, 0, 0);

        // ── Whole body: face the target during actions, fall over on death ──
        float aimBlend = act > 0f ? 1f : 0f;
        Quaternion yaw = Quaternion.Slerp(Quaternion.identity, aimYaw, aimBlend);
        modelRoot.localRotation = yaw * Quaternion.Euler(-85f * Smooth(deathBlend), 0, 0);
        modelRoot.localPosition = rootRest + Vector3.down * 0.15f * deathBlend;
    }

    static float Smooth(float x) => x * x * (3f - 2f * x);
}
