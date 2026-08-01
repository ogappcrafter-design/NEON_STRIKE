// Assets/Scripts/Game/MapEventManager.cs
// Neon Strike — MAP EVENT MANAGER
// Drives THE STRIP's dynamic events (MAP DESIGN):
//   - Strike Surge      : every ~7 min — The Channel floods; clean heroes take
//                         extra damage map-wide, corruption gains amplified.
//   - Corporate Lockdown: random — lane gates close, rerouting movement.
//   - Neon Blackout     : random — vision range cut for a window.
//   - Cathedral Migration: late — the Full Cathedral objective relocates.
// Server-authoritative; broadcasts to clients for VFX + announcements.
//
// ── THE STRIKE SURGE (the mid-match live event) ──────────────────────────────
// This is the match's recurring pressure valve and the reason the corruption
// ladder matters. When The Channel floods:
//
//   • Every STAGE-0 ("clean") hero takes liquid-STRIKE damage map-wide — there
//     is nowhere to stand. The river's rule stops being local and becomes the
//     weather. Stage 1+ heroes are immune (the Gift), exactly as at the river.
//   • Corruption gains are amplified for everyone, so the surge is also the
//     best window to climb a stage. Clean heroes are pushed toward taking the
//     Gift precisely when staying clean hurts most.
//
// The surge is TELEGRAPHED (surgeWarningTime) and publishes a live countdown,
// so teams can plan objectives around it and clean heroes can decide whether to
// bank a stage before it lands. An unannounced map-wide damage event would just
// read as the game cheating.
using UnityEngine;
using Unity.Netcode;
using System.Collections;

public enum MapEventType { StrikeSurge, CorporateLockdown, NeonBlackout, CathedralMigration }

public class MapEventManager : NetworkBehaviour
{
    public static MapEventManager Instance { get; private set; }

    [Header("Cadence")]
    public float strikeSurgeInterval = 420f;   // 7 minutes
    public float strikeSurgeDuration = 25f;
    [Tooltip("Seconds of warning before a surge lands.")]
    public float surgeWarningTime = 20f;
    public float minorEventInterval = 180f;     // a minor event roughly every 3 min
    public float minorEventDuration = 20f;

    [Header("Strike Surge — flood")]
    [Tooltip("True damage per second to Stage-0 heroes anywhere on the map.")]
    public float surgeFloodDPS = 22f;
    [Tooltip("Corruption per second granted to Stage-1+ heroes riding the surge.")]
    public float surgeCorruptionPerSecond = 4f;
    [Tooltip("Multiplier applied to ALL corruption gains while a surge runs.")]
    public float surgeCorruptionMultiplier = 2f;

