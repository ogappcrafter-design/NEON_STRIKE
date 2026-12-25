// Assets/Scripts/Shop/ShopManager.cs
// We Who Remain — Shop Manager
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
// ── Local player's view of their own items (client side, for the shop UI) ──
public static readonly List<string> LocalInventory = new List<string>();
public static event System.Action LocalInventoryChanged;
public static event System.Action<string> LocalPurchased;
static void RaiseLocal() { try { LocalInventoryChanged?.Invoke(); } catch (System.Exception e) { Debug.LogException(e); } }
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
LocalInventory.Clear(); RaiseLocal();
}
public override void OnNetworkDespawn()
{
if (Instance == this) Instance = null;
LocalInventory.Clear(); RaiseLocal();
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
if (!playerInventories.ContainsKey(clientId))
playerInventories[clientId] = new List<string>();
// Consumables: used instantly, no slot
if (item.consumable)
{
if (item.dose != null && hero.IsDead) { PurchaseFailedClientRpc("STRIKE needs a pulse. Wait until you're back.", clientId); return; }
if (item.restoreHP > 0f && hero.currentHP.Value >= hero.maxHP.Value && item.restoreMP <= 0f) { PurchaseFailedClientRpc("Already at full HP.", clientId); return; }
if (item.restoreMP > 0f && hero.currentMP.Value >= hero.maxMP.Value && item.restoreHP <= 0f) { PurchaseFailedClientRpc("Already at full MP.", clientId); return; }
nc.SpendNeon(item.cost);
if (item.restoreHP > 0f) hero.Heal(item.restoreHP);
if (item.restoreMP > 0f) hero.RestoreMana(item.restoreMP);
ApplyStrike(hero, item);
PurchaseSuccessClientRpc(itemId, nc.neon.Value, clientId);
return;
}
// One of each permanent item
if (playerInventories[clientId].Contains(itemId))
{
PurchaseFailedClientRpc("You already own that.", clientId);
return;
}
// Check inventory space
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
// Record for undo window (STRIKE can't be taken back out)
if (!item.sacrifice) lastPurchase[clientId] = (itemId, Time.time);
else lastPurchase.Remove(clientId);
ApplyStrike(hero, item);
// Add corruption if applicable
if (item.corruptionOnPurchase > 0f)
hero.GetComponent<CorruptionSystem>().Real()?.AddCorruptionDebt(item.corruptionOnPurchase);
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
if (item.sacrifice) { PurchaseFailedClientRpc("It's part of you now. STRIKE doesn't come back out.", clientId); return; }
playerInventories[clientId].Remove(itemId);
BaseHero hero = GetHeroForClient(clientId);
if (hero != null)
{
RemoveItemStats(hero, item);
hero.GetComponent<NeonCurrency>().Real()?.AwardNeon(item.sellValue);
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
hero.GetComponent<NeonCurrency>().Real()?.AwardNeon(item.cost); // full refund on undo
}
lastPurchase.Remove(clientId);
UndoSuccessClientRpc(itemId, clientId);
}

// ─────────────────────────────────────────────────────────────────────────
// STAT APPLICATION
// ─────────────────────────────────────────────────────────────────────────
private void ApplyItemStats(BaseHero hero, ItemDefinition item) => ChangeItemStats(hero, item, +1f);

/// <summary>STRIKE sacrifice: Corruption points straight into the body (Debt is handled with every item).</summary>
private void ApplyStrike(BaseHero hero, ItemDefinition item)
{
if (!item.sacrifice) return;
var cs = hero.GetComponent<CorruptionSystem>().Real();
if (cs != null && item.corruptionPoints > 0f) cs.AddCorruptionPoints(item.corruptionPoints);
if (cs != null && item.consumable && item.corruptionOnPurchase > 0f) cs.AddCorruptionDebt(item.corruptionOnPurchase);   // consumable doses skip the usual Debt step
if (item.dose != null) StrikeDose.Take(hero, item, BaseRegen(hero));
StrikeInjectedClientRpc(item.itemId, hero.NetworkObjectId);
}

/// <summary>The hero's HP regen without what their items add (Ozone Choke takes 25% of the base).</summary>
private float BaseRegen(BaseHero hero)
{
float regen = hero.hpRegen;
if (playerInventories.TryGetValue(hero.OwnerClientId, out var inv))
foreach (var id in inv)
{
var it = ItemDatabase.Instance?.GetItem(id);
if (it != null && it.stats != null && !it.consumable) regen -= it.stats.hpRegen;
}
return Mathf.Max(0f, regen);
}

