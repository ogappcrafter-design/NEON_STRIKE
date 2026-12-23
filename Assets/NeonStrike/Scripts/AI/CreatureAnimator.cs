using System.Linq;
using UnityEngine;

/// <summary>
/// Plays a jungle creature's animation clips (Idle, Attack, Hit, Death, Spawn, Roar) with smooth crossfades.
/// One-shots return to Idle by themselves; Death holds its last pose.
///
/// Dec 20: legacy Animation (the same player Nana's rig uses), no longer Mecanim. Through the Generic avatar the
/// whole skeleton could play tipped 90° onto its tail (Kayla's spider, rhino and rat), and in the CI playtest the
/// Mecanim pose never moved at all, so nothing could check it. Legacy clips write the bones exactly as authored,
/// and the playtest can measure them.
/// </summary>
[RequireComponent(typeof(Animation))]
public class CreatureAnimator : MonoBehaviour
{
    public enum Clip { Idle, Attack, Hit, Death, Spawn, Roar, Walk, Grab }   // Walk and Grab: heavy bosses only (GROAN)

    [Tooltip("Order: Idle, Attack, Hit, Death, Spawn, Roar, Walk, Grab (legacy clips; empty slots are fine)")]
    public AnimationClip[] clips = new AnimationClip[8];
    [Tooltip("Seconds between flinches. Big bosses shrug most hits off")]
    public float flinchGap = 0.6f;
    public float fade = 0.15f;
    [Tooltip("Attack clips longer than this play faster so the creature isn't stuck mid-attack between hits")]
    public float maxAttackSeconds = 0.85f;

    // The skeleton's rest pose, taken the first time the creature wakes up. Put back whenever the creature is
    // hidden or shown again, so a creature never comes back frozen in its death pose.
    Transform[] bones;
    Vector3[] restPos; Quaternion[] restRot; Vector3[] restScale;
    Transform body;
    Quaternion restBodyInModel;   // the body bone's turn relative to the creature itself, at rest

    Animation anim;
    string[] names;
    int current = -1;
    float lastHit;
    bool ready;

    void Awake()
    {
        bones = GetComponentsInChildren<Transform>(true).Where(t => t != transform).ToArray();
        restPos = new Vector3[bones.Length]; restRot = new Quaternion[bones.Length]; restScale = new Vector3[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        { restPos[i] = bones[i].localPosition; restRot[i] = bones[i].localRotation; restScale[i] = bones[i].localScale; }
        body = bones.FirstOrDefault(t => t.name == "Body") ?? bones.FirstOrDefault(t => t.name == "Hips") ??
               bones.FirstOrDefault(t => t.name == "Pelvis");
        if (body != null) restBodyInModel = Quaternion.Inverse(transform.rotation) * body.rotation;
        RestShapeRatio = ShapeRatio();

        anim = GetComponent<Animation>();
        anim.playAutomatically = false;
        anim.animatePhysics = false;
        anim.cullingType = AnimationCullingType.AlwaysAnimate;   // six creatures; never freeze half-way off screen
        names = new string[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;
            names[i] = ((Clip)i).ToString();
            if (anim.GetClip(names[i]) == null) anim.AddClip(clips[i], names[i]);
            var st = anim[names[i]];
            if (st == null) continue;
            bool loop = clips[i].wrapMode == WrapMode.Loop || i == (int)Clip.Idle || i == (int)Clip.Walk;
            st.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            st.layer = 0;
        }
    }

    void RestorePose()
    {
        if (bones == null) return;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null) { bones[i].localPosition = restPos[i]; bones[i].localRotation = restRot[i]; bones[i].localScale = restScale[i]; }
    }

    /// <summary>How far the main body is turned from its rest pose, relative to the creature itself, in degrees
    /// (CI posture check). A turn anywhere above the body bone (armature, Root) counts too.</summary>
    public float BodyTilt()
    {
        if (body == null) return 0f;
        Quaternion now = Quaternion.Inverse(transform.rotation) * body.rotation;
        return Quaternion.Angle(restBodyInModel, now);
    }
    public string CurrentClip => current >= 0 ? ((Clip)current).ToString() : "none";

    void OnEnable()
    {
        if (anim == null) return;
        anim.Stop();
        RestorePose();
        ready = true;
        current = -1;
        Play(Clip.Idle, 0f);
    }

    void OnDisable()
    {
        ready = false;
        if (anim != null) anim.Stop();
        RestorePose();
    }

    public void Play(Clip c, float fadeTime = -1f)
    {
        if (!ready) return;
        int i = (int)c;
        if (i >= clips.Length || clips[i] == null || names[i] == null || anim[names[i]] == null)
        { if (c != Clip.Idle) Play(Clip.Idle, fadeTime); return; }
        if (c == Clip.Hit)
        {
            // Don't interrupt an attack, death or spawn with a flinch; throttle spam
            if (current == (int)Clip.Death || current == (int)Clip.Attack || current == (int)Clip.Spawn || current == (int)Clip.Grab ||
                current == (int)Clip.Walk || Time.time - lastHit < flinchGap) return;
            lastHit = Time.time;
        }
        if (current == (int)Clip.Death && c != Clip.Spawn) return;   // dead stays dead until respawn

        if (current < 0 || (c == Clip.Spawn && current == (int)Clip.Death)) fadeTime = 0f;   // no blending out of nothing or out of death
        var st = anim[names[i]];
        st.time = 0f;
        st.speed = c == Clip.Attack && st.length > maxAttackSeconds ? st.length / maxAttackSeconds : 1f;
        float f = fadeTime >= 0f ? fadeTime : fade;
        if (f <= 0f) { anim.Stop(); anim.Play(names[i]); }
        else anim.CrossFade(names[i], f);
        current = i;
    }

    public bool IsPlaying(Clip c) => current == (int)c;

    void Update()
    {
        if (!ready || current < 0) return;
        var st = anim[names[current]];
        if (st == null || st.wrapMode == WrapMode.Loop) return;
        if (st.time >= st.length)
        {
            if (current == (int)Clip.Death) return;   // ClampForever holds the last frame
            Play(Clip.Idle, 0.25f);
        }
    }

    // ── CI: the drawn shape ──────────────────────────────────────────────────
    SkinnedMeshRenderer[] skins;
    Mesh baked;
    readonly System.Collections.Generic.List<Vector3> bakedVerts = new System.Collections.Generic.List<Vector3>();

    /// <summary>Height over length of the creature as it is drawn right now (skinned vertices, in the creature's
    /// own space). Taken at rest in Awake, a standing spider is ~0.4; one tipped up onto its tail is ~1 or more.
    /// This reads the skin, so it sees a tip wherever it comes from (bones, armature, import).</summary>
    public float ShapeRatio()
    {
        if (skins == null) skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (skins.Length == 0) return 0f;
        if (baked == null) baked = new Mesh();
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (var smr in skins)
        {
            if (smr == null || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;
            smr.BakeMesh(baked, true);
            baked.GetVertices(bakedVerts);
            Transform st = smr.transform;
            for (int i = 0; i < bakedVerts.Count; i += 3)   // every 3rd vertex is plenty for a box
            {
                Vector3 p = transform.InverseTransformPoint(st.position + st.rotation * bakedVerts[i]);
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
        }
        if (min.x > max.x) return 0f;
        Vector3 e = max - min;
        return e.y / Mathf.Max(0.001f, Mathf.Max(e.x, e.z));
    }
    public float RestShapeRatio { get; private set; }
}
