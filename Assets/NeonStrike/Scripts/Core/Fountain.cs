// Assets/NeonStrike/Scripts/Core/Fountain.cs
// We Who Remain — each team's fountain, where its heroes spawn and respawn.
//
// Like League: stand on your own fountain and you heal fast (full HP and MP in about 8 seconds).
// Enemies who walk onto it get shredded, so diving the spawn is never worth it.
// Server only; HP/MP are NetworkVariables, so everyone sees the result.

using Unity.Netcode;
using UnityEngine;

public class Fountain : MonoBehaviour
{
    public NeonTeam team;
    [Tooltip("Metres from the centre (the pad is 8 x 8 m)")]
    public float radius = 6.5f;
    [Tooltip("Share of max HP and MP restored per second to allies")]
    public float restorePerSecond = 0.12f;
    [Tooltip("True damage per second to enemy heroes standing on it")]
    public float enemyDamagePerSecond = 1200f;

    const float Tick = 0.25f;
    float timer;

    void Update()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer) return;
        timer += Time.deltaTime;
        if (timer < Tick) return;
        timer -= Tick;

        foreach (var h in BaseHero.All)
        {
            if (h == null || !h.IsSpawned || h.IsDead) continue;
            Vector3 d = h.transform.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > radius * radius) continue;

            if (h.Team == team)
            {
                if (h.currentHP.Value < h.maxHP.Value) h.Heal(h.maxHP.Value * restorePerSecond * Tick);
                if (h.currentMP.Value < h.maxMP.Value) h.RestoreMana(h.maxMP.Value * restorePerSecond * Tick);
            }
            else if (h.Team != NeonTeam.None)
            {
                h.ApplyDamage(enemyDamagePerSecond * Tick, null, DamageType.True);
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = team == NeonTeam.Architecture ? Color.cyan : Color.magenta;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
