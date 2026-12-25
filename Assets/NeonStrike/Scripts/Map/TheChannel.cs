// Assets/Scripts/Map/TheChannel.cs
// We Who Remain — The Channel
// The river between jungles is not water — it is liquid STRIKE.
// Clean characters take 30 dmg/sec and are slowed 20%.
// Stage 1+ characters are immune and move at full speed.
// During Strike Surge (every 7 min): 60 dmg/sec, channel expands.

using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public class TheChannel : NetworkBehaviour
{
    [Header("Damage Settings")]
    public float baseDamagePerSecond   = 30f;
    public float surgeDamagePerSecond  = 60f;
    public float cleanSlowAmount       = 0.20f;   // 20% slow for non-corrupted heroes
    [Tooltip("During a surge the river floods this many metres further out on each bank")]
    public float surgeFloodPerSide     = 1.5f;
    private float baseWidth = -1f;

    [Header("Surge Settings — set by GameManager")]
    public NetworkVariable<bool> isSurging = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // Track heroes currently in the channel
    private HashSet<BaseHero> heroesInChannel = new HashSet<BaseHero>();
    private readonly Dictionary<BaseHero, float> lastSplash = new Dictionary<BaseHero, float>();
    private float damageTimer;

    // ─────────────────────────────────────────────────────────────────────────
    //  TRIGGER DETECTION
    // ─────────────────────────────────────────────────────────────────────────

    void OnTriggerEnter(Collider other)
    {
        if (!IsServer) return;

        BaseHero hero = other.GetComponent<BaseHero>();
        if (hero == null) return;

        heroesInChannel.Add(hero);
        hero.GetComponent<CorruptionSystem>().Real()?.EnterChannel();

        // Splash, at most once every 1.5 s per champion so walking the bank doesn't spam it
        if (!lastSplash.TryGetValue(hero, out float last) || Time.time - last > 1.5f)
        {
            lastSplash[hero] = Time.time;
            SplashClientRpc(hero.transform.position);
        }

        // Apply slow to clean characters
        CorruptionSystem cs = hero.GetComponent<CorruptionSystem>();
        if (cs != null && !cs.GetCurrentStageData().immuneToChannel)
        {
            ApplyChannelSlowClientRpc(hero.OwnerClientId);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!IsServer) return;

        BaseHero hero = other.GetComponent<BaseHero>();
        if (hero == null) return;

        heroesInChannel.Remove(hero);
        hero.GetComponent<CorruptionSystem>().Real()?.ExitChannel();

        RemoveChannelSlowClientRpc(hero.OwnerClientId);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  DAMAGE TICK
    // ─────────────────────────────────────────────────────────────────────────

    void Update()
    {
        if (!IsServer) return;

        damageTimer += Time.deltaTime;
        if (damageTimer < 1f) return;
        damageTimer = 0f;

        float dmg = isSurging.Value ? surgeDamagePerSecond : baseDamagePerSecond;

        foreach (BaseHero hero in heroesInChannel)
        {
            if (hero == null) continue;

            CorruptionSystem cs = hero.GetComponent<CorruptionSystem>();
            if (cs != null && cs.GetCurrentStageData().immuneToChannel) continue;

            hero.ApplyDamage(dmg);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  SURGE
    // ─────────────────────────────────────────────────────────────────────────

    public void ActivateSurge(float duration = 45f)
    {
        if (!IsServer) return;
        isSurging.Value = true;
        SetFlooded(true);

        // Propagate surge flag to all CorruptionSystems currently in channel
        foreach (BaseHero hero in heroesInChannel)
        {
            CorruptionSystem cs = hero?.GetComponent<CorruptionSystem>();
            if (cs != null) cs.channelSurging = true;
        }

        SurgeVisualClientRpc(true);
        StartCoroutine(EndSurge(duration));
    }

    /// <summary>The banks flood while it surges: the damage zone grows wider, then shrinks back.</summary>
    void SetFlooded(bool flooded)
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        if (baseWidth < 0f) baseWidth = box.size.x;
        var size = box.size;
        size.x = baseWidth + (flooded ? surgeFloodPerSide * 2f : 0f);
        box.size = size;
    }

    private IEnumerator EndSurge(float duration)
    {
        yield return new WaitForSeconds(duration);
        isSurging.Value = false;
        SetFlooded(false);
        foreach (BaseHero hero in heroesInChannel)
        {
            CorruptionSystem cs = hero?.GetComponent<CorruptionSystem>();
            if (cs != null) cs.channelSurging = false;
        }
        SurgeVisualClientRpc(false);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT RPCS
    // ─────────────────────────────────────────────────────────────────────────

    [ClientRpc]
    private void ApplyChannelSlowClientRpc(ulong clientId)
    {
        if (NetworkManager.Singleton.LocalClientId != clientId) return;
        // Hook into movement system to apply -20% speed
        Debug.Log("Channel slow applied — STRIKE burns. Get out.");
    }

    [ClientRpc]
    private void SplashClientRpc(Vector3 position)
    {
        Sfx.At("channel_splash", position, isSurging.Value ? 0.6f : 0.45f, Random.Range(0.92f, 1.08f));
    }

    [ClientRpc]
    private void RemoveChannelSlowClientRpc(ulong clientId)
    {
        if (NetworkManager.Singleton.LocalClientId != clientId) return;
        Debug.Log("Channel slow removed.");
    }

    [ClientRpc]
    private void SurgeVisualClientRpc(bool surging)
    {
        // Trigger channel glow intensification, neon spill VFX
        Debug.Log(surging ? "STRIKE SURGE — The Channel overflows." : "Surge ended.");
    }
}
