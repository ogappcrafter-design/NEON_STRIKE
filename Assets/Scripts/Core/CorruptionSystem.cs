// Assets/Scripts/Core/CorruptionSystem.cs
// Neon Strike — STRIKE CORRUPTION SYSTEM
// Per-hero tracker for the 5-stage STRIKE corruption mechanic.
//
// Stage is BOTH a lore property (where a hero starts) AND a live gameplay axis:
// heroes earn corruption points through performance and climb stages mid-match,
// unlocking stronger ability behaviour (see per-hero "Stage N+" branches).
//
// Stages:
//   0 — Clean        (no corruption; The Channel river damages these heroes)
//   1 — Gift         (immune to liquid STRIKE; minor power)
//   2 — Hunger
//   3 — Unmaking
//   4 — Architecture
//   5 — Cathedral    (peak; full corruption identity)
using UnityEngine;
using Unity.Netcode;

public class CorruptionSystem : NetworkBehaviour
{
    public const int MAX_STAGE = 5;

    [Header("Starting Stage (lore — set per hero)")]
    [Range(0, 5)] public int startingStage = 0;

    /// <summary>Current STRIKE stage. Read by other heroes' kits (e.g. Nana's Q).</summary>
    public NetworkVariable<int> currentStage = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Progress toward the next stage (0-100).</summary>
    public NetworkVariable<float> corruptionPoints = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Tooltip("Corruption points required to advance one stage.")]
    public float pointsPerStage = 100f;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
            currentStage.Value = Mathf.Clamp(startingStage, 0, MAX_STAGE);
    }

    /// <summary>Award corruption (kills, objectives, time-in-Channel). May advance a stage.</summary>
    public void AddCorruption(float amount)
    {
        if (!IsServer || currentStage.Value >= MAX_STAGE || amount <= 0f) return;
        // A Strike Surge amplifies EVERY corruption source. Applied here, at the
        // single choke point, so kills/objectives/Channel-time all scale together
        // and no caller can forget it.
        amount *= MapEventManager.Instance != null
            ? MapEventManager.Instance.CorruptionGainMultiplier : 1f;
        corruptionPoints.Value += amount;
        while (corruptionPoints.Value >= pointsPerStage && currentStage.Value < MAX_STAGE)
        {
            corruptionPoints.Value -= pointsPerStage;
            currentStage.Value++;
            OnStageChangedClientRpc(currentStage.Value);
        }
    }

    /// <summary>Stage-1+ heroes are immune to liquid-STRIKE (The Channel) damage.</summary>
    public bool IsImmuneToChannel() => currentStage.Value >= 1;

    [ClientRpc]
    private void OnStageChangedClientRpc(int newStage)
    {
        // Hook: corruption-stage visual upgrade (neon intensifies, silhouette shifts).
    }
}
