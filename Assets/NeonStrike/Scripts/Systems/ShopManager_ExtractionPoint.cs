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
// ─────────────────────────────────────────────────────────────────────────────
// EXTRACTION POINT — Top lane major objective
// Spawns at 8:00. Once only. Replaced by Full Cathedral at 20:00.
// Reward: EXTRACTION BUFF — team-wide 20% damage boost for 3 minutes.
// ─────────────────────────────────────────────────────────────────────────────

public class ExtractionPoint : NetworkBehaviour
{
[Header("Extraction Point")]
public float spawnTime = 480f; // 8:00
public float captureTime = 30f; // 30s to capture
public float buffDuration = 180f; // 3 minutes
public float buffAmount = 0.20f; // +20% damage
public float contestRadius = 4f;
public NetworkVariable<bool> isActive = new NetworkVariable<bool>(false,
NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
public NetworkVariable<float> captureProgress = new NetworkVariable<float>(0f,
NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
public NetworkVariable<int> capturingTeam = new NetworkVariable<int>(-1,
NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
private bool captured;
public override void OnNetworkSpawn()
{
if (!IsServer) return;
StartCoroutine(WaitToSpawn());
}
private System.Collections.IEnumerator WaitToSpawn()
{
// Wait for match time to reach 8:00
while (GameManager.Instance == null ||
GameManager.Instance.gameTime.Value < spawnTime)
yield return new WaitForSeconds(1f);
isActive.Value = true;
SpawnClientRpc();
StartCoroutine(CaptureLoop());
}
private System.Collections.IEnumerator CaptureLoop()
{
while (!captured && isActive.Value)
{
// Count units per team in radius
int teamACount = 0, teamBCount = 0;
Collider[] hits = Physics.OverlapSphere(transform.position, contestRadius);
foreach (var col in hits)
{
BaseHero h = col.GetComponent<BaseHero>();
if (h == null) continue;
if (h.teamId.Value == 1) teamACount++;
else if (h.teamId.Value == 2) teamBCount++;
}
if (teamACount > teamBCount)
{
capturingTeam.Value = 1;
captureProgress.Value += Time.deltaTime;
}
else if (teamBCount > teamACount)
{
capturingTeam.Value = 2;

captureProgress.Value += Time.deltaTime;
}
else
{
// Contested or empty — no progress
}
if (captureProgress.Value >= captureTime)
{
captured = true;
AwardExtractionBuff(capturingTeam.Value);
CapturedClientRpc(capturingTeam.Value);
isActive.Value = false;
}
yield return null;
}
}
private void AwardExtractionBuff(int teamId)
{
var allHeroes = FindObjectsOfType<BaseHero>();
foreach (var hero in allHeroes)
{
if (hero.teamId.Value != teamId) continue;
hero.buffManager?.AddBuff("ExtractionPoint_Damage",
BuffType.DamageBonus, buffAmount, buffDuration);
}
}
[ClientRpc] private void SpawnClientRpc() { /* Spawn VFX + minimap ping */ }
[ClientRpc] private void CapturedClientRpc(int team) { /* Capture celebration VFX */ }
}