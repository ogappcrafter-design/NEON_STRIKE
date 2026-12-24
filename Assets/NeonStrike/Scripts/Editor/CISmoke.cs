#if UNITY_EDITOR
// ─────────────────────────────────────────────────────────────────────────────
//  CISmoke — a robot playtester for the cloud build.
//
//  After the APK is built, CI opens the editor again, presses Play, picks a
//  hero, hits LOCK IN against bots exactly like a player would, and lets the
//  match run for a while. Every error or exception goes into smoke.txt, which
//  the workflow turns into warnings on the build page. So a "tap LOCK IN and
//  nothing happens" bug shows up with its real error message, no phone needed.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

public static class CISmoke
{
    const string ScenePath = "Assets/NeonStrike/Scenes/TheStrip.unity";
    const double HardTimeout = 360;     // seconds of editor time before we give up
    const float MatchSeconds = 60f;     // how long to let the match run after LOCK IN

    static readonly List<string> report = new List<string>();
    static readonly HashSet<string> seen = new HashSet<string>();
    static double started;
    static float playStart = -1f, lockAt = -1f;
    static int phase;
    static float jungleNeonBefore;
    static float surrenderAt;
    static readonly Dictionary<BaseHero, Quaternion> thighBefore = new Dictionary<BaseHero, Quaternion>();
    static readonly Dictionary<BaseHero, Quaternion> chestBefore = new Dictionary<BaseHero, Quaternion>();
    static readonly Dictionary<BaseHero, Vector3> posBefore = new Dictionary<BaseHero, Vector3>();
    static string OutPath => Path.GetFullPath("smoke.txt");

    public static void Run()
    {
        File.WriteAllText(OutPath, "");
        try
        {
            EditorSceneManager.OpenScene(ScenePath);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;   // keep our hooks alive
            Application.logMessageReceivedThreaded += OnLog;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
            Debug.Log("[SMOKE] entering play mode");
        }
        catch (Exception e)
        {
            Note("SETUP FAILED: " + e.GetType().Name + ": " + e.Message);
            Finish();
        }
    }

