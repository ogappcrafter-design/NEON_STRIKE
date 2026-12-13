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
        string first = msg.Split('\n')[0];
        if (!seen.Add(first)) return;
        var lines = (stack ?? "").Split('\n').Where(l => l.Trim().Length > 0).Take(4);
        lock (report) report.Add($"{type.ToString().ToUpper()}: {first} @ {string.Join(" <- ", lines.Select(l => l.Trim()))}");
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > HardTimeout) { Note("TIMEOUT: smoke test ran out of time in phase " + phase); Finish(); return; }
        if (!EditorApplication.isPlaying) return;
        if (playStart < 0f) { playStart = Time.realtimeSinceStartup; return; }
        float t = Time.realtimeSinceStartup - playStart;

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
                var boss = camps.FirstOrDefault(c => c.teamWideBuff) ?? camps.FirstOrDefault();
                if (h != null && boss != null)
                {
                    jungleNeonBefore = po.GetComponent<NeonCurrency>().neon.Value;
                    boss.ServerTakeDamage(99999f, h);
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

                // Match menu + conduct: present, and the tutorial must never arm the leave penalty
                Note($"MATCH MENU: {(UnityEngine.Object.FindObjectOfType<MatchMenu>(true) != null ? "present" : "MISSING")} " +
                     $"conduct={(MatchConduct.Instance != null)} armedInTutorial={(MatchConduct.Instance != null && MatchConduct.Instance.Armed)} (expect False)");
                Note($"LEAVE LOCKOUT MINUTES: {LeaverPenalty.MinutesFor(1)}/{LeaverPenalty.MinutesFor(2)}/{LeaverPenalty.MinutesFor(3)}/{LeaverPenalty.MinutesFor(4)} (expect 5/10/20/20)  " +
                     $"VOTE NEEDS: 1->{SurrenderVote.Needed(1)} 2->{SurrenderVote.Needed(2)} 3->{SurrenderVote.Needed(3)} 4->{SurrenderVote.Needed(4)} 5->{SurrenderVote.Needed(5)} (expect 1/2/3/3/4)");

                // Surrender: refused before 5:00; at 5:00+ a team with one person ends the match on the spot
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