    // ── Networked state (clients render announcements, timers, screen FX) ────
    public NetworkVariable<int> activeEvent = new NetworkVariable<int>(
        -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Seconds until the next Strike Surge (HUD countdown). 0 while one runs.</summary>
    public NetworkVariable<float> nextSurgeIn = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Seconds left in the running surge (0 when none).</summary>
    public NetworkVariable<float> surgeTimeRemaining = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private bool loopRunning;
    private float floodAccum;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    public void BeginEventLoop()
    {
        if (!IsServer || loopRunning) return;
        loopRunning = true;
        StartCoroutine(SurgeLoop());
        StartCoroutine(MinorLoop());
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  STRIKE SURGE
    // ─────────────────────────────────────────────────────────────────────────
    private IEnumerator SurgeLoop()
    {
        while (InMatch())
        {
            // Count down to the next surge so the HUD can show a real timer.
            float t = strikeSurgeInterval;
            bool warned = false;
            while (t > 0f && InMatch())
            {
                t -= Time.deltaTime;
                nextSurgeIn.Value = Mathf.Max(0f, t);
                if (!warned && t <= surgeWarningTime)
                {
                    warned = true;
                    SurgeWarningClientRpc(Mathf.CeilToInt(Mathf.Max(0f, t)));
                }
                yield return null;
            }
            if (!InMatch()) yield break;

            nextSurgeIn.Value = 0f;
            yield return RunEvent(MapEventType.StrikeSurge, strikeSurgeDuration);
        }
    }

    /// <summary>True while a Strike Surge is flooding the map.</summary>
    public bool IsStrikeSurgeActive() => activeEvent.Value == (int)MapEventType.StrikeSurge;

    /// <summary>
    /// Global multiplier on corruption gains. Read by CorruptionSystem so every
    /// source (kills, objectives, Channel time) is amplified from one place.
    /// </summary>
    public float CorruptionGainMultiplier
        => IsStrikeSurgeActive() ? Mathf.Max(1f, surgeCorruptionMultiplier) : 1f;

    /// <summary>
    /// The flood. Runs only while a surge is active: clean heroes take liquid
    /// STRIKE damage wherever they stand; corrupted heroes metabolize it.
    /// Ticked once per second so a surge is punishing but survivable, rather
    /// than a per-frame shredder.
    /// </summary>
    private void TickFlood()
    {
        if (!IsStrikeSurgeActive()) return;

        floodAccum += Time.deltaTime;
        if (floodAccum < 1f) return;
        float seconds = floodAccum;
        floodAccum = 0f;

        var heroes = TeamManager.Instance?.AllHeroes();
        if (heroes == null) return;

        foreach (var h in heroes)
        {
            if (h == null || !h.IsAlive) continue;
            var corruption = h.GetComponent<CorruptionSystem>();
            bool immune = corruption != null && corruption.IsImmuneToChannel();

            if (immune)
            {
                // Stage 1+ ride the surge — this is the window to climb.
                corruption.AddCorruption(surgeCorruptionPerSecond * seconds);
            }
            else
            {
                // True damage: liquid STRIKE ignores armour, same as the river.
                h.TakeDamageServerRpc(surgeFloodDPS * seconds, DamageType.True);
            }
        }
    }

    void Update()
    {
        if (!IsServer) return;
        TickFlood();
        if (IsStrikeSurgeActive())
            surgeTimeRemaining.Value = Mathf.Max(0f, surgeTimeRemaining.Value - Time.deltaTime);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  MINOR EVENTS
    // ─────────────────────────────────────────────────────────────────────────
    private IEnumerator MinorLoop()
    {
        while (InMatch())
        {
            yield return new WaitForSeconds(minorEventInterval);
            if (!InMatch()) yield break;
            // Never stack a minor event on the surge — the surge is the moment
            // the match is meant to be reading.
            if (IsStrikeSurgeActive()) continue;
            var pick = (MapEventType)Random.Range(1, 4); // Lockdown / Blackout / Migration
            yield return RunEvent(pick, minorEventDuration);
        }
    }

    private IEnumerator RunEvent(MapEventType type, float duration)
    {
        activeEvent.Value = (int)type;
        if (type == MapEventType.StrikeSurge) surgeTimeRemaining.Value = duration;
        EventClientRpc((int)type, true);
        OnEventBegin(type);

        yield return new WaitForSeconds(duration);

        OnEventEnd(type);
        EventClientRpc((int)type, false);
        activeEvent.Value = -1;
        surgeTimeRemaining.Value = 0f;
        floodAccum = 0f;
    }

    private void OnEventBegin(MapEventType type)
    {
        switch (type)
        {
            case MapEventType.StrikeSurge:
                // The flood is driven by TickFlood() and the corruption boost is
                // read globally via CorruptionGainMultiplier, so nothing is stamped
                // onto individual heroes — late joiners and respawners are covered
                // automatically, and no buff can leak past the surge.
                break;

            case MapEventType.CathedralMigration:
                ObjectiveManager.Instance?.RelocateFullCathedral();
                break;

            // Lockdown (lane gates) and Blackout (vision) are geometry/vision
            // toggles read from activeEvent by their owners — VisionManager dims
            // on Blackout, lane gates poll IsLockdownActive().
        }
    }

    private void OnEventEnd(MapEventType type) { /* symmetric cleanup hook */ }

    // ── Public queries for map / vision listeners ───────────────────────────
    public bool IsBlackoutActive() => activeEvent.Value == (int)MapEventType.NeonBlackout;
    public bool IsLockdownActive() => activeEvent.Value == (int)MapEventType.CorporateLockdown;

    private static bool InMatch()
        => GameManager.Instance != null && GameManager.Instance.State == GameState.InGame;

    [ClientRpc] private void EventClientRpc(int type, bool started) { /* announcement + screen FX */ }
    [ClientRpc] private void SurgeWarningClientRpc(int secondsOut) { /* "THE CHANNEL IS RISING" banner */ }
}
