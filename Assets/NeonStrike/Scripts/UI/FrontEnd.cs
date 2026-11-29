// Assets/NeonStrike/Scripts/UI/FrontEnd.cs
// ─────────────────────────────────────────────────────────────────────────────
//  NEON STRIKE FRONT END
//  Title (animated key art, pulsing ENTER THE SYSTEM)
//    → Main menu (LoL-style client: PLAY, HOME / HEROES tabs, featured hero)
//    → Game type (VS BOTS · PVP SAME WI-FI · PVP ONLINE)
//    → Hero select (grid of every hero, LOCK IN)
//    → Match (hands off to MatchSpawner + HUD)
//
//  Everything is built in code at runtime from four images and one song in
//  Resources/FrontEnd, so it works without any hand-made prefabs.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class FrontEnd : MonoBehaviour
{
    [Header("Hooked up by NEON STRIKE ▸ Build Everything")]
    public GameObject hudRoot;
    public ushort port = 7777;

    // Palette (style guide)
    static readonly Color Cyan   = Hex("00F0FF");
    static readonly Color Pink   = Hex("FF2D78");
    static readonly Color Purple = Hex("BF00FF");
    static readonly Color Gold   = Hex("FFD700");
    static readonly Color Acid   = Hex("39FF14");
    static readonly Color Ink    = Hex("080810");
    static readonly Color Panel  = new Color(0.03f, 0.03f, 0.07f, 0.82f);

    enum Page { Title, Menu, Mode, Heroes }
    enum MatchMode { Bots, LanHost, LanJoin }

    RectTransform root;
    readonly Dictionary<Page, CanvasGroup> pages = new Dictionary<Page, CanvasGroup>();
    Page current;
    bool busy;

    Sprite artSprite, bgSprite, enterGlowSprite, logoSprite, logoGlowSprite, whiteSprite, gradSprite, gradHSprite;
    AudioSource music;

    // Title
    RectTransform artRt;
    Image enterGlow, logoGlow, flash, fadeBlack;
    TMP_Text tapHint;
    readonly List<RectTransform> rain = new List<RectTransform>();
    readonly List<float> rainSpeed = new List<float>();
    float nextLightning;

    // Menu
    TMP_Text featuredName, featuredTag;
    Image playGlow;
    int featuredIndex;

    // Mode
    TMP_InputField ipField;
    MatchMode mode = MatchMode.Bots;

    // Heroes
    readonly List<Image> tileFrames = new List<Image>();
    TMP_Text heroBigName, heroModeLabel, heroBlurb;
    Image heroBigCard;
    Button lockInButton;
    bool browseOnly;
    int heroIndex;

    TMP_Text toast;
    Coroutine toastCo;
    MatchSpawner spawner;

    // ─────────────────────────────────────────────────────────────────────────
    void Start()
    {
        Application.targetFrameRate = 60;
        UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;
        if (hudRoot != null) hudRoot.SetActive(false);

        root = GetComponent<RectTransform>();
        var oldBg = GetComponent<Image>(); if (oldBg != null) oldBg.color = Ink;
        spawner = FindObjectOfType<MatchSpawner>();
        heroIndex = PlayerPrefs.GetInt("ns_last_hero", 0);

        LoadAssets();
        BuildTitle();
        BuildMenu();
        BuildMode();
        BuildHeroes();
        BuildOverlays();

        foreach (var kv in pages) Show(kv.Value, false);
        Show(pages[Page.Title], true);
        current = Page.Title;
        StartCoroutine(FadeFromBlack(1.4f));
        StartMusic();
        nextLightning = Time.unscaledTime + UnityEngine.Random.Range(4f, 8f);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ASSETS
    // ─────────────────────────────────────────────────────────────────────────
    void LoadAssets()
    {
        artSprite       = LoadSprite("FrontEnd/title_full");
        bgSprite        = LoadSprite("FrontEnd/bg_blur");
        enterGlowSprite = LoadSprite("FrontEnd/enter_glow");
        logoSprite      = LoadSprite("FrontEnd/logo");
        logoGlowSprite  = LoadSprite("FrontEnd/logo_glow");

        var w = new Texture2D(4, 4); var px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        w.SetPixels(px); w.Apply();
        whiteSprite = Sprite.Create(w, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

        // Vertical gradient (transparent top → opaque bottom) for vignettes and card shading
        var g = new Texture2D(1, 64); g.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < 64; y++) g.SetPixel(0, y, new Color(1, 1, 1, 1f - y / 63f));
        g.Apply();
        gradSprite = Sprite.Create(g, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f));

        // Horizontal gradient (opaque left → transparent right) for the key-art side fades
        var gh = new Texture2D(64, 1); gh.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < 64; x++) gh.SetPixel(x, 0, new Color(1, 1, 1, 1f - x / 63f));
        gh.Apply();
        gradHSprite = Sprite.Create(gh, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
    }

    static Sprite LoadSprite(string path)
    {
        var tex = Resources.Load<Texture2D>(path);
        if (tex == null) { Debug.LogWarning("[FrontEnd] Missing art: Resources/" + path); return null; }
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    void StartMusic()
    {
        var clip = Resources.Load<AudioClip>("FrontEnd/lobby_theme");
        if (clip == null) return;
        music = gameObject.AddComponent<AudioSource>();
        music.clip = clip; music.loop = true; music.volume = 0f; music.playOnAwake = false;
        music.Play();
        StartCoroutine(FadeAudio(music, 0.75f, 2.5f));
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  TITLE
    // ─────────────────────────────────────────────────────────────────────────
    void BuildTitle()
    {
        var page = NewPage(Page.Title);

        Fill(page, bgSprite, Color.white);

        // Key art, full height, centered — slow push-in handled in Update
        float aspect = artSprite != null ? (float)artSprite.texture.width / artSprite.texture.height : 0.558f;
        artRt = R("KeyArt", page, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080 * aspect, 1080));
        Img(artRt, artSprite, Color.white).raycastTarget = false;

        // Soft side shadows so the art melts into the background
        SideShade(page, true); SideShade(page, false);

        // Glow overlays sit exactly over the art's logo and bracket (art is 768×1376)
        logoGlow  = OverlayOnArt("LogoGlow",  logoGlowSprite,  10, 40, 758, 460);
        enterGlow = OverlayOnArt("EnterGlow", enterGlowSprite, 115, 585, 665, 785);

        // Rain
        var rainLayer = R("Rain", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        for (int i = 0; i < 70; i++)
        {
            var d = R("Drop", rainLayer, new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(2, UnityEngine.Random.Range(28f, 60f)));
            Img(d, whiteSprite, new Color(0.7f, 0.85f, 1f, UnityEngine.Random.Range(0.08f, 0.25f))).raycastTarget = false;
            d.localRotation = Quaternion.Euler(0, 0, 12f);
            d.anchoredPosition = new Vector2(UnityEngine.Random.Range(-100f, 2400f), UnityEngine.Random.Range(0f, 1200f));
            rain.Add(d); rainSpeed.Add(UnityEngine.Random.Range(1100f, 1700f));
        }

        tapHint = Txt(R("TapHint", page, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 55), new Vector2(900, 50)),
                      "TAP ANYWHERE", 30, new Color(1, 1, 1, 0.7f), true);
        tapHint.characterSpacing = 18;

        // Whole screen is the button
        var hit = Img(page, whiteSprite, new Color(0, 0, 0, 0));
        hit.raycastTarget = true;
        var btn = page.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => { if (!busy) StartCoroutine(EnterSystem()); });
    }

    Image OverlayOnArt(string name, Sprite s, float x0, float y0, float x1, float y1)
    {
        // Convert art pixel box (origin top-left) into the art rect's local space
        const float W = 768f, H = 1376f;
        Vector2 size = artRt.sizeDelta;
        float sx = size.x / W, sy = size.y / H;
        var pos = new Vector2(((x0 + x1) * 0.5f - W * 0.5f) * sx, (H * 0.5f - (y0 + y1) * 0.5f) * sy);
        var rt = R(name, artRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2((x1 - x0) * sx, (y1 - y0) * sy));
        var img = Img(rt, s, new Color(1, 1, 1, 0));
        img.raycastTarget = false;
        return img;
    }

    void SideShade(RectTransform page, bool left)
    {
        // A dark fade strip hugging each edge of the key art
        float half = artRt.sizeDelta.x * 0.5f;
        var rt = R(left ? "ShadeL" : "ShadeR", page, new Vector2(0.5f, 0), new Vector2(0.5f, 1),
                   new Vector2((left ? -1 : 1) * (half - 70f), 0), new Vector2(260, 0));
        var img = Img(rt, gradHSprite, new Color(0, 0, 0, 0.9f));
        img.raycastTarget = false;
        if (!left) rt.localScale = new Vector3(-1, 1, 1);
    }

    IEnumerator EnterSystem()
    {
        busy = true;
        // Surge the bracket, white flash, then cut to the menu
        float t = 0;
        while (t < 0.35f) { t += Time.unscaledDeltaTime; if (enterGlow) enterGlow.color = new Color(1, 1, 1, 1); if (artRt) artRt.localScale = Vector3.one * (1.04f + t * 0.4f); yield return null; }
        yield return Flash(0.55f, 0.25f);
        yield return SwitchTo(Page.Menu, 0.35f);
        busy = false;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  MAIN MENU (client)
    // ─────────────────────────────────────────────────────────────────────────
    void BuildMenu()
    {
        var page = NewPage(Page.Menu);
        Fill(page, bgSprite, new Color(0.7f, 0.7f, 0.8f, 1));
        Img(R("Vignette", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), gradSprite, new Color(0, 0, 0, 0.55f)).raycastTarget = false;

        // Top bar
        var bar = R("TopBar", page, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(0, 140));
        Img(bar, whiteSprite, new Color(0.02f, 0.02f, 0.05f, 0.88f));
        var barLine = R("Line", bar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, 2));
        Img(barLine, whiteSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f));

        // PLAY — LoL puts it top-left; it's the one thing you're here to press
        var play = R("Play", bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(190, 0), new Vector2(300, 96));
        playGlow = Img(R("Glow", play, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(26, 26)), whiteSprite, new Color(Gold.r, Gold.g, Gold.b, 0.25f));
        playGlow.raycastTarget = false;
        Frame(play, Gold, 4);
        Img(R("Fill", play, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, -8)), whiteSprite, new Color(0.12f, 0.09f, 0.02f, 0.95f)).raycastTarget = false;
        Txt(play, "PLAY", 54, Gold, true).characterSpacing = 10;
        MakeButton(play, () => Go(Page.Mode));

        // Logo
        var logo = R("Logo", bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(560, 0), new Vector2(250, 140));
        var li = Img(logo, logoSprite, Color.white); li.preserveAspect = true; li.raycastTarget = false;

        // Tabs
        Tab(bar, "HOME", 820, true, null);
        Tab(bar, "HEROES", 1010, false, () => { browseOnly = true; Go(Page.Heroes); });

        // Back to title (top-right)
        var back = R("Title", bar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-110, 0), new Vector2(160, 70));
        Txt(back, "TITLE", 26, new Color(1, 1, 1, 0.6f), true);
        MakeButton(back, () => Go(Page.Title));

        // Featured hero banner
        var feat = R("Featured", page, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, -60), new Vector2(-160, -340));
        Img(feat, whiteSprite, Panel);
        Frame(feat, new Color(Purple.r, Purple.g, Purple.b, 0.7f), 2);
        var label = Txt(R("Label", feat, new Vector2(0, 1), new Vector2(0, 1), new Vector2(300, -60), new Vector2(500, 50)), "FEATURED HERO", 28, Cyan, true);
        label.alignment = TextAlignmentOptions.Left; label.characterSpacing = 14;
        featuredName = Txt(R("Name", feat, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 40), new Vector2(-120, 200)), "", 150, Pink, true);
        featuredName.enableAutoSizing = true; featuredName.fontSizeMin = 60; featuredName.fontSizeMax = 160;
        featuredTag = Txt(R("Tag", feat, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -110), new Vector2(-120, 60)),
                          "WE WILL NOT DIE IN THE FIRE", 34, new Color(1, 1, 1, 0.75f), true);
        featuredTag.characterSpacing = 12;

        var cta = R("CTA", feat, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(560, 100));
        Frame(cta, Cyan, 3);
        Img(R("Fill", cta, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-6, -6)), whiteSprite, new Color(0, 0.25f, 0.3f, 0.9f)).raycastTarget = false;
        Txt(cta, "PLAY AS THIS HERO", 36, Color.white, true);
        MakeButton(cta, () => { heroIndex = featuredIndex; Go(Page.Mode); });

        featuredIndex = HeroCount() > 0 ? UnityEngine.Random.Range(0, HeroCount()) : 0;
        RefreshFeatured();
        StartCoroutine(RotateFeatured());
    }

    void Tab(RectTransform bar, string text, float x, bool active, Action onClick)
    {
        var rt = R(text, bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(180, 90));
        Txt(rt, text, 32, active ? Color.white : new Color(1, 1, 1, 0.55f), true).characterSpacing = 6;
        if (active) Img(R("Underline", rt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(120, 4)), whiteSprite, Cyan).raycastTarget = false;
        if (onClick != null) MakeButton(rt, onClick);
    }

    IEnumerator RotateFeatured()
    {
        var wait = new WaitForSecondsRealtime(6f);
        while (true)
        {
            yield return wait;
            if (current != Page.Menu || HeroCount() == 0) continue;
            float t = 0;
            while (t < 0.3f) { t += Time.unscaledDeltaTime; featuredName.alpha = 1 - t / 0.3f; yield return null; }
            featuredIndex = (featuredIndex + 1) % HeroCount();
            RefreshFeatured();
            t = 0;
            while (t < 0.3f) { t += Time.unscaledDeltaTime; featuredName.alpha = t / 0.3f; yield return null; }
            featuredName.alpha = 1;
        }
    }

    void RefreshFeatured() { if (featuredName != null) featuredName.text = HeroName(featuredIndex); }

    // ─────────────────────────────────────────────────────────────────────────
    //  GAME TYPE
    // ─────────────────────────────────────────────────────────────────────────
    void BuildMode()
    {
        var page = NewPage(Page.Mode);
        Fill(page, bgSprite, new Color(0.6f, 0.6f, 0.7f, 1));
        Header(page, "CHOOSE GAME TYPE", () => Go(Page.Menu));

        float w = 520, h = 600, gap = 60;
        // VS BOTS
        var bots = ModeCard(page, new Vector2(-(w + gap), -40), new Vector2(w, h), "VS BOTS", "5v5 against AI.\nPractice any hero.", Acid, true);
        MakeButton(bots, () => { mode = MatchMode.Bots; browseOnly = false; Go(Page.Heroes); });

        // PVP SAME WI-FI (host or join)
        var lan = ModeCard(page, new Vector2(0, -40), new Vector2(w, h), "PVP\nSAME WI-FI", "Play friends on\nyour network.", Cyan, true);
        var host = SmallButton(lan, "HOST", new Vector2(-120, -170), new Vector2(210, 80), Cyan);
        MakeButton(host, () => { mode = MatchMode.LanHost; browseOnly = false; Go(Page.Heroes); });
        var join = SmallButton(lan, "JOIN", new Vector2(120, -170), new Vector2(210, 80), Cyan);
        MakeButton(join, () => { mode = MatchMode.LanJoin; browseOnly = false; Go(Page.Heroes); });
        ipField = InputBox(lan, new Vector2(0, -250), new Vector2(450, 64), PlayerPrefs.GetString("ns_last_ip", "192.168.1.2"));

        // PVP ONLINE (locked until Relay)
        var online = ModeCard(page, new Vector2(w + gap, -40), new Vector2(w, h), "PVP ONLINE", "Matchmaking across\nthe internet.", Purple, false);
        var lockTag = R("Soon", online, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(360, 70));
        Img(lockTag, whiteSprite, new Color(Purple.r, Purple.g, Purple.b, 0.25f)).raycastTarget = false;
        Txt(lockTag, "COMING SOON", 30, Purple, true).characterSpacing = 8;
        MakeButton(online, () => ShowToast("Online PvP is next: it needs Unity Relay switched on."));
    }

    RectTransform ModeCard(RectTransform parent, Vector2 pos, Vector2 size, string title, string body, Color accent, bool enabled)
    {
        var card = R(title, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(card, whiteSprite, Panel);
        Frame(card, new Color(accent.r, accent.g, accent.b, enabled ? 0.9f : 0.35f), 3);
        var shade = Img(R("Shade", card, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), gradSprite, new Color(accent.r, accent.g, accent.b, 0.18f));
        shade.raycastTarget = false; shade.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
        var t = Txt(R("Title", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -130), new Vector2(-40, 200)), title, 64, enabled ? accent : new Color(accent.r, accent.g, accent.b, 0.5f), true);
        t.lineSpacing = -20;
        Txt(R("Body", card, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 20), new Vector2(-60, 140)), body, 32, new Color(1, 1, 1, enabled ? 0.8f : 0.4f), false);
        return card;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HERO SELECT
    // ─────────────────────────────────────────────────────────────────────────
    void BuildHeroes()
    {
        var page = NewPage(Page.Heroes);
        Fill(page, bgSprite, new Color(0.5f, 0.5f, 0.6f, 1));
        Header(page, "CHOOSE YOUR HERO", () => Go(browseOnly ? Page.Menu : Page.Mode));

        heroModeLabel = Txt(R("Mode", page, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-260, -70), new Vector2(460, 50)), "", 28, Cyan, true);
        heroModeLabel.alignment = TextAlignmentOptions.Right;

        // Left: selected hero card
        var card = R("Selected", page, new Vector2(0, 0), new Vector2(0, 1), new Vector2(330, -60), new Vector2(560, -260));
        heroBigCard = Img(card, whiteSprite, Panel);
        Frame(card, Pink, 3);
        heroBigName = Txt(R("Name", card, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 120), new Vector2(-40, 200)), "", 90, Pink, true);
        heroBigName.enableAutoSizing = true; heroBigName.fontSizeMin = 40; heroBigName.fontSizeMax = 100;
        heroBlurb = Txt(R("Blurb", card, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -20), new Vector2(-60, 120)), "", 28, new Color(1, 1, 1, 0.7f), false);

        lockInButton = MakeButton(R("LockIn", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(440, 110)), () => LockIn());
        var lockRt = lockInButton.GetComponent<RectTransform>();
        Frame(lockRt, Gold, 4);
        Img(R("Fill", lockRt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, -8)), whiteSprite, new Color(0.12f, 0.09f, 0.02f, 0.95f)).raycastTarget = false;
        Txt(lockRt, "LOCK IN", 50, Gold, true).characterSpacing = 8;

        // Right: scrolling grid
        var area = R("GridArea", page, new Vector2(0, 0), new Vector2(1, 1), new Vector2(340, -60), new Vector2(-760, -260));
        Img(area, whiteSprite, new Color(0, 0, 0, 0.35f));
        var viewport = R("Viewport", area, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20, -20));
        Img(viewport, whiteSprite, new Color(1, 1, 1, 0.003f));
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = R("Content", viewport, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        content.pivot = new Vector2(0.5f, 1);
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(150, 150); grid.spacing = new Vector2(14, 14);
        grid.padding = new RectOffset(10, 10, 10, 10);
        grid.childAlignment = TextAnchor.UpperCenter;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;

        for (int i = 0; i < HeroCount(); i++)
        {
            int idx = i;
            string name = HeroName(i);
            Color c = HeroColor(name);
            var tile = R(name, content, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(150, 150));
            Img(tile, whiteSprite, new Color(c.r * 0.25f, c.g * 0.25f, c.b * 0.3f, 0.95f));
            var shade = Img(R("Shade", tile, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), gradSprite, new Color(c.r, c.g, c.b, 0.45f));
            shade.raycastTarget = false; shade.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            Txt(R("Init", tile, Vector2.zero, Vector2.one, new Vector2(0, 14), Vector2.zero), Initials(name), 60, c, true);
            var n = Txt(R("Name", tile, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 20), new Vector2(-8, 30)), name, 18, Color.white, true);
            n.enableAutoSizing = true; n.fontSizeMin = 10; n.fontSizeMax = 18;
            var frame = Frame(tile, Cyan, 4);
            tileFrames.Add(frame);
            MakeButton(tile, () => SelectHero(idx));
        }
        SelectHero(Mathf.Clamp(heroIndex, 0, Mathf.Max(0, HeroCount() - 1)));
    }

    void SelectHero(int i)
    {
        if (HeroCount() == 0) { if (heroBigName) heroBigName.text = "NO HEROES"; return; }
        heroIndex = i;
        for (int k = 0; k < tileFrames.Count; k++) tileFrames[k].enabled = k == i;
        string name = HeroName(i);
        heroBigName.text = name;
        heroBigName.color = HeroColor(name);
        heroBlurb.text = HeroBlurb(i);
        StartCoroutine(Punch(heroBigName.rectTransform, 1.12f, 0.18f));
    }

    void LockIn()
    {
        if (busy) return;
        if (browseOnly) { browseOnly = false; Go(Page.Mode); return; }
        StartCoroutine(StartMatchRoutine());
    }

    IEnumerator StartMatchRoutine()
    {
        busy = true;
        PlayerPrefs.SetInt("ns_last_hero", heroIndex);
        MatchSpawner.SelectedHeroIndex = heroIndex;
        MatchSpawner.FillWithBots = mode == MatchMode.Bots;

        yield return Flash(0.45f, 0.2f);

        var nm = NetworkManager.Singleton;
        if (nm == null) { ShowToast("No NetworkManager in the scene."); busy = false; yield break; }
        var transport = nm.GetComponent<UnityTransport>();
        bool ok;
        if (mode == MatchMode.LanJoin)
        {
            string ip = ipField != null && !string.IsNullOrWhiteSpace(ipField.text) ? ipField.text.Trim() : "127.0.0.1";
            PlayerPrefs.SetString("ns_last_ip", ip);
            if (transport != null) transport.SetConnectionData(ip, port);
            ok = nm.StartClient();
        }
        else
        {
            if (transport != null) transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            ok = nm.StartHost();
        }
        if (!ok) { ShowToast(mode == MatchMode.LanJoin ? "Couldn't connect. Check the host's IP." : "Couldn't start the match."); busy = false; yield break; }

        if (music != null) StartCoroutine(FadeAudio(music, 0f, 1.2f, stopAfter: true));
        yield return FadeToBlack(0.4f);
        foreach (var kv in pages) Show(kv.Value, false);
        if (hudRoot != null) hudRoot.SetActive(true);
        yield return FadeFromBlack(0.6f);
        gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  NAVIGATION + ANIMATION
    // ─────────────────────────────────────────────────────────────────────────
    void Go(Page p) { if (!busy) StartCoroutine(SwitchTo(p, 0.25f)); }

    IEnumerator SwitchTo(Page p, float dur)
    {
        if (p == current) yield break;
        var from = pages[current]; var to = pages[p];
        if (p == Page.Heroes)
        {
            heroModeLabel.text = browseOnly ? "BROWSING" : mode == MatchMode.Bots ? "VS BOTS" : mode == MatchMode.LanHost ? "PVP · HOSTING" : "PVP · JOINING";
            lockInButton.GetComponentInChildren<TMP_Text>().text = browseOnly ? "PLAY" : "LOCK IN";
            SelectHero(heroIndex);
        }
        to.gameObject.SetActive(true); to.alpha = 0; to.blocksRaycasts = false;
        var toRt = to.GetComponent<RectTransform>();
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime; float k = Mathf.SmoothStep(0, 1, t / dur);
            from.alpha = 1 - k; to.alpha = k;
            toRt.localScale = Vector3.one * Mathf.Lerp(1.04f, 1f, k);
            yield return null;
        }
        Show(from, false); Show(to, true); toRt.localScale = Vector3.one;
        current = p;
    }

    void Update()
    {
        float t = Time.unscaledTime;
        if (current == Page.Title && pages.TryGetValue(Page.Title, out var title) && title.alpha > 0)
        {
            // Slow push-in and drift
            if (!busy && artRt != null)
            {
                float z = 1.0f + 0.035f * (0.5f - 0.5f * Mathf.Cos(t * 0.25f));
                artRt.localScale = new Vector3(z, z, 1);
                artRt.anchoredPosition = new Vector2(Mathf.Sin(t * 0.17f) * 6f, Mathf.Sin(t * 0.21f) * 5f);
            }
            // ENTER THE SYSTEM heartbeat (double pulse, like a neon tube catching)
            if (!busy && enterGlow != null)
            {
                float beat = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 3.2f)), 6f) + 0.6f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 3.2f - 0.9f)), 10f);
                enterGlow.color = new Color(1, 1, 1, Mathf.Clamp01(0.15f + beat));
                enterGlow.rectTransform.localScale = Vector3.one * (1f + 0.035f * beat);
            }
            // Logo neon hum + random flicker
            if (logoGlow != null)
            {
                float hum = 0.35f + 0.15f * Mathf.Sin(t * 1.3f);
                if (UnityEngine.Random.value < 0.012f) hum = UnityEngine.Random.value < 0.5f ? 0f : 0.9f;
                logoGlow.color = new Color(1, 1, 1, hum);
            }
            if (tapHint != null) tapHint.alpha = 0.35f + 0.35f * (0.5f + 0.5f * Mathf.Sin(t * 2.4f));
            // Lightning
            if (t > nextLightning && !busy)
            {
                nextLightning = t + UnityEngine.Random.Range(7f, 15f);
                StartCoroutine(Lightning());
            }
        }
        // Rain runs on title and menu
        if (current == Page.Title || current == Page.Menu)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < rain.Count; i++)
            {
                var p = rain[i].anchoredPosition;
                p.y -= rainSpeed[i] * dt; p.x -= rainSpeed[i] * 0.2f * dt;
                if (p.y < -80) { p.y = UnityEngine.Random.Range(1100f, 1300f); p.x = UnityEngine.Random.Range(-100f, 2600f); }
                rain[i].anchoredPosition = p;
            }
        }
        if (current == Page.Menu && playGlow != null)
            playGlow.color = new Color(Gold.r, Gold.g, Gold.b, 0.12f + 0.18f * (0.5f + 0.5f * Mathf.Sin(t * 2.2f)));
    }

    IEnumerator Lightning()
    {
        yield return Flash(0.22f, 0.08f);
        yield return new WaitForSecondsRealtime(0.09f);
        yield return Flash(0.12f, 0.12f);
    }

    IEnumerator Flash(float peak, float dur)
    {
        if (flash == null) yield break;
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; flash.color = new Color(1, 1, 1, peak * (1 - t / dur)); yield return null; }
        flash.color = new Color(1, 1, 1, 0);
    }

    IEnumerator FadeFromBlack(float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; fadeBlack.color = new Color(0, 0, 0, 1 - t / dur); yield return null; }
        fadeBlack.color = new Color(0, 0, 0, 0);
    }

    IEnumerator FadeToBlack(float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; fadeBlack.color = new Color(0, 0, 0, t / dur); yield return null; }
        fadeBlack.color = Color.black;
    }

    static IEnumerator FadeAudio(AudioSource a, float target, float dur, bool stopAfter = false)
    {
        float start = a.volume, t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; a.volume = Mathf.Lerp(start, target, t / dur); yield return null; }
        a.volume = target;
        if (stopAfter) a.Stop();
    }

    static IEnumerator Punch(RectTransform rt, float scale, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; float k = t / dur; rt.localScale = Vector3.one * Mathf.Lerp(scale, 1f, k * k); yield return null; }
        rt.localScale = Vector3.one;
    }

    void ShowToast(string msg)
    {
        if (toast == null) return;
        if (toastCo != null) StopCoroutine(toastCo);
        toastCo = StartCoroutine(ToastRoutine(msg));
    }

    IEnumerator ToastRoutine(string msg)
    {
        toast.text = msg; toast.transform.parent.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(2.6f);
        toast.transform.parent.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  SHARED PIECES
    // ─────────────────────────────────────────────────────────────────────────
    void BuildOverlays()
    {
        var tb = R("Toast", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 160), new Vector2(1100, 90));
        Img(tb, whiteSprite, new Color(0, 0, 0, 0.85f)).raycastTarget = false;
        Frame(tb, Pink, 2);
        toast = Txt(tb, "", 30, Color.white, false);
        tb.gameObject.SetActive(false);

        var f = R("Flash", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        flash = Img(f, whiteSprite, new Color(1, 1, 1, 0)); flash.raycastTarget = false;
        var b = R("Fade", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        fadeBlack = Img(b, whiteSprite, Color.black); fadeBlack.raycastTarget = false;
    }

    RectTransform NewPage(Page p)
    {
        var rt = R(p.ToString(), root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var cg = rt.gameObject.AddComponent<CanvasGroup>();
        pages[p] = cg;
        return rt;
    }

    static void Show(CanvasGroup cg, bool on)
    {
        cg.alpha = on ? 1 : 0; cg.blocksRaycasts = on; cg.interactable = on;
        cg.gameObject.SetActive(on);
    }

    void Header(RectTransform page, string title, Action onBack)
    {
        var bar = R("Header", page, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(0, 140));
        Img(bar, whiteSprite, new Color(0.02f, 0.02f, 0.05f, 0.88f));
        Img(R("Line", bar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, 2)), whiteSprite, new Color(Pink.r, Pink.g, Pink.b, 0.6f)).raycastTarget = false;
        Txt(bar, title, 56, Color.white, true).characterSpacing = 12;
        var back = R("Back", bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(130, 0), new Vector2(200, 84));
        Frame(back, new Color(1, 1, 1, 0.5f), 2);
        Txt(back, "< BACK", 30, Color.white, true);
        MakeButton(back, onBack);
    }

    RectTransform SmallButton(RectTransform parent, string text, Vector2 pos, Vector2 size, Color accent)
    {
        var rt = R(text, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(rt, whiteSprite, new Color(accent.r * 0.2f, accent.g * 0.2f, accent.b * 0.25f, 0.95f));
        Frame(rt, accent, 3);
        Txt(rt, text, 34, accent, true);
        return rt;
    }

    TMP_InputField InputBox(RectTransform parent, Vector2 pos, Vector2 size, string value)
    {
        var rt = R("IP", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(rt, whiteSprite, new Color(1, 1, 1, 0.08f));
        var label = Txt(R("Label", rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-90, 0), new Vector2(160, 50)), "HOST IP", 22, new Color(1, 1, 1, 0.5f), true);
        label.alignment = TextAlignmentOptions.Right;
        var textRt = R("Text", rt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30, 0));
        var text = textRt.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = 32; text.alignment = TextAlignmentOptions.Center; text.color = Color.white;
        var field = rt.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = rt; field.textComponent = text; field.text = value;
        field.contentType = TMP_InputField.ContentType.Standard;
        return field;
    }

    Button MakeButton(RectTransform rt, Action onClick)
    {
        var img = rt.GetComponent<Image>();
        if (img == null) { img = rt.gameObject.AddComponent<Image>(); img.sprite = whiteSprite; img.color = new Color(0, 0, 0, 0); }
        img.raycastTarget = true;
        var b = rt.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => onClick());
        rt.gameObject.AddComponent<PressScale>();
        return b;
    }

    Image Frame(RectTransform parent, Color c, float thickness)
    {
        // Four thin edges in one container so the whole frame can be toggled
        var holder = R("Frame", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var marker = holder.gameObject.AddComponent<Image>(); marker.sprite = whiteSprite; marker.color = new Color(0, 0, 0, 0); marker.raycastTarget = false;
        void Edge(Vector2 aMin, Vector2 aMax, Vector2 size)
        {
            var e = R("Edge", holder, aMin, aMax, Vector2.zero, size);
            e.pivot = new Vector2(Mathf.Approximately(aMin.x, 1) ? 1 : 0, Mathf.Approximately(aMin.y, 1) ? 1 : 0);
            e.anchoredPosition = Vector2.zero;
            Img(e, whiteSprite, c).raycastTarget = false;
        }
        Edge(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, thickness));
        Edge(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, thickness));
        Edge(new Vector2(0, 0), new Vector2(0, 1), new Vector2(thickness, 0));
        Edge(new Vector2(1, 0), new Vector2(1, 1), new Vector2(thickness, 0));
        return marker.GetComponent<Image>().gameObject.AddComponent<FrameToggle>().Init(marker);
    }

    void Fill(RectTransform page, Sprite s, Color tint)
    {
        var rt = R("Background", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var img = Img(rt, s != null ? s : whiteSprite, s != null ? tint : Ink);
        img.raycastTarget = false;
        if (s != null)
        {
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (float)s.texture.width / s.texture.height;
        }
    }

    static RectTransform R(string name, RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    Image Img(RectTransform rt, Sprite s, Color c)
    {
        var img = rt.gameObject.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.sprite = s != null ? s : whiteSprite; img.color = c;
        return img;
    }

    static TMP_Text Txt(RectTransform parent, string text, float size, Color color, bool bold)
    {
        var rt = R("Text", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false; t.enableWordWrapping = true;
        if (bold) t.fontStyle = FontStyles.Bold;
        return t;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HERO DATA
    // ─────────────────────────────────────────────────────────────────────────
    int HeroCount() => spawner != null ? spawner.heroPrefabs.Count : 0;

    string HeroName(int i)
    {
        if (spawner == null || i < 0 || i >= spawner.heroPrefabs.Count || spawner.heroPrefabs[i] == null) return "???";
        var h = spawner.heroPrefabs[i].GetComponent<BaseHero>();
        return h != null ? h.heroDisplayName.ToUpperInvariant() : spawner.heroPrefabs[i].name.ToUpperInvariant();
    }

    string HeroBlurb(int i)
    {
        if (spawner == null || i < 0 || i >= spawner.heroPrefabs.Count || spawner.heroPrefabs[i] == null) return "";
        var h = spawner.heroPrefabs[i].GetComponent<BaseHero>();
        if (h == null) return "";
        return $"<color=#39FF14>HP</color> {h.maxHP.Value:0}    <color=#00F0FF>AP</color> {h.abilityPower:0}    <color=#FF2D78>ATK</color> {h.autoAttackDamage:0}";
    }

    static Color HeroColor(string name)
    {
        Color[] pal = { Cyan, Pink, Purple, Gold, Acid, Hex("FF6A00") };
        int h = 0; foreach (char ch in name) h = h * 31 + ch;
        return pal[Mathf.Abs(h) % pal.Length];
    }

    static string Initials(string name)
    {
        var parts = name.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2) return ("" + parts[0][0] + parts[1][0]).ToUpperInvariant();
        return name.Length >= 2 ? name.Substring(0, 2).ToUpperInvariant() : name;
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }
}
