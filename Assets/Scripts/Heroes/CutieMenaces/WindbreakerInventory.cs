// Assets/Scripts/Heroes/CutieMenaces/WindbreakerInventory.cs
// Neon Strike — WINDBREAKER INVENTORY
// Pockets-only component.
//
// Her Windbreaker is a secondary item slot unique to her kit.
// Every time she moves through brush or enters stealth, STICKY FINGERS
// attempts to lift a consumable from the nearest enemy (18s cooldown).
// Stolen items sit in the Windbreaker until used or detonated with BunBun.
//
// ITEM EFFECTS when detonated with Windbreaker Bomb (R):
//   Health item    — BunBun heals all nearby allies 150 HP on explosion
//   Speed item     — BunBun zone grants allies 30% move speed for 3s
//   Damage item    — BunBun deals +100 bonus damage on direct hit
//   Mana item      — BunBun refunds 80 mana to all allies in range
//   Unknown item   — Random effect (one of the above, chosen at detonation)
//
// The enemy receives a notification that something was stolen.
// They don't know what. Neither does Pockets, sometimes.
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;
public enum WindbreakerItemType
{
    None,
    Health,
    Speed,
    Damage,
    Mana,
    Unknown
}
[System.Serializable]
public class StolenItem
{
    public WindbreakerItemType type;
    public string              displayName;
    public ulong               stolenFromClientId;
}
[RequireComponent(typeof(PocketsHero))]
public class WindbreakerInventory : NetworkBehaviour
{
    // ──  Max stolen items held at once ─────────────────────────────────────────
    public const int MAX_SLOTS = 3;
    // ──  Networked slot count — HUD reads this ─────────────────────────────────
    public NetworkVariable<int> stolenItemCount = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // ──  Private ───────────────────────────────────────────────────────────────
    private List<StolenItem> inventory = new List<StolenItem>();
    private PocketsHero      pockets;
    // ──  Sticky Fingers cooldown ───────────────────────────────────────────────
    private float stickyCooldown;
    public  const float STICKY_CD = 18f;
    // ─────────────────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────────────────
    public override void OnNetworkSpawn() => pockets = GetComponent<PocketsHero>();
    void Update()
    {
        if (!IsServer) return;
        if (stickyCooldown > 0) stickyCooldown -= Time.deltaTime;
    }
    // ─────────────────────────────────────────────────────────────────────────
    //  STICKY FINGERS — called when Pockets enters stealth or brush
    // ─────────────────────────────────────────────────────────────────────────
    public void TryStealItem()
    {
        if (!IsServer) return;
        if (stickyCooldown > 0) return;
        if (inventory.Count >= MAX_SLOTS) return;
        // Find nearest enemy within 400 range
        Collider[] hits = Physics.OverlapSphere(transform.position, 4f);
        foreach (var col in hits)
        {
            BaseHero enemy = col.GetComponent<BaseHero>();
            if (enemy == null || !pockets.IsEnemy(enemy)) continue;
            stickyCooldown = STICKY_CD;
            // Determine what type of item they "have" based on their build
            // In full implementation: query enemy PlayerInventory.cs
            // For now: infer from their stats
            WindbreakerItemType stolen = InferItemType(enemy);
            inventory.Add(new StolenItem
            {
                type               = stolen,
                displayName        = GetDisplayName(stolen),
                stolenFromClientId = enemy.OwnerClientId
            });
            stolenItemCount.Value = inventory.Count;
            // Notify the victim — they know something was taken, not what
            ItemStolenClientRpc(enemy.OwnerClientId);
            StealVFXClientRpc(enemy.GetComponent<NetworkObject>().NetworkObjectId);
            break;
        }
    }
    private WindbreakerItemType InferItemType(BaseHero enemy)
    {
        // Infer most likely item type from enemy stats/role
        if (enemy.currentHP.Value < enemy.maxHP.Value * 0.40f)
            return WindbreakerItemType.Health;      // They want a heal item
        if (enemy.currentMP.Value < enemy.maxMP.Value * 0.30f)
            return WindbreakerItemType.Mana;        // Low mana — likely has a mana pot
        if (enemy.buffManager != null &&
            enemy.buffManager.GetMoveSpeedMultiplier() > 1.05f)
            return WindbreakerItemType.Speed;       // They have a speed item
        if (enemy.buffManager != null &&
            enemy.buffManager.GetDamageMultiplier() > 1.10f)
            return WindbreakerItemType.Damage;      // Damage item
        return WindbreakerItemType.Unknown;
    }
    private string GetDisplayName(WindbreakerItemType type) => type switch
    {
        WindbreakerItemType.Health  => "Strip Medkit",
        WindbreakerItemType.Speed   => "Sprint Stim",
        WindbreakerItemType.Damage  => "Fracture Shard",
        WindbreakerItemType.Mana    => "Signal Vial",
        _                           => "Unknown Item"
    };
    // ─────────────────────────────────────────────────────────────────────────
    //  DETONATE — called by Windbreaker Bomb (R)
    //  Returns list of bonus effects to apply at explosion site
    // ─────────────────────────────────────────────────────────────────────────
    public List<WindbreakerItemType> ConsumeAllForDetonation()
    {
        if (!IsServer) return new List<WindbreakerItemType>();
        var effects = new List<WindbreakerItemType>();
        foreach (var item in inventory)
        {
            var effect = item.type == WindbreakerItemType.Unknown
                ? (WindbreakerItemType)Random.Range(1, 5)
                : item.type;
            effects.Add(effect);
        }
        inventory.Clear();
        stolenItemCount.Value = 0;
        return effects;
    }
    public bool HasItems() => inventory.Count > 0;
    // ─────────────────────────────────────────────────────────────────────────
    //  CLIENT VFX
    // ─────────────────────────────────────────────────────────────────────────
    [ClientRpc]
    private void ItemStolenClientRpc(ulong victimClientId)
    {
        // Only notify the victim
        if (NetworkManager.Singleton.LocalClientId != victimClientId) return;
        HUDManager hud = FindObjectOfType<HUDManager>();
        hud?.ShowSystemMessage("Something was taken from you.");
        // They don't know what. That's the point.
    }
    [ClientRpc]
    private void StealVFXClientRpc(ulong targetNetId)
    {
        // Glowing fingertip particle effect on Pockets
        // Small item sparkle trails toward her Windbreaker
    }
}
