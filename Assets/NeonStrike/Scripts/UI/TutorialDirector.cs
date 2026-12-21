using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The first-time walkthrough, taught by DR. ROT in a bots match. MANDATORY (Dec 20): FIND MATCH and TRAINING
/// stay locked until it's done, there is no skip, and it ends by going back to the menu (no full match).
/// The player always pilots CATHEDRAL (sturdy, simple) so every line fits.
/// Covers moving (same speed for all; boots are the only speed), the minimap, skill points, lanes and last hits,
/// quick-cast vs drag-aiming (and lock-on), mana/cooldowns, tower rules, the jungle and its buffs, The Channel
/// and the STRIKE Surge, Corruption + Debt, the ultimate, recall + fountain, the shop, and how you win.
/// Stuck on a task for 90 s (a camp already dead, a tower out of reach)? A MOVE ON button appears.
///
/// Portrait: Resources/Tutorial/DrRot_&lt;expression&gt;.png, framed busts at 472x512
/// (2x the 236x256 frame): explaining, scheming, boasting, arguing, pondering, dismissive,
/// manic_joy, rage, shock, terror, despair, disgust. Full-body versions of the same poses
/// live in Art/DrRot/Poses. A missing one falls back to explaining, then his roster portrait.
/// </summary>
public class TutorialDirector : MonoBehaviour
{
    // ── Set by the menu before the match starts ──────────────────────────────
    public static bool Requested;
    public static bool Active { get; private set; }
    public static TutorialDirector Instance { get; private set; }
    public const string HeroName = "CATHEDRAL";
    public const string DoneKey = "ns_tutorial_done";
    public static bool Done => PlayerPrefs.GetInt(DoneKey, 0) == 1;

    /// <summary>Robot playtest: every line and objective passes by itself.</summary>
    public static bool AutoPilot;
    public string CurrentStep { get; private set; } = "";
    public bool Finished { get; private set; }

    static readonly Color Toxic = new Color(0.45f, 1f, 0.25f);
    static readonly Color Gold  = new Color(1f, 0.84f, 0.25f);

    // UI
    RectTransform canvasRt, box, objective, highlight;
    Image portrait, highlightRing;
    TMP_Text body, nameplate, tapHint, objectiveText, skipText;
    bool tapped;
    RectTransform highlightTarget;

    // Shop coach (Dec 21, Kayla: Dr. Rot's box sat over the shop, so you couldn't see the boots to buy them)
    RectTransform shopCoach;
    TMP_Text shopCoachText;
    ShopUI shopUi;
    bool shopDocked;
    int coachStage = -1;
    readonly Dictionary<string, Sprite> faces = new Dictionary<string, Sprite>();

    // World guide
    GameObject guide;
    LineRenderer guideRing, guideArrow;
    Vector3? guideTarget;

    // Progress counters (server events)
    int lastHits, takedowns, camps;
    bool recalled, bought;
    readonly HashSet<int> casts = new HashSet<int>();

    // ─────────────────────────────────────────────────────────────────────────
    public static TutorialDirector Create()
    {
        Requested = false;
        var go = new GameObject("TutorialDirector");
        var d = go.AddComponent<TutorialDirector>();
        d.BuildUi();
        return d;
    }

    void Awake() { Instance = this; Active = true; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Active = false;
        BotBrain.HoldAll = false;
        NeonCurrency.MinionLastHit -= OnLastHit;
        NeonCurrency.HeroTakedown -= OnTakedown;
        JungleCamp.Slain -= OnCampSlain;
        ShopManager.LocalPurchased -= OnBought;
        if (guide != null) Destroy(guide);
    }

    void Start()
    {
        NeonCurrency.MinionLastHit += OnLastHit;
        NeonCurrency.HeroTakedown += OnTakedown;
        JungleCamp.Slain += OnCampSlain;
        ShopManager.LocalPurchased += OnBought;
        BotBrain.HoldAll = true;   // everyone waits at the fountain until the team-fight lesson
        StartCoroutine(Run());
    }

    // ── Hooks ────────────────────────────────────────────────────────────────
    static BaseHero Me()
    {
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        return po != null ? po.GetComponent<BaseHero>() : null;
    }
    void OnLastHit(NeonCurrency nc) { var me = Me(); if (me != null && nc != null && nc.gameObject == me.gameObject) lastHits++; }
    void OnTakedown(NeonCurrency nc) { var me = Me(); if (me != null && nc != null && nc.gameObject == me.gameObject) takedowns++; }
    void OnCampSlain(JungleCamp c, BaseHero killer) { if (killer != null && killer == Me()) camps++; }
    void OnBought(string id) => bought = true;
    void OnCast(int slot) => casts.Add(slot);
    void OnRecalled(Vector3 a, Vector3 b) => recalled = true;

