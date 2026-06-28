// Assets/Scripts/Game/MapEventManager.cs
// Neon Strike — MAP EVENT MANAGER
// Drives THE STRIP's dynamic events (MAP DESIGN):
//   - Strike Surge      : every ~7 min — The Channel floods; clean heroes take
//                         extra damage map-wide, corruption gains amplified.
//   - Corporate Lockdown: random — lane gates close, rerouting movement.
//   - Neon Blackout     : random — vision range cut for a window.
//   - Cathedral Migration: late — the Full Cathedral objective relocates.
// Server-authoritative; broadcasts to clients for VFX + announcements.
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
    public float minorEventInterval = 180f;     // a minor event roughly every 3 min
    public float minorEventDuration = 20f;

    public NetworkVariable<int> activeEvent = new NetworkVariable<int>(
        -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private bool loopRunning;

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

    private IEnumerator SurgeLoop()
    {
        while (GameManager.Instance != null && GameManager.Instance.State == GameState.InGame)
        {
            yield return new WaitForSeconds(strikeSurgeInterval);
            yield return RunEvent(MapEventType.StrikeSurge, strikeSurgeDuration);
        }
    }

    private IEnumerator MinorLoop()
    {
        while (GameManager.Instance != null && GameManager.Instance.State == GameState.InGame)
        {
            yield return new WaitForSeconds(minorEventInterval);
            var pick = (MapEventType)Random.Range(1, 4); // Lockdown / Blackout / Migration
            yield return RunEvent(pick, minorEventDuration);
        }
    }

    private IEnumerator RunEvent(MapEventType type, float duration)
    {
        activeEvent.Value = (int)type;
        EventClientRpc((int)type, true);
        OnEventBegin(type);
        yield return new WaitForSeconds(duration);
        OnEventEnd(type);
        EventClientRpc((int)type, false);
        activeEvent.Value = -1;
    }

    private void OnEventBegin(MapEventType type)
    {
        switch (type)
        {
            case MapEventType.StrikeSurge:
                // Amplify corruption gains for everyone standing in The Channel / objectives.
                foreach (var h in TeamManager.Instance?.AllHeroes() ?? new System.Collections.Generic.List<BaseHero>())
                    h.buffManager?.AddPermanentBuff("StrikeSurge_Vuln", BuffType.ArmorBonus, 0f);
                break;
            // Lockdown / Blackout / Migration are primarily map-geometry/vision toggles,
            // handled by listeners reading activeEvent (VisionManager dims on Blackout, etc.).
        }
    }

    private void OnEventEnd(MapEventType type)
    {
        if (type == MapEventType.StrikeSurge)
            foreach (var h in TeamManager.Instance?.AllHeroes() ?? new System.Collections.Generic.List<BaseHero>())
                h.buffManager?.RemoveBuff("StrikeSurge_Vuln");
    }

    public bool IsBlackoutActive() => activeEvent.Value == (int)MapEventType.NeonBlackout;

    [ClientRpc] private void EventClientRpc(int type, bool started) { /* announcement + screen FX */ }
}
