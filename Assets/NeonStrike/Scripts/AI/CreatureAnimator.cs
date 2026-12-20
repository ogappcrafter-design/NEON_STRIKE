using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Plays a jungle creature's animation clips (Idle, Attack, Hit, Death, Spawn, Roar)
/// with smooth crossfades, without needing an Animator Controller asset.
/// One-shots return to Idle by themselves; Death holds its last pose.
/// </summary>
[RequireComponent(typeof(Animator))]
public class CreatureAnimator : MonoBehaviour
{
    public enum Clip { Idle, Attack, Hit, Death, Spawn, Roar }

    [Tooltip("Order: Idle, Attack, Hit, Death, Spawn, Roar")]
    public AnimationClip[] clips = new AnimationClip[6];
    public float fade = 0.15f;
    [Tooltip("Attack clips longer than this play faster so the creature isn't stuck mid-attack between hits")]
    public float maxAttackSeconds = 0.85f;

    // The skeleton's rest pose, taken the first time the creature wakes up. Put back whenever the creature is
    // hidden or shown again, so the Animator never re-binds while the bones are frozen in the death pose.
    // Spider and Rat die flipped on their backs (180°); re-binding there made any blend lean halfway toward
    // it, which is the "standing up on its back legs / sitting on its butt" look.
    Transform[] bones;
    Vector3[] restPos; Quaternion[] restRot; Vector3[] restScale;
    Transform body;
    Quaternion restBodyInModel;   // the body bone's turn relative to the creature itself, at rest

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] players;
    int current = -1, previous = -1;
    float fadeT = 1f, lastHit;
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

    void RestorePose()
    {
        if (bones == null) return;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null) { bones[i].localPosition = restPos[i]; bones[i].localRotation = restRot[i]; bones[i].localScale = restScale[i]; }
    }

    /// <summary>How far the main body is tipped from standing, in degrees (CI posture check). Measured against the
    /// creature itself, not the body bone's parent, so a turn anywhere above it (armature, Root) counts too:
    /// that's what tipped the spider and rhino onto their tails while the body bone alone looked fine.</summary>
    public float BodyTilt()
    {
        if (body == null) return 0f;
        Quaternion now = Quaternion.Inverse(transform.rotation) * body.rotation;
        return Quaternion.Angle(restBodyInModel, now);   // the whole turn: pitch, roll or yaw (bone axes vary per rig)
    }
    public string CurrentClip => current >= 0 ? ((Clip)current).ToString() : "none";

    void OnEnable()
    {
        var animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        RestorePose();
        animator.Rebind();          // defaults = the rest pose, whatever the bones were doing before
        graph = PlayableGraph.Create("Creature_" + name);
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer = AnimationMixerPlayable.Create(graph, clips.Length);
        players = new AnimationClipPlayable[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;
            players[i] = AnimationClipPlayable.Create(graph, clips[i]);
            players[i].SetApplyFootIK(false);
            graph.Connect(players[i], 0, mixer, i);
            mixer.SetInputWeight(i, 0f);
        }
        var output = AnimationPlayableOutput.Create(graph, "Anim", animator);
        output.SetSourcePlayable(mixer);
        graph.Play();
        ready = true;
        current = -1;
        Play(Clip.Idle, 0f);
    }

    void OnDisable()
    {
        ready = false;
        if (graph.IsValid()) graph.Destroy();
        RestorePose();
    }

    public void Play(Clip c, float fadeTime = -1f)
    {
        if (!ready) return;
        int i = (int)c;
        if (i >= clips.Length || clips[i] == null) { if (c != Clip.Idle) Play(Clip.Idle, fadeTime); return; }
        if (c == Clip.Hit)
        {
            // Don't interrupt an attack, death or spawn with a flinch; throttle spam
            if (current == (int)Clip.Death || current == (int)Clip.Attack || current == (int)Clip.Spawn || Time.time - lastHit < 0.6f) return;
            lastHit = Time.time;
        }
        if (current == (int)Clip.Death && c != Clip.Spawn) return;   // dead stays dead until respawn

        previous = current == i ? -1 : current;
        if (previous < 0) fadeTime = 0f;   // restarting the same clip: no fade, or it would blend with the default pose
        current = i;
        players[i].SetTime(0);
        float speed = c == Clip.Attack && clips[i].length > maxAttackSeconds ? clips[i].length / maxAttackSeconds : 1f;
        players[i].SetSpeed(speed);
        players[i].Play();
        fadeT = 0f;
        fade = fadeTime >= 0f ? fadeTime : 0.15f;
        if (fade <= 0f) { for (int k = 0; k < clips.Length; k++) mixer.SetInputWeight(k, k == i ? 1f : 0f); fadeT = 1f; }
    }

    public bool IsPlaying(Clip c) => current == (int)c;

    void Update()
    {
        if (!ready || current < 0) return;

        if (fadeT < 1f)
        {
            fadeT = Mathf.Min(1f, fadeT + Time.deltaTime / Mathf.Max(0.01f, fade));
            for (int k = 0; k < clips.Length; k++)
                mixer.SetInputWeight(k, k == current ? fadeT : k == previous ? 1f - fadeT : 0f);
        }

        var clip = clips[current];
        if (clip == null || clip.isLooping) return;
        double t = players[current].GetTime();
        if (t >= clip.length)
        {
            if (current == (int)Clip.Death) { players[current].SetTime(clip.length); players[current].Pause(); return; }
            Play(Clip.Idle, 0.25f);
        }
    }
}