    // ─────────────────────────────────────────────────────────────────────────
    //  THE LESSON PLAN
    // ─────────────────────────────────────────────────────────────────────────
    IEnumerator Run()
    {
        // Wait for our hero to exist
        float wait = 0f;
        while (Me() == null && wait < 20f) { wait += Time.deltaTime; yield return null; }
        var me = Me();
        if (me == null) { Finish(false); yield break; }
        me.ServerCasting += OnCast;
        me.RecallCompleted += OnRecalled;
        yield return new WaitForSeconds(1.0f);

        // Dec 20: mandatory (PLAY stays locked until this is done) and brief: one idea per line, every
        // control used once for real, then straight back to the menu. No full match required.

        // 1 ─ Introduction
        Step("intro");
        yield return Say("scheming", "A fresh subject. <b>Wunderbar.</b> I am <color=#73FF40>DR. ROT</color>, inventor of STRIKE. You are <color=#FFD240>CATHEDRAL</color>: very hard to break. This will be quick. Mostly.");

        // 2 ─ Movement
        Step("move");
        Vector3 start = me.transform.position;
        yield return Task("explaining", "Left thumb on the <b>joystick</b> to walk. Everyone runs at the <b>same speed</b>; only <b>boots</b> from the shop make you faster.",
                          "Walk with the joystick", "Joystick", null,
                          () => Flat(me.transform.position - start) > 6f);

        // 3 ─ Minimap
        Step("minimap");
        float peekHeld = 0f;
        var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        yield return Task("explaining", "Top right: the <b>minimap</b>. Allies cyan, enemies red, you gold. <b>Hold a finger on it</b> to peek anywhere.",
                          "Hold a finger on the minimap", "Minimap", null,
                          () => { if (cam != null && cam.IsPeeking) peekHeld += Time.deltaTime; return peekHeld > 0.4f; });

        // 4 ─ Skill points
        Step("rank");
        yield return Task("explaining", "Abilities start <b>locked</b>. Every level gives a <b>skill point</b>: tap the glowing <color=#73FF40>+</color> above <b>Q</b> to learn <b>The Signal</b>.",
                          "Tap the + above Q", "Ability Q/RankUp", null,
                          () => me.AbilityRank(0) >= 1 || (me.skillPoints.Value == 0 && me.AbilityRank(1) + me.AbilityRank(2) > 0));
        yield return Praise("boasting", "Each ability ranks up to <b>five</b>. The ultimate, <b>R</b>, opens at level <b>6</b>. When a <color=#73FF40>+</color> glows, spend it.");

        // 5 ─ Lane + minions
        Step("lane");
        Vector3 lanePoint = LanePoint(me);
        yield return Task("explaining", "<b>Three lanes</b>, each guarded by <b>towers</b>. Follow the green ring to the <b>middle lane</b>.",
                          "Walk to the green ring", null, lanePoint,
                          () => Flat(me.transform.position - lanePoint) < 7f);
        Step("minions");
        lastHits = 0;
        yield return Task("arguing", "<b>Minions</b> march down every lane. Hold <b>ATTACK</b> near enemy ones and land the <b>killing blow</b>: the last hit pays <color=#FFD240>Neon ¢</color>.",
                          () => $"Last-hit enemy minions ({Mathf.Min(lastHits, 2)}/2)", "Attack", null,
                          () => lastHits >= 2);

        // 6 ─ Abilities: quick cast, then aim it yourself
        Step("ability");
        casts.Clear();
        yield return Task("explaining", "<b>Tap Q</b> near enemies. A quick tap <b>aims for you</b>: the closest enemy operative first, otherwise the nearest minion.",
                          "Tap Q near enemies", "Ability Q", null,
                          () => casts.Contains(0));
        Step("aim");
        casts.Clear();
        int aimed0 = AbilityButton.AimedReleases;
        yield return Task("pondering", "Now <b>aim it yourself</b>. Press Q and <b>drag</b>: a cyan line shows where it lands, drag further to reach further. It turns <color=#FF4FA0>pink</color> when it locks onto an enemy operative. <b>Let go</b> to fire.",
                          "Drag from Q to aim, then let go", "Ability Q", null,
                          () => AbilityButton.AimedReleases > aimed0 && casts.Count > 0);
        yield return Say("explaining", "Abilities cost <color=#00F0FF>mana</color>: the blue number on each button. The countdown on a button is its cooldown. New points go into <b>W</b> and <b>E</b> as you level.", "Ability Q");

        // 7 ─ Towers
        Step("tower");
        var tower = NearestEnemyTower(me);
        float towerHp = tower != null ? tower.currentHP.Value : 0f;
        yield return Task("terror", "<b>Towers</b> shoot enemy <b>minions first</b>, then you, harder with every shot. Hit an enemy operative under their tower and it turns on <b>you</b>. Walk in behind your minions and hit it.",
                          "Hit an enemy tower behind your minions", null, tower != null ? tower.transform.position : (Vector3?)null,
                          () => tower == null || tower.isDestroyed.Value ||
                                (tower.currentHP.Value < towerHp - 1f && Flat(tower.transform.position - me.transform.position) < 14f));
        yield return Praise("boasting", "Break the towers lane by lane and you reach their base. More on that at the end.");

        // 8 ─ Jungle
        Step("jungle");
        camps = 0;
        var camp = NearestOwnCamp(me);
        yield return Task("disgust", "Between the lanes: the <b>jungle</b>. My earlier work. Kill a creature for Neon and a buff: <color=#FF8C20>ATK</color> hits harder, <color=#33CCFF>DEF</color> takes less. The big ones, like the <b>Emerald Blade</b>, buff your <b>whole team</b>.",
                          "Slay a jungle monster", null, camp != null ? camp.transform.position : (Vector3?)null,
                          () => camps > 0);
        yield return Say("manic_joy", "And at <b>8:00</b>, <color=#FFB830>RUBBLE</color> wakes in his pit by the river. My finest rat. Take him <b>together</b>: whoever kills him, their whole team gets stronger. Whoever doesn't... regrets it.");

        // 9 ─ The Channel + STRIKE Surge
        Step("channel");
        Guide(NearestChannel(me));
        yield return Say("pondering", "That rainbow river is <b>The Channel</b>: liquid <color=#FF2D78>STRIKE</color>. While your Corruption is at stage zero it <b>burns</b> you. From stage one on, you're immune.");
        yield return Say("terror", "Every <b>seven minutes</b>: a <color=#FF2D78>STRIKE SURGE</color>. A countdown appears under the clock, a siren winds up at ten seconds, then the river floods and burns <b>twice</b> as hard for 45 seconds. Clean? Get out.", "Clock");
        Guide(null);

        // 10 ─ Corruption + Debt
        Step("corruption");
        yield return Say("pondering", "Top left: <color=#BF00FF>CORRUPTION</color>. Fighting fills it; five stages, each stronger and stranger.", "CORRUPTION Bar");
        yield return Say("despair", "Under it, <color=#FF8C20>DEBT</color>: borrowed power. Let it reach one hundred and <b>The Break</b> hits you mid-fight. Watch it.", "DEBT Bar");

        // 11 ─ Ultimate
        Step("ultimate");
        while (me.level.Value < 6) me.AddXP(me.XpToNextLevel - me.xp.Value + 1f);
        yield return Task("scheming", "I accelerated your growth. Don't ask. <b>Level six!</b> Put a point into <b>R</b>, your <b>ultimate</b>.",
                          "Tap the + above R", "Ability R/RankUp", null,
                          () => me.AbilityRank(3) >= 1);
        casts.Clear();
        yield return Task("manic_joy", "<b>FULL CATHEDRAL:</b> six seconds untouchable, allies nearby hit twice as hard. Once per match. Fire it!",
                          "Cast your ultimate (R)", "Ability R", null,
                          () => casts.Contains(3));

        // 12 ─ Recall, fountain, shop
        Step("recall");
        recalled = false;
        yield return Task("shock", "Tap <b>B: RECALL</b> and stand still for <b>eight seconds</b> to go home. Moving or getting hit cancels it.",
                          "Recall home with B", "Recall", null,
                          () => recalled);
        Step("shop");
        me.GetComponent<NeonCurrency>().Real()?.AwardNeon(2000f);
        bought = false;
        yield return Task("scheming", "The <b>fountain</b> heals you and burns intruders. Neon trickles in every second, kills pay extra. Here's a <b>grant</b>: tap <b>SHOP</b> and buy something. Boots, perhaps.",
                          "Open the SHOP and buy an item", "ShopButton", null,
                          () => bought);
        CloseShop();
        yield return Say("manic_joy", "One more thing in there: the <color=#FF2D78>STRIKE</color> tab. My <b>doses</b>. Huge power for a few seconds, and a price your body keeps paying <b>until you die</b>. You'll get a warning first. Read it. Then do it anyway.");

        // 13 ─ How you win, then out
        Step("outro");
        PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save();
        yield return Say("rage", "To <b>win</b>: stay with your team, break their towers, push into their base and destroy their <b>NEXUS</b>. Respawn timers grow as the match goes on.");
        yield return Say("manic_joy", "<b>TUTORIAL COMPLETE.</b> Matchmaking is unlocked. You are eighty-five percent prepared; the other fifteen is regret. Go.");
        Finish(true);
        if (!AutoPilot) StartCoroutine(EndScreen.ReturnToMenu());
    }

