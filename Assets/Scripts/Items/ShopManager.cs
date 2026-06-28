// Assets/Scripts/Items/ShopManager.cs
// Neon Strike — SHOP MANAGER
// Server-authoritative purchase flow. Clients send buy/sell requests by item
// ID; the server validates the player is at their base fountain, charges Neon,
// and updates the hero's ItemInventory. Tabs mirror the UI: ACQUISITION and
// THE MARKET (read from each ItemData.tab).
using UnityEngine;
using Unity.Netcode;

public class ShopManager : NetworkBehaviour
{
    public static ShopManager Instance { get; private set; }

    [Header("Shop")]
    public ItemDatabase database;
    [Tooltip("Players may only buy/sell within this radius of their base fountain.")]
    public float fountainRadius = 12f;
    public Transform stripFountain;
    public Transform architectureFountain;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (database != null) database.Build();
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    // ── Buy ──────────────────────────────────────────────────────────────────
    [ServerRpc(RequireOwnership = false)]
    public void BuyItemServerRpc(string itemID, ServerRpcParams p = default)
    {
        if (!IsServer) return;
        var hero = HeroOf(p.Receive.SenderClientId);
        if (hero == null) return;
        if (!AtOwnFountain(hero)) return;

        var data = database.Get(itemID);
        var inv = hero.GetComponent<ItemInventory>();
        if (data == null || inv == null || inv.IsFull) return;
        if (hero.neonCurrency == null || !hero.neonCurrency.TrySpend(data.cost)) return;

        if (!inv.TryAdd(itemID))
            hero.neonCurrency.AwardNeon(data.cost); // refund if add failed
        else
            ShopResultClientRpc(itemID, true, RpcTo(p.Receive.SenderClientId));
    }

    // ── Sell ─────────────────────────────────────────────────────────────────
    [ServerRpc(RequireOwnership = false)]
    public void SellItemServerRpc(string itemID, ServerRpcParams p = default)
    {
        if (!IsServer) return;
        var hero = HeroOf(p.Receive.SenderClientId);
        if (hero == null || !AtOwnFountain(hero)) return;

        var inv = hero.GetComponent<ItemInventory>();
        if (inv == null || !inv.Has(itemID)) return;

        int refund = inv.Remove(itemID);
        if (refund > 0) hero.neonCurrency?.AwardNeon(refund);
        ShopResultClientRpc(itemID, false, RpcTo(p.Receive.SenderClientId));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────
    private BaseHero HeroOf(ulong clientId)
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var c))
            return c.PlayerObject != null ? c.PlayerObject.GetComponent<BaseHero>() : null;
        return null;
    }

    private bool AtOwnFountain(BaseHero hero)
    {
        Transform f = hero.Team == NeonTeam.Strip ? stripFountain : architectureFountain;
        return f != null && Vector3.Distance(hero.transform.position, f.position) <= fountainRadius;
    }

    private ClientRpcParams RpcTo(ulong clientId) => new ClientRpcParams
    {
        Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
    };

    [ClientRpc] private void ShopResultClientRpc(string itemID, bool bought, ClientRpcParams p = default)
    {
        // Update local shop UI / inventory bar; play purchase chime.
    }
}
