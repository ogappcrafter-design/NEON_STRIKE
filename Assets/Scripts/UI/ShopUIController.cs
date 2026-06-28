// Assets/Scripts/UI/ShopUIController.cs
// Neon Strike — SHOP UI
// Two-tab shop (ACQUISITION / THE MARKET, per UI spec) populated from the
// ItemDatabase. Buying/selling routes through ShopManager's ServerRpcs; the
// server enforces fountain proximity and Neon cost, so the UI is just a sender.
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class ShopUIController : MonoBehaviour
{
    [Header("Data")]
    public ItemDatabase database;

    [Header("UI")]
    public GameObject panel;
    public Transform listContent;
    public ShopEntry entryPrefab;
    public TMP_Text neonText;
    public KeyCode toggleKey = KeyCode.P;

    [Header("Tabs")]
    public ShopTab currentTab = ShopTab.Acquisition;

    private readonly List<ShopEntry> spawned = new();
    private BaseHero hero;

    void Start() { if (database != null) database.Build(); Rebuild(); }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey) && panel != null) panel.SetActive(!panel.activeSelf);
        if (hero == null) hero = HUDUtil.LocalHero();
        if (neonText != null && hero?.neonCurrency != null) neonText.text = hero.neonCurrency.neon.Value.ToString();
    }

    public void ShowTab(int tab) { currentTab = (ShopTab)tab; Rebuild(); }

    private void Rebuild()
    {
        foreach (var e in spawned) if (e != null) Destroy(e.gameObject);
        spawned.Clear();
        if (database == null || entryPrefab == null || listContent == null) return;

        foreach (var item in database.items)
        {
            if (item == null || item.tab != currentTab) continue;
            var e = Instantiate(entryPrefab, listContent);
            e.Bind(item, Buy, Sell);
            spawned.Add(e);
        }
    }

    private void Buy(string itemID)  => ShopManager.Instance?.BuyItemServerRpc(itemID);
    private void Sell(string itemID) => ShopManager.Instance?.SellItemServerRpc(itemID);
}
