using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ─────────────────────────────────────────────────────────────────────────────
//  STORE (skins + the FIRST RESPONDER launch icon) and the COPYRIGHT page that
//  opens the game (also behind LEGAL on the main menu).
// ─────────────────────────────────────────────────────────────────────────────
public partial class FrontEnd
{
    class StoreCard { public NeonStore.Item item; public TMP_Text button; public Image fill, rim; public GameObject worn; }
    readonly List<StoreCard> storeCards = new List<StoreCard>();
    readonly Dictionary<string, Sprite> storeArt = new Dictionary<string, Sprite>();

    Sprite StoreArt(NeonStore.Item item)
    {
        if (!storeArt.TryGetValue(item.id, out var s) || s == null)
            storeArt[item.id] = s = NeonStore.HasArt(item) ? LoadSprite(item.ArtPath) : null;
        return s;
    }

    void BuildStore()
    {
        var page = NewPage(Page.Store);
        Fill(page, bgSprite, new Color(0.5f, 0.45f, 0.65f, 1));
        Img(R("Vignette", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), gradSprite, new Color(0, 0, 0, 0.6f)).raycastTarget = false;
        Header(page, "STORE", () => Go(Page.Menu));

        const float w = 334, h = 740, gap = 26;
        int n = NeonStore.Items.Length;
        float x0 = -(n - 1) * (w + gap) * 0.5f;
        storeCards.Clear();
        for (int i = 0; i < n; i++) StoreCardFor(page, NeonStore.Items[i], new Vector2(x0 + i * (w + gap), -30), new Vector2(w, h));

        var note = Txt(R("Note", page, new Vector2(0, 0), new Vector2(1, 0), new Vector2(-170, 62), new Vector2(-520, 60)),
            NeonStore.TestBuild ? "TEST BUILD: buying is free here and nothing is charged. Looks only, no gameplay advantage."
                                : "Looks only, no gameplay advantage. Payments are handled by Google Play.", 24, new Color(1, 1, 1, 0.7f), false);
        note.enableAutoSizing = true; note.fontSizeMin = 16; note.fontSizeMax = 24;
        var restore = R("Restore", page, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-230, 62), new Vector2(360, 66));
        Img(restore, whiteSprite, new Color(0.04f, 0.04f, 0.08f, 0.85f));
        Frame(restore, new Color(1, 1, 1, 0.4f), 1.5f);
        Txt(restore, "RESTORE PURCHASES", 24, new Color(1, 1, 1, 0.85f), true);
        MakeButton(restore, NeonStore.Restore);

