using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The first-time walkthrough: a full bots match taught by DR. ROT.
/// The player always pilots CATHEDRAL (sturdy, simple) so every line fits.
/// Covers moving, the minimap, skill points / ability ranks, the shop, lanes and
/// minions, abilities, towers, the jungle and its buffs, recall and the fountain,
/// Corruption + Debt, the ultimate, team fights and the Nexus.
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
    bool tapped, skipArmed;
    float skipArmedAt;
    RectTransform highlightTarget;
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
        yield return new WaitForSeconds(1.2f);

        // 1 ─ Introduction
        Step("intro");
        yield return Say("scheming",     "Ah! A fresh subject. <b>Wunderbar.</b> I am <color=#73FF40>DR. ROT</color>: chemist, visionary, and, regrettably, the man who invented STRIKE.");
        yield return Say("dismissive", "I regret approximately <b>fifteen percent</b> of that. Today you help me raise the number. For research.");
        yield return Say("explaining",  "You are piloting <color=#FFD240>CATHEDRAL</color>. Five thousand hit points of walking architecture. Very hard to break. I checked. Repeatedly.");

        // 2 ─ Movement
        Step("move");
        Vector3 start = me.transform.position;
        yield return Task("explaining", "Left thumb on the <b>joystick</b>. Drag it and Cathedral walks. Six meters will satisfy my clipboard.",
                          "Walk with the joystick", "Joystick", null,
                          () => Flat(me.transform.position - start) > 6f);
        yield return Praise("pondering", "Locomotion confirmed. Note to self: subject did not fall over.");

        // 3 ─ Minimap
        Step("minimap");
        float peekHeld = 0f;
        var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        yield return Task("explaining", "Top right: the <b>minimap</b>. All of The Strip, shrunk to a postage stamp. Allies are cyan, enemies red, and you are the gold one. <b>Hold your finger on it</b> to peek anywhere.",
                          "Hold a finger on the minimap", "Minimap", null,
                          () => { if (cam != null && cam.IsPeeking) peekHeld += Time.deltaTime; return peekHeld > 0.4f; });
        yield return Praise("scheming", "Spying! Excellent. Science is ninety percent looking where you are not supposed to.");

        // 4 ─ Skill points / ability ranks
        Step("rank");
        yield return Task("explaining", "Your abilities start <b>locked</b>. Each level gives one <b>skill point</b>. See the glowing <color=#73FF40>+</color> above <b>Q</b>? Tap it to learn <b>The Signal</b>.",
                          "Tap the + above Q", "Ability Q/RankUp", null,
                          () => me.AbilityRank(0) >= 1 || (me.skillPoints.Value == 0 && me.AbilityRank(1) + me.AbilityRank(2) > 0));
        yield return Say("boasting", "Rank one! Every ability goes up to <b>rank five</b> and hits harder each time. Your ultimate, <b>R</b>, opens at level <b>6</b>, then 11 and 16. When a <color=#73FF40>+</color> glows, spend it.");

        // 5 ─ Shop
        Step("shop");
        me.GetComponent<NeonCurrency>().Real()?.AwardNeon(2000f);
        bought = false;
        yield return Task("scheming", "Money. We call it <color=#FFD240>Neon ¢</color>. It trickles in every second; kills pay extra. I have slipped you a <b>research grant</b>: two thousand. Tap <b>SHOP</b> and buy something nice. I will not ask for a receipt.",
                          "Open the SHOP and buy an item", "ShopButton", null,
                          () => bought);
        yield return Say("explaining", "Gear adds its stats <b>permanently</b>: six slots. Sell it back for sixty percent if you change your mind. Consumables, like the syringe, work instantly. Close the shop with the <b>X</b>.");
        CloseShop();

        // 6 ─ Walk to the lane
        Step("lane");
        Vector3 lanePoint = LanePoint(me);
        yield return Task("explaining", "The Strip has <b>three lanes</b> (top, middle, bottom) guarded by <b>towers</b>. Follow the green ring to the <b>middle lane</b>.",
                          "Walk to the green ring", null, lanePoint,
                          () => Flat(me.transform.position - lanePoint) < 7f);
        yield return Praise("dismissive", "Gut. Now, observe the locals.");

        // 7 ─ Minions + basic attacks
        Step("minions");
        lastHits = 0;
        yield return Task("arguing", "Those marching things are <b>minions</b>. They push the lane for you. Hold <b>ATTACK</b> near enemy ones, and land the <b>killing blow</b>: the last hit pays the Neon.",
                          () => $"Finish off enemy minions ({Mathf.Min(lastHits, 3)}/3)", "Attack", null,
                          () => lastHits >= 3);
        yield return Praise("manic_joy", "Ha! Ha ha ha! Forgive me. The laugh is involuntary. Like most of my side effects.");

        // 8 ─ Abilities
        Step("ability");
        casts.Clear();
        yield return Task("explaining", "Now, an ability. Tap <b>Q: The Signal</b> near enemies. It drags them in and hurts them. A quick tap aims at the closest enemy for you; drag to aim it yourself.",
                          "Cast Q near enemies", "Ability Q", null,
                          () => casts.Contains(0));
        yield return Say("pondering", "Abilities cost <color=#00F0FF>mana</color> (the blue bar) and need time to recharge. The number on the button counts it down. Spend new skill points on <b>W</b> and <b>E</b> as you level.");

        // 9 ─ Towers
        Step("tower");
        int enemyTowersAtStart = EnemyTowersDown(me);
        var tower = NearestEnemyTower(me);
        yield return Task("terror", "<b>Towers</b> hurt. A lot. They shoot whoever is closest, so let your minions walk in <b>first</b> and soak the shots. Then knock it down.",
                          "Destroy an enemy tower", null, tower != null ? tower.transform.position : (Vector3?)null,
                          () => EnemyTowersDown(me) > enemyTowersAtStart);
        yield return Praise("boasting", "Structure demolished! I have never built anything that wasn't later used as a weapon. Proud of you.");

        // 10 ─ Jungle
        Step("jungle");
        camps = 0;
        var camp = NearestOwnCamp(me);
        yield return Task("disgust", "Between the lanes lies the <b>jungle</b>. The creatures there are... mine. Earlier work. Kill one for a little Neon and a temporary boost: <color=#FF8C20>ATK</color> hits harder, <color=#33CCFF>DEF</color> takes less. The big ones buff your <b>whole team</b>.",
                          "Slay a jungle monster", null, camp != null ? camp.transform.position : (Vector3?)null,
                          () => camps > 0);
        yield return Praise("explaining", "See the chip under your money? That's the buff timer. Use it before it fades.");

        // 11 ─ Recall + fountain
        Step("recall");
        recalled = false;
        yield return Task("shock", "You look tired. Tap <b>B: RECALL</b>. Stand still for <b>eight seconds</b> and you go home. Moving, attacking or getting hit cancels it.",
                          "Recall home with B", "Recall", null,
                          () => recalled);
        yield return Say("scheming", "Home. The <b>fountain</b> heals you and refills your mana, and enemies who wander in regret it. Spend your Neon here before you head back out.");

        // 12 ─ Corruption + Debt
        Step("corruption");
        yield return Say("pondering", "Now, the important part. Top left: your <color=#BF00FF>CORRUPTION</color> bar. Fighting fills it. Each stage makes you stronger and... stranger. Five stages in all.", "CORRUPTION Bar");
        yield return Say("despair", "Under it, <color=#FF8C20>DEBT</color>. Some power is borrowed. Let Debt reach one hundred and <b>The Break</b> hits you mid-fight. I speak from experience. Stage three. Self-administered.", "DEBT Bar");

        // 13 ─ Ultimate
        Step("ultimate");
        while (me.level.Value < 6) me.AddXP(me.XpToNextLevel - me.xp.Value + 1f);
        yield return Task("scheming", "I have accelerated your growth slightly. Do not ask how. <b>Level six!</b> Put a point into <b>R</b>, your <b>ultimate</b>.",
                          "Tap the + above R", "Ability R/RankUp", null,
                          () => me.AbilityRank(3) >= 1);
        casts.Clear();
        yield return Task("manic_joy", "<b>FULL CATHEDRAL.</b> Six seconds untouchable, and nearby allies hit twice as hard. <b>Once per match</b>, so use it when it matters. Try it now.",
                          "Cast your ultimate (R)", "Ability R", null,
                          () => casts.Contains(3));

        // 14 ─ Team fight
        Step("teamfight");
        BotBrain.HoldAll = false;
        takedowns = 0;
        yield return Task("arguing", "The other operatives are awake now. Stay with your team, focus one target, and take down an <b>enemy operative</b>.",
                          "Get a takedown (kill or assist)", null, null,
                          () => takedowns > 0);
        yield return Praise("boasting", "Takedown! Respawn timers grow the longer a match runs. Theirs, ideally.");

        // 15 ─ The Nexus
        Step("nexus");
        var nexus = EnemyNexus(me);
        yield return Task("rage", "Final lesson. Break the towers, push into their base and destroy their <b>NEXUS</b>. Kill it and we win.",
                          "Destroy the enemy Nexus", null, nexus != null ? nexus.transform.position : (Vector3?)null,
                          () => nexus == null || nexus.isDestroyed.Value);

        // 16 ─ Graduation
        Step("outro");
        PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save();
        yield return Say("manic_joy", "VICTORY! For research! You are now, let me check, <b>eighty-five percent</b> prepared.");
        yield return Say("dismissive",  "The other fifteen is regret. You'll grow into it. Now go. The Strip is waiting, and it is <b>not</b> patient.");
        Finish(true);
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
        while (true)
        {
            bool ok = false;
            try { ok = done(); } catch (Exception e) { Debug.LogException(e); ok = true; }
            if (ok || (AutoPilot && t > 1f)) break;
            var me = Me();
            string extra = me != null && me.skillPoints.Value > 0 && CurrentStep != "rank" && CurrentStep != "ultimate" ? "   <color=#73FF40>+ skill point ready</color>" : "";
            objectiveText.text = "OBJECTIVE  ›  " + goal() + extra;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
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

    void Skip()
    {
        if (!skipArmed || Time.unscaledTime - skipArmedAt > 3f)
        {
            skipArmed = true; skipArmedAt = Time.unscaledTime;
            skipText.text = "TAP AGAIN TO SKIP";
            return;
        }
        StopAllCoroutines();
        Step("skipped");
        Finish(true);
    }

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

        // Skip
        var sk = R("Skip", canvasRt, new Vector2(0.5f, 1f), new Vector2(-660, -40), new Vector2(260, 52));
        var skbg = sk.gameObject.AddComponent<Image>(); skbg.color = new Color(0.05f, 0.05f, 0.08f, 0.85f);
        NeonStyle.Glassify(skbg, Color.white);
        NeonStyle.AddRim(sk, new Color(1, 1, 1, 0.35f), 1.5f);
        skipText = Label(sk, "SKIP TUTORIAL", 22, new Color(1, 1, 1, 0.75f), TextAlignmentOptions.Center, false);
        var sb = sk.gameObject.AddComponent<Button>(); sb.transition = Selectable.Transition.None;
        sb.onClick.AddListener(Skip);
        sk.gameObject.AddComponent<PressScale>();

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
        if (skipArmed && Time.unscaledTime - skipArmedAt > 3f) { skipArmed = false; skipText.text = "SKIP TUTORIAL"; }
    }
}
