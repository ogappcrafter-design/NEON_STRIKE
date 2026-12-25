// Assets/NeonStrike/Scripts/Core/NeonStore.cs
// We Who Remain — the STORE: what's for sale, what you own, what you're wearing.
//
// Everything here is cosmetic: skins and profile icons, never power.
//
// Money: Google Play handles every payment through Unity In-App Purchasing. The price on the button comes from
// Google, in the player's own currency; the price below is only shown until Google answers. The product ids must
// exist in the Play Console (Monetize ▸ Products ▸ One-time products) with EXACTLY these names, and can never be
// changed or reused once created.
//
// Owning: Google Play is the record. Every connection asks it what this Google account bought, so purchases come
// back after a reinstall or on a new phone, and refunded items go away. The copy on the phone only covers playing
// offline.
//
// Test builds (the Unity editor and the cloud APK, which defines NEON_PLAYTEST) never touch real money: BUY just
// unlocks the item on that device. The Play Store .aab made on the laptop doesn't have the define, so it charges.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

public static class NeonStore
{
    public enum Kind { Skin, Icon }

    public class Item
    {
        public string id;          // our name for it; also the art and model folder name
        public string productId;   // Google Play product id
        public Kind   kind;
        public string hero;        // BaseHero.heroDisplayName the skin belongs to
        public string title, line, tier, price;
        public string color;
        /// <summary>Card art (3:4) for skins, square art for icons.</summary>
        public string ArtPath => kind == Kind.Skin ? "Store/" + id : "Avatars/" + id;
    }

    public const string FirstResponder = "first_responder";

    public static readonly Item[] Items =
    {
        new Item { id = "count_rot",   productId = "skin_drrot_count_rot",    kind = Kind.Skin, hero = "Dr. Rot",
                   title = "COUNT ROT",  line = "The doctor will drain you now.", tier = "LEGENDARY", price = "$4.99", color = "#FF2D78" },
        new Item { id = "deep_tide",   productId = "skin_widoweight_deep_tide", kind = Kind.Skin, hero = "Widow Eight",
                   title = "DEEP TIDE",  line = "Eight legs. No surface.", tier = "LEGENDARY", price = "$4.99", color = "#00F0FF" },
        new Item { id = "black_tie",   productId = "skin_naught_black_tie",   kind = Kind.Skin, hero = "Naught",
                   title = "BLACK TIE",  line = "Dressed for your funeral.", tier = "EPIC", price = "$3.99", color = "#BF00FF" },
        new Item { id = "block_party", productId = "skin_nine_block_party",   kind = Kind.Skin, hero = "Nine",
                   title = "BLOCK PARTY", line = "Some assembly required.", tier = "RARE", price = "$2.99", color = "#39FF14" },
        new Item { id = FirstResponder, productId = "icon_first_responder",   kind = Kind.Icon, hero = "",
                   title = "FIRST RESPONDER", line = "You were here at launch.", tier = "LAUNCH ICON", price = "$1.99", color = "#FFD700" },
    };

    public static Item Find(string id)
    {
        foreach (var i in Items) if (i.id == id) return i;
        return null;
    }

    static Item ByProduct(string productId)
    {
        foreach (var i in Items) if (i.productId == productId) return i;
        return null;
    }

#if UNITY_EDITOR || NEON_PLAYTEST
    public const bool TestBuild = true;
#else
    public const bool TestBuild = false;
#endif

    /// <summary>Owned items, equipped skins or prices changed: redraw.</summary>
    public static event Action Changed;
    /// <summary>One line for the player (thanks, cancelled, no connection ...).</summary>
    public static event Action<string> Message;

    // ── owning ───────────────────────────────────────────────────────────────

    static string OwnKey(string id) => (TestBuild ? "ns_testown_" : "ns_own_") + id;
    public static bool Owns(string id) => !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(OwnKey(id), 0) == 1;

    static void SetOwned(string id, bool owned)
    {
        if (Owns(id) == owned) return;
        if (owned) PlayerPrefs.SetInt(OwnKey(id), 1); else PlayerPrefs.DeleteKey(OwnKey(id));
        PlayerPrefs.Save();
    }

    /// <summary>The art for this item is in the build (an item without art can't be sold yet).</summary>
    public static bool HasArt(Item item) => item != null && Resources.Load<Texture2D>(item.ArtPath) != null;

    // ── wearing ──────────────────────────────────────────────────────────────