    static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
        if (msg.StartsWith("[SMOKE]")) return;
        if (msg.Contains("duplicate GlobalObjectIdHash")) dupHash++;
        string first = msg.Split('\n')[0];
        if (!seen.Add(first)) return;
        var lines = (stack ?? "").Split('\n').Where(l => l.Trim().Length > 0).Take(4);
        lock (report) report.Add($"{type.ToString().ToUpper()}: {first} @ {string.Join(" <- ", lines.Select(l => l.Trim()))}");
    }

    static int dupHash;

    // Creature posture: while alive and in Idle/Attack/Hit/Roar, a creature's body should stay within ~30° of rest
    static readonly List<JungleCamp> respawned = new List<JungleCamp>();
    static readonly Dictionary<string, (float tilt, string clip, float at)> worstTilt = new Dictionary<string, (float, string, float)>();
    static readonly Dictionary<string, (float ratio, float rest, string clip, float at)> worstShape = new Dictionary<string, (float, float, string, float)>();
    static int shapeTick;
    static float postureFrom = -1f;

    static void SamplePosture(float t)
    {
        if (postureFrom < 0f) return;
        foreach (var c in UnityEngine.Object.FindObjectsOfType<JungleCamp>())
        {
            if (!c.isAlive.Value) continue;
            var ca = c.GetComponentInChildren<CreatureAnimator>();
            if (ca == null || !ca.isActiveAndEnabled) continue;
            string clip = ca.CurrentClip;
            if (clip != "Death" && (shapeTick++ % 4) == 0)   // the drawn shape, spawning included (baking is slow-ish)
            {
                float ratio = ca.ShapeRatio();
                if (!worstShape.TryGetValue(c.monsterName, out var ws) || ratio > ws.ratio) worstShape[c.monsterName] = (ratio, ca.RestShapeRatio, clip, t - postureFrom);
            }
            if (clip == "Death" || clip == "Spawn") continue;
            float tilt = ca.BodyTilt();
            if (!worstTilt.TryGetValue(c.monsterName, out var w) || tilt > w.tilt) worstTilt[c.monsterName] = (tilt, clip, t - postureFrom);
        }
    }

    static void PostureReport()
    {
        var sb = new StringBuilder("CREATURE POSTURE (worst body tilt while alive, not dying/spawning; expect < 35):");
        foreach (var kv in worstTilt.OrderBy(k => k.Key)) sb.Append($" [{kv.Key} {kv.Value.tilt:0}° in {kv.Value.clip} at +{kv.Value.at:0.0}s]");
        sb.Append(" respawned: " + string.Join(",", respawned.Select(c => $"{c.monsterName} alive={c.isAlive.Value}")));
        Note(sb.ToString());
        var sh = new StringBuilder("CREATURE SHAPE (height/length as drawn; worst while alive vs at rest; tipped up onto its tail = about 1 or more):");
        foreach (var kv in worstShape.OrderBy(k => k.Key)) sh.Append($" [{kv.Key} {kv.Value.ratio:0.00} vs rest {kv.Value.rest:0.00} in {kv.Value.clip} at +{kv.Value.at:0.0}s]");
        Note(sh.ToString());
    }

    /// <summary>On the main menu, before any match: (1) re-run Netcode's prefab registration the way a phone does when
    /// NetworkManager wakes after our registrar; it must not find duplicates. (2) The in-match menu button is hidden.</summary>
    static void FrontEndChecks()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.NetworkConfig?.Prefabs != null)
        {
            int before = dupHash;
            var init = typeof(NetworkPrefabs).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            try { init?.Invoke(nm.NetworkConfig.Prefabs, new object[] { true }); }
            catch (Exception e) { Note("PREFAB LIST: re-init threw " + (e.InnerException ?? e).Message); }
            int listed = nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Sum(l => l != null ? l.PrefabList.Count : 0);
            Note($"PREFAB LIST: inLists={listed} registered={nm.NetworkConfig.Prefabs.Prefabs.Count} duplicateErrors={dupHash - before} (expect 0)");
        }
        string[] shared = { "match_victory", "match_defeat", "gen_hurt_m", "gen_hurt_f", "gen_death_m", "gen_death_f",
                            "gen_attack_melee_f", "gen_beam", "gen_crystal_form", "gen_crystal_shatter", "gen_dash", "gen_tether" };
        int loaded = shared.Count(Sfx.Has);
        bool takes = Resources.Load<AudioClip>("Audio/Sfx/gen_hurt_m_v2") != null && Sfx.Clip("gen_hurt_m") != null;
        Note($"SOUNDS: {loaded}/{shared.Length} shared sounds load, extra takes {(takes ? "found" : "MISSING")} (expect 12/12, found)");
        var mm = UnityEngine.Object.FindObjectOfType<MatchMenu>(true);
        var btn = mm != null ? mm.transform.Find("MenuButton") : null;
        Note($"MENU BUTTON ON MAIN MENU: {(btn == null ? "not built yet" : btn.gameObject.activeInHierarchy ? "VISIBLE" : "hidden")} (expect hidden or not built yet)");
    }

    static float animAt;
    static readonly Dictionary<BaseHero, float> legMax = new Dictionary<BaseHero, float>();
    static readonly Dictionary<BaseHero, float> skateSum = new Dictionary<BaseHero, float>();
    static readonly Dictionary<BaseHero, float> moveSum = new Dictionary<BaseHero, float>();
    static readonly Dictionary<BaseHero, Vector3> lastFoot = new Dictionary<BaseHero, Vector3>();
    static readonly Dictionary<BaseHero, Vector3> lastBody = new Dictionary<BaseHero, Vector3>();
    static readonly Dictionary<BaseHero, bool> lastWhich = new Dictionary<BaseHero, bool>();

    /// <summary>Every frame of the walk window: biggest thigh swing, and how far the planted (lower) foot slides
    /// over the ground compared with how far the body travels. Feet that stay put = no skating.</summary>
    static void SampleAnimation()
    {
        foreach (var kv in thighBefore)
        {
            var h = kv.Key; if (h == null) continue;
            var anim = h.GetComponent<ProceduralRigAnimator>(); if (anim == null) continue;
            float a = Quaternion.Angle(kv.Value, anim.bones[11].localRotation);
            legMax[h] = Mathf.Max(legMax.TryGetValue(h, out var m) ? m : 0f, a);
            var fr = anim.bones[13].position; var fl = anim.bones[16].position;
            bool rightDown = fr.y < fl.y;
            var foot = rightDown ? fr : fl;                                 // the planted (lower) foot
            var body = h.transform.position;
            bool sameFoot = lastWhich.TryGetValue(h, out var lw) && lw == rightDown;   // a hand-over between feet isn't a slide
            lastWhich[h] = rightDown;
            if (sameFoot && lastFoot.TryGetValue(h, out var lf) && lastBody.TryGetValue(h, out var lb))
            {
                float bodyStep = new Vector2(body.x - lb.x, body.z - lb.z).magnitude;
                if (bodyStep > 0.005f && bodyStep < 1f)                     // moving, not teleporting
                {
                    skateSum[h] = (skateSum.TryGetValue(h, out var ss) ? ss : 0f) + new Vector2(foot.x - lf.x, foot.z - lf.z).magnitude;
                    moveSum[h] = (moveSum.TryGetValue(h, out var ms) ? ms : 0f) + bodyStep;
                }
            }
            lastFoot[h] = foot; lastBody[h] = body;
            if (pausedBrains.Contains(h.GetComponent<BotBrain>()))
            {
                Vector3 toMid = -h.transform.position; toMid.y = 0f;                 // walk toward the middle of the map
                var dir = toMid.sqrMagnitude > 1f ? new Vector2(toMid.x, toMid.z).normalized : Vector2.right;
                h.SetMoveInputLocal(dir);
            }
        }
    }
    static readonly List<BotBrain> pausedBrains = new List<BotBrain>();

    static JungleCamp rubble, groan; static BaseHero groanBait;
    static float doseAtk0, doseAp0, doseMax0, doseNeon0;
    static JungleCamp pounceCamp; static BaseHero pounceHero; static Vector3 pounceHome; static float pounceHpBefore;

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > HardTimeout) { Note("TIMEOUT: smoke test ran out of time in phase " + phase); Finish(); return; }
        if (!EditorApplication.isPlaying) return;
        if (playStart < 0f) { playStart = Time.realtimeSinceStartup; return; }
        float t = Time.realtimeSinceStartup - playStart;
        SamplePosture(t);

        try
        {
            if (phase == 0 && t > 3f)
            {
                // Press LOCK IN the same way the player does: bots mode, first hero
                var fe = UnityEngine.Object.FindObjectOfType<FrontEnd>(true);
                if (fe == null) { Note("NO FrontEnd IN SCENE"); phase = 9; return; }
                var type = typeof(FrontEnd);
                var modeField = type.GetField("mode", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (modeField != null) modeField.SetValue(fe, Enum.Parse(modeField.FieldType, "Bots"));
                var lockIn = type.GetMethod("LockIn", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (lockIn == null) { Note("NO LockIn METHOD"); phase = 9; return; }
                // Run the first-time tutorial on autopilot during the same match
                TutorialDirector.Requested = true;
                TutorialDirector.AutoPilot = true;
                FrontEndChecks();
                Debug.Log("[SMOKE] pressing LOCK IN");
                lockIn.Invoke(fe, null);
                lockAt = t; phase = 1;
            }
            else if (phase == 1 && t > lockAt + 6f)
            {
                var fe = UnityEngine.Object.FindObjectOfType<FrontEnd>(true);
                var nm = NetworkManager.Singleton;
                Note($"AFTER LOCK IN (6s): frontEndActive={(fe != null && fe.gameObject.activeInHierarchy)} listening={(nm != null && nm.IsListening)} " +
                     $"spawned={(nm != null && nm.SpawnManager != null ? nm.SpawnManager.SpawnedObjectsList.Count : -1)} " +
                     $"hud={(UnityEngine.Object.FindObjectOfType<HUDManager>() != null)}");
                phase = 2;
            }
            else if (phase == 2 && t > lockAt + 9f)
            {
                // Shop: open the market UI, give the hero money, buy a weapon and a consumable
                var shopUi = UnityEngine.Object.FindObjectOfType<ShopUI>(true);
                if (shopUi == null) Note("SHOP: no ShopUI in HUD");
                else typeof(ShopUI).GetMethod("Open", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(shopUi, null);
                var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
                var nc = po != null ? po.GetComponent<NeonCurrency>() : null;
                if (nc == null || ShopManager.Instance == null) Note("SHOP: no local hero / NeonCurrency / ShopManager");
                else
                {
                    Note($"SHOP: starting Neon {nc.neon.Value}");
                    nc.neon.Value = 6000f;
                    ShopManager.Instance.PurchaseItemServerRpc("thermal_plasma_cannon");
                    ShopManager.Instance.PurchaseItemServerRpc("bio_foam_injector");
                }
                phase = 3;
            }
            else if (phase == 3 && t > lockAt + 12f)
            {
                var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
                var h = po != null ? po.GetComponent<BaseHero>() : null;
                var nc = po != null ? po.GetComponent<NeonCurrency>() : null;
                Note($"SHOP RESULT: inventory=[{string.Join(",", ShopManager.LocalInventory)}] neonLeft={(nc != null ? nc.neon.Value : -1)} " +
                     $"atk={(h != null ? h.baseAttackDamage : -1)} rangeBonus={(h != null ? h.attackRangeBonus : -1)} items={(ItemDatabase.Instance != null ? ItemDatabase.Instance.AllItems.Count : -1)} " +
                     $"icons={(ItemDatabase.Instance != null ? ItemDatabase.Instance.AllItems.Count(i => i.icon != null) : -1)}");
                // STRIKE doses: Heart-Breaker (+75 ATK, 30% lifesteal, -25% max HP) and Echo Chamber (+120 AP, no cooldowns 8 s)
                if (h != null && nc != null && ShopManager.Instance != null)
                {
                    nc.neon.Value += 1000f;
                    doseAtk0 = h.baseAttackDamage; doseAp0 = h.bonusAbilityPower; doseMax0 = h.maxHP.Value; doseNeon0 = nc.neon.Value;
                    ShopManager.Instance.PurchaseItemServerRpc("strike_heart_breaker");
                    ShopManager.Instance.PurchaseItemServerRpc("strike_echo_chamber");
                    var sd = h.strikeDose;
                    Note($"STRIKE DOSES: atk {doseAtk0}->{h.baseAttackDamage} (+75) ap {doseAp0}->{h.bonusAbilityPower} (+120) " +
                         $"maxHP {doseMax0:0}->{h.maxHP.Value:0} (x0.75) neon -{doseNeon0 - nc.neon.Value:0} (730) " +
                         $"lifesteal={(sd != null ? sd.Lifesteal : -1)} noCooldowns={(sd != null && sd.NoCooldowns)} cdDelta={h.CooldownDelta / Mathf.Max(1e-6f, Time.deltaTime):0}x " +
                         $"icons={ItemDatabase.Instance.AllItems.Count(i => i.dose != null && i.icon != null)}/6");
                }
                phase = 4;
            }
            else if (phase == 4 && t > lockAt + 14f)
            {
                // Jungle: every camp should have a live animated creature; kill one and check the rewards
                var camps = UnityEngine.Object.FindObjectsOfType<JungleCamp>();
                var sb = new StringBuilder($"JUNGLE: {camps.Length} camps:");
                foreach (var c in camps)
                {
                    var ca = c.GetComponentInChildren<CreatureAnimator>(true);
                    sb.Append($" [{c.monsterName} alive={c.isAlive.Value} hp={c.campHP.Value} clips={(ca != null ? ca.clips.Count(x => x != null) : -1)}]");
                }
                Note(sb.ToString());
                var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
                var h = po != null ? po.GetComponent<BaseHero>() : null;
                var boss = camps.FirstOrDefault(c => c.teamWideBuff && !c.announce && c.isAlive.Value) ?? camps.FirstOrDefault(c => c.isAlive.Value);
                // RUBBLE (mid-game boss): asleep until 8:00; wake him now so the next phase can check him and kill him
                rubble = camps.FirstOrDefault(c => c.monsterName == "RUBBLE");
                if (rubble != null)
                {
                    Note($"RUBBLE ASLEEP: alive={rubble.isAlive.Value} hp={rubble.campHP.Value}/{rubble.campMaxHP.Value} (expect alive=False before 8:00)");
                    rubble.ServerWakeNow();
                }
                else Note("RUBBLE: no boss pit in the scene");
                // GROAN (late boss): asleep until 12:00; wake him now, fight a bot, then check slams and the claw
                groan = camps.FirstOrDefault(c => c.monsterName == "GROAN");
                if (groan != null)
                {
                    Note($"GROAN ASLEEP: alive={groan.isAlive.Value} hp={groan.campHP.Value}/{groan.campMaxHP.Value} at {groan.transform.position} (expect alive=False)");
                    groan.ServerWakeNow();
                }
                else Note("GROAN: no boss pit in the scene");
                if (h != null && boss != null)
                {
                    jungleNeonBefore = po.GetComponent<NeonCurrency>().neon.Value;
                    boss.ServerTakeDamage(99999f, h);
                }
                // Pounce: a bot pokes another camp from 7 m away; the monster should leap at it and bite
                pounceCamp = camps.FirstOrDefault(c => c != boss && c.isAlive.Value);
                pounceHero = BaseHero.All.FirstOrDefault(x => x != null && x != h && !x.IsDead);
                if (pounceCamp != null && pounceHero != null)
                {
                    pounceHome = pounceCamp.transform.position;
                    Vector3 spot = pounceHome + new Vector3(7f, 0f, 0f);
                    if (NavMesh.SamplePosition(spot, out var hit, 4f, NavMesh.AllAreas)) spot = hit.position;
                    pounceHero.TeleportTo(spot);
                    pounceHpBefore = pounceHero.currentHP.Value;
                    pounceCamp.ServerTakeDamage(1f, pounceHero);
                }
                // Death -> hidden -> respawn on the two creatures that die flat on the floor (Shogun, Plague Rat),
                // fast-forwarded: they should come back standing normally
                foreach (var c in camps.Where(c => c != boss && c != pounceCamp && c.isAlive.Value &&
                                                   (c.monsterName.Contains("SHOGUN") || c.monsterName.Contains("PLAGUE RAT"))))
                {
                    c.respawnTime = 5f;
                    c.ServerTakeDamage(99999f, (BaseHero)null);
                    respawned.Add(c);
                }
                postureFrom = t;
                // -nographics: nothing is ever on screen, so culled animators never pose their bones and the
                // posture read 0° for everything (Dec 19 run). Make them animate so the check sees real poses.
                foreach (var cc in camps)
                {
                    foreach (var an in cc.GetComponentsInChildren<Animator>(true)) an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    foreach (var an in cc.GetComponentsInChildren<Animation>(true)) an.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                phase = 5;
            }
            else if (phase == 5 && t > lockAt + 16f)
            {
                var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
                var h = po != null ? po.GetComponent<BaseHero>() : null;
                if (h != null)
                    Note($"JUNGLE KILL: neon +{po.GetComponent<NeonCurrency>().neon.Value - jungleNeonBefore:0} " +
                         $"atkBuff={h.buffManager != null && h.buffManager.HasBuff("Jungle_ATK")} defBuff={h.buffManager != null && h.buffManager.HasBuff("Jungle_DEF_Armor")}");
                if (rubble != null && h != null)
                {
                    var rca = rubble.GetComponentInChildren<CreatureAnimator>(true);
                    Note($"RUBBLE AWAKE: alive={rubble.isAlive.Value} hp={rubble.campHP.Value}/{rubble.campMaxHP.Value} (expect 4200) " +
                         $"clips={(rca != null ? rca.clips.Count(x => x != null) : -1)}/6 clip={(rca != null ? rca.CurrentClip : "-")} maxAttack={(rca != null ? rca.maxAttackSeconds : -1)}");
                    rubble.ServerTakeDamage(99999f, h);
                    Note($"RUBBLE KILL: alive={rubble.isAlive.Value} rubbleAtk={h.buffManager != null && h.buffManager.HasBuff("Rubble_ATK")} " +
                         $"rubbleDef={h.buffManager != null && h.buffManager.HasBuff("Rubble_DEF_Armor")} (expect False True True)");
                }
                if (groan != null)
                {
                    var gca = groan.GetComponentInChildren<CreatureAnimator>(true);
                    Note($"GROAN AWAKE: alive={groan.isAlive.Value} hp={groan.campHP.Value}/{groan.campMaxHP.Value} (expect 9000) " +
                         $"clips={(gca != null ? gca.clips.Count(x => x != null) : -1)}/8 clip={(gca != null ? gca.CurrentClip : "-")}");
                    groanBait = BaseHero.All.LastOrDefault(x => x != null && x != h && x != pounceHero && !x.IsDead);
                    if (groanBait != null)
                    {
                        Vector3 near = groan.transform.position + new Vector3(-4.6f, 0f, 1.5f);
                        if (NavMesh.SamplePosition(near, out var gh, 4f, NavMesh.AllAreas)) near = gh.position;
                        groanBait.TeleportTo(near);
                        groan.ServerTakeDamage(1f, groanBait);
                    }
                }
                if (pounceCamp != null && pounceHero != null)
                {
                    float moved = Vector3.Distance(new Vector3(pounceHome.x, 0, pounceHome.z), new Vector3(pounceCamp.transform.position.x, 0, pounceCamp.transform.position.z));
                    float gap = Vector3.Distance(new Vector3(pounceHero.transform.position.x, 0, pounceHero.transform.position.z),
                                                 new Vector3(pounceCamp.transform.position.x, 0, pounceCamp.transform.position.z));
                    Note($"JUNGLE POUNCE: {pounceCamp.monsterName} leapt {moved:0.0}m, now {gap:0.0}m from {pounceHero.heroDisplayName}; " +
                         $"hero hp {pounceHpBefore:0}->{pounceHero.currentHP.Value:0} (expect leapt > 2 and hp lower)");
                }
                phase = 6;
            }
            else if (phase == 6 && t > lockAt + 17f)
            {
                // Recall: step out of base, press B, wait 8s, should be home
                var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
                var h = po != null ? po.GetComponent<BaseHero>() : null;
                Note($"MINIMAP: {(UnityEngine.Object.FindObjectOfType<MinimapUI>() != null ? "present" : "MISSING")} RECALL BUTTON: {(UnityEngine.Object.FindObjectOfType<RecallButtonUI>() != null ? "present" : "MISSING")}");
                if (h != null && !h.IsDead)
                {
                    var home = TeamManager.Instance != null ? TeamManager.Instance.GetSpawnPoint(h.Team) : null;
                    Vector3 away = home != null ? Vector3.MoveTowards(home.position, Vector3.zero, 14f) : new Vector3(-35, 0, -35);
                    h.TeleportTo(away);
                    h.RequestRecall();
                    Note($"RECALL START: recalling={h.recalling.Value} at {away}");
                }
                phase = 7;
            }
            else if (phase == 7 && t > lockAt + 27f)
            {
                var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
                var h = po != null ? po.GetComponent<BaseHero>() : null;
                var home = h != null && TeamManager.Instance != null ? TeamManager.Instance.GetSpawnPoint(h.Team) : null;
                if (groan != null && h != null)
                {
                    Note($"GROAN FIGHT: slams={groan.Slams} (hit {groan.SlamHits}) grabs={groan.Grabs} (caught {groan.GrabHits}) hp={groan.campHP.Value:0} at {groan.transform.position} (expect slams + grabs > 0)");
                    groan.ServerTakeDamage(groan.campMaxHP.Value * 0.8f, h);
                    groan.ServerTakeDamage(99999f, h);
                    var gb = h.buffManager;
                    Note($"GROAN KILL: alive={groan.isAlive.Value} atk={gb != null && gb.HasBuff("Groan_ATK")} def={gb != null && gb.HasBuff("Groan_DEF_Armor")} " +
                         $"extraction={gb != null && gb.HasBuff("ExtractionCharge_Speed")} (expect False True True True)");
                }
                if (h != null && home != null)
                    Note($"RECALL END: recalling={h.recalling.Value} distanceFromFountain={Vector3.Distance(h.transform.position, home.position):0.0}m");
                if (h != null)
                {
                    // Skill points: learn Q and (if level 6+) R the way the + badge does
                    h.RequestRankUp(0); h.RequestRankUp(3);
                }
                phase = 8;
            }
            else if (phase == 8 && t > lockAt + MatchSeconds)
            {
                var td = TutorialDirector.Instance;
                Note($"TUTORIAL: created={(td != null)} step={(td != null ? td.CurrentStep : "-")} finished={(td != null && td.Finished)} doneFlag={TutorialDirector.Done}");
                var po2 = NetworkManager.Singleton.LocalClient?.PlayerObject;
                var h2 = po2 != null ? po2.GetComponent<BaseHero>() : null;
                if (h2 != null)
                    Note($"RANKS: level={h2.level.Value} Q={h2.AbilityRank(0)} W={h2.AbilityRank(1)} E={h2.AbilityRank(2)} R={h2.AbilityRank(3)} points={h2.skillPoints.Value} rankUI={UnityEngine.Object.FindObjectsOfType<AbilityRankUI>().Length}");
                int botsRanked = 0, bots = 0;
                foreach (var b in BaseHero.All) if (b != null && b.isBot) { bots++; if (b.AbilityRank(0) + b.AbilityRank(1) + b.AbilityRank(2) + b.AbilityRank(3) > 0) botsRanked++; }
                Note($"BOT RANKS: {botsRanked}/{bots} bots have learned abilities");
                var nm = NetworkManager.Singleton;
                Note($"AFTER {MatchSeconds}s: spawned={(nm != null && nm.SpawnManager != null ? nm.SpawnManager.SpawnedObjectsList.Count : -1)}");

                VisualCheck();

                // Match menu + conduct: present, and the tutorial must never arm the leave penalty
                Note($"MATCH MENU: {(UnityEngine.Object.FindObjectOfType<MatchMenu>(true) != null ? "present" : "MISSING")} " +
                     $"conduct={(MatchConduct.Instance != null)} armedInTutorial={(MatchConduct.Instance != null && MatchConduct.Instance.Armed)} (expect False)");
                Note($"LEAVE LOCKOUT MINUTES: {LeaverPenalty.MinutesFor(1)}/{LeaverPenalty.MinutesFor(2)}/{LeaverPenalty.MinutesFor(3)}/{LeaverPenalty.MinutesFor(4)} (expect 5/10/20/20)  " +
                     $"VOTE NEEDS: 1->{SurrenderVote.Needed(1)} 2->{SurrenderVote.Needed(2)} 3->{SurrenderVote.Needed(3)} 4->{SurrenderVote.Needed(4)} 5->{SurrenderVote.Needed(5)} (expect 1/2/3/3/4)");

                animAt = t; phase = 11;          // watch the heroes walk for 3 s before the surrender ends the match
            }
            else if (phase == 11)
            {
                SampleAnimation();
                if (t < animAt + 3f) return;
                VisualCheckAfter();
                // Surrender: refused before 5:00; at 5:00+ a team with one person ends the match on the spot
                var nm = NetworkManager.Singleton;
                var gm = GameManager.Instance;
                var sv = SurrenderVote.Instance;
                if (gm == null || sv == null || nm == null) { Note("SURRENDER: no GameManager / SurrenderVote"); phase = 9; }
                else
                {
                    sv.ServerCall(nm.LocalClientId);
                    Note($"SURRENDER EARLY at {gm.GetFormattedGameTime()}: gameActive={gm.gameActive.Value} (expect True)");
                    gm.gameTime.Value = SurrenderVote.UnlockSeconds + 1f;
                    sv.ServerCall(nm.LocalClientId);
                    surrenderAt = t; phase = 10;
                }
            }
            else if (phase == 10 && t > surrenderAt + 2f)
            {
                var gm = GameManager.Instance;
                Note($"SURRENDER AT 5:01: gameActive={(gm != null && gm.gameActive.Value)} (expect False) endScreen={EndScreen.IsShowing} (expect True)");
                phase = 9;
            }
            else if (phase == 9)
            {
                Finish();
            }
        }
        catch (Exception e)
        {
            var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            Note($"THROWN IN PHASE {phase}: {inner.GetType().Name}: {inner.Message} @ {string.Join(" <- ", (inner.StackTrace ?? "").Split('\n').Take(4).Select(l => l.Trim()))}");
            phase = 9;
        }
    }

    // ── Visual checks (Dec 13 playtest: invisible minions, yellow pod after respawn, kill feed, sliding heroes) ──
    static void VisualCheck()
    {
        var key = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional).Select(l => $"{l.name}={l.intensity:0.00}");
        Note($"LIGHTS: ambient={RenderSettings.ambientMode} sky={RenderSettings.ambientSkyColor} [{string.Join(", ", key)}]");

        // Minions: their real posed height on screen, per team (knight was ~0.01 m before the fix)
        foreach (var team in new[] { NeonTeam.TheStrip, NeonTeam.Architecture })
        {
            var m = UnityEngine.Object.FindObjectsOfType<Minion>().FirstOrDefault(x => x.TargetTeam == team && x.IsTargetAlive);
            if (m == null) { Note($"MINION {team}: none alive"); continue; }
            var model = m.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is LineRenderer)).ToArray();
            ModelMeasure.WorldBounds(m.gameObject, out var b);
            Note($"MINION {team}: renderers={model.Length} posedHeight={b.size.y:0.00}m (expect ~1.2-1.65) centerOffset={(b.center - m.transform.position).magnitude:0.00}m");
        }

        // Top lane: are waves getting past the corner? (top-left of the map; index 2+ = past it)
        var top = UnityEngine.Object.FindObjectsOfType<Minion>().Where(x => x.IsTargetAlive && (x.transform.position.x < -34f || x.transform.position.z > 34f)).ToList();
        Note($"TOP LANE MINIONS: {top.Count} " + string.Join(" ", top.Take(12).Select(x => $"[{(x.TargetTeam == NeonTeam.TheStrip ? "S" : "A")} wp{x.WaypointIndex} ({x.transform.position.x:0},{x.transform.position.z:0})]")));

        // Mid lane (Dec 21: the base exits were walled shut): minions on the diagonal, and how far down it they got.
        // A wave that made it out of its base is past x+z = ±64 (the old choke point was at about ±74).
        var midM = UnityEngine.Object.FindObjectsOfType<Minion>().Where(x => x.IsTargetAlive && Mathf.Abs(x.transform.position.x - x.transform.position.z) < 9f).ToList();
        int archOut = midM.Count(x => x.TargetTeam == NeonTeam.Architecture && x.transform.position.x + x.transform.position.z < 64f);
        int stripOut = midM.Count(x => x.TargetTeam == NeonTeam.TheStrip && x.transform.position.x + x.transform.position.z > -64f);
        // River (Dec 21, Kayla: a rock wall cut through the STRIKE river): sweep both branches, 1 m inside each bank
        var wetWalls = new HashSet<Transform>();
        foreach (var (path, r) in new[] { (NeonStrikeSetup.ChannelLine, NeonStrikeSetup.ChannelHalfWidth - 1f),
                                          (NeonStrikeSetup.ChannelArm, NeonStrikeSetup.ChannelArmHalfWidth - 1f) })
            for (int i = 0; i < path.Length - 1; i++)
                for (float f = 0f; f <= 1.001f; f += 0.05f)
                    foreach (var c in Physics.OverlapSphere(Vector3.Lerp(path[i], path[i + 1], f) + Vector3.up, r))
                        for (var tr = c.transform; tr != null; tr = tr.parent)
                            if (tr.name == "ARENA WALLS" || tr.name == "Jungle Walls") { wetWalls.Add(c.transform); break; }
        Note($"RIVER CLEAR: {wetWalls.Count} wall pieces in the water (expect 0) " +
             string.Join(" ", wetWalls.Take(6).Select(w => $"[{w.name} ({w.position.x:0},{w.position.z:0})]")));

        Note($"MID LANE MINIONS: {midM.Count} on mid, out of their base: Architecture {archOut}, Strip {stripOut} (expect both > 0) " +
             string.Join(" ", midM.Take(10).Select(x => $"[{(x.TargetTeam == NeonTeam.TheStrip ? "S" : "A")} ({x.transform.position.x:0},{x.transform.position.z:0})]")));
        foreach (var (name, from) in new[] { ("Architecture", new Vector3(46f, 0f, 46f)), ("Strip", new Vector3(-46f, 0f, -46f)) })
        {
            var path = new NavMeshPath();
            bool okA = NavMesh.SamplePosition(from, out var ha, 6f, NavMesh.AllAreas);
            bool okB = NavMesh.SamplePosition(Vector3.zero, out var hb, 6f, NavMesh.AllAreas);
            bool got = okA && okB && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            float len = 0f; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            Note($"MID EXIT PATH {name}: {(got ? path.status.ToString() : "no path")} length={len:0}m straight={Vector3.Distance(from, Vector3.zero):0}m (expect PathComplete, length close to straight)");
        }

        // Kill feed: pinned under the minimap, not floating next to the hero
        var hud = UnityEngine.Object.FindObjectOfType<HUDManager>();
        if (hud != null && hud.killFeedText != null)
        {
            var kf = hud.killFeedText.rectTransform;
            HUDManager.PostKillFeed("SmokeKiller", "SmokeVictim");
            Note($"KILL FEED: parent={kf.parent.name} anchor={kf.anchorMin} pos={kf.anchoredPosition} lines={hud.killFeedText.text.Split('\n').Length}");
        }

        // Respawn: hide the local hero like a death does, then bring it back in VisualCheckAfter
        var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
        var rs = po != null ? po.GetComponent<RespawnSystem>() : null;
        if (rs != null) typeof(RespawnSystem).GetMethod("DisableHeroClientRpc", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(rs, null);

        // Heroes: textured skin, capsule hidden, and remember a thigh bone to see if it moves
        thighBefore.Clear(); chestBefore.Clear(); posBefore.Clear();
        legMax.Clear(); skateSum.Clear(); moveSum.Clear(); lastFoot.Clear(); lastBody.Clear(); lastWhich.Clear();
        BotBrain.HoldAll = false;                        // the tutorial parks bots at the fountain: let them walk
        var sb = new StringBuilder("HEROES:");
        foreach (var h in BaseHero.All)
        {
            if (h == null) continue;
            var smr = h.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var capsule = h.GetComponent<MeshRenderer>();
            var anim = h.GetComponent<ProceduralRigAnimator>();
            var tex = smr != null && smr.sharedMaterial != null ? smr.sharedMaterial.mainTexture : null;
            sb.Append($" [{h.heroDisplayName} skin={(smr != null)} tex={(tex != null ? tex.name : "NONE")} capsuleOn={(capsule != null && capsule.enabled)}]");
            if (anim != null && anim.bones != null && anim.bones.Length > 11 && anim.bones[11] != null)
            {
                // Walk them ourselves for the 3 s window (at 1:00 the bots are mostly waiting for minions)
                var brain = h.GetComponent<BotBrain>();
                if (brain != null && brain.enabled) { brain.enabled = false; pausedBrains.Add(brain); }
                thighBefore[h] = anim.bones[11].localRotation;
                chestBefore[h] = anim.bones[2].localRotation;
                posBefore[h] = h.transform.position;
            }
        }
        Note(sb.ToString());

        // Effects: every folder loaded, effects actually played during the match, and a burn shows fire
        int recipes = BaseHero.All.Count(x => x != null && HeroFX.HasRecipe(x.heroDisplayName));
        Note($"FX: {NeonFX.LoadedCount()}/{NeonFX.Names.Length} effects loaded, {NeonFX.Spawned} played so far this match, " +
             $"{recipes}/{BaseHero.All.Count} heroes on the field have hand-picked recipes (expect all effects loaded and played > 0)");
        Note($"SFX packs: minion_shot={Sfx.Has("minion_shot")} siege_shot={Sfx.Has("siege_shot")} prism_q_lance={Sfx.Has("prism_q_lance")} " +
             $"surge_strike={Sfx.Has("surge_strike")} channel_splash={Sfx.Has("channel_splash")} status_burn={Sfx.Has("status_burn")} (expect all True)");
        burnTest = BaseHero.All.FirstOrDefault(x => x != null && !x.IsDead && x.GetComponent<StatusEffectSystem>() != null);
        if (burnTest != null) burnTest.GetComponent<StatusEffectSystem>().ApplyBurn(null, 1f, 4f);
    }
    static BaseHero burnTest;

    /// <summary>The Boardroom (Architecture spawn platform): every spawn spot must be on the walkable floor and have a
    /// complete path out to mid lane, so nobody respawns stuck inside a room of the platform.</summary>
    static void BoardroomCheck()
    {
        var tm = TeamManager.Instance;
        var pts = tm != null ? tm.architectureSpawnPoints : null;
        if (pts == null || pts.Length == 0) { Note("BOARDROOM: no Architecture spawn points"); return; }
        bool art = GameObject.Find("ArchFountain (art)") != null;
        int onMesh = 0, paths = 0;
        var path = new NavMeshPath();
        foreach (var t in pts)
        {
            if (t == null || !NavMesh.SamplePosition(t.position, out var hit, 1.2f, NavMesh.AllAreas)) continue;
            onMesh++;
            Vector3 mid = new Vector3(38f, 0f, 38f);   // on the plaza steps now: stand on the ramp there
            if (NavMesh.SamplePosition(mid + Vector3.up, out var midHit, 3f, NavMesh.AllAreas)) mid = midHit.position;
            if (NavMesh.CalculatePath(hit.position, mid, NavMesh.AllAreas, path) &&
                path.status == NavMeshPathStatus.PathComplete) paths++;
        }
        Note($"BOARDROOM: art={art} spawnsOnFloor={onMesh}/{pts.Length} pathsToMid={paths}/{pts.Length} (expect True 5/5 5/5)");
    }

    /// <summary>The raised Architecture plateau: the floor really is up there (hero collider and minion NavMesh),
    /// the painted stairs ramp evenly down to the lanes, and both fountains can walk out to all three of their lanes.</summary>
    static void PlazaCheck()
    {
        float top = FloorAt(new Vector3(47f, 0f, 47f)), stairs = FloorAt(new Vector3(38.85f, 0f, 46.5f)), lane = FloorAt(new Vector3(35f, 0f, 46f));
        float navTop = NavMesh.SamplePosition(new Vector3(47f, 1.2f, 47f), out var nt, 1f, NavMesh.AllAreas) ? nt.position.y : float.NaN;
        bool art = GameObject.Find("Plateau + stairs") != null;
        Note($"ARCH PLATEAU: art={art} floorTop={top:0.00} navTop={navTop:0.00} (expect ~1.20) stairsHalfway={stairs:0.00} (expect ~0.60) lane={lane:0.00} (expect 0.00)");
        var tm = TeamManager.Instance;
        var nodes = UnityEngine.Object.FindObjectsOfType<StructuralNode>();
        var nexus = UnityEngine.Object.FindObjectsOfType<NexusCore>();
        foreach (var (name, team, spawns) in new[]
        {
            ("STRIP", NeonTeam.TheStrip, tm != null ? tm.stripSpawnPoints : null),
            ("ARCH", NeonTeam.Architecture, tm != null ? tm.architectureSpawnPoints : null),
        })
        {
            int routes = 0, tried = 0;
            var path = new NavMeshPath();
            Transform from = spawns != null && spawns.Length > 0 ? spawns[0] : null;
            float spawnY = from != null ? from.position.y : float.NaN;
            if (from != null && NavMesh.SamplePosition(from.position, out var fh, 1.5f, NavMesh.AllAreas))
                foreach (var n in nodes)
                {
                    if (n == null || n.owningTeam != team || n.nodeType != NodeType.Inhibitor) continue;
                    tried++;
                    if (NavMesh.SamplePosition(n.transform.position, out var nh, 6f, NavMesh.AllAreas) &&
                        NavMesh.CalculatePath(fh.position, nh.position, NavMesh.AllAreas, path) &&
                        path.status == NavMeshPathStatus.PathComplete) routes++;
                }
            var core = nexus.FirstOrDefault(c => c != null && c.owningTeam == team);
            Note($"BASE {name}: spawnY={spawnY:0.00} (expect {(team == NeonTeam.Architecture ? "~2.20" : "~1.00")}) " +
                 $"nexusY={(core != null ? core.transform.position.y : float.NaN):0.00} fountainToInhibitors={routes}/{tried} (expect 3/3)");
        }
    }

    /// <summary>Raised sidewalks: block tops stand 0.35 m up, the NavMesh is on top of them, and you can walk
    /// from a block down to the street and back (the curb ramps connect).</summary>
    static void SidewalkCheck()
    {
        bool art = GameObject.Find("Sidewalks") != null;
        var pts = new[] { new Vector3(-37.66f, 0f, 12.3f), new Vector3(6.76f, 0f, 11.37f), new Vector3(-40.74f, 0f, -28.45f), new Vector3(1.81f, 0f, -13.26f) };
        string floors = string.Join(",", pts.Select(q => FloorAt(q).ToString("0.00")));
        string navs = string.Join(",", pts.Select(q => NavMesh.SamplePosition(q + Vector3.up * 0.4f, out var h, 1f, NavMesh.AllAreas) ? h.position.y.ToString("0.00") : "none"));
        int routes = 0;
        var tm = TeamManager.Instance;
        var path = new NavMeshPath();
        var spawn = tm != null && tm.stripSpawnPoints != null && tm.stripSpawnPoints.Length > 0 ? tm.stripSpawnPoints[0] : null;
        if (spawn != null && NavMesh.SamplePosition(spawn.position, out var sh, 1.5f, NavMesh.AllAreas))
            foreach (var q in pts)
                if (NavMesh.SamplePosition(q + Vector3.up * 0.4f, out var qh, 1f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(sh.position, qh.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) routes++;
        Note($"SIDEWALKS: art={art} blockFloors={floors} navOnBlocks={navs} (expect ~0.35 each) fountainToBlocks={routes}/{pts.Length} (expect all)");
    }

    /// <summary>Heroes built from Kayla's own rig (RiggedHero): the clips are there and really move the bones.
    /// Poses a copy of the model off to the side, so it works whether or not that hero is in this match.</summary>
    static void RiggedHeroCheck()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/NeonStrike/Prefabs" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var player = prefab != null ? prefab.GetComponent<HeroClipAnimator>() : null;
            if (player == null) continue;
            var modelSrc = prefab.transform.Find("Model");
            var copy = UnityEngine.Object.Instantiate(modelSrc.gameObject, new Vector3(0f, -50f, 0f), Quaternion.identity);
            var anim = copy.GetComponent<Animation>();
            var smr = copy.GetComponentInChildren<SkinnedMeshRenderer>();
            int clips = anim != null ? anim.GetClipCount() : 0;
            string probe = player.casts != null && player.casts.Length > 0 ? player.casts[0] : player.idle;
            var hand = copy.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.ToLowerInvariant().StartsWith("hand"));
            float moved = -1f;
            var clip = anim != null ? anim.GetClip(probe ?? "") : null;
            if (clip != null && hand != null)
            {
                clip.SampleAnimation(copy, 0f); Vector3 a0 = hand.position;
                clip.SampleAnimation(copy, clip.length * 0.45f); moved = Vector3.Distance(a0, hand.position);
            }
            var missing = new[] { player.idle, player.move, player.spawn, player.death, player.hit }
                .Concat(player.attacks ?? new string[0]).Concat(player.casts ?? new string[0])
                .Where(n => !string.IsNullOrEmpty(n) && (anim == null || anim.GetClip(n) == null)).ToArray();
            Note($"RIGGED HERO {prefab.name}: clips={clips} bones={(smr != null ? smr.bones.Length : 0)} tris={(smr != null && smr.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 : 0)} " +
                 $"tex={(smr != null && smr.sharedMaterial != null && smr.sharedMaterial.mainTexture != null ? smr.sharedMaterial.mainTexture.name : "none")} " +
                 $"handMoved={moved:0.00}m in {probe} (expect > 0.1) missingClips=[{string.Join(",", missing)}] (expect none)");
            UnityEngine.Object.Destroy(copy);
        }
    }

    /// <summary>The jungle creatures stand the right way up while their clips play: a fresh copy of each model,
    /// rest pose vs the Idle and attack clips the camps really use (and the raw imported Idle, to show what the
    /// fix removed). Measures the body bone's world tilt, so a tipped armature shows even when no bone moves locally.</summary>
    static void CreatureWorldPosture()
    {
        var done = new HashSet<string>();
        foreach (var ca in UnityEngine.Object.FindObjectsOfType<CreatureAnimator>(true))
        {
            string creature = ca.gameObject.name;
            if (!done.Add(creature) || ca.clips == null || ca.clips.Length < 2) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/NeonStrike/Models/Creatures/{creature}/{creature}.fbx");
            var raw = AssetDatabase.LoadAllAssetsAtPath($"Assets/NeonStrike/Models/Creatures/{creature}/{creature}@Idle.fbx")
                                   .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (prefab == null) continue;
            var copy = UnityEngine.Object.Instantiate(prefab, new Vector3(0f, -80f, 0f), Quaternion.identity);
            var bones = copy.GetComponentsInChildren<Transform>(true);
            var body = bones.FirstOrDefault(t => t.name == "Body") ?? bones.FirstOrDefault(t => t.name == "Hips") ?? bones.FirstOrDefault(t => t.name == "Pelvis");
            if (body == null) { UnityEngine.Object.Destroy(copy); continue; }
            Quaternion rest = Quaternion.Inverse(copy.transform.rotation) * body.rotation;
            var restPts = bones.Select(b => copy.transform.InverseTransformPoint(b.position)).ToArray();
            float moved = 0f, rootTurn = 0f;
            Quaternion rootRest = copy.transform.rotation;
            // Creatures play legacy clips now (CreatureAnimator), and SampleAnimation is exactly how those pose
            float Tilt(AnimationClip c, float f)
            {
                if (c == null) return float.NaN;
                copy.transform.rotation = rootRest;
                c.SampleAnimation(copy, c.length * f);
                rootTurn = Mathf.Max(rootTurn, Quaternion.Angle(rootRest, copy.transform.rotation));   // the whole creature turned
                for (int k = 0; k < bones.Length; k++)
                    moved = Mathf.Max(moved, Vector3.Distance(restPts[k], copy.transform.InverseTransformPoint(bones[k].position)) / Mathf.Max(0.01f, copy.transform.lossyScale.x));
                Quaternion now = Quaternion.Inverse(copy.transform.rotation) * body.rotation;
                return Quaternion.Angle(rest, now);
            }
            float idle = Mathf.Max(Tilt(ca.clips[0], 0.25f), Tilt(ca.clips[0], 0.75f));
            float attack = Tilt(ca.clips[1], 0.5f);
            float spawnEnd = ca.clips.Length > 4 ? Tilt(ca.clips[4], 0.999f) : float.NaN;
            float ourRootTurn = rootTurn;
            rootTurn = 0f;
            if (raw != null) Tilt(raw, 0.5f);   // the clip as imported, for comparison
            Note($"CREATURE CLIP POSTURE {creature}: idle={idle:0}° attack={attack:0}° spawnEnd={spawnEnd:0}° (expect < 35) bonesMoved={moved:0.00}m (expect > 0.05) " +
                 $"wholeCreatureTurned={ourRootTurn:0}° (expect 0) importedClipTurnsIt={rootTurn:0}° (90 = the tipped-over bug) legacy={ca.clips.All(x => x == null || x.legacy)}");
            UnityEngine.Object.Destroy(copy);
        }
    }

    /// <summary>Heroes walk through minions (their layers never collide) and minions steer round heroes; a
    /// tapped ability locks on to a champion first, then the nearest minion.</summary>
    static void UnitChecks()
    {
        var heroes = UnityEngine.Object.FindObjectsOfType<BaseHero>();
        var minions = UnityEngine.Object.FindObjectsOfType<Minion>();
        int heroL = heroes.Count(h => h.gameObject.layer == UnitLayers.Heroes), minL = minions.Count(m => m.gameObject.layer == UnitLayers.Minions);
        int obst = heroes.Count(h => h.GetComponent<UnityEngine.AI.NavMeshObstacle>() != null);
        bool ignored = Physics.GetIgnoreLayerCollision(UnitLayers.Heroes, UnitLayers.Minions);
        Note($"UNIT COLLISION: heroesOnLayer={heroL}/{heroes.Length} minionsOnLayer={minL}/{minions.Length} heroMinionCollisionOff={ignored} heroAvoidance={obst}/{heroes.Length} (expect all)");
        // Lock-on: stand a hero next to an enemy minion with no enemy champion near, then next to both
        var m = minions.FirstOrDefault(x => x != null && x.IsTargetAlive);
        var h = m != null ? heroes.FirstOrDefault(x => x != null && Targeting.IsHostile(x.Team, m.TargetTeam)) : null;
        if (m != null && h != null)
        {
            Vector3 from = m.transform.position + Vector3.right * 4f;
            Vector3 got = HeroController.QuickCastTargetFrom(from, h, 9f, from + Vector3.forward * 5f);
            float toMinion = Vector3.Distance(new Vector3(got.x, 0, got.z), new Vector3(m.transform.position.x, 0, m.transform.position.z));
            var enemyHero = heroes.FirstOrDefault(x => x != null && x != h && Targeting.IsHostile(h.Team, x.Team) && !x.IsDead &&
                                                       Vector3.Distance(x.transform.position, from) <= 9f);
            Note($"QUICK CAST LOCK-ON: {h.heroDisplayName} near a minion -> {(enemyHero != null ? "champion in range, aimed " + Vector3.Distance(got, enemyHero.transform.position).ToString("0.0") + "m from them" : "aimed " + toMinion.ToString("0.0") + "m from the minion")} (expect ~0)");
        }
    }

    /// <summary>Height of the first solid floor under p (everything that blocks a hero, plaza ramps included).</summary>
    static float FloorAt(Vector3 p) =>
        Physics.Raycast(new Vector3(p.x, 30f, p.z), Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : float.NaN;

    static void VisualCheckAfter()
    {
        var po = NetworkManager.Singleton.LocalClient?.PlayerObject;
        var rs = po != null ? po.GetComponent<RespawnSystem>() : null;
        if (rs != null)
        {
            typeof(RespawnSystem).GetMethod("EnableHeroClientRpc", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(rs, null);
            var capsule = po.GetComponent<MeshRenderer>();
            var smr = po.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Note($"RESPAWN VISUALS: capsuleOn={(capsule != null && capsule.enabled)} (expect False when a model exists) modelOn={(smr != null && smr.enabled)} (expect True)");
        }
        foreach (var br in pausedBrains) if (br != null) { br.enabled = true; br.GetComponent<BaseHero>().Real()?.SetMoveInputLocal(Vector2.zero); }
        pausedBrains.Clear();
        BoardroomCheck();
        PlazaCheck();
        RiggedHeroCheck();
        CreatureWorldPosture();
        UnitChecks();
        SidewalkCheck();
        PostureReport();
        if (burnTest != null)
            Note($"FX BURN: {burnTest.heroDisplayName} burning={burnTest.GetComponent<StatusEffectSystem>().isBurning.Value} fireOnScreen={NeonFX.ActiveCount("Burn")} (expect True / 1+)");
        var sb = new StringBuilder("HERO ANIMATION (3 s, bots released):");
        foreach (var kv in thighBefore)
        {
            var h = kv.Key;
            if (h == null) continue;
            var anim = h.GetComponent<ProceduralRigAnimator>();
            if (anim == null) continue;
            float walked = Vector3.Distance(posBefore[h], h.transform.position);
            float legDeg = legMax.TryGetValue(h, out var lm) ? lm : Quaternion.Angle(kv.Value, anim.bones[11].localRotation);
            float chestDeg = Quaternion.Angle(chestBefore[h], anim.bones[2].localRotation);
            float moved = moveSum.TryGetValue(h, out var mv) ? mv : 0f, skate = skateSum.TryGetValue(h, out var sk) ? sk : 0f;
            string slide = moved > 0.5f ? $"{100f * skate / moved:0}%" : "-";
            sb.Append($" [{h.heroDisplayName} walked={walked:0.0}m legMax={legDeg:0.0}deg footSlide={slide} chest={chestDeg:0.0}deg]");
        }
        Note(sb.ToString() + "  (walking hero: legMax > 15; footSlide = how far the planted foot slides vs the body, lower is better, < 35% reads as stepping)");
    }

    static void Note(string s) { lock (report) report.Add(s); Debug.Log("[SMOKE] " + s); }

    static bool finished;
    static void Finish()
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        Application.logMessageReceivedThreaded -= OnLog;
        var sb = new StringBuilder();
        lock (report) foreach (var r in report) sb.AppendLine(r.Replace("\r", " ").Replace("\n", " "));
        if (report.Count == 0) sb.AppendLine("CLEAN: no errors");
        File.WriteAllText(OutPath, sb.ToString());
        Debug.Log("[SMOKE] done\n" + sb);
        EditorApplication.Exit(0);
    }
}
#endif
