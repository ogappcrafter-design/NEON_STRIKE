// Assets/Scripts/Vision/VisionManager.cs
// Neon Strike — VISION MANAGER
// Server-authoritative fog-of-war / minimap visibility. A target is visible to
// an observing team if any of that team's vision sources (heroes, wards,
// objectives, towers) has line-of-distance to it — modified by special hero
// rules and the Neon Blackout map event.
//
// Special rules (TECH ARCHITECTURE):
//   - NON       : never appears on the enemy minimap, regardless of vision.
//   - Echo Null : suppresses enemy ward vision in a radius (handled via flag).
//   - Hollow    : invisible while stationary.
//   - Oracle    : sees a short window into enemy future positions (ghosts).
//   - Whisper   : reveals enemies it damages for a short duration.
// Hero kits raise these by adding marker buffs ("Vision_Untracked", etc.) or by
// the hero type; this manager reads them when resolving visibility.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class VisionManager : NetworkBehaviour
{
    public static VisionManager Instance { get; private set; }

    [Header("Vision")]
    public float baseHeroVisionRadius = 16f;
    public float wardVisionRadius = 18f;
    public float blackoutVisionMultiplier = 0.5f;

    private readonly List<WardSystem> wards = new List<WardSystem>();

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

    public void RegisterWard(WardSystem w)   { if (!wards.Contains(w)) wards.Add(w); }
    public void UnregisterWard(WardSystem w) => wards.Remove(w);

    /// <summary>Is `target` visible to `observingTeam` right now?</summary>
    public bool IsVisible(BaseHero target, NeonTeam observingTeam)
    {
        if (target == null) return false;
        if (target.Team == observingTeam) return true;             // always see allies

        // NON is never tracked on the enemy minimap.
        if (target.buffManager != null && target.buffManager.HasBuff("Non_Unseen")) return false;

        // Hollow: invisible while stationary.
        if (target.buffManager != null && target.buffManager.HasBuff("Hollow_Stationary")) return false;

        // Whisper-style forced reveal overrides fog.
        if (target.buffManager != null && target.buffManager.HasBuff("Revealed")) return true;

        float visionMult = (MapEventManager.Instance != null && MapEventManager.Instance.IsBlackoutActive())
            ? blackoutVisionMultiplier : 1f;

        // Any allied hero with line-of-distance?
        var observers = TeamManager.Instance?.GetHeroes(observingTeam);
        if (observers != null)
            foreach (var o in observers)
            {
                if (o == null || !o.IsAlive) continue;
                if (Vector3.Distance(o.transform.position, target.transform.position) <= baseHeroVisionRadius * visionMult)
                    return true;
            }

        // Any allied ward?
        foreach (var w in wards)
            if (w != null && w.team == observingTeam &&
                Vector3.Distance(w.transform.position, target.transform.position) <= wardVisionRadius * visionMult)
                return true;

        return false;
    }

    /// <summary>Should `target` show on `observingTeam`'s minimap? NON never does.</summary>
    public bool ShowsOnMinimap(BaseHero target, NeonTeam observingTeam)
    {
        if (target != null && target.buffManager != null && target.buffManager.HasBuff("Non_Unseen")
            && target.Team != observingTeam)
            return false;
        return IsVisible(target, observingTeam);
    }
}