/// <summary>Everyone sees (and hears) someone take STRIKE.</summary>
[ClientRpc]
private void StrikeInjectedClientRpc(string itemId, ulong heroId)
{
if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(heroId, out var no)) return;
StrikeWarning.PlayInjected(no.transform);
}
private void RemoveItemStats(BaseHero hero, ItemDefinition item) => ChangeItemStats(hero, item, -1f);

/// <summary>Adds (sign +1) or removes (sign -1) every stat and passive an item gives.</summary>
private void ChangeItemStats(BaseHero hero, ItemDefinition item, float sign)
{
if (item.stats == null || item.consumable) return;
var s = item.stats;
if (s.maxHP != 0)
{
hero.maxHP.Value = Mathf.Max(100f, hero.maxHP.Value + s.maxHP * sign);
// Buying HP fills it; selling it can't leave you above the new max; STRIKE taking HP never kills you outright
hero.currentHP.Value = Mathf.Clamp(sign > 0 && s.maxHP > 0 ? hero.currentHP.Value + s.maxHP : hero.currentHP.Value, 1f, hero.maxHP.Value);
}
if (s.maxMP != 0)
{
hero.maxMP.Value += s.maxMP * sign;
hero.currentMP.Value = sign > 0 ? hero.currentMP.Value + s.maxMP : Mathf.Min(hero.currentMP.Value, hero.maxMP.Value);
}
hero.baseAttackDamage   += s.attackDamage * sign;
hero.bonusAbilityPower  += s.abilityPower * sign;
hero.armor              += s.armor * sign;
hero.magicResist        += s.magicResist * sign;
hero.moveSpeed          += s.moveSpeed * sign;
hero.hpRegen            += s.hpRegen * sign;
hero.attackSpeedBonus   += s.attackSpeedPct * sign;
hero.critChance         += s.critChance * sign;
hero.critDamageBonus    += s.critDamage * sign;
hero.armorPen           += s.armorPen * sign;
hero.attackRangeBonus   += s.attackRangePct * sign;
hero.abilityDamageBonus += s.abilityDamagePct * sign;
hero.evasion            += s.evasion * sign;
hero.slowResist         += s.slowResist * sign;
switch (item.passive)
{
case ItemPassive.Deflect:  hero.deflectStacks += (int)sign; break;
case ItemPassive.Detect:   hero.detectStacks  += (int)sign; break;
case ItemPassive.Hardened: hero.tenacity      += 0.3f * sign; break;
}
string key = $"Item_{item.itemId}_";
if (sign > 0)
{
if (s.moveSpeedPct > 0) hero.buffManager?.AddPermanentBuff(key + "Speed", BuffType.MoveSpeedBonus, s.moveSpeedPct);
if (s.healingBonus != 0) hero.buffManager?.AddPermanentBuff(key + "Heal", BuffType.HealingBonus, s.healingBonus);   // STRIKE can make it negative
if (s.neonGenBonus > 0) hero.buffManager?.AddPermanentBuff(key + "Neon", BuffType.NeonGenerationBonus, s.neonGenBonus);
if (s.cooldownReduction > 0) hero.buffManager?.AddPermanentBuff(key + "CDR", BuffType.CooldownReduction, s.cooldownReduction);
}
else
{
hero.buffManager?.RemoveBuff(key + "Speed");
hero.buffManager?.RemoveBuff(key + "Heal");
hero.buffManager?.RemoveBuff(key + "Neon");
hero.buffManager?.RemoveBuff(key + "CDR");
}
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
var item = ItemDatabase.Instance?.GetItem(itemId);
if (item != null && !item.consumable && !LocalInventory.Contains(itemId)) LocalInventory.Add(itemId);
RaiseLocal();
try { LocalPurchased?.Invoke(itemId); } catch (System.Exception e) { Debug.LogException(e); }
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
LocalInventory.Remove(itemId); RaiseLocal();
}
[ClientRpc] private void UndoSuccessClientRpc(string itemId, ulong targetId)
{
if (NetworkManager.Singleton.LocalClientId != targetId) return;
LocalInventory.Remove(itemId); RaiseLocal();
HUDManager hud = FindObjectOfType<HUDManager>();
hud?.ShowSystemMessage("Purchase undone.");
}
[ClientRpc] private void UndoFailedClientRpc(string reason, ulong targetId)
{
if (NetworkManager.Singleton.LocalClientId != targetId) return;
}
}