    static Vector3? NearestChannel(BaseHero me)
    {
        TheChannel best = null; float bestD = float.MaxValue;
        foreach (var c in FindObjectsOfType<TheChannel>())
        {
            float d = Flat(c.transform.position - me.transform.position);
            if (d < bestD) { bestD = d; best = c; }
        }
        return best != null ? best.transform.position : (Vector3?)null;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  STEP HELPERS
    // ─────────────────────────────────────────────────────────────────────────
    void Step(string id) { CurrentStep = id; Debug.Log("[Tutorial] step " + id); }

    IEnumerator Say(string face, string text, string highlightName = null)
    {
        ShowBox(face, text, true);
        Highlight(highlightName);
        tapped = false;
        float shown = 0f;
        yield return Type(text);
        while (!tapped) { shown += Time.unscaledDeltaTime; if (AutoPilot && shown > 0.3f) break; yield return null; }
        Highlight(null);
    }

    IEnumerator Praise(string face, string text)
    {
        ShowBox(face, text, false);
        yield return Type(text);
        float t = 0f; tapped = false;
        while (t < 2.6f && !tapped) { t += Time.unscaledDeltaTime; if (AutoPilot && t > 0.3f) break; yield return null; }
    }

    IEnumerator Task(string face, string text, string goal, string highlightName, Vector3? worldTarget, Func<bool> done)
        => Task(face, text, () => goal, highlightName, worldTarget, done);

    IEnumerator Task(string face, string text, Func<string> goal, string highlightName, Vector3? worldTarget, Func<bool> done)
    {
        ShowBox(face, text, false);
        Highlight(highlightName);
        Guide(worldTarget);
        objective.gameObject.SetActive(true);
        yield return Type(text);
        float t = 0f;
        moveOn = false;
        while (true)
        {
            bool ok = false;
            try { ok = done(); } catch (Exception e) { Debug.LogException(e); ok = true; }
            if (ok || moveOn || (AutoPilot && t > 1f)) break;
            if (skipText != null) skipText.transform.parent.gameObject.SetActive(t > 90f);
            var me = Me();
            string extra = me != null && me.skillPoints.Value > 0 && CurrentStep != "rank" && CurrentStep != "ultimate" ? "   <color=#73FF40>+ skill point ready</color>" : "";
            objectiveText.text = "OBJECTIVE  ›  " + goal() + extra;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        if (skipText != null) skipText.transform.parent.gameObject.SetActive(false);
        moveOn = false;
        objectiveText.text = "OBJECTIVE  ›  " + goal() + "   <color=#73FF40>DONE</color>";
        NeonZap.Fire(objective, Toxic, 0.8f);
        Highlight(null);
        Guide(null);
        yield return new WaitForSecondsRealtime(AutoPilot ? 0.1f : 0.6f);
        objective.gameObject.SetActive(false);
    }

    IEnumerator Type(string text)
    {
        body.text = text;
        body.maxVisibleCharacters = 0;
        body.ForceMeshUpdate();
        int total = body.textInfo.characterCount;
        tapped = false;
        float shown = 0f;
        while (shown < total)
        {
            if (tapped || AutoPilot) { shown = total; tapped = false; break; }
            shown += Time.unscaledDeltaTime * 55f;
            body.maxVisibleCharacters = Mathf.FloorToInt(shown);
            yield return null;
        }
        body.maxVisibleCharacters = 99999;
    }

    void Finish(bool completed)
    {
        Finished = true;
        BotBrain.HoldAll = false;
        Guide(null); Highlight(null);
        if (completed) { PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save(); }
        Active = false;
        if (canvasRt != null) canvasRt.gameObject.SetActive(false);
    }

    /// <summary>No skipping the tutorial: this only appears after 90 s stuck on one task, and moves past that task.</summary>
    bool moveOn;
    void Skip() => moveOn = true;

    static void CloseShop()
    {
        var shop = FindObjectOfType<ShopUI>();
        if (shop != null && shop.gameObject.activeSelf) shop.gameObject.SetActive(false);
    }

    // ── Map knowledge ────────────────────────────────────────────────────────
    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    static Vector3 LanePoint(BaseHero me)
    {
        foreach (var n in FindObjectsOfType<NexusCore>())
            if (n.owningTeam == me.Team) return Vector3.Lerp(n.transform.position, Vector3.zero, 0.5f);
        return Vector3.Lerp(me.transform.position, Vector3.zero, 0.5f);
    }

    static int EnemyTowersDown(BaseHero me)
    {
        int n = 0;
        foreach (var t in FindObjectsOfType<StructuralNode>()) if (t.owningTeam != me.Team && t.isDestroyed.Value) n++;
        return n;
    }

    static StructuralNode NearestEnemyTower(BaseHero me)
    {
        StructuralNode best = null; float bestD = float.MaxValue;
        foreach (var t in FindObjectsOfType<StructuralNode>())
        {
            if (t.owningTeam == me.Team || t.isDestroyed.Value) continue;
            float d = Flat(t.transform.position - me.transform.position);
            if (d < bestD) { bestD = d; best = t; }
        }
        return best;
    }

    static JungleCamp NearestOwnCamp(BaseHero me)
    {
        JungleCamp best = null; float bestD = float.MaxValue;
        foreach (var c in FindObjectsOfType<JungleCamp>())
        {
            if (c.teamWideBuff || !c.isAlive.Value) continue;
            float d = Flat(c.transform.position - me.transform.position) + (c.associatedTeam == me.Team ? 0f : 40f);
            if (d < bestD) { bestD = d; best = c; }
        }
        return best;
    }

    static NexusCore EnemyNexus(BaseHero me)
    {
        foreach (var n in FindObjectsOfType<NexusCore>()) if (n.owningTeam != me.Team) return n;
        return null;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  UI
    // ─────────────────────────────────────────────────────────────────────────
    void BuildUi()
    {
        var root = new GameObject("TutorialCanvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        canvasRt = (RectTransform)root.transform;

        // Highlight ring (follows HUD controls)
        highlight = R("Highlight", canvasRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100, 100));
        highlightRing = highlight.gameObject.AddComponent<Image>();
        highlightRing.sprite = NeonStyle.Rim; highlightRing.type = Image.Type.Sliced; highlightRing.pixelsPerUnitMultiplier = 0.7f;
        highlightRing.color = Toxic; highlightRing.raycastTarget = false;
        var finger = R("Finger", highlight, new Vector2(0.5f, 1f), new Vector2(0, 44), new Vector2(80, 60));
        var ft = finger.gameObject.AddComponent<TextMeshProUGUI>();
        ft.text = "▼"; ft.fontSize = 56; ft.color = Toxic; ft.alignment = TextAlignmentOptions.Center; ft.raycastTarget = false;
        highlight.gameObject.SetActive(false);

        // Dialogue box, top centre (under the clock)
        box = R("Dialogue", canvasRt, new Vector2(0.5f, 1f), new Vector2(60, -265), new Vector2(1060, 230));
        var bg = box.gameObject.AddComponent<Image>();
        bg.color = new Color(0.02f, 0.05f, 0.03f, 0.94f);
        NeonStyle.Glassify(bg, Toxic);
        NeonStyle.AddRim(box, Toxic, 3f);
        var btn = box.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => tapped = true);

        // Portrait (pops out of the left edge)
        var pf = R("Portrait", box, new Vector2(0f, 0.5f), new Vector2(-40, 18), new Vector2(250, 270));
        var pbg = pf.gameObject.AddComponent<Image>();
        pbg.color = new Color(0.03f, 0.08f, 0.04f, 0.97f); pbg.raycastTarget = false;
        NeonStyle.Glassify(pbg, Toxic);
        var pm = R("Mask", pf, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236, 256));
        pm.gameObject.AddComponent<RectMask2D>();
        portrait = R("Face", pm, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236, 256)).gameObject.AddComponent<Image>();
        portrait.preserveAspect = false; portrait.raycastTarget = false;
        NeonStyle.AddGloss(pf);
        NeonStyle.AddRim(pf, Toxic, 2.5f);

        var np = R("Name", box, new Vector2(0f, 1f), new Vector2(240, 4), new Vector2(230, 48));
        var npbg = np.gameObject.AddComponent<Image>(); npbg.color = new Color(0.06f, 0.2f, 0.04f, 0.98f); npbg.raycastTarget = false;
        NeonStyle.Glassify(npbg, Toxic);
        NeonStyle.AddRim(np, Toxic, 2f);
        nameplate = Label(np, "DR. ROT", 30, Toxic, TextAlignmentOptions.Center, true);

        var bt = R("Body", box, new Vector2(0.5f, 0.5f), new Vector2(110, -6), new Vector2(800, 170));
        body = bt.gameObject.AddComponent<TextMeshProUGUI>();
        body.fontSize = 30; body.color = Color.white; body.alignment = TextAlignmentOptions.MidlineLeft;
        body.enableWordWrapping = true; body.raycastTarget = false; body.richText = true;
        body.enableAutoSizing = true; body.fontSizeMin = 20; body.fontSizeMax = 30;
        NeonStyle.StyleText(body, false);

        var th = R("Tap", box, new Vector2(1f, 0f), new Vector2(-90, 22), new Vector2(170, 34));
        tapHint = Label(th, "TAP  ›", 22, Toxic, TextAlignmentOptions.Right, false);

        // Objective tracker (left, under the shop)
        objective = R("Objective", canvasRt, new Vector2(0f, 1f), new Vector2(330, -515), new Vector2(620, 64));
        var obg = objective.gameObject.AddComponent<Image>();
        obg.color = new Color(0.02f, 0.06f, 0.03f, 0.9f); obg.raycastTarget = false;
        NeonStyle.Glassify(obg, Toxic);
        NeonStyle.AddRim(objective, Toxic, 2f);
        objectiveText = Label(R("T", objective, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(590, 58)), "", 24, Color.white, TextAlignmentOptions.MidlineLeft, false);
        objectiveText.richText = true; objectiveText.enableAutoSizing = true; objectiveText.fontSizeMin = 15; objectiveText.fontSizeMax = 24;
        objective.gameObject.SetActive(false);

        // Shop coach: while the shop is open on the shop step, Dr. Rot's box and the objective step aside and this
        // slim chip sits in the empty middle of the shop's header strip, between its title and the Neon balance.
        // The shop panel is 1800 x 980 and centred, so its header row is 428 above the screen's centre line.
        // Nothing in it takes a tap, so every card and button under the tutorial stays pressable.
        shopCoach = R("ShopCoach", canvasRt, new Vector2(0.5f, 0.5f), new Vector2(70, 428), new Vector2(470, 74));
        var cbg = shopCoach.gameObject.AddComponent<Image>();
        cbg.color = new Color(0.02f, 0.06f, 0.03f, 0.92f);
        NeonStyle.Glassify(cbg, Toxic);
        NeonStyle.AddRim(shopCoach, Toxic, 2f);
        shopCoachText = Label(R("T", shopCoach, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 64)), "", 26, Color.white, TextAlignmentOptions.Center, false);
        shopCoachText.richText = true; shopCoachText.enableAutoSizing = true; shopCoachText.fontSizeMin = 16; shopCoachText.fontSizeMax = 26;
        foreach (var g in shopCoach.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        shopCoach.gameObject.SetActive(false);

        // Skip
        var sk = R("Skip", canvasRt, new Vector2(0.5f, 1f), new Vector2(-660, -40), new Vector2(260, 52));
        var skbg = sk.gameObject.AddComponent<Image>(); skbg.color = new Color(0.05f, 0.05f, 0.08f, 0.85f);
        NeonStyle.Glassify(skbg, Color.white);
        NeonStyle.AddRim(sk, new Color(1, 1, 1, 0.35f), 1.5f);
        skipText = Label(sk, "STUCK? MOVE ON", 22, new Color(1, 1, 1, 0.75f), TextAlignmentOptions.Center, false);
        var sb = sk.gameObject.AddComponent<Button>(); sb.transition = Selectable.Transition.None;
        sb.onClick.AddListener(Skip);
        sk.gameObject.AddComponent<PressScale>();
        sk.gameObject.SetActive(false);

        box.gameObject.SetActive(false);
    }