        NeonStore.Changed += RefreshStore;
        NeonStore.Message += ShowToast;
        RefreshStore();
        _ = NeonStore.ConnectAsync();        // prices and past purchases, ready before the store is opened
    }

    void CloseStoreEvents() { NeonStore.Changed -= RefreshStore; NeonStore.Message -= ShowToast; }

    void StoreCardFor(RectTransform page, NeonStore.Item item, Vector2 pos, Vector2 size)
    {
        Color c = Hex(item.color.TrimStart('#'));
        bool icon = item.kind == NeonStore.Kind.Icon;
        var card = R(item.id, page, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(card, whiteSprite, Panel);
        card.gameObject.AddComponent<RectMask2D>();

        // Art: skins fill the card, the icon sits in a round frame like a profile picture
        var art = StoreArt(item);
        if (!icon)
        {
            var artRt = R("Art", card, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, size.x * 4f / 3f));
            artRt.pivot = new Vector2(0.5f, 1); artRt.anchoredPosition = Vector2.zero;
            Img(artRt, art != null ? art : whiteSprite, art != null ? Color.white : new Color(c.r * 0.2f, c.g * 0.2f, c.b * 0.25f, 1)).raycastTarget = false;
            var lip = R("Lip", artRt, new Vector2(0, 0), new Vector2(1, 0.35f), Vector2.zero, Vector2.zero);
            Img(lip, gradSprite, new Color(0.02f, 0.02f, 0.06f, 1f)).raycastTarget = false;
            var cap = Img(R("Cap", artRt, new Vector2(0, 0.84f), new Vector2(1, 1), Vector2.zero, Vector2.zero), gradSprite, new Color(0.02f, 0.02f, 0.06f, 0.95f));
            cap.raycastTarget = false; cap.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);     // dark behind the tier label
        }
        else
        {
            Img(R("Glow", card, new Vector2(0, 0.4f), new Vector2(1, 1), Vector2.zero, Vector2.zero), gradSprite, new Color(c.r, c.g, c.b, 0.16f)).raycastTarget = false;
            Image face;
            AvatarCircle(card, new Vector2(0, 150), 236, out face);
            if (art != null) { face.sprite = art; CropToSquare(face); }
            else face.color = new Color(0.35f, 0.35f, 0.4f, 1f);
        }

        var tier = Txt(R("Tier", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -28), new Vector2(-24, 34)), item.tier, 20, c, true);
        tier.characterSpacing = 8;

        var title = Txt(R("Title", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 250), new Vector2(-24, 70)), item.title, 50, c, true);
        title.enableAutoSizing = true; title.fontSizeMin = 24; title.fontSizeMax = 50; title.enableWordWrapping = false;
        Txt(R("Who", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 202), new Vector2(-24, 32)),
            icon ? "PROFILE ICON" : item.hero.ToUpperInvariant() + " SKIN", 21, new Color(1, 1, 1, 0.85f), true).characterSpacing = 4;
        var line = Txt(R("Line", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 152), new Vector2(-36, 60)), item.line, 22, new Color(1, 1, 1, 0.65f), false);
        line.enableAutoSizing = true; line.fontSizeMin = 15; line.fontSizeMax = 22;

        var rim = Frame(card, new Color(c.r, c.g, c.b, 0.85f), 3);

        var btn = R("Buy", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 66), new Vector2(size.x - 44, 84));
        var fill = Img(R("Fill", btn, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), whiteSprite, Acid);
        fill.raycastTarget = false;
        Frame(btn, new Color(1, 1, 1, 0.5f), 2);
        var label = Txt(btn, item.price, 38, Ink, true);
        label.enableAutoSizing = true; label.fontSizeMin = 18; label.fontSizeMax = 38; label.enableWordWrapping = false;
        MakeButton(btn, () => StoreTap(item));

        storeCards.Add(new StoreCard { item = item, button = label, fill = fill, rim = rim });
    }

    void StoreTap(NeonStore.Item item)
    {
        if (NeonStore.Busy) return;
        if (!NeonStore.Owns(item.id)) { NeonStore.Buy(item); return; }
        if (item.kind == NeonStore.Kind.Icon) { PickAvatar(item.id); ShowToast(item.title + " is now your profile picture."); }
        else if (NeonStore.IsEquipped(item)) { NeonStore.Unequip(item.hero); ShowToast(item.hero + " is back to the original look."); }
        else { NeonStore.Equip(item); ShowToast(item.hero + " is wearing " + item.title + "."); }
        RefreshStore();
    }

    void RefreshStore()
    {
        var on = Acid; var owned = new Color(0f, 0.55f, 0.65f, 1f); var off = new Color(0.16f, 0.16f, 0.22f, 1f);
        string avatar = NeonAccount.Current != null ? NeonAccount.Current.avatar : "";
        foreach (var k in storeCards)
        {
            if (k.button == null) continue;
            bool has = NeonStore.Owns(k.item.id);
            bool worn = k.item.kind == NeonStore.Kind.Icon ? has && avatar == k.item.id : NeonStore.IsEquipped(k.item);
            string text; Color fill, ink = Color.white;
            if (worn)                            { text = "EQUIPPED"; fill = owned; }
            else if (has)                        { text = "EQUIP"; fill = owned; }
            else if (!NeonStore.HasArt(k.item))  { text = "COMING SOON"; fill = off; }
            else                                 { text = NeonStore.PriceLabel(k.item); fill = on; ink = Ink; }
            k.button.text = text; k.button.color = ink;
            k.fill.color = fill;
        }
        RefreshSkinPortraits();
    }

    /// <summary>Hero select shows the skin you're wearing.</summary>
    void RefreshSkinPortraits()
    {
        for (int i = 0; i < portraits.Count && i < HeroCount(); i++)
        {
            var prefab = spawner.heroPrefabs[i];
            var h = prefab != null ? prefab.GetComponent<BaseHero>() : null;
            if (h == null || i >= basePortraits.Count) continue;
            var skin = NeonStore.Find(NeonStore.EquippedSkin(h.heroDisplayName));
            var art = skin != null ? StoreArt(skin) : null;
            if (art == null) art = basePortraits[i];
            if (art == null || portraits[i] == art) continue;
            portraits[i] = art;
            if (i < tileArt.Count) tileArt[i].sprite = art;
        }
    }
    readonly List<Sprite> basePortraits = new List<Sprite>();

    // ─────────────────────────────────────────────────────────────────────────
    //  COPYRIGHT — first screen of the game (a few seconds, tap to go on), and LEGAL on the main menu
    // ─────────────────────────────────────────────────────────────────────────
    const float LegalSeconds = 6f;
    float legalLeft = -1f;             // > 0: opening screen, moves on by itself
    TMP_Text legalHint;

    void BuildLegal()
    {
        var page = NewPage(Page.Legal);
        Fill(page, bgSprite, new Color(0.28f, 0.26f, 0.38f, 1));
        Img(R("Dark", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), whiteSprite, new Color(0.01f, 0.01f, 0.03f, 0.72f)).raycastTarget = false;

        if (logoSprite != null)
        {
            var logo = Img(R("Logo", page, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -125), new Vector2(560, 190)), logoSprite, Color.white);
            logo.preserveAspect = true; logo.raycastTarget = false;
        }

        var main = Txt(R("Owner", page, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -262), new Vector2(-160, 60)),
                       "© 2026 KAYLA CAYSIE JONES. ALL RIGHTS RESERVED.", 44, Color.white, true);
        main.enableAutoSizing = true; main.fontSizeMin = 24; main.fontSizeMax = 44; main.enableWordWrapping = false;
        Txt(R("Studio", page, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -316), new Vector2(-160, 40)),
            "A FLOATSKYWARD GAME", 26, Cyan, true).characterSpacing = 10;

        LegalColumn(page, 0.04f, 0.6f, "OWNERSHIP", Pink,
            "WE WHO REMAIN is an original work created and owned by Kayla Caysie Jones. That includes The Strip, the Corruption System, " +
            "and the game's original characters, names, stories, dialogue, artwork, models, maps, music, sound, interface, text and code, " +
            "except for the third-party material listed on this page.\n\n" +
            "WE WHO REMAIN™, FLOATSKYWARD™, their logos, and the names and likenesses of the game's original characters are claimed as " +
            "trademarks of Kayla Caysie Jones.\n\n" +
            "No part of this game may be copied, extracted, redistributed, resold, modified, or used in another game, product, NFT or " +
            "AI training set without written permission from the owner. Buying a skin or icon gives you a personal licence to use it in " +
            "this game. It does not transfer ownership.\n\n" +
            "This is a work of fiction. Any resemblance to real people, living or dead, or to real events is coincidental.");
        LegalColumn(page, 0.62f, 0.96f, "THIRD-PARTY CREDITS", Cyan,
            "Made with Unity®. Unity is a trademark of Unity Technologies.\n\n" +
            "Google Play is a trademark of Google LLC.\n\n" +
            "Fonts: Orbitron and Rajdhani, SIL Open Font License 1.1.\n\n" +
            "Rubble by JoeyCan2 Studios. UI kit by Ultra-Knight. Sci-fi weapon sounds by Lentikula (CC0). " +
            "Additional creatures (CC0). Some character animation from Adobe Mixamo.\n\n" +
            "All third-party material belongs to its owners and is used under licence.");

        legalHint = Txt(R("Hint", page, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(900, 44)), "TAP TO CONTINUE", 26, new Color(1, 1, 1, 0.7f), true);
        legalHint.characterSpacing = 14;

        var hit = Img(page, whiteSprite, new Color(0, 0, 0, 0));
        hit.raycastTarget = true;
        var btn = page.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(LeaveLegal);
    }

    void LegalColumn(RectTransform page, float x0, float x1, string title, Color c, string body)
    {
        var box = R(title, page, new Vector2(x0, 0), new Vector2(x1, 1), Vector2.zero, Vector2.zero);
        box.offsetMin = new Vector2(0, 96); box.offsetMax = new Vector2(0, -356);
        Img(box, whiteSprite, Panel).raycastTarget = false;
        Frame(box, new Color(c.r, c.g, c.b, 0.7f), 2);
        var t = Txt(R("Title", box, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -40), new Vector2(-60, 44)), title, 28, c, true);
        t.alignment = TextAlignmentOptions.Left; t.characterSpacing = 8;
        var b = Txt(R("Body", box, Vector2.zero, Vector2.one, new Vector2(0, -26), new Vector2(-60, -100)), body, 25, new Color(1, 1, 1, 0.86f), false);
        b.alignment = TextAlignmentOptions.TopLeft;
        b.enableAutoSizing = true; b.fontSizeMin = 16; b.fontSizeMax = 25;
    }

    void LeaveLegal()
    {
        if (busy || current != Page.Legal) return;
        bool opening = legalLeft > 0f;
        legalLeft = -1f;
        Go(opening ? Page.Title : Page.Menu);
    }

    void TickLegal()
    {
        // Counted in frames actually shown: loading the title's art and shader behind it used to eat the page's time
        if (legalLeft <= 0f || current != Page.Legal) return;
        legalLeft -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (legalLeft <= 0f) LeaveLegal();
    }
}
