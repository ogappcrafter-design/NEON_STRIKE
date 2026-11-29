// Assets/Scripts/Shop/ShopManager.cs
// Neon Strike — Shop Manager
// Handles purchase validation, inventory management, item application.
// Two shops per team: ACQUISITION (Architecture) / THE MARKET (Strip).
// Functionally identical. Aesthetically different. Both feel like back-alley deals.
// Players access shop when inside their base fountain zone OR via shop button
// (button opens shop anywhere but only allows purchase inside base — design choice).
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

[RequireComponent(typeof(NetworkObject))]
public class ShopManager : NetworkBehaviour
{
public static ShopManager Instance { get; private set; }
[Header("Shop Identity")]
public NeonTeam owningTeam;
[Tooltip("ACQUISITION for Architecture, THE MARKET for Strip")]
public string shopName = "THE MARKET";
// ── Player inventory tracking ─────────────────────────────────────────────
// 6 item slots per player
private const int MAX_ITEM_SLOTS = 6;
private Dictionary<ulong, List<string>> playerInventories
= new Dictionary<ulong, List<string>>();
// Undo window: 5s after purchase
private Dictionary<ulong, (string itemId, float purchaseTime)> lastPurchase
= new Dictionary<ulong, (string, float)>();
// ─────────────────────────────────────────────────────────────────────────
// LIFECYCLE
// ─────────────────────────────────────────────────────────────────────────
public override void OnNetworkSpawn()
{
if (Instance == null) Instance = this;
}
// ─────────────────────────────────────────────────────────────────────────
// PURCHASE
// ─────────────────────────────────────────────────────────────────────────
[ServerRpc(RequireOwnership = false)]
public void PurchaseItemServerRpc(string itemId, ServerRpcParams rpc = default)
{
ulong clientId = rpc.Receive.SenderClientId;
if (!IsServer) return;
// Validate item exists
ItemDefinition item = ItemDatabase.Instance?.GetItem(itemId);
if (item == null)
{

PurchaseFailedClientRpc("Item not found.", clientId);
return;
}
// Validate team
BaseHero hero = GetHeroForClient(clientId);
if (hero == null) return;
// Check if hero is near their base (or item shop accessible anywhere)
// For now: allow purchase anywhere for mobile accessibility
// Production: add proximity check to base fountain
// Check Neon currency
NeonCurrency nc = hero.GetComponent<NeonCurrency>();
if (nc == null || nc.neon.Value < item.cost)
{
PurchaseFailedClientRpc("Not enough Neon.", clientId);
return;
}
// Check inventory space
if (!playerInventories.ContainsKey(clientId))
playerInventories[clientId] = new List<string>();
if (playerInventories[clientId].Count >= MAX_ITEM_SLOTS)
{
PurchaseFailedClientRpc("Inventory full.", clientId);
return;
}
// Check jungle-only restriction
if (item.jungleOnly && !HasJungleItem(clientId))
{
PurchaseFailedClientRpc("Requires Jungle Item.", clientId);
return;
}
// Deduct Neon
nc.SpendNeon(item.cost);
// Add to inventory
playerInventories[clientId].Add(itemId);
// Apply stats to hero
ApplyItemStats(hero, item);
// Record for undo window
lastPurchase[clientId] = (itemId, Time.time);
// Add corruption if applicable
if (item.corruptionOnPurchase > 0f)
hero.GetComponent<CorruptionSystem>()?.AddCorruptionDebt(item.corruptionOnPurchase);
PurchaseSuccessClientRpc(itemId, nc.neon.Value, clientId);
}
// ─────────────────────────────────────────────────────────────────────────
// SELL
// ─────────────────────────────────────────────────────────────────────────

[ServerRpc(RequireOwnership = false)]
public void SellItemServerRpc(string itemId, ServerRpcParams rpc = default)
{
ulong clientId = rpc.Receive.SenderClientId;
if (!IsServer) return;
if (!playerInventories.ContainsKey(clientId)) return;
if (!playerInventories[clientId].Contains(itemId)) return;
ItemDefinition item = ItemDatabase.Instance?.GetItem(itemId);
if (item == null) return;
playerInventories[clientId].Remove(itemId);
BaseHero hero = GetHeroForClient(clientId);
if (hero != null)
{
RemoveItemStats(hero, item);
hero.GetComponent<NeonCurrency>()?.AwardNeon(item.sellValue);
}
SellSuccessClientRpc(itemId, clientId);
}
// ─────────────────────────────────────────────────────────────────────────
// UNDO LAST PURCHASE (5s window)
// ─────────────────────────────────────────────────────────────────────────
[ServerRpc(RequireOwnership = false)]
public void UndoLastPurchaseServerRpc(ServerRpcParams rpc = default)
{
ulong clientId = rpc.Receive.SenderClientId;
if (!IsServer) return;
if (!lastPurchase.ContainsKey(clientId)) return;
var (itemId, purchaseTime) = lastPurchase[clientId];
if (Time.time - purchaseTime > 5f)
{
UndoFailedClientRpc("Undo window expired.", clientId);
return;
}
// Remove and refund
if (playerInventories.ContainsKey(clientId))
playerInventories[clientId].Remove(itemId);
ItemDefinition item = ItemDatabase.Instance?.GetItem(itemId);
BaseHero hero = GetHeroForClient(clientId);
if (item != null && hero != null)
{
RemoveItemStats(hero, item);
hero.GetComponent<NeonCurrency>()?.AwardNeon(item.cost); // full refund on undo
}
lastPurchase.Remove(clientId);
UndoSuccessClientRpc(itemId, clientId);
}

// ─────────────────────────────────────────────────────────────────────────
// STAT APPLICATION
// ─────────────────────────────────────────────────────────────────────────
private void ApplyItemStats(BaseHero hero, ItemDefinition item)
{
if (item.stats == null) return;
var s = item.stats;
if (s.maxHP > 0) hero.maxHP.Value += s.maxHP;
if (s.maxMP > 0) hero.maxMP.Value += s.maxMP;
if (s.attackDamage > 0) hero.baseAttackDamage+= s.attackDamage;
if (s.abilityPower > 0) hero.bonusAbilityPower += s.abilityPower;
if (s.armor > 0) hero.armor += s.armor;
if (s.magicResist > 0) hero.magicResist += s.magicResist;
if (s.moveSpeed > 0) hero.moveSpeed += s.moveSpeed;
if (s.moveSpeedPct > 0)
hero.buffManager?.AddPermanentBuff($"Item_{item.itemId}_Speed",
BuffType.MoveSpeedBonus, s.moveSpeedPct);
if (s.healingBonus > 0)
hero.buffManager?.AddPermanentBuff($"Item_{item.itemId}_Heal",
BuffType.HealingBonus, s.healingBonus);
if (s.neonGenBonus > 0)
hero.buffManager?.AddPermanentBuff($"Item_{item.itemId}_Neon",
BuffType.NeonGenerationBonus, s.neonGenBonus);
if (s.cooldownReduction > 0)
hero.buffManager?.AddPermanentBuff($"Item_{item.itemId}_CDR",
BuffType.CooldownReduction, s.cooldownReduction);
}
private void RemoveItemStats(BaseHero hero, ItemDefinition item)
{
if (item.stats == null) return;
var s = item.stats;
if (s.maxHP > 0) hero.maxHP.Value -= s.maxHP;
if (s.maxMP > 0) hero.maxMP.Value -= s.maxMP;
if (s.attackDamage > 0) hero.baseAttackDamage-= s.attackDamage;
if (s.abilityPower > 0) hero.bonusAbilityPower -= s.abilityPower;
if (s.armor > 0) hero.armor -= s.armor;
if (s.magicResist > 0) hero.magicResist -= s.magicResist;
if (s.moveSpeed > 0) hero.moveSpeed -= s.moveSpeed;
hero.buffManager?.RemoveBuff($"Item_{item.itemId}_Speed");
hero.buffManager?.RemoveBuff($"Item_{item.itemId}_Heal");
hero.buffManager?.RemoveBuff($"Item_{item.itemId}_Neon");
hero.buffManager?.RemoveBuff($"Item_{item.itemId}_CDR");
}
// ─────────────────────────────────────────────────────────────────────────
// HELPERS
// ─────────────────────────────────────────────────────────────────────────
private BaseHero GetHeroForClient(ulong clientId)
{
if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
return client.PlayerObject?.GetComponent<BaseHero>();
return null;
}

private bool HasJungleItem(ulong clientId)
{
if (!playerInventories.ContainsKey(clientId)) return false;
foreach (var id in playerInventories[clientId])
{
var item = ItemDatabase.Instance?.GetItem(id);
if (item != null && item.category == ItemCategory.Jungle) return true;
}
return false;
}
public List<string> GetPlayerInventory(ulong clientId)
{
playerInventories.TryGetValue(clientId, out var inv);
return inv ?? new List<string>();
}
// ─────────────────────────────────────────────────────────────────────────
// CLIENT CALLBACKS — UI responds to these
// ─────────────────────────────────────────────────────────────────────────
[ClientRpc] private void PurchaseSuccessClientRpc(string itemId, float newNeon, ulong targetId)
{
if (NetworkManager.Singleton.LocalClientId != targetId) return;
// Update shop UI, inventory display, Neon counter
}
[ClientRpc] private void PurchaseFailedClientRpc(string reason, ulong targetId)
{
if (NetworkManager.Singleton.LocalClientId != targetId) return;
HUDManager hud = FindObjectOfType<HUDManager>();
hud?.ShowSystemMessage(reason);
}
[ClientRpc] private void SellSuccessClientRpc(string itemId, ulong targetId)
{
if (NetworkManager.Singleton.LocalClientId != targetId) return;
}
[ClientRpc] private void UndoSuccessClientRpc(string itemId, ulong targetId)
{
if (NetworkManager.Singleton.LocalClientId != targetId) return;
HUDManager hud = FindObjectOfType<HUDManager>();
hud?.ShowSystemMessage("Purchase undone.");
}
[ClientRpc] private void UndoFailedClientRpc(string reason, ulong targetId)
{
if (NetworkManager.Singleton.LocalClientId != targetId) return;
}
}
