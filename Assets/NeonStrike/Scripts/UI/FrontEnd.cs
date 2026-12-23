// Assets/NeonStrike/Scripts/UI/FrontEnd.cs
// ─────────────────────────────────────────────────────────────────────────────
//  NEON STRIKE FRONT END
//  Copyright page (a few seconds, tap to skip)
//    → Title (animated key art, pulsing ENTER THE SYSTEM)
//    → Main menu (client: PLAY · OPERATIVES · ARSENAL · STORE · EVENTS, WHO ARE YOU? fit test,
//      featured operative, patch notes)
//    → Fit Test (15 questions → your operative)
//    → Game type (VS BOTS · PVP SAME WI-FI · PLAY A FRIEND with a join code)
//    → Hero select (grid of every hero, LOCK IN)
//    → Match (hands off to MatchSpawner + HUD)
//
//  Everything is built in code at runtime from four images and one song in
//  Resources/FrontEnd, so it works without any hand-made prefabs.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class FrontEnd : MonoBehaviour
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

    enum Page { Legal, Title, Menu, Mode, Heroes, FitTest, Login, Profile, Store }
    enum MatchMode { Bots, LanHost, LanJoin, CodeHost, CodeJoin }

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
    TMP_Text featuredName, featuredTag, whoResult, whoButtonText;
    Image playGlow;
    int featuredIndex;

    // Mode
    TMP_InputField ipField, codeField;
    MatchMode mode = MatchMode.Bots;

    // Heroes
    readonly List<Image> tileFrames = new List<Image>();
    readonly List<Image> tileArt = new List<Image>();
    readonly List<Sprite> portraits = new List<Sprite>();
    TMP_Text heroBigName, heroModeLabel, heroBlurb;
    Image heroBigCard, heroBigArt;
    Coroutine bigArtFade;
    readonly List<TMP_Text> lockLabels = new List<TMP_Text>();

    // Kit popup (opens when a hero card is tapped)
    CanvasGroup kitRoot;
    RectTransform kitPanel;
    Image kitArt;
    TMP_Text kitName, kitTagline, kitMeta, kitDifficulty, kitPlaystyle;
    readonly TMP_Text[] kitKey = new TMP_Text[5], kitAbilityName = new TMP_Text[5], kitCooldown = new TMP_Text[5], kitDesc = new TMP_Text[5];
    readonly Image[] kitBadge = new Image[5];
    Coroutine kitAnim;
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

        StartAccountResume();                     // restore a saved login while the title plays
        LoadAssets();
        BuildTitle();
        BuildMenu();
        BuildMode();
        BuildHeroes();
        BuildFitTest();
        BuildLogin();
        BuildProfile();
        BuildStore();
        BuildLegal();
        BuildOverlays();
        RefreshAccountUi();

        foreach (var kv in pages) Show(kv.Value, false);
        Show(pages[Page.Legal], true);            // who owns this, before anything else
        current = Page.Legal;
        legalUntil = Time.unscaledTime + LegalSeconds;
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
        // Signed in already? Straight to the menu. Otherwise: login / create account.
        Page next = Page.Login;
        yield return ResolveEntryPage(p => next = p);
        yield return SwitchTo(next, 0.35f);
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

        // ── Top bar: PLAY · OPERATIVES · ARSENAL · STORE · EVENTS ──
        var bar = R("TopBar", page, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -62), new Vector2(-40, 108));
        Img(bar, whiteSprite, new Color(0.02f, 0.02f, 0.06f, 0.9f));
        Frame(bar, new Color(Cyan.r, Cyan.g, Cyan.b, 0.45f), 2);

        var play = R("Play", bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(150, 0), new Vector2(250, 84));
        playGlow = Img(R("Glow", play, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(22, 22)), whiteSprite, new Color(Pink.r, Pink.g, Pink.b, 0.25f));
        playGlow.raycastTarget = false;
        playGlow.sprite = NeonStyle.Rim; playGlow.type = Image.Type.Sliced; playGlow.pixelsPerUnitMultiplier = 0.7f;
        playGlow.rectTransform.sizeDelta = new Vector2(NeonStyle.RimPad * 2 / 0.7f, NeonStyle.RimPad * 2 / 0.7f);
        // Kayla's UI kit: PLAY is the green slanted button, with a breathing glow in the same shape behind it
        NeonStyle.SlantButton(play, new Color(0.22f, 1f, 0.08f), true);
        if (NeonStyle.Kit("Slant") != null)
        {
            playGlow.sprite = NeonStyle.Kit("Slant"); playGlow.pixelsPerUnitMultiplier = NeonStyle.Kit("Slant").rect.height / 106f;
            playGlow.rectTransform.sizeDelta = new Vector2(22, 22);
        }
        Txt(play, "PLAY", 50, Color.white, true).characterSpacing = 8;
        MakeButton(play, () => Go(Page.Mode));

        NavTab(bar, "OPERATIVES", "Characters", 430, () => { browseOnly = true; Go(Page.Heroes); });
        NavTab(bar, "ARSENAL", "Loadout", 690, () => ShowToast("ARSENAL opens with the item & loadout update."));
        NavTab(bar, "STORE", "", 950, () => Go(Page.Store));
        NavTab(bar, "EVENTS", "", 1210, () => ShowToast("EVENTS start with online play."));

        var logo = R("Logo", bar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-150, 0), new Vector2(240, 100));
        var li = Img(logo, logoSprite, Color.white); li.preserveAspect = true;
        MakeButton(logo, () => Go(Page.Title));
        BuildProfileChip(page);

        // ── Left: WHO ARE YOU? (fit test) ──
        var who = R("WhoAreYou", page, new Vector2(0, 1), new Vector2(0, 1), new Vector2(300, -390), new Vector2(520, 380));
        Img(who, whiteSprite, Panel);
        Frame(who, new Color(Pink.r, Pink.g, Pink.b, 0.85f), 3);
        Img(R("Shade", who, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), gradSprite, new Color(Purple.r, Purple.g, Purple.b, 0.25f)).raycastTarget = false;
        var whoTitle = Txt(R("Title", who, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(-30, 90)), "WHO ARE YOU?", 62, Cyan, true);
        whoTitle.enableWordWrapping = false;   // one line; it used to wrap onto "TAKE THE FIT TEST"
        whoTitle.enableAutoSizing = true; whoTitle.fontSizeMin = 36; whoTitle.fontSizeMax = 62;
        Txt(R("Sub", who, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -140), new Vector2(-30, 50)), "TAKE THE FIT TEST", 32, Color.white, true).characterSpacing = 6;
        whoResult = Txt(R("Result", who, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -195), new Vector2(-40, 60)), "Discover your operative", 26, new Color(1, 1, 1, 0.65f), false);
        var start = R("Start", who, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 75), new Vector2(330, 88));
        Img(start, whiteSprite, new Color(0, 0.2f, 0.25f, 0.95f));
        Frame(start, Cyan, 3);
        whoButtonText = Txt(start, "START TEST", 36, Color.white, true);
        MakeButton(start, () => { BeginFitTest(); Go(Page.FitTest); });
        RefreshWhoAreYou();

        // ── Left lower: quick play ──
        var quick = R("QuickPlay", page, new Vector2(0, 0), new Vector2(0, 0), new Vector2(300, 190), new Vector2(520, 300));
        Img(quick, whiteSprite, Panel);
        Frame(quick, new Color(Cyan.r, Cyan.g, Cyan.b, 0.5f), 2);
        var ql = Txt(R("Label", quick, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -35), new Vector2(-40, 40)), "PLAY", 28, Cyan, true);
        ql.alignment = TextAlignmentOptions.Left; ql.characterSpacing = 10;
        var find = R("FindMatch", quick, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -115), new Vector2(460, 90));
        NeonStyle.SlantButton(find, Pink, true);
        var findLabel = Txt(find, "FIND MATCH", 44, Color.white, true);
        findLabel.characterSpacing = 6;
        find.gameObject.AddComponent<LockoutLabel>().Init(findLabel);      // shows LOCKED m:ss after leaving a match
        MakeButton(find, () =>
        {
            if (LeaverPenalty.Locked) { ShowToast($"Matchmaking locked for {LeaverPenalty.Clock(LeaverPenalty.SecondsLeft)}: you left a match early. TRAINING still works."); return; }
            practice = false; Go(Page.Mode);
        });
        var training = R("Training", quick, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-118, 55), new Vector2(224, 66));
        Img(training, whiteSprite, new Color(1, 1, 1, 0.06f));
        Frame(training, new Color(1, 1, 1, 0.4f), 1);
        Txt(training, "TRAINING", 30, new Color(1, 1, 1, 0.85f), true);
        var tutorial = R("Tutorial", quick, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(118, 55), new Vector2(224, 66));
        Img(tutorial, whiteSprite, new Color(0.04f, 0.14f, 0.03f, 0.9f));
        Frame(tutorial, new Color(0.45f, 1f, 0.25f, 0.8f), 2);
        Txt(tutorial, "TUTORIAL", 30, new Color(0.6f, 1f, 0.45f), true);
        MakeButton(tutorial, StartTutorial);
        MakeButton(training, () => { if (TutorialGate()) return; practice = true; mode = MatchMode.Bots; browseOnly = false; Go(Page.Heroes); });

        // ── Center: featured operative ──
        var feat = R("Featured", page, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(60, -60), new Vector2(700, -320));
        Img(feat, whiteSprite, new Color(0, 0, 0, 0.35f));
        Frame(feat, new Color(Purple.r, Purple.g, Purple.b, 0.6f), 2);
        var label = Txt(R("Label", feat, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -45), new Vector2(-40, 40)), "FEATURED OPERATIVE", 28, Cyan, true);
        label.characterSpacing = 12;
        featuredName = Txt(R("Name", feat, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 60), new Vector2(-60, 180)), "", 120, Pink, true);
        featuredName.enableAutoSizing = true; featuredName.fontSizeMin = 50; featuredName.fontSizeMax = 130;
        featuredTag = Txt(R("Tag", feat, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -60), new Vector2(-80, 90)), "", 28, new Color(1, 1, 1, 0.75f), false);
        var cta = R("CTA", feat, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(460, 90));
        Img(cta, whiteSprite, new Color(0, 0.2f, 0.25f, 0.95f));
        Frame(cta, Cyan, 3);
        Txt(cta, "PLAY THIS OPERATIVE", 34, Color.white, true);
        MakeButton(cta, () => { heroIndex = featuredIndex; Go(Page.Mode); });

        // ── Right: patch notes & news (real, not filler) ──
        var news = R("News", page, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-280, -60), new Vector2(480, -320));
        Img(news, whiteSprite, Panel);
        Frame(news, new Color(Purple.r, Purple.g, Purple.b, 0.6f), 2);
        var nl = Txt(R("Label", news, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -45), new Vector2(-40, 40)), "PATCH NOTES & NEWS", 28, Purple, true);
        nl.characterSpacing = 6;
        var body = Txt(R("Body", news, Vector2.zero, Vector2.one, new Vector2(0, -40), new Vector2(-60, -130)),
            "<color=#00F0FF><b>BUILD 0.2</b></color>  The Strip in 3D\n\n" +
            $"• {HeroCount()} operatives ready, more on the way\n" +
            $"• {MatchFormat()} vs bots on The Strip\n" +
            "• Play a friend anywhere with a code\n" +
            "• Corruption stages + Black Market\n\n" +
            "<color=#FF2D78><b>NEXT</b></color>\n" +
            "• New operatives as they're finished\n• Ability VFX\n• Ranked", 26, new Color(1, 1, 1, 0.8f), false);
        body.alignment = TextAlignmentOptions.TopLeft;

        // Bottom right: who owns the game
        var legal = R("Legal", page, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-280, 38), new Vector2(480, 44));
        Txt(legal, "© 2026 KAYLA CAYSIE JONES  ·  LEGAL  ›", 18, new Color(1, 1, 1, 0.6f), true).characterSpacing = 3;
        MakeButton(legal, () => Go(Page.Legal));

        featuredIndex = HeroCount() > 0 ? UnityEngine.Random.Range(0, HeroCount()) : 0;
        RefreshFeatured();
        StartCoroutine(RotateFeatured());
    }

    void NavTab(RectTransform bar, string text, string sub, float x, Action onClick)
    {
        var rt = R(text, bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(240, 84));
        NeonStyle.SlantButton(rt, new Color(0.3f, 0.42f, 1f));          // the kit's blue slanted button
        Txt(R("T", rt, Vector2.zero, Vector2.one, new Vector2(0, string.IsNullOrEmpty(sub) ? 0 : 10), Vector2.zero), text, 32, Color.white, true).characterSpacing = 4;
        if (!string.IsNullOrEmpty(sub))
            Txt(R("S", rt, Vector2.zero, Vector2.one, new Vector2(0, -24), Vector2.zero), "(" + sub + ")", 18, new Color(1, 1, 1, 0.5f), false);
        MakeButton(rt, onClick);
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

    void RefreshFeatured()
    {
        if (featuredName == null) return;
        string n = HeroName(featuredIndex);
        featuredName.text = n;
        featuredName.color = HeroColor(n);
        var op = FindOperative(n);
        featuredTag.text = op != null ? op.tagline : "";
    }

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
        var bots = ModeCard(page, new Vector2(-(w + gap), -40), new Vector2(w, h), "VS BOTS", $"{MatchFormat()} against AI.\nPractice any hero.", Acid, true);
        MakeButton(bots, () => { mode = MatchMode.Bots; browseOnly = false; Go(Page.Heroes); });

        // PVP SAME WI-FI (host or join)
        var lan = ModeCard(page, new Vector2(0, -40), new Vector2(w, h), "PVP\nSAME WI-FI", "Play friends on\nyour network.", Cyan, true);
        var host = SmallButton(lan, "HOST", new Vector2(-120, -170), new Vector2(210, 80), Cyan);
        MakeButton(host, () => { mode = MatchMode.LanHost; browseOnly = false; Go(Page.Heroes); });
        var join = SmallButton(lan, "JOIN", new Vector2(120, -170), new Vector2(210, 80), Cyan);
        MakeButton(join, () => { mode = MatchMode.LanJoin; browseOnly = false; Go(Page.Heroes); });
        ipField = InputBox(lan, new Vector2(0, -250), new Vector2(450, 64), PlayerPrefs.GetString("ns_last_ip", "192.168.1.2"));

        // PLAY A FRIEND: you + bots vs them + bots, over the internet, joined with a code
        var friend = ModeCard(page, new Vector2(w + gap, -40), new Vector2(w, h), "PLAY A\nFRIEND", "You + bots vs them + bots.\nAnywhere, with a code.", Purple, true);
        var create = SmallButton(friend, "CREATE CODE", new Vector2(0, -150), new Vector2(450, 80), Purple);
        MakeButton(create, () => { mode = MatchMode.CodeHost; browseOnly = false; Go(Page.Heroes); });
        codeField = InputBox(friend, new Vector2(-70, -245), new Vector2(300, 64), "", "CODE");
        codeField.contentType = TMP_InputField.ContentType.Alphanumeric;
        codeField.characterLimit = 12;
        codeField.onValueChanged.AddListener(v => { string up = v.ToUpperInvariant(); if (up != v) codeField.text = up; });
        var joinCode = SmallButton(friend, "JOIN", new Vector2(170, -245), new Vector2(150, 64), Purple);
        MakeButton(joinCode, () =>
        {
            if (string.IsNullOrWhiteSpace(codeField.text)) { ShowToast("Type the code your friend sent you."); return; }
            mode = MatchMode.CodeJoin; browseOnly = false; Go(Page.Heroes);
        });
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
        Header(page, "CHOOSE YOUR OPERATIVE", () => Go(browseOnly ? Page.Menu : Page.Mode));

        heroModeLabel = Txt(R("Mode", page, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-260, -70), new Vector2(460, 50)), "", 28, Cyan, true);
        heroModeLabel.alignment = TextAlignmentOptions.Right;

        // Left: selected hero card — their full art, with name, stats and LOCK IN on a dark fade at the bottom
        var card = R("Selected", page, new Vector2(0, 0), new Vector2(0, 1), new Vector2(330, -60), new Vector2(560, -260));
        heroBigCard = Img(card, whiteSprite, Panel);
        card.gameObject.AddComponent<RectMask2D>();
        var bigArtRt = R("Art", card, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        bigArtRt.pivot = new Vector2(0.5f, 1f);                        // overflow drops off the bottom, never the head
        heroBigArt = Img(bigArtRt, whiteSprite, Color.white);
        heroBigArt.raycastTarget = false;
        heroBigArt.enabled = false;                                    // until a hero with art is picked
        var bigFit = bigArtRt.gameObject.AddComponent<AspectRatioFitter>();
        bigFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        bigFit.aspectRatio = 0.75f;
        var deep = new Color(0.02f, 0.02f, 0.05f, 0.92f);
        Img(R("Fade", card, new Vector2(0, 0.42f), new Vector2(1, 0.72f), Vector2.zero, Vector2.zero), gradSprite, deep).raycastTarget = false;
        Img(R("Base", card, new Vector2(0, 0), new Vector2(1, 0.42f), Vector2.zero, Vector2.zero), whiteSprite, deep).raycastTarget = false;
        Frame(card, Pink, 3);

        var nameRt = R("Name", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 288), new Vector2(-40, 80));
        nameRt.pivot = new Vector2(0.5f, 0f); nameRt.anchoredPosition = new Vector2(0, 288);
        heroBigName = Txt(nameRt, "", 80, Pink, true);
        heroBigName.enableAutoSizing = true; heroBigName.fontSizeMin = 36; heroBigName.fontSizeMax = 84;
        heroBigName.enableWordWrapping = false; heroBigName.overflowMode = TextOverflowModes.Ellipsis;
        var blurbRt = R("Blurb", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 152), new Vector2(-60, 132));
        blurbRt.pivot = new Vector2(0.5f, 0f); blurbRt.anchoredPosition = new Vector2(0, 152);
        heroBlurb = Txt(blurbRt, "", 26, new Color(1, 1, 1, 0.82f), false);
        heroBlurb.enableAutoSizing = true; heroBlurb.fontSizeMin = 15; heroBlurb.fontSizeMax = 26;

        MakeButton(card, () => ShowKit(heroIndex));                       // tap the big card to see the full kit
        lockInButton = NeonLockButton(R("LockIn", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(400, 100)), 46);

        // Right: scrolling grid
        var area = R("GridArea", page, new Vector2(0, 0), new Vector2(1, 1), new Vector2(340, -60), new Vector2(-760, -260));
        Img(area, whiteSprite, new Color(0, 0, 0, 0.35f));
        var viewport = R("Viewport", area, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20, -20));
        Img(viewport, whiteSprite, new Color(1, 1, 1, 0.003f));
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = R("Content", viewport, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        content.pivot = new Vector2(0.5f, 1);
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        var layout = content.gameObject.AddComponent<HeroGridLayout>();
        layout.scroll = scroll;
        const float nameStrip = 40f;
        layout.nameHeight = nameStrip;

        for (int i = 0; i < HeroCount(); i++)
        {
            int idx = i;
            string name = HeroName(i);
            Color c = HeroColor(name);
            Sprite art = LoadPortrait(name);
            portraits.Add(art);
            basePortraits.Add(art);

            // Card: portrait on top, name in its own strip underneath (never over the art)
            var tile = R(name, content, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(195, 300));
            Img(tile, whiteSprite, Ink);

            var artRt = R("Art", tile, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            artRt.offsetMin = new Vector2(0, nameStrip); artRt.offsetMax = Vector2.zero;
            if (art != null)
            {
                var a = Img(artRt, art, Color.white);
                a.raycastTarget = false;
                tileArt.Add(a);
            }
            else
            {
                // No portrait yet: the old coloured tile with initials
                var a = Img(artRt, whiteSprite, new Color(c.r * 0.25f, c.g * 0.25f, c.b * 0.3f, 0.95f));
                a.raycastTarget = false;
                tileArt.Add(a);
                var shade = Img(R("Shade", artRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), gradSprite, new Color(c.r, c.g, c.b, 0.45f));
                shade.raycastTarget = false; shade.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
                Txt(artRt, Initials(name), 60, c, true);
            }
            // Soft dark lip where the art meets the name strip
            var lip = R("Lip", artRt, new Vector2(0, 0), new Vector2(1, 0.22f), Vector2.zero, Vector2.zero);
            Img(lip, gradSprite, new Color(0, 0, 0, 0.55f)).raycastTarget = false;

            var strip = R("NameStrip", tile, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, nameStrip));
            strip.pivot = new Vector2(0.5f, 0f); strip.anchoredPosition = Vector2.zero;
            Img(strip, whiteSprite, new Color(0.02f, 0.02f, 0.05f, 0.96f)).raycastTarget = false;
            var accent = R("Accent", strip, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 2));
            accent.pivot = new Vector2(0.5f, 1f); accent.anchoredPosition = Vector2.zero;
            Img(accent, whiteSprite, new Color(c.r, c.g, c.b, 0.9f)).raycastTarget = false;
            var nRt = R("Name", strip, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12, -6));
            var n = Txt(nRt, name, 21, Color.white, true);
            n.enableAutoSizing = true; n.fontSizeMin = 13; n.fontSizeMax = 21;
            n.enableWordWrapping = false; n.overflowMode = TextOverflowModes.Ellipsis;
            n.characterSpacing = 4;

            Frame(tile, new Color(1, 1, 1, 0.14f), 1);                  // thin edge on every card
            var frame = Frame(tile, Cyan, 2.5f);                           // bright edge on the selected one
            tileFrames.Add(frame);
            NeonStyle.AddGloss(tile);
            MakeButton(tile, () => { SelectHero(idx); ShowKit(idx); });
        }
        SelectHero(Mathf.Clamp(heroIndex, 0, Mathf.Max(0, HeroCount() - 1)));
        BuildKitPopup(page);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  KIT POPUP — everything about a hero before you take them in
    // ─────────────────────────────────────────────────────────────────────────
    Button NeonLockButton(RectTransform rt, float fontSize)
    {
        // Soft glow behind, solid neon green face, black label: impossible to miss, not shouting
        Img(rt, whiteSprite, new Color(0, 0, 0, 0));                       // invisible: just catches the tap
        var glow = R("Glow", rt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(22, 22));
        var gi = Img(glow, whiteSprite, new Color(Acid.r, Acid.g, Acid.b, 0.5f)); gi.raycastTarget = false;
        gi.sprite = NeonStyle.Rim; gi.type = Image.Type.Sliced; gi.pixelsPerUnitMultiplier = 0.8f;
        var face = Img(R("Face", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), whiteSprite, Acid); face.raycastTarget = false;
        NeonStyle.Glassify(face, Acid);
        NeonStyle.AddRim(rt, new Color(0.75f, 1f, 0.65f, 1f), 2);
        var label = Txt(rt, "LOCK IN", fontSize, new Color(0.02f, 0.06f, 0.02f, 1f), true);
        label.characterSpacing = 10;
        lockLabels.Add(label);
        return MakeButton(rt, () => LockIn());
    }

    void BuildKitPopup(RectTransform page)
    {
        var root = R("KitPopup", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        kitRoot = root.gameObject.AddComponent<CanvasGroup>();

        // Dim everything behind; tapping outside the panel closes it
        var dim = R("Dim", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Img(dim, whiteSprite, new Color(0, 0, 0, 0.74f));
        var dimBtn = dim.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(() => HideKit());

        kitPanel = R("Panel", root, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f), Vector2.zero, Vector2.zero);
        Img(kitPanel, whiteSprite, new Color(0.025f, 0.025f, 0.06f, 0.98f));
        Frame(kitPanel, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f), 2);

        // Left: the hero's art with name and tagline over a dark fade
        var artCol = R("ArtCol", kitPanel, new Vector2(0, 0), new Vector2(0.3f, 1), Vector2.zero, Vector2.zero);
        artCol.gameObject.AddComponent<RectMask2D>();
        var artRt = R("Art", artCol, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        artRt.pivot = new Vector2(0.5f, 1f);
        kitArt = Img(artRt, whiteSprite, Color.white);
        kitArt.raycastTarget = false;
        var fit = artRt.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 0.75f;
        var deep = new Color(0.025f, 0.025f, 0.06f, 0.95f);
        Img(R("Fade", artCol, new Vector2(0, 0.18f), new Vector2(1, 0.5f), Vector2.zero, Vector2.zero), gradSprite, deep).raycastTarget = false;
        Img(R("Base", artCol, new Vector2(0, 0), new Vector2(1, 0.18f), Vector2.zero, Vector2.zero), whiteSprite, deep).raycastTarget = false;
        Img(R("Edge", artCol, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-1, 0), new Vector2(2, 0)), whiteSprite, new Color(1, 1, 1, 0.12f)).raycastTarget = false;
        var nameRt = R("Name", artCol, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(-36, 76));
        nameRt.pivot = new Vector2(0.5f, 0f); nameRt.anchoredPosition = new Vector2(0, 70);
        kitName = Txt(nameRt, "", 64, Pink, true);
        kitName.enableAutoSizing = true; kitName.fontSizeMin = 34; kitName.fontSizeMax = 68;
        kitName.enableWordWrapping = false; kitName.overflowMode = TextOverflowModes.Ellipsis;
        var tagRt = R("Tagline", artCol, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(-36, 52));
        tagRt.pivot = new Vector2(0.5f, 0f); tagRt.anchoredPosition = new Vector2(0, 18);
        kitTagline = Txt(tagRt, "", 22, new Color(1, 1, 1, 0.78f), false);
        kitTagline.fontStyle = FontStyles.Italic;
        kitTagline.enableAutoSizing = true; kitTagline.fontSizeMin = 15; kitTagline.fontSizeMax = 22;

        // Right: role line, playstyle, then passive + Q W E R
        var info = R("Info", kitPanel, new Vector2(0.3f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        info.offsetMin = new Vector2(44, 32); info.offsetMax = new Vector2(-40, -30);

        var metaRt = R("Meta", info, new Vector2(0, 1), new Vector2(0.72f, 1), Vector2.zero, new Vector2(0, 40));
        metaRt.pivot = new Vector2(0.5f, 1f); metaRt.anchoredPosition = Vector2.zero;
        kitMeta = Txt(metaRt, "", 24, Cyan, true);
        kitMeta.alignment = TextAlignmentOptions.Left; kitMeta.characterSpacing = 3;
        kitMeta.enableAutoSizing = true; kitMeta.fontSizeMin = 15; kitMeta.fontSizeMax = 24;
        kitMeta.enableWordWrapping = false; kitMeta.overflowMode = TextOverflowModes.Ellipsis;

        var diffRt = R("Difficulty", info, new Vector2(0.72f, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 40));
        diffRt.pivot = new Vector2(0.5f, 1f); diffRt.anchoredPosition = Vector2.zero;
        kitDifficulty = Txt(diffRt, "", 21, new Color(1, 1, 1, 0.7f), true);
        kitDifficulty.alignment = TextAlignmentOptions.Right;
        kitDifficulty.enableWordWrapping = false;

        var playRt = R("Playstyle", info, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 40));
        playRt.pivot = new Vector2(0.5f, 1f); playRt.anchoredPosition = new Vector2(0, -44);
        kitPlaystyle = Txt(playRt, "", 23, new Color(1, 1, 1, 0.88f), false);
        kitPlaystyle.alignment = TextAlignmentOptions.Left; kitPlaystyle.fontStyle = FontStyles.Italic;
        kitPlaystyle.enableAutoSizing = true; kitPlaystyle.fontSizeMin = 15; kitPlaystyle.fontSizeMax = 23;

        var rule = R("Rule", info, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 2));
        rule.pivot = new Vector2(0.5f, 1f); rule.anchoredPosition = new Vector2(0, -94);
        Img(rule, whiteSprite, new Color(1, 1, 1, 0.12f)).raycastTarget = false;

        // Five evenly spaced rows between the rule and the buttons
        var list = R("Abilities", info, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        list.offsetMin = new Vector2(0, 118); list.offsetMax = new Vector2(0, -108);
        for (int i = 0; i < 5; i++)
        {
            var row = R("Row" + i, list, new Vector2(0, 1f - (i + 1) / 5f), new Vector2(1, 1f - i / 5f), Vector2.zero, Vector2.zero);
            row.offsetMin = new Vector2(0, 6); row.offsetMax = new Vector2(0, -6);

            var badge = R("Badge", row, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(60, 60));
            badge.pivot = new Vector2(0, 1); badge.anchoredPosition = Vector2.zero;
            kitBadge[i] = Img(badge, whiteSprite, new Color(1, 1, 1, 0.08f));
            kitBadge[i].raycastTarget = false;
            Frame(badge, new Color(1, 1, 1, 0.35f), 2);
            kitKey[i] = Txt(badge, i == 0 ? "P" : "QWER".Substring(i - 1, 1), 32, Color.white, true);

            var head = R("Head", row, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            head.pivot = new Vector2(0, 1); head.offsetMin = new Vector2(80, -34); head.offsetMax = new Vector2(0, 0);
            kitAbilityName[i] = Txt(head, "", 26, Color.white, true);
            kitAbilityName[i].alignment = TextAlignmentOptions.Left;
            kitAbilityName[i].enableWordWrapping = false; kitAbilityName[i].overflowMode = TextOverflowModes.Ellipsis;
            kitAbilityName[i].margin = new Vector4(0, 0, 230, 0);                       // leave room for the cooldown
            kitAbilityName[i].enableAutoSizing = true; kitAbilityName[i].fontSizeMin = 16; kitAbilityName[i].fontSizeMax = 29;   // must fit the 34px row or Ellipsis hides it
            kitCooldown[i] = Txt(head, "", 19, Gold, true);
            kitCooldown[i].alignment = TextAlignmentOptions.Right; kitCooldown[i].characterSpacing = 3;
            kitCooldown[i].enableWordWrapping = false;

            var desc = R("Desc", row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            desc.offsetMin = new Vector2(80, 0); desc.offsetMax = new Vector2(0, -38);
            kitDesc[i] = Txt(desc, "", 21, new Color(1, 1, 1, 0.8f), false);
            kitDesc[i].alignment = TextAlignmentOptions.TopLeft;
            kitDesc[i].enableAutoSizing = true; kitDesc[i].fontSizeMin = 16; kitDesc[i].fontSizeMax = 26;
            kitDesc[i].lineSpacing = -6;
        }

        // Bottom right: BACK and the neon green LOCK IN
        var lockRt = R("LockIn", info, new Vector2(1, 0), new Vector2(1, 0), Vector2.zero, new Vector2(380, 88));
        lockRt.pivot = new Vector2(1, 0); lockRt.anchoredPosition = new Vector2(0, 4);
        NeonLockButton(lockRt, 42);
        var backRt = R("Back", info, new Vector2(1, 0), new Vector2(1, 0), Vector2.zero, new Vector2(200, 88));
        backRt.pivot = new Vector2(1, 0); backRt.anchoredPosition = new Vector2(-410, 4);
        Img(backRt, whiteSprite, new Color(1, 1, 1, 0.04f));
        Frame(backRt, new Color(1, 1, 1, 0.45f), 2);
        Txt(backRt, "BACK", 30, Color.white, true).characterSpacing = 6;
        MakeButton(backRt, () => HideKit());

        root.gameObject.SetActive(false);
    }

    void ShowKit(int i)
    {
        if (kitRoot == null || i < 0 || i >= HeroCount()) return;
        string name = HeroName(i);
        Color c = HeroColor(name);
        var kit = HeroKits.Get(Norm(name));
        var op = FindOperative(name);

        Sprite art = i < portraits.Count ? portraits[i] : null;
        kitArt.enabled = art != null;
        if (art != null) kitArt.sprite = art;
        kitName.text = name; kitName.color = c;
        kitTagline.text = op != null ? op.tagline : "";

        string role = kit != null ? kit.role : op != null ? op.role : "";
        string faction = kit != null ? kit.faction : op != null ? op.faction : "";
        string stage = kit != null ? kit.stage : op != null ? op.stage : "";
        kitMeta.text = string.Join("   ·   ", new[] { role, faction, stage }).ToUpperInvariant().Trim(' ', '·');
        int d = kit != null ? Mathf.Clamp(kit.difficulty, 1, 3) : 0;
        kitDifficulty.text = d == 0 ? "" : "DIFFICULTY  " + (d == 1 ? "<color=#39FF14>EASY</color>" : d == 2 ? "<color=#FFD700>MEDIUM</color>" : "<color=#FF2D78>HARD</color>");
        kitPlaystyle.text = kit != null ? kit.playstyle : "Full kit details are on the way for this operative.";

        for (int k = 0; k < 5; k++)
        {
            var a = kit != null && kit.abilities != null && k < kit.abilities.Length ? kit.abilities[k] : null;
            kitAbilityName[k].text = a != null ? a.name.ToUpperInvariant() : (k == 0 ? "PASSIVE" : "QWER".Substring(k - 1, 1));
            kitCooldown[k].text = a == null ? "" : a.cooldown == "PASSIVE" ? "PASSIVE" : a.cooldown.EndsWith("s") ? a.cooldown + " COOLDOWN" : a.cooldown;
            kitDesc[k].text = a != null ? a.desc : "";
            kitKey[k].color = k == 4 ? Gold : c;                                              // ultimate in gold
            kitBadge[k].color = new Color(c.r, c.g, c.b, 0.12f);
        }

        kitRoot.gameObject.SetActive(true);
        kitRoot.transform.SetAsLastSibling();
        if (kitAnim != null) StopCoroutine(kitAnim);
        kitAnim = StartCoroutine(KitFade(true));
    }

    void HideKit(bool instant = false)
    {
        if (kitRoot == null || !kitRoot.gameObject.activeSelf) return;
        if (kitAnim != null) StopCoroutine(kitAnim);
        if (instant || !isActiveAndEnabled) { kitRoot.alpha = 0f; kitRoot.gameObject.SetActive(false); return; }
        kitAnim = StartCoroutine(KitFade(false));
    }

    IEnumerator KitFade(bool show)
    {
        float t = 0f, dur = show ? 0.18f : 0.12f;
        kitRoot.blocksRaycasts = show;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0, 1, t / dur);
            kitRoot.alpha = show ? k : 1f - k;
            kitPanel.localScale = Vector3.one * (show ? Mathf.Lerp(0.95f, 1f, k) : Mathf.Lerp(1f, 0.97f, k));
            yield return null;
        }
        kitRoot.alpha = show ? 1f : 0f;
        kitPanel.localScale = Vector3.one;
        if (!show) kitRoot.gameObject.SetActive(false);
    }

    /// <summary>Hero select art: Resources/Portraits/&lt;name&gt;.jpg ("Chef Kuro" → chefkuro.jpg). Null if not there yet.</summary>
    static Sprite LoadPortrait(string heroName)
    {
        var tex = Resources.Load<Texture2D>("Portraits/" + Norm(heroName).ToLowerInvariant());
        if (tex == null) return null;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    void SelectHero(int i)
    {
        if (HeroCount() == 0) { if (heroBigName) heroBigName.text = "NO HEROES"; return; }
        heroIndex = i;
        for (int k = 0; k < tileFrames.Count; k++) tileFrames[k].enabled = k == i;
        for (int k = 0; k < tileArt.Count; k++)
            if (k < portraits.Count && portraits[k] != null)
                tileArt[k].color = k == i ? Color.white : new Color(0.72f, 0.72f, 0.78f, 1f);   // picked card pops
        if (heroBigArt != null)
        {
            Sprite big = i < portraits.Count ? portraits[i] : null;
            heroBigArt.enabled = big != null;
            if (big != null)
            {
                heroBigArt.sprite = big;
                if (bigArtFade != null) StopCoroutine(bigArtFade);
                bigArtFade = StartCoroutine(FadeIn(heroBigArt, 0.22f));
            }
        }
        string name = HeroName(i);
        heroBigName.text = name;
        heroBigName.color = HeroColor(name);
        var op = FindOperative(name);
        heroBlurb.text = (op != null ? "<b>" + op.tagline + "</b>\n<size=80%>" + op.role + " · " + op.faction + "</size>\n\n" : "") + HeroBlurb(i);
        StartCoroutine(Punch(heroBigName.rectTransform, 1.12f, 0.18f));
    }

    // ── First-time tutorial (Dr. Rot teaches, you play CATHEDRAL vs bots) ──────
    bool pendingTutorial;
    /// <summary>TRAINING: never counts toward the leave penalty, and still works while locked out.</summary>
    bool practice;

    void StartTutorial()
    {
        if (busy) return;
        int idx = FindHeroIndex(TutorialDirector.HeroName);
        int previous = PlayerPrefs.GetInt("ns_last_hero", 0);
        heroIndex = idx >= 0 ? idx : 0;
        mode = MatchMode.Bots; browseOnly = false;
        TutorialDirector.Requested = true;
        StartCoroutine(StartTutorialRoutine(previous));
    }

    IEnumerator StartTutorialRoutine(int previousHero)
    {
        yield return StartMatchRoutine();
        PlayerPrefs.SetInt("ns_last_hero", previousHero);   // the tutorial doesn't change your usual pick
        if (!(NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)) TutorialDirector.Requested = false;
    }

    /// <summary>After creating an account, leaving the profile page starts the tutorial once.</summary>
    void LeaveProfile()
    {
        if (pendingTutorial && !TutorialDirector.Done) { pendingTutorial = false; StartTutorial(); }
        else Go(Page.Menu);
    }

    void LockIn()
    {
        if (busy) return;
        HideKit(true);
        if (browseOnly) { browseOnly = false; Go(Page.Mode); return; }
        if (TutorialGate()) return;
        StartCoroutine(StartMatchRoutine());
    }

    // A crash while spawning the match must never leave the menu frozen with busy stuck on
    static bool SafeStart(Func<bool> start, out string error)
    {
        error = null;
        try { return start(); }
        catch (Exception e) { Debug.LogException(e); error = e.GetType().Name + ": " + e.Message; return false; }
    }

    IEnumerator StartMatchRoutine()
    {
        bool counted = !practice && !TutorialDirector.Requested;
        if (counted && LeaverPenalty.Locked)
        {
            ShowToast($"Matchmaking locked for {LeaverPenalty.Clock(LeaverPenalty.SecondsLeft)}: you left a match early. TRAINING still works.");
            yield break;
        }
        LeaverPenalty.ModeCounts = counted;
        LeaverPenalty.NeedsSecondPlayer = mode == MatchMode.CodeHost || mode == MatchMode.LanHost;
        busy = true;
        PlayerPrefs.SetInt("ns_last_hero", heroIndex);
        MatchSpawner.SelectedHeroIndex = heroIndex;
        MatchSpawner.SelectedSkin = NeonStore.EquippedSkin(HeroDisplayName(heroIndex));
        bool codeMatch = mode == MatchMode.CodeHost || mode == MatchMode.CodeJoin;
        MatchSpawner.FillWithBots = mode == MatchMode.Bots || mode == MatchMode.CodeHost;   // the host decides; guests never spawn bots
        MatchSpawner.WaitForOpponent = mode == MatchMode.CodeHost;

        yield return Flash(0.45f, 0.2f);

        var nm = NetworkManager.Singleton;
        if (nm == null) { ShowToast("No NetworkManager in the scene."); busy = false; yield break; }
        var transport = nm.GetComponent<UnityTransport>();
        bool ok;
        string startError = null;
        string hostCode = null;
        if (codeMatch)
        {
            // Relay: the host gets a code to send; the friend's phone connects through it. No IPs, works on mobile data.
            ShowToast(mode == MatchMode.CodeHost ? "Creating your code…" : "Joining your friend…");
            Task<string> hostTask = null;
            Task work = mode == MatchMode.CodeHost ? (Task)(hostTask = NeonRelay.HostAsync()) : NeonRelay.JoinAsync(codeField.text);
            while (!work.IsCompleted) yield return null;
            if (work.IsFaulted || work.IsCanceled)
            {
                ShowToast(NeonRelay.Friendly(work.Exception ?? new Exception("cancelled")));
                busy = false; yield break;
            }
            if (hostTask != null) hostCode = hostTask.Result;
            ok = SafeStart(mode == MatchMode.CodeHost ? (Func<bool>)nm.StartHost : nm.StartClient, out startError);
        }
        else if (mode == MatchMode.LanJoin)
        {
            string ip = ipField != null && !string.IsNullOrWhiteSpace(ipField.text) ? ipField.text.Trim() : "127.0.0.1";
            PlayerPrefs.SetString("ns_last_ip", ip);
            if (transport != null) transport.SetConnectionData(ip, port);
            ok = SafeStart(nm.StartClient, out startError);
        }
        else
        {
            if (transport != null) transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            ok = SafeStart(nm.StartHost, out startError);
        }
        if (!ok)
        {
            if (nm.IsListening || nm.IsClient || nm.IsServer) nm.Shutdown();
            ShowToast(startError != null ? "Match failed to start: " + startError : mode == MatchMode.LanJoin ? "Couldn't connect. Check the host's IP." : "Couldn't start the match.");
            busy = false; yield break;
        }
        if (hostCode != null) JoinCodeBanner.Show(hostCode);

        if (music != null) StartCoroutine(FadeAudio(music, 0f, 1.2f, stopAfter: true));
        yield return FadeToBlack(0.4f);
        foreach (var kv in pages) Show(kv.Value, false);
        if (hudRoot != null) hudRoot.SetActive(true);
        yield return FadeFromBlack(0.6f);
        gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  WHO ARE YOU? — THE FIT TEST
    // ─────────────────────────────────────────────────────────────────────────
    RectTransform fitQuestionPanel, fitResultPanel;
    TMP_Text fitCounter, fitQuestion, fitSub, fitResName, fitResTag, fitResMeta, fitResDesc, fitResSecond, fitPlayText;
    Image fitProgress, fitResAccent;
    readonly TMP_Text[] fitOptionText = new TMP_Text[4];
    readonly RectTransform[] fitOptionRt = new RectTransform[4];
    readonly Dictionary<string, int> fitScores = new Dictionary<string, int>();
    int fitIndex;
    FitTestData.Operative fitBest;

    void BuildFitTest()
    {
        var page = NewPage(Page.FitTest);
        Fill(page, bgSprite, new Color(0.55f, 0.5f, 0.65f, 1));
        Header(page, "WHO ARE YOU?", () => Go(Page.Menu));

        // Questions
        fitQuestionPanel = R("Questions", page, Vector2.zero, Vector2.one, new Vector2(0, -70), new Vector2(-200, -220));
        fitCounter = Txt(R("Counter", fitQuestionPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -25), new Vector2(0, 40)), "", 28, Cyan, true);
        fitCounter.characterSpacing = 10;
        var track = R("Track", fitQuestionPanel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(900, 8));
        Img(track, whiteSprite, new Color(1, 1, 1, 0.12f));
        fitProgress = Img(R("Fill", track, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), whiteSprite, Pink);
        fitProgress.type = Image.Type.Filled; fitProgress.fillMethod = Image.FillMethod.Horizontal; fitProgress.raycastTarget = false;

        fitQuestion = Txt(R("Q", fitQuestionPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -160), new Vector2(-100, 150)), "", 52, Color.white, true);
        fitQuestion.enableAutoSizing = true; fitQuestion.fontSizeMin = 30; fitQuestion.fontSizeMax = 54;
        fitSub = Txt(R("Sub", fitQuestionPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -255), new Vector2(-100, 44)), "", 26, new Color(1, 1, 1, 0.55f), false);

        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var opt = R("Option" + i, fitQuestionPanel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 390 - i * 112), new Vector2(1300, 96));
            Img(opt, whiteSprite, new Color(0.03f, 0.03f, 0.08f, 0.88f));
            Frame(opt, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f), 2);
            Img(R("Bar", opt, new Vector2(0, 0), new Vector2(0, 1), new Vector2(4, 0), new Vector2(8, 0)), whiteSprite, i % 2 == 0 ? Cyan : Pink).raycastTarget = false;
            var t = Txt(R("T", opt, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-80, -10)), "", 30, Color.white, false);
            t.alignment = TextAlignmentOptions.Left; t.enableAutoSizing = true; t.fontSizeMin = 18; t.fontSizeMax = 30;
            fitOptionText[i] = t; fitOptionRt[i] = opt;
            MakeButton(opt, () => AnswerFit(idx));
        }

        // Result
        fitResultPanel = R("Result", page, Vector2.zero, Vector2.one, new Vector2(0, -70), new Vector2(-200, -200));
        Img(fitResultPanel, whiteSprite, Panel);
        fitResAccent = Img(R("Accent", fitResultPanel, new Vector2(0, 0), new Vector2(0, 1), new Vector2(5, 0), new Vector2(10, 0)), whiteSprite, Pink);
        fitResAccent.raycastTarget = false;
        Txt(R("You", fitResultPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -45), new Vector2(0, 40)), "YOUR OPERATIVE", 28, Cyan, true).characterSpacing = 14;
        fitResName = Txt(R("Name", fitResultPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -130), new Vector2(-80, 130)), "", 110, Pink, true);
        fitResName.enableAutoSizing = true; fitResName.fontSizeMin = 50; fitResName.fontSizeMax = 120;
        fitResTag = Txt(R("Tag", fitResultPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -215), new Vector2(-80, 50)), "", 34, Color.white, true);
        fitResMeta = Txt(R("Meta", fitResultPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -265), new Vector2(-80, 40)), "", 24, new Color(1, 1, 1, 0.6f), false);
        fitResDesc = Txt(R("Desc", fitResultPanel, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -20), new Vector2(-220, 240)), "", 30, new Color(1, 1, 1, 0.85f), false);
        fitResDesc.enableAutoSizing = true; fitResDesc.fontSizeMin = 18; fitResDesc.fontSizeMax = 30;
        fitResSecond = Txt(R("Second", fitResultPanel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 175), new Vector2(-80, 40)), "", 24, new Color(1, 1, 1, 0.55f), false);

        var playAs = R("PlayAs", fitResultPanel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-230, 85), new Vector2(520, 96));
        Img(playAs, whiteSprite, new Color(0.1f, 0.03f, 0.12f, 0.96f));
        Frame(playAs, Pink, 3);
        fitPlayText = Txt(playAs, "PLAY AS", 34, Color.white, true);
        MakeButton(playAs, () =>
        {
            int idx = fitBest != null ? FindHeroIndex(fitBest.name) : -1;
            if (idx < 0) { ShowToast("That operative's kit isn't in this build yet."); return; }
            heroIndex = idx; Go(Page.Mode);
        });
        var retake = R("Retake", fitResultPanel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(230, 85), new Vector2(360, 96));
        Img(retake, whiteSprite, new Color(1, 1, 1, 0.06f));
        Frame(retake, new Color(1, 1, 1, 0.4f), 2);
        Txt(retake, "RETAKE", 34, Color.white, true);
        MakeButton(retake, () => { BeginFitTest(); });
    }

    void BeginFitTest()
    {
        fitScores.Clear(); fitIndex = 0; fitBest = null;
        if (fitQuestionPanel == null) return;
        fitQuestionPanel.gameObject.SetActive(true);
        fitResultPanel.gameObject.SetActive(false);
        ShowFitQuestion();
    }

    void ShowFitQuestion()
    {
        var qs = FitTestData.Questions;
        var q = qs[fitIndex];
        fitCounter.text = $"QUESTION {fitIndex + 1} / {qs.Length}";
        fitProgress.fillAmount = (float)fitIndex / qs.Length;
        fitQuestion.text = q.q;
        fitSub.text = q.sub;
        for (int i = 0; i < 4; i++)
        {
            bool has = i < q.options.Length;
            fitOptionRt[i].gameObject.SetActive(has);
            if (has) fitOptionText[i].text = q.options[i].text;
        }
        StartCoroutine(Punch(fitQuestion.rectTransform, 1.06f, 0.2f));
    }

    void AnswerFit(int option)
    {
        var q = FitTestData.Questions[fitIndex];
        if (option >= q.options.Length) return;
        foreach (var t in q.options[option].tags)
            fitScores[t.key] = (fitScores.TryGetValue(t.key, out var v) ? v : 0) + t.weight;
        StartCoroutine(Punch(fitOptionRt[option], 0.95f, 0.15f));

        fitIndex++;
        if (fitIndex < FitTestData.Questions.Length) { ShowFitQuestion(); return; }
        StartCoroutine(RevealFit());
    }

    IEnumerator RevealFit()
    {
        // Only operatives that are in this build can be your result (falls back to everyone if none match)
        var ranked = FitTestData.Rank(fitScores);
        var playable = ranked.FindAll(kv => FindHeroIndex(kv.Key.name) >= 0);
        if (playable.Count > 0) ranked = playable;
        fitBest = ranked[0].Key;
        var second = ranked.Count > 1 ? ranked[1].Key : null;
        PlayerPrefs.SetString("ns_operative", fitBest.name);
        RefreshWhoAreYou();

        fitProgress.fillAmount = 1;
        yield return Flash(0.5f, 0.3f);
        fitQuestionPanel.gameObject.SetActive(false);
        fitResultPanel.gameObject.SetActive(true);

        Color c = Hex(fitBest.color.TrimStart('#'));
        fitResAccent.color = c;
        fitResName.color = c;
        fitResTag.text = fitBest.tagline.ToUpperInvariant();
        fitResMeta.text = $"{fitBest.role}   ·   {fitBest.faction}   ·   {fitBest.stage}";
        fitResDesc.text = fitBest.desc;
        fitResSecond.text = second != null ? "Close second: <b>" + second.name + "</b>" : "";
        fitPlayText.text = "PLAY AS " + fitBest.name;

        // Name decodes in, letter by letter
        string full = fitBest.name;
        const string glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ#%&*";
        for (int step = 0; step <= full.Length; step++)
        {
            var chars = new char[full.Length];
            for (int k = 0; k < full.Length; k++)
                chars[k] = k < step || full[k] == ' ' ? full[k] : glyphs[UnityEngine.Random.Range(0, glyphs.Length)];
            fitResName.text = new string(chars);
            yield return new WaitForSecondsRealtime(0.045f);
        }
        fitResName.text = full;
        StartCoroutine(Punch(fitResName.rectTransform, 1.15f, 0.3f));
    }

    void RefreshWhoAreYou()
    {
        if (whoResult == null) return;
        string saved = PlayerPrefs.GetString("ns_operative", "");
        if (string.IsNullOrEmpty(saved)) { whoResult.text = "Discover your operative"; whoButtonText.text = "START TEST"; }
        else { whoResult.text = "You are <color=#FF2D78><b>" + saved + "</b></color>"; whoButtonText.text = "RETAKE TEST"; }
    }

    static FitTestData.Operative FindOperative(string heroName)
    {
        string key = Norm(heroName);
        foreach (var op in FitTestData.Operatives) if (Norm(op.name) == key) return op;
        return null;
    }

    int FindHeroIndex(string operativeName)
    {
        string key = Norm(operativeName);
        for (int i = 0; i < HeroCount(); i++) if (Norm(HeroName(i)) == key) return i;
        return -1;
    }

    /// <summary>"RUIN (THE WILDCARD)", "The Shepherd", "Dr. Rot" → comparable keys.</summary>
    static string Norm(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.ToUpperInvariant();
        int paren = s.IndexOf('('); if (paren > 0) s = s.Substring(0, paren);
        if (s.StartsWith("THE ")) s = s.Substring(4);
        var sb = new System.Text.StringBuilder();
        foreach (char c in s) if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  NAVIGATION + ANIMATION
    // ─────────────────────────────────────────────────────────────────────────
    void Go(Page p)
    {
        if (busy) return;
        // The tutorial is mandatory (Dec 20, like Mobile Legends): every way into a match runs through Page.Mode,
        // so until Dr. Rot signs you off, asking for it starts the tutorial instead.
        if (p == Page.Mode && TutorialGate()) return;
        StartCoroutine(SwitchTo(p, 0.25f));
    }

    /// <summary>True (and the tutorial starts) when PLAY is still locked behind the tutorial.</summary>
    bool TutorialGate()
    {
        if (TutorialDirector.Done || TutorialDirector.Requested) return false;
        ShowToast("Finish Dr. Rot's tutorial first. It's short, and it unlocks PLAY.");
        StartTutorial();
        return true;
    }

    IEnumerator SwitchTo(Page p, float dur)
    {
        if (p == current) yield break;
        var from = pages[current]; var to = pages[p];
        if (p == Page.Heroes)
        {
            heroModeLabel.text = browseOnly ? "BROWSING" : mode == MatchMode.Bots ? "VS BOTS" : mode == MatchMode.LanHost ? "PVP · HOSTING"
                               : mode == MatchMode.LanJoin ? "PVP · JOINING" : mode == MatchMode.CodeHost ? "VS A FRIEND · YOUR CODE" : "VS A FRIEND · JOINING";
            foreach (var l in lockLabels) l.text = browseOnly ? "PLAY" : "LOCK IN";
            HideKit(true);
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
        TickLegal();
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
            playGlow.color = new Color(0.4f, 1f, 0.3f, 0.10f + 0.22f * (0.5f + 0.5f * Mathf.Sin(t * 2.2f)));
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

    static IEnumerator FadeIn(Image img, float dur)
    {
        float t = 0f;
        while (t < dur) { t += Time.unscaledDeltaTime; img.color = new Color(1, 1, 1, Mathf.Clamp01(t / dur)); yield return null; }
        img.color = Color.white;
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
        NeonStyle.Glassify(Img(bar, whiteSprite, new Color(0.02f, 0.02f, 0.05f, 0.88f)), Pink);
        Img(R("Line", bar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, 2)), whiteSprite, new Color(Pink.r, Pink.g, Pink.b, 0.6f)).raycastTarget = false;
        Txt(bar, title, 56, Color.white, true).characterSpacing = 12;
        var back = R("Back", bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(130, 0), new Vector2(200, 84));
        Img(back, whiteSprite, new Color(0.05f, 0.05f, 0.1f, 0.9f));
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

    TMP_InputField InputBox(RectTransform parent, Vector2 pos, Vector2 size, string value, string caption = "HOST IP")
    {
        var rt = R("IP", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(rt, whiteSprite, new Color(0.03f, 0.05f, 0.1f, 0.9f));
        Frame(rt, new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f), 2);
        var label = Txt(R("Label", rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-90, 0), new Vector2(160, 50)), caption, 22, new Color(1, 1, 1, 0.5f), true);
        label.alignment = TextAlignmentOptions.Right;
        var textRt = R("Text", rt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30, 0));
        var text = textRt.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = 32; text.alignment = TextAlignmentOptions.Center; text.color = Color.white;
        NeonStyle.StyleText(text, false);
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
        // Glass slab (the panel's own fill, or its Fill/Face child) + a glowing neon rim.
        // The rim Image is returned so callers can show/hide or recolour it.
        var body = parent.GetComponent<Image>();
        if (body == null || body.color.a < 0.01f)
            foreach (Transform ch in parent)
                if ((ch.name == "Fill" || ch.name == "Face") && ch.GetComponent<Image>() != null) { body = ch.GetComponent<Image>(); break; }
        if (body != null && (body.sprite == whiteSprite || body.sprite == null)) NeonStyle.Glassify(body, c);
        var rim = NeonStyle.AddRim(parent, c, thickness);
        NeonStyle.MatchCorners(body, rim.pixelsPerUnitMultiplier);
        return rim;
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
        NeonStyle.StyleText(t);
        return t;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HERO DATA
    // ─────────────────────────────────────────────────────────────────────────
    int HeroCount() => spawner != null ? spawner.heroPrefabs.Count : 0;

    /// <summary>"3v3" or "5v5", whatever MatchSpawner will actually play.</summary>
    string MatchFormat() { int n = spawner != null ? spawner.TeamSize : 5; return $"{n}v{n}"; }

    string HeroName(int i)
    {
        if (spawner == null || i < 0 || i >= spawner.heroPrefabs.Count || spawner.heroPrefabs[i] == null) return "???";
        var h = spawner.heroPrefabs[i].GetComponent<BaseHero>();
        return h != null ? h.heroDisplayName.ToUpperInvariant() : spawner.heroPrefabs[i].name.ToUpperInvariant();
    }

    /// <summary>The hero's name as written on the prefab ("Dr. Rot"), for skins.</summary>
    string HeroDisplayName(int i)
    {
        if (spawner == null || i < 0 || i >= spawner.heroPrefabs.Count || spawner.heroPrefabs[i] == null) return "";
        var h = spawner.heroPrefabs[i].GetComponent<BaseHero>();
        return h != null ? h.heroDisplayName : "";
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
