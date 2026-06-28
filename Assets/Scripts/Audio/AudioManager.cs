// Assets/Scripts/Audio/AudioManager.cs
// Neon Strike — AUDIO MANAGER
// Singleton SFX/music bus. Pools one-shot AudioSources for positional SFX and
// crossfades music between match phases. Volume buses are simple multipliers
// the settings menu can drive.
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Buses (0-1)")]
    [Range(0, 1)] public float masterVolume = 1f;
    [Range(0, 1)] public float sfxVolume = 1f;
    [Range(0, 1)] public float musicVolume = 0.7f;

    [Header("Music")]
    public AudioSource musicSourceA;
    public AudioSource musicSourceB;
    public float crossfadeTime = 2f;

    [Header("SFX pool")]
    public int poolSize = 16;
    private readonly List<AudioSource> sfxPool = new();
    private int poolCursor;
    private bool usingA = true;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        for (int i = 0; i < poolSize; i++)
        {
            var go = new GameObject($"sfx_{i}");
            go.transform.SetParent(transform);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f;
            sfxPool.Add(src);
        }
    }

    public void PlaySFX(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        var src = sfxPool[poolCursor]; poolCursor = (poolCursor + 1) % sfxPool.Count;
        src.transform.position = position;
        src.clip = clip; src.volume = volume * sfxVolume * masterVolume; src.pitch = pitch;
        src.spatialBlend = 1f; src.Play();
    }

    public void PlayUI(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        var src = sfxPool[poolCursor]; poolCursor = (poolCursor + 1) % sfxPool.Count;
        src.spatialBlend = 0f; src.clip = clip;
        src.volume = volume * sfxVolume * masterVolume; src.pitch = 1f; src.Play();
    }

    public void PlayMusic(AudioClip track)
    {
        if (track == null) return;
        var from = usingA ? musicSourceA : musicSourceB;
        var to   = usingA ? musicSourceB : musicSourceA;
        usingA = !usingA;
        StartCoroutine(Crossfade(from, to, track));
    }

    private IEnumerator Crossfade(AudioSource from, AudioSource to, AudioClip track)
    {
        if (to == null) yield break;
        to.clip = track; to.volume = 0f; to.loop = true; to.Play();
        float t = 0f, target = musicVolume * masterVolume;
        while (t < crossfadeTime)
        {
            t += Time.unscaledDeltaTime;
            float k = t / crossfadeTime;
            to.volume = Mathf.Lerp(0f, target, k);
            if (from != null) from.volume = Mathf.Lerp(target, 0f, k);
            yield return null;
        }
        if (from != null) from.Stop();
    }
}
