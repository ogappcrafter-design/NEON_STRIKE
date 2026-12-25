// Assets/Scripts/UI/HUDManager_Updated.cs
// We Who Remain — HUD Manager (Updated)
// Displays: HP bar, MP bar, Neon currency, Corruption stage,
// Corruption Debt bar, respawn timer, game clock, ability cooldowns.
// Uses TextMeshPro instead of legacy UI.Text.
// Replace original HUDManager.cs with this file.

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

public class HUDManager : MonoBehaviour
{
    [Header("Health / Mana")]
    public Image  hpBar;
    public Image  mpBar;
    public TMP_Text hpText;
    public TMP_Text mpText;

    [Header("Neon Currency")]
    public TMP_Text neonText;

    [Header("Corruption")]
    public Image    corruptionBar;        // fill = corruption points toward next stage
    public Image    corruptionDebtBar;    // fill = debt / breakThreshold
    public TMP_Text corruptionStageText;
    public Image    breakIndicator;       // lights up red during The Break

    [Header("Respawn")]
    public GameObject respawnPanel;
    public TMP_Text   respawnTimerText;

    [Header("Game Clock")]
    public TMP_Text gameTimerText;

    [Header("Ability Cooldown Icons (Q W E R)")]
    public Image    qIcon;
    public Image    wIcon;
    public Image    eIcon;
    public Image    rIcon;
    public TMP_Text qCDText;
    public TMP_Text wCDText;
    public TMP_Text eCDText;
    public TMP_Text rCDText;

    [Header("Team Banner")]
    public TMP_Text teamNameText;
    public Image    teamColorBand;
    public Color    architectureColor = new Color(0.6f, 0.85f, 1f);
    public Color    stripColor        = new Color(1f, 0.3f, 0.75f);

    // ── Private ──────────────────────────────────────────────────────────────

    private BaseHero        localHero;
    private CorruptionSystem corruptionSystem;
    private NeonCurrency    neonCurrency;
    private RespawnSystem   respawnSystem;
    [Header("Kill Feed / Toasts")]
    public TMP_Text killFeedText;
    public TMP_Text toastText;
    private static HUDManager instance;
    private readonly System.Collections.Generic.Queue<string> killFeed = new System.Collections.Generic.Queue<string>();
    private float toastHideTime;

    void Awake() { instance = this; ShopManager.LocalPurchased += OnStrikeDose; }
    void OnDestroy() { ShopManager.LocalPurchased -= OnStrikeDose; }

    // ─────────────────────────────────────────────────────────────────────────
    //  LOOK: round buttons, working fill bars, ability names
    // ─────────────────────────────────────────────────────────────────────────

    static readonly string[] Keys = { "Q", "W", "E", "R" };
    private readonly TMP_Text[] keyLabels = new TMP_Text[4];
    private readonly TMP_Text[] nameLabels = new TMP_Text[4];
    private readonly TMP_Text[] manaLabels = new TMP_Text[4];
    private readonly GameObject[] manaPills = new GameObject[4];
    private readonly int[] shownCost = { -1, -1, -1, -1 };
    static readonly Color ManaBlue = new Color(0.42f, 0.72f, 1f);
    static readonly Color NoManaRed = new Color(1f, 0.42f, 0.42f);
    private Image[] icons;
    private TMP_Text[] cdTexts;
    private Color[] readyColors;
    private string namesFor;