    static string WearKey(string hero)
    {
        var sb = new System.Text.StringBuilder("ns_skin_");
        foreach (char c in hero ?? "") if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    /// <summary>The skin this hero is wearing, or "" for the original look. Only ever an owned one.</summary>
    public static string EquippedSkin(string hero)
    {
        string id = PlayerPrefs.GetString(WearKey(hero), "");
        var item = Find(id);
        return item != null && item.kind == Kind.Skin && WearKey(item.hero) == WearKey(hero) && Owns(id) ? id : "";
    }

    public static bool IsEquipped(Item item) => item != null && item.kind == Kind.Skin && EquippedSkin(item.hero) == item.id;

    public static void Equip(Item item)
    {
        if (item == null || item.kind != Kind.Skin || !Owns(item.id)) return;
        PlayerPrefs.SetString(WearKey(item.hero), item.id);
        PlayerPrefs.Save();
        Raise();
    }

    public static void Unequip(string hero)
    {
        PlayerPrefs.DeleteKey(WearKey(hero));
        PlayerPrefs.Save();
        Raise();
    }

    // ── buying ───────────────────────────────────────────────────────────────

    static StoreController store;
    static bool connecting, productsReady;
    static string buying;              // product id waiting on Google's payment sheet

    /// <summary>What the BUY button says: Google's local price when we have it.</summary>
    public static string PriceLabel(Item item)
    {
        if (TestBuild) return item.price;
        var p = productsReady ? store?.GetProductById(item.productId) : null;
        string local = p?.metadata?.localizedPriceString;
        return string.IsNullOrEmpty(local) ? item.price : local;
    }

    public static bool Busy => buying != null;

    /// <summary>Connects to Google Play, gets prices, and finds out what this account already bought. Safe to call often.</summary>
    public static async Task ConnectAsync()
    {
        if (TestBuild || connecting || productsReady) return;
        connecting = true;
        try
        {
            await NeonAccount.InitAsync();
            if (store == null)
            {
                store = UnityIAPServices.StoreController();
                store.OnStoreDisconnected += d => { productsReady = false; Debug.LogWarning("[Store] disconnected: " + d?.message); };
                store.OnProductsFetched += products => { productsReady = products != null && products.Count > 0; store.FetchPurchases(); Raise(); };
                store.OnProductsFetchFailed += f => Debug.LogWarning("[Store] products: " + f?.FailureReason);
                store.OnPurchasesFetched += OnOwnedFetched;
                store.OnPurchasesFetchFailed += f => Debug.LogWarning("[Store] couldn't read past purchases; using the copy on this phone");
                store.OnPurchasePending += OnPaid;
                store.OnPurchaseConfirmed += OnConfirmed;
                store.OnPurchaseFailed += OnFailed;
                store.OnPurchaseDeferred += o => { buying = null; Say("Payment pending. Your item unlocks as soon as Google confirms it."); Raise(); };
            }
            await store.Connect();
            var wanted = new List<ProductDefinition>();
            foreach (var i in Items) wanted.Add(new ProductDefinition(i.productId, ProductType.NonConsumable));
            store.FetchProducts(wanted);
        }
        catch (Exception e) { Debug.LogWarning("[Store] connect: " + e.Message); }
        finally { connecting = false; }
    }

    public static void Buy(Item item)
    {
        if (item == null || buying != null) return;
        if (Owns(item.id)) { Raise(); return; }
        if (!HasArt(item)) { Say(item.title + " isn't for sale yet."); return; }
        if (TestBuild)
        {
            SetOwned(item.id, true);
            Say(item.title + " unlocked. Test build: nothing was charged.");
            Raise();
            return;
        }
        var product = productsReady ? store?.GetProductById(item.productId) : null;
        if (product == null || !product.availableToPurchase)
        {
            Say("The store can't reach Google Play right now. Check your connection and try again.");
            _ = ConnectAsync();
            return;
        }
        buying = item.productId;
        Raise();
        store.PurchaseProduct(product);
    }

    /// <summary>"I already bought this": asks Google Play again.</summary>
    public static void Restore()
    {
        if (TestBuild) { Say("Test build: nothing to restore."); return; }
        if (!productsReady) { Say("Connecting to Google Play…"); _ = ConnectAsync(); return; }
        Say("Checking your purchases…");
        store.FetchPurchases();
    }

    static IEnumerable<Item> ItemsIn(Order order)
    {
        var cart = order?.CartOrdered?.Items();
        if (cart == null) yield break;
        foreach (var c in cart)
        {
            var item = ByProduct(c?.Product?.definition?.id);
            if (item != null) yield return item;
        }
    }

    // Paid: hand the item over first, then tell Google it was delivered (Google refunds anything not confirmed in 3 days)
    static void OnPaid(PendingOrder order)
    {
        foreach (var item in ItemsIn(order)) { SetOwned(item.id, true); Say(item.title + " is yours. Thank you!"); }
        buying = null;
        store.ConfirmPurchase(order);
        Raise();
    }

    static void OnConfirmed(Order order)
    {
        if (order is FailedOrder f) Debug.LogWarning($"[Store] confirm failed: {f.FailureReason} {f.Details}");   // retried on the next connection
        buying = null;
        Raise();
    }

    static void OnFailed(FailedOrder order)
    {
        buying = null;
        if (order != null && order.FailureReason == PurchaseFailureReason.DuplicateTransaction) { Say("You already own this. Restoring it…"); store.FetchPurchases(); }
        else if (order != null && order.FailureReason == PurchaseFailureReason.UserCancelled) Say("Purchase cancelled. Nothing was charged.");
        else { Debug.LogWarning($"[Store] purchase failed: {order?.FailureReason} {order?.Details}"); Say("The purchase didn't go through."); }
        Raise();
    }

    // Google's list is the truth: add what's on it, drop what isn't (refunds)
    static void OnOwnedFetched(Orders orders)
    {
        var have = new HashSet<string>();
        foreach (var o in orders.ConfirmedOrders) foreach (var i in ItemsIn(o)) have.Add(i.id);
        foreach (var o in orders.PendingOrders)   foreach (var i in ItemsIn(o)) have.Add(i.id);
        foreach (var i in Items) SetOwned(i.id, have.Contains(i.id));
        Raise();
    }

    static void Say(string s) { try { Message?.Invoke(s); } catch (Exception e) { Debug.LogException(e); } }
    static void Raise() { try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); } }
}
