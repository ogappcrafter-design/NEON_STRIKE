using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The in-match shop: SHOP button on the HUD, then a full-screen glass market with
/// category tabs, item cards (Kayla's art), a detail pane with BUY / SELL / UNDO
/// and the 6-slot inventory. Purchases go through ShopManager on the server, which
/// applies the stats for real.
/// </summary>
public class ShopUI : MonoBehaviour
{
    static readonly Color Gold   = new Color(1f, 0.82f, 0.25f);
    static readonly Color Acid   = new Color(0.22f, 1f, 0.08f);
    static readonly Color Ink    = new Color(0.03f, 0.03f, 0.06f);
    static readonly Color Panel  = new Color(0.03f, 0.03f, 0.07f, 0.9f);

    static Color CatColor(ItemCategory c)
    {
        switch (c)
        {
            case ItemCategory.Consumable: return new Color(1f, 0.28f, 0.32f);
            case ItemCategory.Attack:     return new Color(1f, 0.55f, 0.12f);
            case ItemCategory.Mage:       return new Color(0.74f, 0.32f, 1f);
            case ItemCategory.Defense:    return new Color(0.2f, 0.8f, 1f);
            case ItemCategory.Speed:      return new Color(0.2f, 1f, 0.78f);
            case ItemCategory.Corrupted:  return new Color(0.86f, 0.12f, 0.62f);   // STRIKE: bruised magenta
            default:                      return new Color(0.9f, 0.9f, 1f);
        }
    }

    static readonly (string label, ItemCategory? cat)[] Tabs =
    {
        ("ALL", null), ("CONSUMABLE", ItemCategory.Consumable), ("ATTACK", ItemCategory.Attack),
        ("MAGE", ItemCategory.Mage), ("DEFENSE", ItemCategory.Defense), ("SPEED", ItemCategory.Speed),
        ("STRIKE", ItemCategory.Corrupted),
    };

    RectTransform root, panel, gridContent;
    CanvasGroup group;
    TMP_Text balanceText, title;
    Image shopPip;
    readonly List<Image> tabRims = new List<Image>();
    readonly List<(ItemDefinition item, RectTransform card, TMP_Text price, GameObject owned)> cards = new List<(ItemDefinition, RectTransform, TMP_Text, GameObject)>();
    ItemCategory? filter;
    ItemDefinition selected;

    // Detail pane
    Image detailArt;
    TMP_Text detailName, detailTag, detailStats, detailPassive, detailDesc, actionText;
    Image actionFill, actionRim;
    RectTransform actionBtn, undoBtn;
    readonly Image[] slotArt = new Image[6];
    readonly Image[] slotRim = new Image[6];
    float undoUntil, pipTimer, shownNeon = -1f;

    BaseHero hero;
    NeonCurrency neon;

    // Read by the tutorial's shop coach, which points at the SPEED tab, a pair of boots, then BUY
    public ItemDefinition Selected => selected;
    public ItemCategory? Filter => filter;
    public RectTransform BuyButton => actionBtn;
    public RectTransform Tab(string label) => panel != null ? panel.Find("Tab_" + label) as RectTransform : null;
    public RectTransform CardFor(string itemId)
    {
        foreach (var c in cards) if (c.item != null && c.item.itemId == itemId) return c.card;
        return null;
    }