    void Start()
    {
        // Fill bars only shrink when the Image has a sprite: give every bar and sweep one
        Sprite white = WorldBars.WhiteSprite();
        foreach (var bar in new[] { hpBar, mpBar, corruptionBar, corruptionDebtBar })
            if (bar != null && bar.sprite == null) bar.sprite = white;

        Sprite circle = Circle();
        icons   = new[] { qIcon, wIcon, eIcon, rIcon };
        cdTexts = new[] { qCDText, wCDText, eCDText, rCDText };
        readyColors = new Color[4];
        for (int i = 0; i < 4; i++)
        {
            if (icons[i] == null) continue;
            icons[i].sprite = circle;
            icons[i].type = Image.Type.Filled; icons[i].fillMethod = Image.FillMethod.Radial360;
            icons[i].fillOrigin = (int)Image.Origin360.Top; icons[i].fillClockwise = true;
            readyColors[i] = icons[i].color;
            var button = icons[i].transform.parent as RectTransform;
            var bg = button != null ? button.GetComponent<Image>() : null;
            if (bg != null) { bg.sprite = circle; bg.color = new Color(0.05f, 0.05f, 0.1f, 0.92f); }
            if (button == null) continue;

            foreach (var t in button.GetComponentsInChildren<TMP_Text>(true))
                if (t != cdTexts[i] && t.text == Keys[i]) keyLabels[i] = t;
            if (keyLabels[i] != null) { keyLabels[i].fontStyle = FontStyles.Bold; keyLabels[i].color = new Color(0.02f, 0.03f, 0.06f, 1f); }
            if (cdTexts[i] != null)
            {
                var r = cdTexts[i].rectTransform; r.anchoredPosition = Vector2.zero;
                cdTexts[i].fontSize = i == 3 ? 50 : 44; cdTexts[i].fontStyle = FontStyles.Bold; cdTexts[i].color = Color.white;
            }

            // Ability name under each button (filled in once we know the hero)
            var nGo = new GameObject("Name", typeof(RectTransform));
            var nrt = nGo.GetComponent<RectTransform>();
            nrt.SetParent(button, false);
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0f); nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0, -6); nrt.sizeDelta = new Vector2(150, 24);
            var nt = nGo.AddComponent<TextMeshProUGUI>();
            nt.fontSize = 17; nt.fontStyle = FontStyles.Bold; nt.alignment = TextAlignmentOptions.Center; nt.color = new Color(1, 1, 1, 0.9f);
            nt.enableAutoSizing = true; nt.fontSizeMin = 11; nt.fontSizeMax = 17; nt.enableWordWrapping = false;
            nt.raycastTarget = false; nt.outlineWidth = 0.25f; nt.outlineColor = new Color32(0, 0, 0, 255);
            nameLabels[i] = nt;

