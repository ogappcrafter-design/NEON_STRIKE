// Assets/NeonStrike/Scripts/Audio/MusicManager.cs
// We Who Remain — adaptive 3-state score (PEACEFUL / COMBAT / CATHEDRAL ACTIVE).
//
// Export your stems at the SAME tempo and key (e.g. "Fallen City Protocol": 129 BPM, E minor),
// same length, loopable. All three play in sync; only their volumes change, and only on a
// bar line, so state changes never sound like a track skip.
//
// Put this on an empty GameObject in the scene and drag the three clips in.

using UnityEngine;
using Unity.Netcode;

public class MusicManager : MonoBehaviour
{
    public enum MusicState { Peaceful, Combat, Cathedral }

    [Header("Stems (same BPM, key, length)")]
    public AudioClip peacefulStem;
    public AudioClip combatStem;
    public AudioClip cathedralStem;

    [Header("Timing")]
    public float bpm = 129f;
    public int   beatsPerBar = 4;
    [Tooltip("Seconds for a crossfade once it starts on the bar")]
    public float fadeTime = 1.2f;

    [Header("Mix")]
    [Range(0, 1)] public float masterVolume = 0.7f;

    [Header("Combat detection")]
    public float combatRadius = 12f;
    public float combatHoldSeconds = 6f;

    private AudioSource peaceful, combat, cathedral;
    private MusicState current = MusicState.Peaceful, pending = MusicState.Peaceful;
    private double startDsp;
    private double nextBarDsp;
    private float  lastCombatTime = -999f;
    private float  lastHp = -1f;

    void Start()
    {
        peaceful  = MakeSource(peacefulStem);
        combat    = MakeSource(combatStem);
        cathedral = MakeSource(cathedralStem);
        startDsp  = AudioSettings.dspTime + 0.2;
        foreach (var s in new[] { peaceful, combat, cathedral }) if (s.clip != null) s.PlayScheduled(startDsp);
        nextBarDsp = startDsp;
        SetTargetVolumes(true);
    }

    AudioSource MakeSource(AudioClip clip)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip; s.loop = true; s.playOnAwake = false; s.volume = 0f; s.spatialBlend = 0f;
        return s;
    }

    void Update()
    {
        pending = DecideState();

        double barLength = 60.0 / bpm * beatsPerBar;
        double now = AudioSettings.dspTime;
        while (nextBarDsp <= now) nextBarDsp += barLength;

        // Change state only when we cross a bar line
        if (pending != current && now + Time.deltaTime >= nextBarDsp - 0.02)
            current = pending;

        SetTargetVolumes(false);
    }

    MusicState DecideState()
    {
        var cath = FindObjectOfType<CathedralSignalObjective>();
        if (cath != null && cath.isAlive.Value && cath.isFullCathedral.Value) return MusicState.Cathedral;

        var nm = NetworkManager.Singleton;
        var me = nm != null && nm.LocalClient != null && nm.LocalClient.PlayerObject != null
            ? nm.LocalClient.PlayerObject.GetComponent<BaseHero>() : null;
        if (me == null) return MusicState.Peaceful;

        if (lastHp >= 0f && me.currentHP.Value < lastHp - 0.5f) lastCombatTime = Time.time;
        lastHp = me.currentHP.Value;
        if (Targeting.FindTarget(me.transform.position, combatRadius, me.Team, me, TargetKind.Hero) != null) lastCombatTime = Time.time;

        return Time.time - lastCombatTime < combatHoldSeconds ? MusicState.Combat : MusicState.Peaceful;
    }

    void SetTargetVolumes(bool instant)
    {
        float k = instant ? 1f : Mathf.Clamp01(Time.deltaTime / Mathf.Max(0.05f, fadeTime));
        Fade(peaceful,  current == MusicState.Peaceful,  k);
        Fade(combat,    current == MusicState.Combat,    k);
        Fade(cathedral, current == MusicState.Cathedral, k);
    }

    void Fade(AudioSource s, bool on, float k)
    {
        if (s == null) return;
        s.volume = Mathf.Lerp(s.volume, on ? masterVolume : 0f, k);
    }

    /// <summary>Force a state (cutscenes, victory screen).</summary>
    public void ForceState(MusicState state) { pending = current = state; }
}