    public static ShopUI Create(RectTransform hudRoot)
    {
        var go = new GameObject("ShopUI", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(hudRoot, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        var ui = go.AddComponent<ShopUI>();
        ui.Build(hudRoot);
        return ui;
    }

    // ─────────────────────────────────────────────────────────────────────────
    void Build(RectTransform hud)
    {
        // HUD button
        // Kayla's UI kit: gold slanted button with the cart icon, under the player panel
        var btn = R("ShopButton", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(178, -262), new Vector2(300, 80));
        NeonStyle.SlantButton(btn, Gold, true);
        var cart = NeonStyle.Kit("Icon_cart");
        if (cart != null)
        {
            var ic = R("Cart", btn, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(62, 0), new Vector2(56, 40));
            var ii = ic.gameObject.AddComponent<Image>(); ii.sprite = cart; ii.preserveAspect = true; ii.raycastTarget = false;
        }
        var bt = Txt(btn, "SHOP", 44, Color.white); bt.characterSpacing = 10;
        if (cart != null) bt.margin = new Vector4(70, 0, 0, 0);
        NeonStyle.StyleText(bt);
        Button(btn, Open);
        var pip = R("Pip", btn, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-6, -6), new Vector2(30, 30));
        shopPip = pip.gameObject.AddComponent<Image>();
        shopPip.sprite = NeonStyle.Circle; shopPip.color = Acid; shopPip.raycastTarget = false;
        shopPip.enabled = false;

        // Full-screen market
        root = (RectTransform)transform;
        root.SetAsLastSibling();
        group = gameObject.AddComponent<CanvasGroup>();
        var dim = R("Dim", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Img(dim, new Color(0, 0, 0, 0.72f)).raycastTarget = true;

        panel = R("Market", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800, 980));
        Img(panel, Panel);
        NeonStyle.Glassify(panel.GetComponent<Image>(), Gold);
        NeonStyle.AddRim(panel, Gold, 3);

        title = Txt(R("Title", panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(380, -62), new Vector2(700, 90)), "THE MARKET", 64, Color.white);
        title.alignment = TextAlignmentOptions.Left; title.characterSpacing = 10;
        NeonStyle.StyleText(title);

        balanceText = Txt(R("Balance", panel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-380, -62), new Vector2(440, 80)), "0 ¢", 56, Gold);
        balanceText.alignment = TextAlignmentOptions.Right;
        NeonStyle.StyleText(balanceText);

        var close = R("Close", panel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-82, -62), new Vector2(96, 86));
        Img(close, new Color(0.2f, 0.02f, 0.06f, 0.95f));
        NeonStyle.Glassify(close.GetComponent<Image>(), new Color(1f, 0.18f, 0.47f));
        NeonStyle.AddRim(close, new Color(1f, 0.18f, 0.47f), 2.5f);
        NeonStyle.StyleText(Txt(close, "X", 48, Color.white));
        Button(close, Close);