            // Mana cost in a small dark pill at the bottom of the button
            var mGo = new GameObject("Mana", typeof(RectTransform));
            var mrt = mGo.GetComponent<RectTransform>();
            mrt.SetParent(button, false);
            mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0f); mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.anchoredPosition = new Vector2(0, 15); mrt.sizeDelta = new Vector2(60, 26);
            var mbg = mGo.AddComponent<Image>();
            mbg.sprite = circle; mbg.color = new Color(0.02f, 0.05f, 0.14f, 0.94f); mbg.raycastTarget = false;
            var mtGo = new GameObject("Cost", typeof(RectTransform));
            var mtrt = mtGo.GetComponent<RectTransform>();
            mtrt.SetParent(mrt, false);
            mtrt.anchorMin = Vector2.zero; mtrt.anchorMax = Vector2.one; mtrt.offsetMin = Vector2.zero; mtrt.offsetMax = Vector2.zero;
            var mt = mtGo.AddComponent<TextMeshProUGUI>();
            mt.fontSize = 18; mt.fontStyle = FontStyles.Bold; mt.alignment = TextAlignmentOptions.Center;
            mt.color = ManaBlue; mt.raycastTarget = false; mt.enableWordWrapping = false;
            manaLabels[i] = mt; manaPills[i] = mGo;
            mGo.SetActive(false);
        }

        // Round attack button and joystick
        foreach (var atk in FindObjectsOfType<AttackButton>())
        {
            var img = atk.GetComponent<Image>();
            if (img != null) img.sprite = circle;
        }
        foreach (var joy in FindObjectsOfType<VirtualJoystick>())
        {
            if (joy.joystickBackground != null && joy.joystickBackground.GetComponent<Image>() != null) joy.joystickBackground.GetComponent<Image>().sprite = circle;
            if (joy.joystickHandle != null && joy.joystickHandle.GetComponent<Image>() != null) joy.joystickHandle.GetComponent<Image>().sprite = circle;
        }

        // Player panel: Kayla's kit profile frame with your portrait, glass bars beside it
        BuildPlayerPanel();

        // Glass orbs, glossy bars and word-art labels over the whole HUD
        NeonStyle.PolishHud(transform);
        if (toastText != null)
        {
            toastRibbon = NeonStyle.Ribbon((RectTransform)toastText.transform.parent, NeonUi.Cyan);
            if (toastRibbon != null) toastRibbon.gameObject.SetActive(toastText.gameObject.activeSelf);
        }

        // In-match shop (built after the polish pass so it isn't styled twice)
        shopUI = ShopUI.Create((RectTransform)transform);

        // League-style minimap (top-right) and RECALL button; the kill feed moves under the minimap
        MinimapUI.Create((RectTransform)transform);
        RecallButtonUI.Create((RectTransform)transform);
        if (killFeedText != null)
        {
            // The label is a stretched child of its frame: moving the child (as before) threw it into the
            // middle of the screen next to your hero. Re-home it on the HUD, pinned under the minimap.
            var kf = killFeedText.rectTransform;
            kf.SetParent(transform, false);
            kf.anchorMin = kf.anchorMax = new Vector2(1, 1);
            kf.pivot = new Vector2(1, 1);
            kf.anchoredPosition = new Vector2(-28, -(28 + 340 + 14));   // minimap: 28 px margin, 340 px square
            kf.sizeDelta = new Vector2(520, 150);
            killFeedText.alignment = TMPro.TextAlignmentOptions.TopRight;
            killFeedText.enableAutoSizing = false;
            killFeedText.raycastTarget = false;
            killFeedText.text = "";
        }
        AbilityRankUI.AttachAll(transform);    // rank pips, + skill point badges, locked look
        MatchMenu.Create();                    // ≡ by the clock: resume, surrender vote, leave match
        if (GetComponent<MatchConduct>() == null) gameObject.AddComponent<MatchConduct>();   // AFK + leave penalty
        shopUI.transform.SetAsLastSibling();   // the market opens over everything

        // First-time walkthrough with Dr. Rot
        if (TutorialDirector.Requested) TutorialDirector.Create();
    }

    ShopUI shopUI;
    Image toastRibbon;

    // ── Player panel (top-left) ───────────────────────────────────────────────
    // Kayla's sci-fi kit: the character profile frame (green, three stripes) around your portrait, a glass level
    // plate on its corner, and the HP / mana / corruption / debt glass tubes stacked beside it.
    static readonly Color YouGreen = new Color(0.22f, 1f, 0.08f);
    Image portraitImg;
    TMP_Text levelText;
    string portraitFor;
    int shownLevel = -1;

    void BuildPlayerPanel()
    {
        var hud = (RectTransform)transform;
        var frameSprite = NeonStyle.Kit("ProfileFrame");
        if (frameSprite != null)
        {
            var fr = UiRect("ProfileFrame", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20 + 75, -(14 + 89)), new Vector2(150, 178));
            var maskSprite = NeonStyle.Kit("ProfileMask");
            var inner = UiRect("Inside", fr, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var mi = inner.gameObject.AddComponent<Image>();
            mi.sprite = maskSprite != null ? maskSprite : WorldBars.WhiteSprite();
            mi.color = new Color(0.03f, 0.06f, 0.1f, 0.9f); mi.raycastTarget = false;
            if (maskSprite != null) inner.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var pr = UiRect("Portrait", inner, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 150));
            pr.pivot = new Vector2(0.5f, 1f); pr.anchoredPosition = Vector2.zero;
            portraitImg = pr.gameObject.AddComponent<Image>(); portraitImg.raycastTarget = false; portraitImg.enabled = false;
            var gloss = NeonStyle.AddGloss(inner); gloss.color = new Color(1, 1, 1, 0.55f);
            var frame = UiRect("Frame", fr, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fi = frame.gameObject.AddComponent<Image>(); fi.sprite = frameSprite; fi.color = YouGreen; fi.raycastTarget = false;

            var lv = UiRect("Level", fr, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26, 30), new Vector2(46, 40));
            var lbg = lv.gameObject.AddComponent<Image>(); lbg.color = new Color(0.02f, 0.06f, 0.03f, 0.95f); lbg.raycastTarget = false;
            NeonStyle.Glassify(lbg, YouGreen);
            var lrim = NeonStyle.AddRim(lv, YouGreen, 2f);
            NeonStyle.MatchCorners(lbg, lrim.pixelsPerUnitMultiplier);
            var lt = UiRect("Text", lv, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            levelText = lt.gameObject.AddComponent<TextMeshProUGUI>();
            levelText.text = "1"; levelText.fontSize = 28; levelText.fontStyle = FontStyles.Bold; levelText.color = Color.white;
            levelText.alignment = TextAlignmentOptions.Center; levelText.raycastTarget = false; levelText.enableWordWrapping = false;
        }

        // Bars beside the frame (left edge at x = 186), as glass tubes. HP gets ticks every 250 and a damage trail.
        const float x0 = 186f;
        PlaceBar(hpBar, x0, -40, 470, 34);
        PlaceBar(mpBar, x0, -76, 430, 18);
        PlaceBar(corruptionBar, x0, -110, 290, 14);
        PlaceBar(corruptionDebtBar, x0, -133, 290, 10);
        Dress(hpBar, YouGreen, true, () => localHero != null ? localHero.maxHP.Value : 0f);
        Dress(mpBar, ManaBlue, true, null);
        Dress(corruptionBar, corruptionBar != null ? corruptionBar.color : Color.magenta, false, null);
        Dress(corruptionDebtBar, corruptionDebtBar != null ? corruptionDebtBar.color : new Color(1f, 0.5f, 0.1f), false, null);
        if (hpText != null) { hpText.fontSize = 22; hpText.alignment = TextAlignmentOptions.Center; }
        if (mpText != null) { mpText.fontSize = 15; mpText.alignment = TextAlignmentOptions.Center; }
        // Corruption stage and DEBT read to the right of their thin bars
        OutsideLabel(corruptionStageText, 20);
        if (corruptionDebtBar != null)
            foreach (var t in corruptionDebtBar.transform.parent.GetComponentsInChildren<TMP_Text>(true)) { OutsideLabel(t, 16); t.text = "DEBT"; }
        if (neonText != null)
        {
            var n = neonText.rectTransform.parent as RectTransform ?? neonText.rectTransform;
            n.anchorMin = n.anchorMax = new Vector2(0, 1); n.pivot = new Vector2(0, 0.5f);
            n.anchoredPosition = new Vector2(x0, -172); n.sizeDelta = new Vector2(300, 46);
            neonText.alignment = TextAlignmentOptions.Left; neonText.fontSize = 34;
        }
        if (breakIndicator != null)
        {
            var b = breakIndicator.rectTransform;
            b.anchorMin = b.anchorMax = new Vector2(0, 1); b.pivot = new Vector2(0, 0.5f);
            b.anchoredPosition = new Vector2(x0 + 380, -122); b.sizeDelta = new Vector2(120, 36);
        }
    }

    static void PlaceBar(Image fill, float left, float centerY, float width, float height)
    {
        var track = fill != null ? fill.transform.parent as RectTransform : null;
        if (track == null) return;
        track.anchorMin = track.anchorMax = new Vector2(0, 1); track.pivot = new Vector2(0, 0.5f);
        track.anchoredPosition = new Vector2(left, centerY); track.sizeDelta = new Vector2(width, height);
    }

    static void Dress(Image fill, Color c, bool trail, System.Func<float> tickMax)
    {
        if (fill == null) return;
        NeonStyle.DressBar(fill, c, trail, tickMax, 0f, fill.rectTransform.parent is RectTransform p && p.sizeDelta.y < 16f ? 0.6f : 1f,
                           fill.rectTransform.parent is RectTransform q && q.sizeDelta.y < 16f ? 1.5f : 2f);
        if (fill.GetComponent<GlassMark>() == null) fill.gameObject.AddComponent<GlassMark>();
        var track = fill.transform.parent;
        if (track != null && track.GetComponent<GlassMark>() == null) track.gameObject.AddComponent<GlassMark>();
    }

    static void OutsideLabel(TMP_Text t, float size)
    {
        if (t == null) return;
        var r = t.rectTransform;
        r.anchorMin = new Vector2(1, 0.5f); r.anchorMax = new Vector2(1, 0.5f); r.pivot = new Vector2(0, 0.5f);
        r.anchoredPosition = new Vector2(10, 0); r.sizeDelta = new Vector2(240, 26);
        t.alignment = TextAlignmentOptions.Left; t.fontSize = size; t.enableAutoSizing = false; t.enableWordWrapping = false;
    }

    static RectTransform UiRect(string name, RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    /// <summary>Your portrait and level in the profile frame (once the hero is known, and on level-up).</summary>
    void UpdatePlayerPanel()
    {
        if (localHero == null) return;
        if (portraitImg != null && portraitFor != localHero.heroDisplayName)
        {
            portraitFor = localHero.heroDisplayName;
            // Wearing a store skin? Show that. (localHero is the skin's prefab, so its name says so.)
            var skin = NeonStore.Find(NeonStore.EquippedSkin(portraitFor));
            var skinTex = skin != null && localHero.name.Contains("_skin_" + skin.id) ? Resources.Load<Texture2D>(skin.ArtPath) : null;
            var sp = skinTex != null ? Sprite.Create(skinTex, new Rect(0, (skinTex.height - skinTex.width) * 0.85f, skinTex.width, skinTex.width), new Vector2(0.5f, 0.5f), 100f)   // square, keeps the face
                                     : MinimapUI.HeroPortrait(portraitFor);
            portraitImg.sprite = sp; portraitImg.enabled = sp != null;
        }
        if (levelText != null && localHero.level.Value != shownLevel)
        {
            shownLevel = localHero.level.Value;
            levelText.text = shownLevel.ToString();
        }
    }

    // ── Jungle buff chips (ATK / DEF countdowns under the SHOP button) ─────────
    float atkUntil, defUntil;
    TMPro.TMP_Text atkChip, defChip;

    public void ShowJungleBuff(bool atk, bool def, float duration)
    {
        if (atkChip == null) atkChip = BuffChip("ATK", new Vector2(125, -342), new Color(1f, 0.45f, 0.12f));
        if (defChip == null) defChip = BuffChip("DEF", new Vector2(280, -342), new Color(0.2f, 0.8f, 1f));
        if (atk) { atkUntil = Time.time + duration; NeonZap.Fire((RectTransform)atkChip.transform.parent, new Color(1f, 0.45f, 0.12f), 0.8f); }
        if (def) { defUntil = Time.time + duration; NeonZap.Fire((RectTransform)defChip.transform.parent, new Color(0.2f, 0.8f, 1f), 0.8f); }
        TickJungleBuffs();
    }

    // ── STRIKE dose chips (magenta countdowns under the jungle buff chips) ───
    static readonly Color StrikeMagenta = new Color(0.86f, 0.12f, 0.62f);
    class DoseChip { public string id, label; public float until; public TMPro.TMP_Text text; }
    readonly System.Collections.Generic.List<DoseChip> doseChips = new System.Collections.Generic.List<DoseChip>();

    void OnStrikeDose(string itemId)
    {
        var item = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItem(itemId) : null;
        if (item == null || item.dose == null || item.dose.seconds <= 0f) return;
        DoseChip c = null;
        foreach (var d in doseChips) if (d.id == itemId) c = d;
        if (c == null)
        {
            c = new DoseChip { id = itemId, label = string.IsNullOrEmpty(item.dose.label) ? item.displayName.ToUpperInvariant() : item.dose.label };
            c.text = BuffChip(c.label, Vector2.zero, StrikeMagenta, 250f);
            c.text.fontSize = 22;
            doseChips.Add(c);
        }
        c.until = Time.time + item.dose.seconds;
        TickStrikeDoses();
        NeonZap.Fire((RectTransform)c.text.transform.parent, StrikeMagenta, 0.8f);
    }

    /// <summary>Running doses, two per row under ATK / DEF. They all end when you die.</summary>
    void TickStrikeDoses()
    {
        bool dead = localHero != null && localHero.IsDead;
        int k = 0;
        foreach (var c in doseChips)
        {
            if (dead) c.until = 0f;
            TickChip(c.text, c.label, c.until);
            if (c.until <= Time.time) continue;
            ((RectTransform)c.text.transform.parent).anchoredPosition = new Vector2(177f + (k % 2) * 260f, -404f - (k / 2) * 62f);
            k++;
        }
    }

    TMPro.TMP_Text BuffChip(string label, Vector2 pos, Color c, float width = 146f)
    {
        var rt = new GameObject(label + " Buff", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(width, 54);
        var bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        bg.color = new Color(c.r * 0.15f, c.g * 0.15f, c.b * 0.15f, 0.92f); bg.raycastTarget = false;
        NeonStyle.Glassify(bg, c);
        NeonStyle.AddRim(rt, c, 2f);
        var trt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        trt.SetParent(rt, false); trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.sizeDelta = Vector2.zero;
        var t = trt.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
        t.fontSize = 28; t.color = c; t.alignment = TMPro.TextAlignmentOptions.Center; t.raycastTarget = false; t.fontStyle = TMPro.FontStyles.Bold;
        NeonStyle.StyleText(t, false);
        rt.gameObject.SetActive(false);
        return t;
    }

    void TickJungleBuffs()
    {
        TickChip(atkChip, "ATK", atkUntil);
        TickChip(defChip, "DEF", defUntil);
    }

    static void TickChip(TMPro.TMP_Text chip, string label, float until)
    {
        if (chip == null) return;
        float left = until - Time.time;
        var go = chip.transform.parent.gameObject;
        if (left <= 0f) { if (go.activeSelf) go.SetActive(false); return; }
        if (!go.activeSelf) go.SetActive(true);
        chip.text = $"{label} ▲ {Mathf.CeilToInt(left)}";
        // Blink the last 5 seconds
        chip.alpha = left > 5f ? 1f : 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 6f));
    }

    static Sprite circleSprite;
    static Sprite Circle()
    {
        if (circleSprite != null) return circleSprite;
        const int N = 256;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[N * N];
        float c = (N - 1) / 2f, rad = N / 2f - 1.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                byte a = (byte)(Mathf.Clamp01(rad - d + 0.5f) * 255f);   // smooth 1-pixel edge
                px[y * N + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px); tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        return circleSprite;
    }

    /// <summary>Ability names under the buttons, from the hero's kit.</summary>
    void UpdateAbilityNames()
    {
        string key = localHero.heroDisplayName;
        if (key == namesFor) return;
        namesFor = key;
        var sb = new System.Text.StringBuilder();
        foreach (char ch in key.ToUpperInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        var kit = HeroKits.Get(sb.ToString());
        for (int i = 0; i < 4; i++)
            if (nameLabels[i] != null)
                nameLabels[i].text = kit != null && kit.abilities != null && kit.abilities.Length > i + 1 ? kit.abilities[i + 1].name.ToUpperInvariant() : "";
    }

    public static HUDManager Instance => instance;

    /// <summary>Instance form used by heroes and the shop.</summary>
    public void ShowSystemMessage(string message) => PostToast(message);

    /// <summary>Called from BaseHero on every client when a hero dies.</summary>
    public static void PostKillFeed(string killer, string victim)
    {
        if (instance == null || instance.killFeedText == null) return;
        instance.killFeed.Enqueue($"<color=#FF2D78>{killer}</color> killed <color=#00F0FF>{victim}</color>");
        instance.killFeedTimes.Enqueue(Time.time);
        while (instance.killFeed.Count > 4) { instance.killFeed.Dequeue(); instance.killFeedTimes.Dequeue(); }
        instance.killFeedText.text = string.Join("\n", instance.killFeed);
    }

    const float KillFeedSeconds = 8f;
    private readonly System.Collections.Generic.Queue<float> killFeedTimes = new System.Collections.Generic.Queue<float>();

    /// <summary>Each kill line goes away after a few seconds, oldest first.</summary>
    void TickKillFeed()
    {
        if (killFeedText == null || killFeedTimes.Count == 0) return;
        bool changed = false;
        while (killFeedTimes.Count > 0 && Time.time - killFeedTimes.Peek() > KillFeedSeconds)
        { killFeedTimes.Dequeue(); killFeed.Dequeue(); changed = true; }
        if (changed) killFeedText.text = string.Join("\n", killFeed);
    }

    /// <summary>Short centered message: level ups, objective alerts, shop errors.</summary>
    public static void PostToast(string message, float seconds = 2.5f)
    {
        if (instance == null || instance.toastText == null) return;
        instance.toastText.text = message;
        instance.toastText.gameObject.SetActive(true);
        if (instance.toastRibbon != null) instance.toastRibbon.gameObject.SetActive(true);
        instance.toastHideTime = Time.time + seconds;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UPDATE
    // ─────────────────────────────────────────────────────────────────────────

    void Update()
    {
        TryFindLocalHero();
        if (localHero == null) return;
        UpdatePlayerPanel();

        UpdateHealthMana();
        UpdateNeon();
        UpdateCorruption();
        UpdateRespawn();
        UpdateGameClock();
        UpdateAbilityCooldowns();
        UpdateAbilityNames();
        UpdateTeamBanner();
        TickJungleBuffs();
        TickStrikeDoses();
        TickKillFeed();
        if (toastText != null && toastText.gameObject.activeSelf && Time.time > toastHideTime)
        {
            toastText.gameObject.SetActive(false);
            if (toastRibbon != null) toastRibbon.gameObject.SetActive(false);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  FIND LOCAL HERO
    // ─────────────────────────────────────────────────────────────────────────

    private void TryFindLocalHero()
    {
        if (localHero != null) return;

        if (NetworkManager.Singleton == null ||
            NetworkManager.Singleton.LocalClient == null ||
            NetworkManager.Singleton.LocalClient.PlayerObject == null)
            return;

        GameObject playerObj = NetworkManager.Singleton.LocalClient.PlayerObject.gameObject;
        localHero        = playerObj.GetComponent<BaseHero>();
        corruptionSystem = playerObj.GetComponent<CorruptionSystem>();
        neonCurrency     = playerObj.GetComponent<NeonCurrency>();
        respawnSystem    = playerObj.GetComponent<RespawnSystem>();

        // Set team color
        NeonTeam team = localHero != null ? localHero.Team : NeonTeam.None;

        if (teamColorBand != null)
            teamColorBand.color = team == NeonTeam.Architecture ? architectureColor : stripColor;
        if (teamNameText != null)
            teamNameText.text = team == NeonTeam.Architecture ? "THE ARCHITECTURE" : "THE STRIP";
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UI UPDATE METHODS
    // ─────────────────────────────────────────────────────────────────────────

    private void UpdateHealthMana()
    {
        if (hpBar != null && localHero.maxHP.Value > 0)
            hpBar.fillAmount = localHero.currentHP.Value / localHero.maxHP.Value;

        if (hpText != null)
            hpText.text = $"{Mathf.CeilToInt(localHero.currentHP.Value)} / {Mathf.CeilToInt(localHero.maxHP.Value)}";

        if (mpBar != null && localHero.maxMP.Value > 0)
            mpBar.fillAmount = localHero.currentMP.Value / localHero.maxMP.Value;

        if (mpText != null)
            mpText.text = $"{Mathf.CeilToInt(localHero.currentMP.Value)} / {Mathf.CeilToInt(localHero.maxMP.Value)}";
    }

    private void UpdateNeon()
    {
        if (neonText == null || neonCurrency == null) return;
        neonText.text = $"{Mathf.FloorToInt(neonCurrency.neon.Value):N0} ¢";
        if (shopUI != null) shopUI.TickPip();
    }

    private void UpdateCorruption()
    {
        if (corruptionSystem == null) return;

        CorruptionStageData current = corruptionSystem.GetCurrentStageData();
        int stageIdx = corruptionSystem.currentStageIndex.Value;

        // Stage name
        if (corruptionStageText != null)
            corruptionStageText.text = current.stageName.ToUpper();

        // Corruption progress bar toward next stage
        if (corruptionBar != null)
        {
            bool isMaxStage = stageIdx >= corruptionSystem.stages.Length - 1;
            if (isMaxStage)
            {
                corruptionBar.fillAmount = 1f;
            }
            else
            {
                float currentReq = current.corruptionPointsRequired;
                float nextReq    = corruptionSystem.stages[stageIdx + 1].corruptionPointsRequired;
                float progress   = (corruptionSystem.corruptionPoints.Value - currentReq) / (nextReq - currentReq);
                corruptionBar.fillAmount = Mathf.Clamp01(progress);
            }
        }

        // Debt bar
        if (corruptionDebtBar != null)
        {
            float debtRatio = corruptionSystem.corruptionDebt.Value / corruptionSystem.breakThreshold;
            corruptionDebtBar.fillAmount = Mathf.Clamp01(debtRatio);
            corruptionDebtBar.color = Color.Lerp(Color.yellow, Color.red, debtRatio);
        }

        // Break indicator
        if (breakIndicator != null)
        {
            breakIndicator.gameObject.SetActive(corruptionSystem.isInBreak.Value);
        }
    }

    private void UpdateRespawn()
    {
        if (respawnSystem == null || respawnPanel == null) return;

        bool dead = respawnSystem.isDead.Value;
        respawnPanel.SetActive(dead);

        if (dead && respawnTimerText != null)
        {
            float t = respawnSystem.respawnTimer.Value;
            respawnTimerText.text = $"RESPAWNING IN {Mathf.CeilToInt(t)}s";
        }
    }

    private void UpdateGameClock()
    {
        if (gameTimerText == null || GameManager.Instance == null) return;
        gameTimerText.text = GameManager.Instance.GetFormattedGameTime();
    }

    private void UpdateAbilityCooldowns()
    {
        if (icons == null) return;
        for (int i = 0; i < 4; i++)
            SetCooldownUI(i, localHero.HudCooldownRatio(i), localHero.HudCooldownSeconds(i));
    }

    /// <summary>Ready: bright disc with the key letter. Cooling down: the disc refills clockwise,
    /// dimmed, with the seconds left in the middle.</summary>
    private void SetCooldownUI(int i, float ratio, float seconds)
    {
        var icon = icons[i];
        if (icon == null) return;
        bool onCD = ratio > 0.001f;
        Color ready = readyColors != null ? readyColors[i] : Color.white;

        // Mana: cost in the pill; a ready ability you can't afford turns slate blue with a red cost
        float cost = localHero != null ? localHero.GetManaCost(i) : 0f;
        bool cantAfford = !onCD && cost > 0f && localHero.currentMP.Value < cost;
        int costInt = Mathf.RoundToInt(cost);
        if (manaLabels[i] != null && shownCost[i] != costInt)
        {
            shownCost[i] = costInt;
            manaLabels[i].text = costInt > 0 ? costInt.ToString() : "";
            if (manaPills[i] != null) manaPills[i].SetActive(costInt > 0);
        }
        if (manaLabels[i] != null) manaLabels[i].color = cantAfford ? NoManaRed : ManaBlue;

        icon.color = onCD ? new Color(ready.r * 0.45f, ready.g * 0.45f, ready.b * 0.45f, 0.9f)
                   : cantAfford ? new Color(0.27f, 0.35f, 0.6f, 0.95f)
                   : ready;
        icon.fillAmount = 1f - Mathf.Clamp01(ratio);
        if (keyLabels[i] != null) keyLabels[i].enabled = !onCD;
        var label = cdTexts[i];
        if (label != null)
            label.text = !onCD ? "" : seconds <= 0f ? "" : seconds < 1f ? seconds.ToString("0.0") : Mathf.CeilToInt(seconds).ToString();
    }

    private void UpdateTeamBanner()
    {
        NeonTeam team = localHero.Team;
        if (teamColorBand != null) teamColorBand.color = team == NeonTeam.Architecture ? architectureColor : stripColor;
        if (teamNameText != null) teamNameText.text = team == NeonTeam.Architecture ? "THE ARCHITECTURE" : team == NeonTeam.TheStrip ? "THE STRIP" : "";
    }
}
