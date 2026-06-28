// Assets/Scripts/Audio/VoiceLineSystem.cs
// Neon Strike — VOICE LINE SYSTEM
// Per-hero voice barks with anti-spam cooldown. Attach to a hero prefab and
// assign clip banks per category in the Editor. Hero kits / events call Play().
using UnityEngine;

public class VoiceLineSystem : MonoBehaviour
{
    public enum Line { Select, Move, Attack, Ability, Death, Taunt }

    [Header("Banks")]
    public AudioClip[] select;
    public AudioClip[] move;
    public AudioClip[] attack;
    public AudioClip[] ability;
    public AudioClip[] death;
    public AudioClip[] taunt;

    [Header("Anti-spam")]
    public float minInterval = 1.2f;
    [Range(0f, 1f)] public float chance = 0.35f;

    private float lastPlayed;

    public void Play(Line line, bool force = false)
    {
        if (!force)
        {
            if (Time.time - lastPlayed < minInterval) return;
            if (Random.value > chance) return;
        }
        var bank = Bank(line);
        if (bank == null || bank.Length == 0) return;
        var clip = bank[Random.Range(0, bank.Length)];
        lastPlayed = Time.time;
        AudioManager.Instance?.PlaySFX(clip, transform.position, 1f);
    }

    private AudioClip[] Bank(Line l) => l switch
    {
        Line.Select  => select,
        Line.Move    => move,
        Line.Attack  => attack,
        Line.Ability => ability,
        Line.Death   => death,
        Line.Taunt   => taunt,
        _ => null,
    };
}
