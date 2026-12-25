// Assets/Scripts/Map/MapEvents.cs
// We Who Remain — Dynamic Map Events
// Handles: Corporate Lockdown, Neon Blackout, Cathedral Migration
// per the Map Design Document v1.0

using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class MapEvents : NetworkBehaviour
{
    public static MapEvents Instance;

    // ── Corporate Lockdown ───────────────────────────────────────────────────

    [Header("Corporate Lockdown")]
    [Tooltip("Architecture towers destroyed needed to trigger Lockdown")]
    public int    lockdownTowerThreshold    = 2;
    public float  lockdownJungleRespawnMult = 0.5f;   // 50% faster respawn
    public float  lockdownTowerAttackBonus  = 0.20f;  // +20% attack speed

    public NetworkVariable<bool> lockdownActive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Neon Blackout ────────────────────────────────────────────────────────

    [Header("Neon Blackout")]
    public float blackoutEarliestTime  = 600f;    // 10:00
    public float blackoutLatestTime    = 1500f;   // 25:00
    public float blackoutDuration      = 60f;
    public float blackoutVisionPenalty = 0.40f;   // -40% vision for clean characters

    public NetworkVariable<bool> blackoutActive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Cathedral Migration ──────────────────────────────────────────────────

    [Header("Cathedral Migration")]
    public NetworkVariable<bool> migrationActive = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Internal ─────────────────────────────────────────────────────────────

    private int  architectureTowersDestroyed = 0;
    private bool blackoutScheduled           = false;
    private bool fullCathedralKilledOnce     = false;

    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        StartCoroutine(ScheduleNeonBlackout());
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API — called by other systems
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Call when an Architecture tower is destroyed.</summary>
    public void OnArchitectureTowerDestroyed()
    {
        if (!IsServer) return;

        architectureTowersDestroyed++;

        if (architectureTowersDestroyed >= lockdownTowerThreshold && !lockdownActive.Value)
            ActivateLockdown();

        // If Architecture re-gains ground, deactivate
        // (tracked separately — call OnArchitectureTowerRestored if needed)
    }

    /// <summary>Call when Architecture loses a tower (lockdown deactivates).</summary>
    public void OnArchitectureTowerRestored()
    {
        if (!IsServer) return;
        if (lockdownActive.Value && architectureTowersDestroyed < lockdownTowerThreshold)
            DeactivateLockdown();
    }

    /// <summary>Call when Full Cathedral is killed for the first time.</summary>
    public void OnFullCathedralKilled()
    {
        if (!IsServer || fullCathedralKilledOnce) return;
        fullCathedralKilledOnce  = true;
        migrationActive.Value    = true;
        CathedralMigrationClientRpc();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CORPORATE LOCKDOWN
    // ─────────────────────────────────────────────────────────────────────────

    private void ActivateLockdown()
    {
        lockdownActive.Value = true;
        LockdownActivatedClientRpc();
        Debug.Log("CORPORATE LOCKDOWN INITIATED. Architecture jungle respawn accelerated.");
    }

    private void DeactivateLockdown()
    {
        lockdownActive.Value = false;
        LockdownDeactivatedClientRpc();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  NEON BLACKOUT
    // ─────────────────────────────────────────────────────────────────────────

    private IEnumerator ScheduleNeonBlackout()
    {
        float gameStart = Time.time;

        // Wait until within the blackout window
        yield return new WaitUntil(() =>
            GameManager.Instance != null &&
            GameManager.Instance.gameTime.Value >= blackoutEarliestTime);

        float delay = Random.Range(0f, blackoutLatestTime - blackoutEarliestTime);
        yield return new WaitForSeconds(delay);

        // 3-minute warning to minimap
        BlackoutWarningClientRpc(180f);
        yield return new WaitForSeconds(180f);

        ActivateBlackout();
    }

    private void ActivateBlackout()
    {
        blackoutActive.Value = true;
        BlackoutStartClientRpc();
        StartCoroutine(EndBlackout());
    }

    private IEnumerator EndBlackout()
    {
        yield return new WaitForSeconds(blackoutDuration);
        blackoutActive.Value = false;
        BlackoutEndClientRpc();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT RPCS
    // ─────────────────────────────────────────────────────────────────────────

    [ClientRpc]
    private void LockdownActivatedClientRpc()
    {
        Debug.Log("⚠️  CORPORATE LOCKDOWN — Architecture jungle accelerated. Tower attack speed increased.");
        // Trigger red pulse lighting on Architecture jungle side
    }

    [ClientRpc]
    private void LockdownDeactivatedClientRpc()
    {
        Debug.Log("Lockdown lifted.");
    }

    [ClientRpc]
    private void BlackoutWarningClientRpc(float secondsUntil)
    {
        Debug.Log($"NEON BLACKOUT incoming in {secondsUntil}s. Corrupted characters will have the advantage.");
    }

    [ClientRpc]
    private void BlackoutStartClientRpc()
    {
        // Kill neon lighting on Strip half
        // Stage 2+ characters hear the low resonance hum
        CorruptionSystem localCS = NetworkManager.Singleton.LocalClient?.PlayerObject?.GetComponent<CorruptionSystem>();
        bool isCorrupted = localCS != null && (int)localCS.GetCurrentStage() >= 2;

        if (isCorrupted)
            Debug.Log("NEON BLACKOUT — You glow in the dark. They can't hide from you.");
        else
            Debug.Log("NEON BLACKOUT — The Strip goes dark. -40% vision. Get off the street.");
    }

    [ClientRpc]
    private void BlackoutEndClientRpc()
    {
        Debug.Log("The neon returns. For now.");
    }

    [ClientRpc]
    private void CathedralMigrationClientRpc()
    {
        Debug.Log("Cathedral entities migrate to the dead zones. The deep jungle is no longer safe.");
        // Trigger ambient Cathedral presence VFX and audio in deep jungle
    }
}
