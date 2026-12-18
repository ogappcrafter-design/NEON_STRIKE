using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;


// ─────────────────────────────────────────────────────────────────────────────
//  SUPPLY DROP — Periodic resource crash-land
// ─────────────────────────────────────────────────────────────────────────────

public class SupplyDrop : NetworkBehaviour
{
    [Header("Supply Drop")]
    public float healAmount     = 0.25f;  // 25% max HP
    public float neonBonus      = 80f;
    public float spawnInterval  = 120f;   // every 2 minutes

    public NetworkVariable<bool> isAvailable = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        StartCoroutine(DropCycle());
    }

    private IEnumerator DropCycle()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);
            isAvailable.Value = true;
            DropArrivedClientRpc();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsServer || !isAvailable.Value) return;

        BaseHero hero = other.GetComponent<BaseHero>();
        if (hero == null) return;

        isAvailable.Value    = false;
        float heal           = hero.maxHP.Value * healAmount;
        hero.currentHP.Value = Mathf.Min(hero.currentHP.Value + heal, hero.maxHP.Value);
        hero.GetComponent<NeonCurrency>().Real()?.AwardNeon(neonBonus);

        SupplyClaimedClientRpc(hero.OwnerClientId);
    }

    [ClientRpc] private void DropArrivedClientRpc()    { Debug.Log("Supply Drop has landed. Move."); }
    [ClientRpc] private void SupplyClaimedClientRpc(ulong claimant) { Debug.Log($"Supply Drop claimed by {claimant}."); }
}
