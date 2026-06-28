// Assets/Scripts/Heroes/Babies/PrenatalStrikeSystem.cs
// Neon Strike — PRENATAL STRIKE SYSTEM
// Static-only component. Per tech architecture spec.
//
// Static's prenatal STRIKE exposure means corruption never behaved
// normally in his body. It grew up with him. It responds to him.
//
// This system:
//   - Applies 15% mana cost reduction to ALL of Static's abilities
//   - Applies 20% bonus to ALL of Static's healing effects
//   - Tracks whether Sunday is within 800 range (SundayConnection)
//   - Fires SundayConnectionChanged event when proximity changes
//   - StaticHero subscribes to SundayConnectionChanged for R heal doubling
//
// Integrates with SundayHero.RegisterStaticConnection() on match start.
using UnityEngine;
using Unity.Netcode;
using System;
[RequireComponent(typeof(StaticHero))]
public class PrenatalStrikeSystem : NetworkBehaviour
{
    // ──  Constants ─────────────────────────────────────────────────────────────
    public const float MANA_COST_REDUCTION = 0.15f;   // 15% less mana
    public const float HEAL_BONUS          = 0.20f;   // 20% stronger heals
    public const float SUNDAY_RANGE        = 8f;       // 800 units →  8 world units
    // ──  Sunday Connection ─────────────────────────────────────────────────────
    public NetworkVariable<bool> sundayNearby = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // ──  Events ────────────────────────────────────────────────────────────────
    public event Action<bool> OnSundayConnectionChanged;
    // ──  Private ───────────────────────────────────────────────────────────────
    private StaticHero   staticHero;
    private SundayHero   sunday;
    private float        checkTimer;
    private const float  CHECK_INTERVAL = 1f;
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn()
    {
        staticHero = GetComponent<StaticHero>();
        if (!IsServer) return;
        // Find Sunday on same team at match start
        StartCoroutine(FindSundayOnTeam());
    }
    private System.Collections.IEnumerator FindSundayOnTeam()
    {
        // Wait a frame for all heroes to spawn
        yield return new WaitForSeconds(1f);
        var allHeroes = FindObjectsOfType<SundayHero>();
        foreach (var s in allHeroes)
        {
            if (s.teamId.Value == staticHero.teamId.Value)
            {
                sunday = s;
                // Tell Sunday about Static — activates her STATIC CONNECTION passive
                sunday.RegisterStaticConnection(staticHero.OwnerClientId);
                SundayFoundClientRpc();
                break;
            }
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  PROXIMITY CHECK
    // ─────────────────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsServer || sunday == null) return;
        checkTimer += Time.deltaTime;
        if (checkTimer < CHECK_INTERVAL) return;
        checkTimer = 0f;
        float dist      = Vector3.Distance(transform.position, sunday.transform.position);
        bool  isNearby  = dist <= SUNDAY_RANGE;
        if (isNearby != sundayNearby.Value)
        {
            sundayNearby.Value = isNearby;
            OnSundayConnectionChanged?.Invoke(isNearby);
            SundayProximityChangedClientRpc(isNearby);
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  PUBLIC API — StaticHero calls these
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Apply prenatal mana reduction to a cost before spending.
    /// Call this instead of spending mana directly.
    /// </summary>
    public float ApplyManaCostReduction(float baseCost)
        => baseCost * (1f - MANA_COST_REDUCTION);
    /// <summary>
    /// Apply prenatal heal bonus to a heal value.
    /// Called in every heal Static produces.
    /// </summary>
    public float ApplyHealBonus(float baseHeal)
        => baseHeal * (1f + HEAL_BONUS);
    /// <summary>Is Sunday on this team and close enough to activate R heal doubling?</summary>
    public bool IsSundayNearby() => sundayNearby.Value;
    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT VFX / NOTIFICATIONS
    // ─────────────────────────────────────────────────────────────────────────
    [ClientRpc]
    private void SundayFoundClientRpc()
    {
        // Subtle HUD notification to Static's local player only:
        // A small icon appears near his portrait — she's here.
        // He doesn't know she knows. She doesn't know he knows.
        // The system does. It always did.
        if (NetworkManager.Singleton.LocalClientId != staticHero.OwnerClientId) return;
        HUDManager hud = FindObjectOfType<HUDManager>();
        hud?.ShowSystemMessage("Sunday is on your team.");
    }
    [ClientRpc]
    private void SundayProximityChangedClientRpc(bool nearby)
    {
        // HUD stage indicator subtly brightens when Sunday is nearby
        // Visual: the small exposure bar below Static's ability bar pulses once
    }
}
