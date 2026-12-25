// Assets/Scripts/Core/RespawnSystem.cs
// We Who Remain — Respawn System
// Heroes respawn at their team fountain after a timer that scales with game time.
// Surge mechanic reduces respawn timers for the losing team.

using UnityEngine;
using Unity.Netcode;
using System.Collections;

[RequireComponent(typeof(BaseHero))]
public class RespawnSystem : NetworkBehaviour
{
    public NetworkVariable<bool> isDead = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> respawnTimer = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Header("Respawn Settings")]
    [Tooltip("Base respawn time in seconds")]
    public float baseRespawnTime    = 8f;

    [Tooltip("Additional seconds per game-minute elapsed")]
    public float respawnScalePerMin = 2.5f;

    [Tooltip("Max respawn time cap")]
    public float maxRespawnTime     = 60f;

    [Tooltip("Surge reduction on respawn timer (multiplier, e.g. 0.75 = 25% faster)")]
    public float surgeRespawnMult   = 0.75f;

    private BaseHero    hero;
    private NeonCurrency neonCurrency;

    public override void OnNetworkSpawn()
    {
        hero         = GetComponent<BaseHero>();
        neonCurrency = GetComponent<NeonCurrency>();
    }

    /// <summary>Trigger death and start the respawn countdown. Called by BaseHero.Die()</summary>
    public void TriggerDeath()
    {
        if (!IsServer || isDead.Value) return;
        isDead.Value = true;

        float timer = CalculateRespawnTime();
        StartCoroutine(RespawnCountdown(timer));

        DisableHeroClientRpc();
    }

    private float CalculateRespawnTime()
    {
        float gameMinutes = (GameManager.Instance != null ? GameManager.Instance.gameTime.Value : Time.time) / 60f;
        float timer       = baseRespawnTime + (gameMinutes * respawnScalePerMin);
        timer             = Mathf.Min(timer, maxRespawnTime);

        // Surge bonus for losing team
        if (neonCurrency != null && neonCurrency.isSurging)
            timer *= surgeRespawnMult;

        return timer;
    }

    private IEnumerator RespawnCountdown(float duration)
    {
        respawnTimer.Value = duration;

        while (respawnTimer.Value > 0f)
        {
            yield return new WaitForSeconds(1f);
            respawnTimer.Value -= 1f;
        }

        Respawn();
    }

    private void Respawn()
    {
        if (!IsServer) return;

        isDead.Value = false;
        hero.OnRespawned();

        // Back to the team fountain (server-authoritative teleport; NetworkTransform syncs it)
        Transform spawn = TeamManager.Instance != null ? TeamManager.Instance.GetSpawnPoint(hero.Team) : null;
        if (spawn != null) hero.TeleportTo(spawn.position);

        EnableHeroClientRpc();
    }

    // What death hid, so respawn shows exactly that again. Turning every renderer back on also woke the
    // hidden placeholder capsule, and the hero stayed a yellow pod for the rest of the match.
    private readonly System.Collections.Generic.List<Renderer> hiddenRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Collider> hiddenColliders = new System.Collections.Generic.List<Collider>();

    [ClientRpc]
    private void DisableHeroClientRpc()
    {
        // Hide model, disable input
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r.enabled) { r.enabled = false; if (!hiddenRenderers.Contains(r)) hiddenRenderers.Add(r); }

        // Colliders off so dead heroes can't be targeted or block lanes
        foreach (var c in GetComponentsInChildren<Collider>())
            if (!(c is CharacterController) && c.enabled) { c.enabled = false; if (!hiddenColliders.Contains(c)) hiddenColliders.Add(c); }
    }

    [ClientRpc]
    private void EnableHeroClientRpc()
    {
        foreach (var r in hiddenRenderers) if (r != null) r.enabled = true;
        foreach (var c in hiddenColliders) if (c != null) c.enabled = true;
        hiddenRenderers.Clear();
        hiddenColliders.Clear();
    }
}
