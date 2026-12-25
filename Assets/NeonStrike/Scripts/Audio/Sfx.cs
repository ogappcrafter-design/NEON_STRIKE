// Assets/NeonStrike/Scripts/Audio/Sfx.cs
// We Who Remain — one-shot sound effects.
//
// Clips live in Resources/Audio/Sfx/<name>.ogg and are found by file name, so adding a sound is
// just dropping a file in that folder with the name from the sound sheet. A name with no file yet
// is skipped without an error: heroes play whatever sounds exist so far. Extra takes of one sound go
// beside it as <name>_v2, <name>_v3… and play in random turns.
//
//   Sfx.At("gen_explosion", position);      // in the world: louder the closer it is to the camera
//   Sfx.UI("level_up");                     // flat, for the local player only

using System.Collections.Generic;
using UnityEngine;

public static class Sfx
{
    /// <summary>Master volume for every sound effect (0..1). Music is separate.</summary>
    public static float Volume = 1f;

    const string Folder = "Audio/Sfx/";
    const int    Voices = 24;          // most sounds that can ring at once
    const float  MinGap = 0.05f;       // the same clip can't restart faster than this (stops stacking)

    static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
    static readonly Dictionary<string, int> lastTake = new Dictionary<string, int>();
    static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    static AudioSource[] pool;
    static int next;

    /// <summary>The clip for a sound name, or null if that file isn't in the game yet. Extra takes of the same
    /// sound ("gen_hurt_m_v2", "_v3"…) are picked at random, never the same take twice in a row, so grunts
    /// and hits don't repeat robotically.</summary>
    public static AudioClip Clip(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        AudioClip[] takes;
        if (!clips.TryGetValue(name, out takes))
        {
            var found = new List<AudioClip>();
            var first = Resources.Load<AudioClip>(Folder + name);
            if (first != null)
            {
                found.Add(first);
                for (int v = 2; v <= 8; v++)
                {
                    var more = Resources.Load<AudioClip>(Folder + name + "_v" + v);
                    if (more == null) break;
                    found.Add(more);
                }
            }
            takes = found.Count > 0 ? found.ToArray() : null;
            clips[name] = takes;                   // remember misses too, so we only look once
        }
        if (takes == null) return null;
        if (takes.Length == 1) return takes[0];
        int last;
        lastTake.TryGetValue(name, out last);
        int pick = Random.Range(0, takes.Length - 1);
        if (pick >= last) pick++;                  // any take but the one we just played
        lastTake[name] = pick;
        return takes[pick];
    }

    /// <summary>True if the game has a file for this sound name (doesn't pick a take).</summary>
    public static bool Has(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (!clips.ContainsKey(name)) Clip(name);
        return clips[name] != null;
    }

    /// <summary>Plays a sound at a spot in the world.</summary>
    public static void At(string name, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        Play(name, position, true, volume, pitch);
    }

    /// <summary>Plays the first of several names ("tower_destroyed|gen_explosion") whose file exists.
    /// Lets a specific sound take over from a shared one the moment its file is added.</summary>
    public static void AtFirst(string options, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        if (string.IsNullOrEmpty(options)) return;
        foreach (string name in options.Split('|'))
            if (Has(name)) { At(name, position, volume, pitch); return; }
    }

    /// <summary>Plays a sound with no position (menus, your own level-up).</summary>
    public static void UI(string name, float volume = 1f, float pitch = 1f)
    {
        Play(name, Vector3.zero, false, volume, pitch);
    }

    static void Play(string name, Vector3 position, bool inWorld, float volume, float pitch)
    {
        if (Volume <= 0f || volume <= 0f) return;
        AudioClip clip = Clip(name);
        if (clip == null) return;

        float now = Time.unscaledTime, last;
        if (lastPlayed.TryGetValue(name, out last) && now - last < MinGap) return;
        lastPlayed[name] = now;

        AudioSource s = NextVoice();
        s.transform.position = position;
        s.spatialBlend = inWorld ? 1f : 0f;
        s.pitch  = pitch;
        s.volume = Mathf.Clamp01(volume * Volume);
        s.clip   = clip;
        s.Play();
    }

    static AudioSource NextVoice()
    {
        if (pool == null || pool[0] == null) BuildPool();
        // Prefer a voice that's free; if all are busy, take the oldest one
        for (int i = 0; i < Voices; i++)
        {
            AudioSource s = pool[(next + i) % Voices];
            if (!s.isPlaying) { next = (next + i + 1) % Voices; return s; }
        }
        AudioSource oldest = pool[next];
        next = (next + 1) % Voices;
        return oldest;
    }

    static void BuildPool()
    {
        var root = new GameObject("Sfx Voices");
        Object.DontDestroyOnLoad(root);
        pool = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            var go = new GameObject("Voice " + i);
            go.transform.SetParent(root.transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake  = false;
            s.dopplerLevel = 0f;
            s.spread       = 60f;                          // soften hard left/right panning
            s.rolloffMode  = AudioRolloffMode.Linear;
            // The camera sits about 19 m from your hero, so 20 m is "right here" and
            // a fight half a map away (about 55 m) is silent.
            s.minDistance  = 20f;
            s.maxDistance  = 55f;
            pool[i] = s;
        }
        next = 0;
    }
}