        // Tabs
        for (int i = 0; i < Tabs.Length; i++)
        {
            var (label, cat) = Tabs[i];
            Color c = cat.HasValue ? CatColor(cat.Value) : Gold;
            var tab = R("Tab_" + label, panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40 + 105 + i * 222, -158), new Vector2(210, 64));
            Img(tab, new Color(c.r * 0.12f, c.g * 0.12f, c.b * 0.12f, 0.95f));
            NeonStyle.Glassify(tab.GetComponent<Image>(), c);
            tabRims.Add(NeonStyle.AddRim(tab, c, 2f));
            var t = Txt(tab, label, 26, Color.white); NeonStyle.StyleText(t); t.characterSpacing = 4;
            int idx = i;
            Button(tab, () => SetFilter(idx));
        }

        // Item grid (left)
        var gridView = R("Grid", panel, new Vector2(0, 0), new Vector2(0, 1), new Vector2(40 + 555, -85), new Vector2(1110, -250));
        gridView.gameObject.AddComponent<RectMask2D>();
        Img(gridView, new Color(0, 0, 0, 0.001f)).raycastTarget = true;
        var scroll = gridView.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40;
        gridContent = R("Content", gridView, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        gridContent.pivot = new Vector2(0.5f, 1);
        scroll.viewport = gridView; scroll.content = gridContent;

        var db = ItemDatabase.Instance;
        if (db != null)
            foreach (var item in db.AllItems)
                if (item != null) cards.Add(BuildCard(item));

        BuildDetail();
        SetFilter(0);
        Select(cards.Count > 0 ? cards[0].item : null);

        ShopManager.LocalInventoryChanged += RefreshAll;
        ShopManager.LocalPurchased += OnPurchased;
        gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        ShopManager.LocalInventoryChanged -= RefreshAll;
        ShopManager.LocalPurchased -= OnPurchased;
    }

    (ItemDefinition, RectTransform, TMP_Text, GameObject) BuildCard(ItemDefinition item)
    {
        Color c = CatColor(item.category);
        var card = R("Card_" + item.itemId, gridContent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(352, 318));
        Img(card, new Color(c.r * 0.16f, c.g * 0.16f, c.b * 0.16f, 0.95f));
        NeonStyle.Glassify(card.GetComponent<Image>(), c);

        var art = Img(R("Art", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -102), new Vector2(330, 176)), Color.white);
        art.sprite = item.icon; art.preserveAspect = true; art.raycastTarget = false;
        if (item.icon == null) art.enabled = false;

        var name = Txt(R("Name", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 116), new Vector2(-24, 40)), item.displayName.ToUpperInvariant(), 26, Color.white);
        name.alignment = TextAlignmentOptions.Left; name.enableAutoSizing = true; name.fontSizeMin = 16; name.fontSizeMax = 26;
        NeonStyle.StyleText(name, false);
        var tag = Txt(R("Tag", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 84), new Vector2(-24, 26)), item.tag ?? "", 17, c);
        tag.alignment = TextAlignmentOptions.Left; tag.characterSpacing = 3;
        NeonStyle.StyleText(tag, false);
        var stat = Txt(R("Stats", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(-80, 38), new Vector2(-184, 44)), item.statLine ?? "", 17, new Color(1, 1, 1, 0.85f));
        stat.alignment = TextAlignmentOptions.Left; stat.enableAutoSizing = true; stat.fontSizeMin = 12; stat.fontSizeMax = 18;
        NeonStyle.StyleText(stat, false);

        var badge = R("Price", card, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-78, 38), new Vector2(140, 50));
        Img(badge, new Color(0.16f, 0.11f, 0.01f, 0.95f));
        NeonStyle.Glassify(badge.GetComponent<Image>(), Gold);
        NeonStyle.AddRim(badge, Gold, 1.5f);
        var price = Txt(badge, $"{item.cost:N0} ¢", 24, Gold); price.enableAutoSizing = true; price.fontSizeMin = 14; price.fontSizeMax = 26;
        NeonStyle.StyleText(price, false);

        var owned = R("Owned", card, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-70, -26), new Vector2(118, 34));
        Img(owned, new Color(0.05f, 0.25f, 0.02f, 0.95f));
        NeonStyle.AddRim(owned, Acid, 1.5f);
        NeonStyle.StyleText(Txt(owned, "OWNED", 18, Acid), false);

        NeonStyle.AddRim(card, c, 2f);
        NeonStyle.AddGloss(card);
        Button(card, () => Select(item), c);
        return (item, card, price, owned.gameObject);
    }

    void BuildDetail()
    {
        var d = R("Detail", panel, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-340, -85), new Vector2(610, -250));
        Img(d, new Color(0.02f, 0.02f, 0.05f, 0.9f));
        NeonStyle.Glassify(d.GetComponent<Image>(), Gold);
        NeonStyle.AddRim(d, new Color(1, 1, 1, 0.3f), 1.5f);

        detailArt = Img(R("Art", d, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -115), new Vector2(560, 210)), Color.white);
        detailArt.preserveAspect = true; detailArt.raycastTarget = false;

        detailName = Txt(R("Name", d, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -255), new Vector2(-40, 62)), "", 44, Color.white);
        detailName.enableAutoSizing = true; detailName.fontSizeMin = 22; detailName.fontSizeMax = 44;
        NeonStyle.StyleText(detailName);
        detailTag = Txt(R("Tag", d, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -298), new Vector2(-40, 30)), "", 20, Gold);
        detailTag.characterSpacing = 4; NeonStyle.StyleText(detailTag, false);
        detailStats = Txt(R("Stats", d, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -360), new Vector2(-60, 84)), "", 28, Color.white);
        detailStats.enableAutoSizing = true; detailStats.fontSizeMin = 16; detailStats.fontSizeMax = 28;
        NeonStyle.StyleText(detailStats, false);
        detailPassive = Txt(R("Passive", d, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -432), new Vector2(-60, 48)), "", 19, Gold);
        detailPassive.enableAutoSizing = true; detailPassive.fontSizeMin = 13; detailPassive.fontSizeMax = 20;
        NeonStyle.StyleText(detailPassive, false);
        detailDesc = Txt(R("Desc", d, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -476), new Vector2(-60, 32)), "", 18, new Color(1, 1, 1, 0.55f));
        detailDesc.enableAutoSizing = true; detailDesc.fontSizeMin = 12; detailDesc.fontSizeMax = 18;
        NeonStyle.StyleText(detailDesc, false);

        // Inventory slots
        var invLabel = Txt(R("InvLabel", d, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 222), new Vector2(-40, 28)), "INVENTORY", 18, new Color(1, 1, 1, 0.6f));
        invLabel.characterSpacing = 8; NeonStyle.StyleText(invLabel, false);
        for (int i = 0; i < 6; i++)
        {
            var slot = R("Slot" + i, d, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-235 + i * 94, 160), new Vector2(84, 84));
            Img(slot, new Color(0.04f, 0.04f, 0.09f, 0.95f));
            NeonStyle.Glassify(slot.GetComponent<Image>(), Color.white);
            slotArt[i] = Img(R("Art", slot, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, -8)), Color.white);
            slotArt[i].preserveAspect = true; slotArt[i].raycastTarget = false;
            slotRim[i] = NeonStyle.AddRim(slot, new Color(1, 1, 1, 0.3f), 1.2f);
            int idx = i;
            Button(slot, () =>
            {
                var inv = ShopManager.LocalInventory;
                if (idx < inv.Count) Select(ItemDatabase.Instance?.GetItem(inv[idx]));
            });
        }

        // BUY / SELL
        actionBtn = R("Action", d, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-60, 62), new Vector2(420, 92));
        actionFill = Img(R("Fill", actionBtn, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), Acid);
        actionFill.raycastTarget = false;
        NeonStyle.Glassify(actionFill, Acid);
        Img(actionBtn, new Color(0, 0, 0, 0.001f));
        actionRim = NeonStyle.AddRim(actionBtn, new Color(0.75f, 1f, 0.65f), 3);
        actionText = Txt(actionBtn, "BUY", 38, Ink);
        actionText.characterSpacing = 4; actionText.enableAutoSizing = true; actionText.fontSizeMin = 20; actionText.fontSizeMax = 38;
        NeonStyle.StyleText(actionText);
        Button(actionBtn, DoAction);

        undoBtn = R("Undo", d, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(220, 62), new Vector2(130, 92));
        Img(undoBtn, new Color(0.08f, 0.08f, 0.12f, 0.95f));
        NeonStyle.Glassify(undoBtn.GetComponent<Image>(), Color.white);
        NeonStyle.AddRim(undoBtn, new Color(1, 1, 1, 0.6f), 2);
        NeonStyle.StyleText(Txt(undoBtn, "UNDO", 26, Color.white), false);
        Button(undoBtn, () => { ShopManager.Instance?.UndoLastPurchaseServerRpc(); undoUntil = 0f; });
        undoBtn.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────────
    void SetFilter(int idx)
    {
        filter = Tabs[idx].cat;
        for (int i = 0; i < tabRims.Count; i++)
        {
            var c = Tabs[i].cat.HasValue ? CatColor(Tabs[i].cat.Value) : Gold;
            tabRims[i].color = i == idx ? c : new Color(c.r, c.g, c.b, 0.25f);
        }
        const int cols = 3; const float w = 352, h = 318, gap = 22;
        int n = 0;
        foreach (var (item, card, _, _) in cards)
        {
            bool show = !filter.HasValue || item.category == filter.Value;
            card.gameObject.SetActive(show);
            if (!show) continue;
            int c = n % cols, r = n / cols;
            card.anchoredPosition = new Vector2(-(cols - 1) * (w + gap) / 2 + c * (w + gap), -(gap + h / 2 + r * (h + gap)));
            n++;
        }
        gridContent.sizeDelta = new Vector2(0, Mathf.CeilToInt(n / (float)cols) * (h + gap) + gap);
        gridContent.anchoredPosition = Vector2.zero;
    }

    void Select(ItemDefinition item)
    {
        selected = item;
        if (item == null) return;
        Color c = CatColor(item.category);
        detailArt.sprite = item.icon; detailArt.enabled = item.icon != null;
        detailName.text = item.displayName.ToUpperInvariant();
        detailName.color = Color.white;
        detailTag.text = item.tag; detailTag.color = c;
        detailStats.text = (item.statLine ?? "").Replace(" · ", "\n");
        detailPassive.text = item.sacrifice
            ? $"<color=#FF3B6B>COSTS YOU: {item.costLine}</color>\nCan never be sold or undone."
            : item.consumable ? "USED INSTANTLY — DOESN'T TAKE A SLOT" : item.PassiveText;
        detailDesc.text = item.description;
        RefreshAction();
    }

    void RefreshAll()
    {
        var inv = ShopManager.LocalInventory;
        foreach (var (item, _, _, owned) in cards) owned.SetActive(inv.Contains(item.itemId));
        for (int i = 0; i < 6; i++)
        {
            var item = i < inv.Count ? ItemDatabase.Instance?.GetItem(inv[i]) : null;
            slotArt[i].sprite = item?.icon; slotArt[i].enabled = item?.icon != null;
            slotRim[i].color = item != null ? CatColor(item.category) : new Color(1, 1, 1, 0.3f);
        }
        RefreshAction();
    }

    void RefreshAction()
    {
        if (selected == null || actionText == null) return;
        bool owned = ShopManager.LocalInventory.Contains(selected.itemId);
        float money = neon != null ? neon.neon.Value : 0f;
        bool full = !selected.consumable && ShopManager.LocalInventory.Count >= 6;
        if (owned && selected.sacrifice)
        {
            actionText.text = "PART OF YOU NOW";
            SetActionColor(new Color(0.45f, 0.1f, 0.3f), false);
        }
        else if (owned)
        {
            actionText.text = $"SELL  +{selected.sellValue:N0} ¢";
            SetActionColor(new Color(1f, 0.25f, 0.45f), true);
        }
        else if (full)
        {
            actionText.text = "INVENTORY FULL";
            SetActionColor(new Color(0.4f, 0.4f, 0.45f), false);
        }
        else
        {
            actionText.text = $"BUY  {selected.cost:N0} ¢";
            SetActionColor(money >= selected.cost ? Acid : new Color(0.45f, 0.45f, 0.5f), money >= selected.cost);
        }
    }

    void SetActionColor(Color c, bool live)
    {
        actionFill.color = new Color(c.r * 0.85f, c.g * 0.85f, c.b * 0.85f, live ? 1f : 0.6f);
        actionRim.color = live ? Color.Lerp(c, Color.white, 0.4f) : new Color(c.r, c.g, c.b, 0.4f);
        actionText.color = live ? Ink : new Color(1, 1, 1, 0.6f);
    }

    void DoAction()
    {
        var sm = ShopManager.Instance;
        if (selected == null || sm == null) { HudMessage("Shop is offline."); return; }
        if (ShopManager.LocalInventory.Contains(selected.itemId))
        {
            if (selected.sacrifice) { HudMessage("It's part of you now. STRIKE doesn't come back out."); return; }
            sm.SellItemServerRpc(selected.itemId); return;
        }
        float money = neon != null ? neon.neon.Value : 0f;
        if (money < selected.cost) { HudMessage($"Need {selected.cost - money:N0} ¢ more."); return; }
        if (!selected.consumable && ShopManager.LocalInventory.Count >= 6) { HudMessage("Inventory full."); return; }
        if (selected.sacrifice)
        {
            // STRIKE: the warning comes first, and you have to hold to go through with it
            string id = selected.itemId;
            StrikeWarning.Show(selected, neon != null ? neon.GetComponent<CorruptionSystem>() : null, () => sm.PurchaseItemServerRpc(id));
            return;
        }
        sm.PurchaseItemServerRpc(selected.itemId);
    }

    void OnPurchased(string itemId)
    {
        var item = ItemDatabase.Instance?.GetItem(itemId);
        if (item == null) return;
        if (!item.consumable && !item.sacrifice) undoUntil = Time.unscaledTime + 5f;
        NeonZap.Fire(panel, CatColor(item.category), 1f);
        HudMessage(item.consumable ? $"{item.displayName.ToUpperInvariant()} USED" : $"{item.displayName.ToUpperInvariant()} ACQUIRED");
        RefreshAll();
    }

    static void HudMessage(string msg) => FindObjectOfType<HUDManager>()?.ShowSystemMessage(msg);

    // ─────────────────────────────────────────────────────────────────────────
    void Open()
    {
        FindLocal();
        var team = hero != null ? hero.Team : NeonTeam.TheStrip;
        title.text = team == NeonTeam.Architecture ? "ACQUISITION" : "THE MARKET";
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        RefreshAll();
        StartCoroutine(PopIn());
    }

    void Close() => gameObject.SetActive(false);

    System.Collections.IEnumerator PopIn()
    {
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.22f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            group.alpha = e;
            panel.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
            yield return null;
        }
    }

    void FindLocal()
    {
        if (hero != null && neon != null) return;
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        if (po == null) return;
        hero = po.GetComponent<BaseHero>();
        neon = po.GetComponent<NeonCurrency>();
    }

    void Update()
    {
        // Runs while closed too? No: this object is inactive when closed, so the
        // pip is driven from ShopPipTicker below.
        FindLocal();
        float money = neon != null ? neon.neon.Value : 0f;
        if (!Mathf.Approximately(money, shownNeon))
        {
            shownNeon = shownNeon < 0 ? money : Mathf.MoveTowards(shownNeon, money, Mathf.Max(30f, Mathf.Abs(money - shownNeon) * 6f) * Time.unscaledDeltaTime);
            balanceText.text = $"{Mathf.FloorToInt(shownNeon):N0} ¢";
            RefreshAction();
            foreach (var (item, _, price, _) in cards) price.color = money >= item.cost ? Gold : new Color(1f, 0.45f, 0.45f);
        }
        if (undoBtn != null) undoBtn.gameObject.SetActive(Time.unscaledTime < undoUntil);
    }

    /// <summary>Called by HUDManager every frame: lights the pip when you can afford something new.</summary>
    public void TickPip()
    {
        if (shopPip == null || (pipTimer -= Time.unscaledDeltaTime) > 0f) return;
        pipTimer = 0.5f;
        FindLocal();
        float money = neon != null ? neon.neon.Value : 0f;
        bool any = false;
        var db = ItemDatabase.Instance;
        if (db != null && ShopManager.LocalInventory.Count < 6)
            foreach (var it in db.AllItems)
                if (it != null && !it.consumable && money >= it.cost && !ShopManager.LocalInventory.Contains(it.itemId)) { any = true; break; }
        shopPip.enabled = any;
        if (any) shopPip.transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f));
    }

    // ── tiny UI helpers ─────────────────────────────────────────────────────
    static RectTransform R(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static Image Img(RectTransform rt, Color c)
    {
        var img = rt.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    static TextMeshProUGUI Txt(RectTransform rt, string text, float size, Color c)
    {
        var holder = rt.GetComponent<Graphic>() != null ? R("Text", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero) : rt;
        var t = holder.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = c; t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.enableWordWrapping = true;
        return t;
    }

    static void Button(RectTransform rt, UnityEngine.Events.UnityAction onClick, Color? accent = null)
    {
        if (rt.GetComponent<Image>() == null) Img(rt, new Color(0, 0, 0, 0.001f));
        rt.GetComponent<Image>().raycastTarget = true;
        var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(onClick);
        rt.gameObject.AddComponent<PressScale>();
    }
}