    static RectTransform R(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static TMP_Text Label(RectTransform rt, string s, float size, Color c, TextAlignmentOptions align, bool title)
    {
        // A GameObject can hold only one Graphic. The name plate and SKIP button already carry their glass Image,
        // so AddComponent<TextMeshProUGUI> returned null there and the whole tutorial UI stopped building
        // (no name, no tap hint, no objective tracker, no SKIP). Text goes on a full-size child in that case.
        if (rt.GetComponent<Graphic>() != null)
        {
            var child = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            child.SetParent(rt, false);
            child.anchorMin = Vector2.zero; child.anchorMax = Vector2.one;
            child.offsetMin = Vector2.zero; child.offsetMax = Vector2.zero;
            rt = child;
        }
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = s; t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false; t.fontStyle = FontStyles.Bold;
        NeonStyle.StyleText(t, false);
        return t;
    }

    void ShowBox(string face, string text, bool waitTap)
    {
        if (!box.gameObject.activeSelf) { box.gameObject.SetActive(true); StartCoroutine(Pop(box)); }
        portrait.sprite = Face(face);
        tapHint.gameObject.SetActive(waitTap);
        NeonZap.Fire(box, Toxic, 0.4f);
    }

    IEnumerator Pop(RectTransform rt)
    {
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.22f)
        {
            float e = 1f - Mathf.Pow(1f - t, 3f);
            rt.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, e);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    Sprite Face(string expr)
    {
        if (faces.TryGetValue(expr, out var s) && s != null) return s;
        var tex = Resources.Load<Texture2D>("Tutorial/DrRot_" + expr) ?? Resources.Load<Texture2D>("Tutorial/DrRot_explaining")
                  ?? Resources.Load<Texture2D>("Portraits/drrot");
        if (tex != null)
        {
            // Keep the face: square-ish crop from the upper part of tall art
            float w = tex.width, h = Mathf.Min(tex.height, tex.width * 256f / 236f);
            s = Sprite.Create(tex, new Rect(0, tex.height - h - (tex.height - h) * 0.1f, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
        faces[expr] = s;
        return s;
    }

    /// <summary>Shop step: while the shop is open, hide the dialogue box and objective (they covered the cards) and
    /// walk the player through it with the chip and the ring: SPEED tab, then a pair of boots, then BUY.
    /// Closing the shop without buying brings the box back and points at the SHOP button again.</summary>
    void ShopCoach()
    {
        if (shopCoach == null) return;
        bool active = CurrentStep == "shop" && !bought;
        if (active && shopUi == null) shopUi = FindObjectOfType<ShopUI>(true);
        bool open = active && shopUi != null && shopUi.isActiveAndEnabled;
        if (open != shopDocked)
        {
            shopDocked = open;
            shopCoach.gameObject.SetActive(open);
            if (open)
            {
                box.gameObject.SetActive(false);
                objective.gameObject.SetActive(false);
                NeonZap.Fire(shopCoach, Toxic, 0.5f);
                coachStage = -1;
            }
            else
            {
                HighlightRect(null);
                if (active)
                {
                    box.gameObject.SetActive(true);
                    objective.gameObject.SetActive(true);
                    Highlight("ShopButton");
                }
            }
        }
        if (!open) return;

        var sel = shopUi.Selected;
        int stage = sel != null && sel.category == ItemCategory.Speed ? 2 : shopUi.Filter == ItemCategory.Speed ? 1 : 0;
        if (stage == coachStage) return;
        coachStage = stage;
        switch (stage)
        {
            case 0: shopCoachText.text = "Tap the <color=#73FF40>SPEED</color> tab";          HighlightRect(shopUi.Tab("SPEED")); break;
            case 1: shopCoachText.text = "Tap a pair of <color=#73FF40>boots</color>";        HighlightRect(shopUi.CardFor("kineti_step_thrusters")); break;
            default: shopCoachText.text = "Now tap <color=#73FF40>BUY</color>";               HighlightRect(shopUi.BuyButton); break;
        }
        NeonZap.Fire(shopCoach, Toxic, 0.35f);
    }

    void HighlightRect(RectTransform target)
    {
        highlightTarget = target;
        highlight.gameObject.SetActive(target != null && target.gameObject.activeInHierarchy);
    }

#if UNITY_EDITOR
    /// <summary>CI screenshots only: park the tutorial on its shop step without playing the steps before it.</summary>
    public void CiShowShopStep()
    {
        StopAllCoroutines();
        CurrentStep = "shop";
        bought = false;
        ShowBox("scheming", "", false);
        body.text = "The <b>fountain</b> heals you and burns intruders. Neon trickles in every second, kills pay extra. Here's a <b>grant</b>: tap <b>SHOP</b> and buy something. Boots, perhaps.";
        objective.gameObject.SetActive(true);
        objectiveText.text = "OBJECTIVE  ›  Open the SHOP and buy an item";
        Highlight("ShopButton");
    }
#endif

    void Highlight(string path)
    {
        highlightTarget = null;
        if (!string.IsNullOrEmpty(path))
        {
            var hud = FindObjectOfType<HUDManager>();
            var t = hud != null ? hud.transform.Find(path) : null;
            if (t == null && hud != null)
            {
                string leaf = path.Contains("/") ? path.Substring(path.LastIndexOf('/') + 1) : path;
                foreach (var c in hud.GetComponentsInChildren<RectTransform>(true)) if (c.name == leaf) { t = c; break; }
            }
            highlightTarget = t as RectTransform;
        }
        highlight.gameObject.SetActive(highlightTarget != null);
    }

    void Guide(Vector3? target)
    {
        guideTarget = target;
        if (target.HasValue && guide == null)
        {
            guide = new GameObject("TutorialGuide");
            var mat = new Material(Shader.Find("Sprites/Default"));
            guideRing = NewLine(guide.transform, mat, true, 48);
            guideArrow = NewLine(guide.transform, mat, false, 3);
        }
        if (guide != null) guide.SetActive(target.HasValue);
    }

    static LineRenderer NewLine(Transform parent, Material m, bool loop, int count)
    {
        var lr = new GameObject("Line").AddComponent<LineRenderer>();
        lr.transform.SetParent(parent, false);
        lr.sharedMaterial = m; lr.useWorldSpace = true; lr.loop = loop; lr.positionCount = count;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return lr;
    }

    void LateUpdate()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
        ShopCoach();

        // Highlight ring follows its HUD control
        if (highlightTarget != null && highlight.gameObject.activeSelf)
        {
            if (!highlightTarget.gameObject.activeInHierarchy) highlight.gameObject.SetActive(false);
            var corners = new Vector3[4];
            highlightTarget.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, a, null, out var la);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, b, null, out var lb);
            highlight.anchoredPosition = (la + lb) * 0.5f;
            float grow = 34f + 14f * pulse;
            highlight.sizeDelta = new Vector2(Mathf.Abs(lb.x - la.x) + grow, Mathf.Abs(lb.y - la.y) + grow);
            highlightRing.color = new Color(Toxic.r, Toxic.g, Toxic.b, 0.55f + 0.45f * pulse);
        }
        else if (highlightTarget != null && highlightTarget.gameObject.activeInHierarchy) highlight.gameObject.SetActive(true);

        // World guide: pulsing ring at the target + chevron at your feet pointing to it
        if (guide != null && guideTarget.HasValue)
        {
            var me = Me();
            Vector3 tgt = guideTarget.Value;
            // sit on whatever floor is there (the nexus plazas stand 1.4 m above the lanes)
            tgt.y = (UnityEngine.AI.NavMesh.SamplePosition(tgt, out var floorHit, 4f, UnityEngine.AI.NavMesh.AllAreas) ? floorHit.position.y : 0f) + 0.12f;
            float r = 2.2f + 0.4f * pulse;
            for (int i = 0; i < 48; i++)
            {
                float ang = i * Mathf.PI * 2f / 48f;
                guideRing.SetPosition(i, tgt + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r));
            }
            guideRing.widthMultiplier = 0.22f;
            guideRing.startColor = guideRing.endColor = new Color(Toxic.r, Toxic.g, Toxic.b, 0.6f + 0.4f * pulse);
            if (me != null)
            {
                Vector3 p = me.transform.position; p.y = 0.15f;
                Vector3 dir = tgt - p; dir.y = 0f;
                bool show = dir.magnitude > 4f;
                guideArrow.enabled = show;
                if (show)
                {
                    dir.Normalize();
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    Vector3 tip = p + dir * (2.6f + 0.3f * pulse);
                    guideArrow.SetPosition(0, tip - dir * 0.9f + side * 0.8f);
                    guideArrow.SetPosition(1, tip);
                    guideArrow.SetPosition(2, tip - dir * 0.9f - side * 0.8f);
                    guideArrow.widthMultiplier = 0.28f;
                    guideArrow.startColor = guideArrow.endColor = Toxic;
                }
            }
        }

        if (tapHint != null && tapHint.gameObject.activeSelf) tapHint.alpha = 0.45f + 0.55f * pulse;
    }
}
