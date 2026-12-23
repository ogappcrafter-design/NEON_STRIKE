#if UNITY_EDITOR
// ─────────────────────────────────────────────────────────────────────────────
//  CIShots — screenshots of the real UI from the cloud build.
//
//  The APK build and the robot playtest run with -nographics, so nobody sees a
//  pixel until the APK is on Kayla's phone. This runs the editor a third time
//  WITH graphics (software OpenGL under a virtual display), walks the front end
//  and a short match, and saves 1920x1080 PNGs of each screen to shots/. The
//  workflow uploads them to the "ci-shots" release so they can be checked
//  before anyone installs anything.
//
//  Overlay canvases aren't drawn by cameras, so for each shot every camera
//  renders into one 1920x1080 texture and every overlay canvas is switched to
//  "Screen Space - Camera" on the top camera for a few frames, then put back.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CIShots
{
    const string ScenePath = "Assets/NeonStrike/Scenes/TheStrip.unity";
    const double HardTimeout = 600;
    const int W = 1920, H = 1080;

    static string OutDir => Path.GetFullPath("shots");
    static readonly List<string> notes = new List<string>();
    static double started;
    static float playStart = -1f, stepAt;
    static int step;
    static bool legalShot;
    static readonly List<UnityEngine.UI.RectMask2D> unmasked = new List<UnityEngine.UI.RectMask2D>();
    static string pending;                    // shot being prepared (canvases switched, camera on the texture)
    static float pendingAt;
    static RenderTexture rt;
    static readonly List<Canvas> switched = new List<Canvas>();
    static readonly List<Camera> targeted = new List<Camera>();

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        try
        {
            Note($"graphics: {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { Note("no graphics device: nothing to draw with"); Quit(); return; }
            EditorSettings.asyncShaderCompilation = false;            // no cyan stand-in shaders in the pictures
            EditorSceneManager.OpenScene(ScenePath);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            PlayerPrefs.SetInt(TutorialDirector.DoneKey, 1);          // straight into a match, no tutorial overlay
            PlayerPrefs.Save();
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Note("SETUP FAILED: " + e); Quit(); }
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > HardTimeout) { Note("TIMEOUT at step " + step); Quit(); return; }
        if (!EditorApplication.isPlaying) return;
        if (playStart < 0f) { playStart = Time.realtimeSinceStartup; stepAt = 9f; return; }
        float t = Time.realtimeSinceStartup - playStart;

        try
        {
            if (pending != null)
            {
                if (t >= pendingAt) { Capture(pending); pending = null; }
                return;
            }
            // The copyright page opens the game and moves on to the title by itself after 6 s
            if (!legalShot && t >= 2.5f) { legalShot = true; Prepare("00_copyright", t); return; }
            if (t < stepAt) return;

            var fe = UnityEngine.Object.FindObjectOfType<FrontEnd>(true);
            switch (step)
            {
                case 0: Prepare("01_title", t); Next(t, 2f); break;
                case 1: GoPage(fe, "Menu"); Next(t, 3f); break;
                case 2: Prepare("02_menu", t); step = 99; Next(t, 2f); break;
                // Store: as a new player sees it, then with everything bought and COUNT ROT on
                case 100: GoPage(fe, "Store"); Next(t, 3f); break;
                case 101: Prepare("02b_store", t); Next(t, 2f); break;
                case 102:
                {
                    foreach (var it in NeonStore.Items) if (NeonStore.HasArt(it)) NeonStore.Buy(it);
                    NeonStore.Equip(NeonStore.Find("count_rot")); NeonStore.Equip(NeonStore.Find("deep_tide"));
                    var sp = UnityEngine.Object.FindObjectOfType<MatchSpawner>(true);
                    int rot = sp != null ? sp.heroPrefabs.FindIndex(h => h != null && h.GetComponent<BaseHero>().heroDisplayName == "Dr. Rot") : -1;
                    if (rot >= 0) SetField(fe, "heroIndex", rot);
                    Note($"STORE: equipped on Dr. Rot = '{NeonStore.EquippedSkin("Dr. Rot")}', skins in build = {(sp != null ? sp.skins.Count : -1)}");
                    Next(t, 6f); break;
                }
                case 103: Prepare("02c_store_owned", t); step = 2; Next(t, 2f); break;
                case 3: GoPage(fe, "Mode"); Next(t, 2.5f); break;
                case 4: Prepare("03_mode", t); Next(t, 2f); break;
                case 5:
                    SetField(fe, "browseOnly", false);
                    SetEnum(fe, "mode", "Bots");
                    GoPage(fe, "Heroes"); Next(t, 3f); break;
                case 6: GridNote(); Prepare("04_heroes", t); Next(t, 2f); break;
                case 7:
                    if (fe != null) Invoke(fe, "LockIn");
                    Next(t, 12f); break;
                case 8:
                {
                    // Knock 35% off the player so the damage trail and ticks show up in the HUD and the bar overhead
                    var h = LocalHero();
                    if (h != null) h.ApplyDamage(h.maxHP.Value * 0.35f);
                    Next(t, 0.25f); break;
                }
                case 9: Prepare("05_hud", t, 0.1f); Next(t, 2f); break;
                case 10: Invoke(UnityEngine.Object.FindObjectOfType<ShopUI>(true), "Open"); Next(t, 2f); break;
                case 11: Prepare("06_shop", t); Next(t, 2f); break;
                case 12:
                    Invoke(UnityEngine.Object.FindObjectOfType<ShopUI>(true), "Close");
                    Invoke(UnityEngine.Object.FindObjectOfType<MatchMenu>(true), "Open"); Next(t, 2f); break;
                case 13: Prepare("07_matchmenu", t); Next(t, 2f); break;
                case 14:
                {
                    Invoke(UnityEngine.Object.FindObjectOfType<MatchMenu>(true), "Close");
                    var item = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItem("strike_heart_breaker") : null;
                    var h = LocalHero();
                    if (item != null) StrikeWarning.Show(item, h != null ? h.GetComponent<CorruptionSystem>() : null, () => { });
                    Next(t, 3.5f); break;
                }
                case 15: Prepare("08_strike_warning", t); Next(t, 2f); break;
                case 16:
                {
                    var sw = UnityEngine.Object.FindObjectOfType<StrikeWarning>(true);
                    if (sw != null) UnityEngine.Object.Destroy(sw.gameObject);
                    HUDManager.PostToast("SHOT: toast on the kit ribbon", 6f);
                    Next(t, 18f); break;                                            // let a minion wave walk out
                }
                case 17: BarNote(); Prepare("09_hud_minions", t); Next(t, 2f); break;
                // Tutorial shop step (Dec 21: Dr. Rot's box covered the shop): the box with the SHOP button ringed,
                // then the shop open with the box out of the way and the coach on the SPEED tab, then on the boots
                case 18:
                {
                    var td = TutorialDirector.Instance != null ? TutorialDirector.Instance : TutorialDirector.Create();
                    Next(t, 1.5f); break;
                }
                case 19: TutorialDirector.Instance?.CiShowShopStep(); Next(t, 1.5f); break;
                case 20: Prepare("10_tutorial_shop_step", t); Next(t, 2f); break;
                case 21: Invoke(UnityEngine.Object.FindObjectOfType<ShopUI>(true), "Open"); Next(t, 2f); break;
                case 22: Prepare("11_tutorial_shop_open", t); Next(t, 2f); break;
                case 23:
                {
                    var shop = UnityEngine.Object.FindObjectOfType<ShopUI>(true);
                    var m = shop != null ? shop.GetType().GetMethod("SetFilter", BindingFlags.Instance | BindingFlags.NonPublic) : null;
                    m?.Invoke(shop, new object[] { 5 });   // SPEED
                    Next(t, 1.5f); break;
                }
                case 24: Prepare("12_tutorial_boots", t); Next(t, 2f); break;
                case 25:
                {
                    var h = LocalHero();
                    Note($"SKIN IN MATCH: {(h != null ? h.name : "no hero")}");
                    SkinShot(); Next(t, 1f); break;
                }
                // GROAN in his pit: just risen, then with a slam on the way down
                case 26:
                {
                    groan = UnityEngine.Object.FindObjectsOfType<JungleCamp>().FirstOrDefault(c => c.monsterName == "GROAN");
                    if (groan == null) { Note("GROAN: no pit"); step = 99; break; }
                    groan.ServerWakeNow(); Next(t, 4f); break;
                }
                case 27: WorldShot("14_groan", groan.transform.position); Next(t, 0.5f); break;
                case 28:
                {
                    var h = LocalHero();
                    if (h != null) { h.TeleportTo(groan.transform.position + new Vector3(3.2f, 0f, -3.2f)); groan.ServerTakeDamage(6500f, h); }
                    Next(t, 0.1f); break;
                }
                case 29:   // hurt past his overdrive point he roars first; then catch a slam mid-swing
                {
                    var ca = groan.GetComponentInChildren<CreatureAnimator>();
                    if (ca != null && ca.IsPlaying(CreatureAnimator.Clip.Attack)) { Next(t, 0.75f); break; }
                    if (groanWait == 0f) groanWait = t;
                    else if (t > groanWait + 14f) { Note("GROAN: never slammed"); Next(t, 0.1f); break; }
                    stepAt = t + 0.03f; break;
                }
                case 30:
                    WorldShot("15_groan_slam", groan.transform.position);
                    Note($"GROAN: slams={groan.Slams} grabs={groan.Grabs} hp={groan.campHP.Value:0}"); Next(t, 0.5f); break;
                default: Quit(); return;
            }
        }
        catch (Exception e) { Note($"STEP {step} FAILED: {e.GetType().Name}: {e.Message}"); Next(t, 0.5f); }
    }

    static void Next(float t, float wait) { step++; stepAt = t + wait; }

    /// <summary>Where the local hero's over-head bar sits against the hero on screen (it floated far too high in
    /// the Dec 21 shots): feet and head points, the measured bar height, and the bar's position on its canvas.</summary>
    static void BarNote()
    {
        try
        {
            var h = LocalHero(); var cam = Camera.main;
            if (h == null || cam == null) { Note("BAR: no hero or camera"); return; }
            Vector3 feet = cam.WorldToScreenPoint(h.transform.position);
            var list = typeof(WorldBars).GetField("entries", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as System.Collections.IEnumerable;
            if (list == null) { Note("BAR: no entries field"); return; }
            foreach (var e in list)
            {
                var et = e.GetType();
                var anchor = et.GetField("anchor")?.GetValue(e) as Transform;
                if (anchor != h.transform) continue;
                float height = (float)(et.GetField("height")?.GetValue(e) ?? -1f);
                var root = et.GetField("root")?.GetValue(e) as RectTransform;
                Vector3 top = cam.WorldToScreenPoint(h.transform.position + Vector3.up * height);
                float topY = float.MinValue;
                foreach (var r in h.GetComponentsInChildren<Renderer>()) if (r.enabled) topY = Mathf.Max(topY, r.bounds.max.y);
                Note($"BAR: hero {h.heroDisplayName} at ({h.transform.position.x:0.0},{h.transform.position.y:0.0},{h.transform.position.z:0.0}) " +
                     $"renderer top y={topY:0.0} measured height={height:0.00} | screen feet=({feet.x:0},{feet.y:0}) barPoint=({top.x:0},{top.y:0}) " +
                     $"cam px {cam.pixelWidth}x{cam.pixelHeight} | bar anchored=({(root != null ? root.anchoredPosition.x : 0):0},{(root != null ? root.anchoredPosition.y : 0):0}) " +
                     $"canvas {(root != null && root.parent is RectTransform pr ? pr.rect.size.ToString() : "-")}");
                return;
            }
            Note("BAR: local hero not tracked");
        }
        catch (Exception ex) { Note("BAR NOTE FAILED: " + ex.Message); }
    }

    /// <summary>Hero select, as the player has it (before the picture switches canvases): are the cards there and drawn?</summary>
    static void GridNote()
    {
        var g = UnityEngine.Object.FindObjectOfType<HeroGridLayout>(true);
        if (g == null) { Note("HERO GRID: missing"); return; }
        int cards = 0, drawn = 0;
        foreach (Transform c in g.transform)
        {
            cards++;
            var art = c.Find("Art"); var cr = art != null ? art.GetComponent<CanvasRenderer>() : null;
            if (cr != null && !cr.cull && c.gameObject.activeInHierarchy && ((RectTransform)c).rect.width > 50f) drawn++;
        }
        Note($"HERO GRID: {cards} cards, {drawn} drawn on screen (expect all)");
    }

    static JungleCamp groan; static float groanWait;

    /// <summary>The arena itself from the game's own angle, without the HUD.</summary>
    static void WorldShot(string name, Vector3 at)
    {
        var go = new GameObject("WorldShotCam"); var cam = go.AddComponent<Camera>();
        if (Camera.main != null) cam.CopyFrom(Camera.main);
        cam.enabled = false; cam.fieldOfView = 42f; cam.nearClipPlane = 0.3f;
        cam.transform.position = at + new Vector3(8f, 9.5f, -10f);
        cam.transform.LookAt(at + Vector3.up * 1.4f);
        var tex = new RenderTexture(W, H, 24) { antiAliasing = 4 };
        cam.targetTexture = tex; cam.Render();
        RenderTexture.active = tex;
        var img = new Texture2D(W, H, TextureFormat.RGB24, false); img.ReadPixels(new Rect(0, 0, W, H), 0, 0); img.Apply();
        RenderTexture.active = null; cam.targetTexture = null; tex.Release();
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), img.EncodeToPNG());
        UnityEngine.Object.Destroy(go);
        Note("shot " + name);
    }

    /// <summary>Every store skin side by side, mid-step with the arms down, to see that the rig bends cleanly.</summary>
    static void SkinShot()
    {
        var sp = UnityEngine.Object.FindObjectOfType<MatchSpawner>(true);
        if (sp == null || sp.skins.Count == 0) { Note("SKINS: none in the build"); return; }
        var made = new List<GameObject>(); Vector3 at = new Vector3(0, 300, 0); int n = 0;
        foreach (var s in sp.skins)
        {
            var src = s.prefab != null ? s.prefab.transform.Find("Model") : null;
            if (src == null) { Note($"SKIN {s.id}: no Model"); continue; }
            var m = UnityEngine.Object.Instantiate(src.gameObject).transform; made.Add(m.gameObject);
            m.position = at + Vector3.right * (n++ * 2.1f); m.rotation = Quaternion.Euler(0, 155, 0);
            foreach (var b in m.GetComponentsInChildren<Transform>())
            {
                float z = b.name == "UpperArm.R" ? -58f : b.name == "UpperArm.L" ? 58f : 0f;
                float x = b.name == "Thigh.R" ? -26f : b.name == "Shin.R" ? 30f : b.name == "Thigh.L" ? 20f : b.name == "Shin.L" ? 14f : 0f;
                if (z != 0f) b.rotation = Quaternion.AngleAxis(z, m.forward) * b.rotation;
                if (x != 0f) b.rotation = Quaternion.AngleAxis(x, m.right) * b.rotation;
            }
            var smr = m.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) { smr.updateWhenOffscreen = true; Note($"SKIN {s.id}: {smr.sharedMesh.triangles.Length / 3} tris, tex={(smr.sharedMaterial.mainTexture != null)}, bump={smr.sharedMaterial.IsKeywordEnabled("_NORMALMAP")}"); }
        }
        var go = new GameObject("SkinCam"); made.Add(go);
        var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.10f, 0.10f, 0.16f);
        cam.transform.position = at + new Vector3((n - 1) * 1.05f, 1.25f, -8.4f);
        cam.transform.LookAt(at + new Vector3((n - 1) * 1.05f, 0.95f, 0));
        var tex = new RenderTexture(W, H, 24) { antiAliasing = 4 };
        cam.targetTexture = tex; cam.Render();
        RenderTexture.active = tex;
        var img = new Texture2D(W, H, TextureFormat.RGB24, false); img.ReadPixels(new Rect(0, 0, W, H), 0, 0); img.Apply();
        RenderTexture.active = null; cam.targetTexture = null; tex.Release();
        File.WriteAllBytes(Path.Combine(OutDir, "13_skins.png"), img.EncodeToPNG());
        foreach (var g in made) UnityEngine.Object.Destroy(g);
        Note("shot 13_skins");
    }

    static BaseHero LocalHero()
    {
        var nm = NetworkManager.Singleton;
        var po = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
        return po != null ? po.GetComponent<BaseHero>() : null;
    }

    // ── capture ─────────────────────────────────────────────────────────────

    /// <summary>Point every camera at the 1920x1080 texture and every overlay canvas at the top camera; the
    /// picture is taken a few frames later, once layout and the health-bar positions have caught up.</summary>
    static void Prepare(string name, float t, float delay = 0.4f)
    {
        var cams = Camera.allCameras.Where(c => c != null && c.enabled && c.gameObject.activeInHierarchy).OrderBy(c => c.depth).ToList();
        if (cams.Count == 0)
        {
            var go = new GameObject("CIShots Camera");
            var c = go.AddComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; c.cullingMask = 0;
            cams.Add(c);
        }
        if (rt == null) { rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 }; rt.Create(); }
        targeted.Clear();
        foreach (var c in cams) { c.targetTexture = rt; targeted.Add(c); }
        var top = cams.Last();
        switched.Clear();
        foreach (var cv in UnityEngine.Object.FindObjectsOfType<Canvas>())
        {
            if (cv == null || !cv.isRootCanvas || cv.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            cv.renderMode = RenderMode.ScreenSpaceCamera;
            cv.worldCamera = top;
            cv.planeDistance = Mathf.Clamp(top.nearClipPlane + 0.05f + 0.001f * (1000 - Mathf.Clamp(cv.sortingOrder, -999, 999)), top.nearClipPlane + 0.01f, top.farClipPlane * 0.5f);
            switched.Add(cv);
        }
        // Scroll views clip with RectMask2D: re-register them so they clip in the switched canvases (the hero grid
        // came out empty without this)
        foreach (var m in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.RectMask2D>())
            if (m.enabled) { m.enabled = false; unmasked.Add(m); }   // off for the picture: they kept culling in the old canvas space
        pending = name; pendingAt = t + delay;
    }

    static void Capture(string name)
    {
        try
        {
            Canvas.ForceUpdateCanvases();
            foreach (var c in targeted.Where(c => c != null).OrderBy(c => c.depth)) c.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Note($"shot {name}: {switched.Count} canvases, {targeted.Count} cameras");
        }
        catch (Exception e) { Note($"SHOT {name} FAILED: {e.GetType().Name}: {e.Message}"); }
        finally
        {
            foreach (var cv in switched) if (cv != null) { cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.worldCamera = null; }
            foreach (var c in targeted) if (c != null) c.targetTexture = null;
            foreach (var m in unmasked) if (m != null) m.enabled = true;
            unmasked.Clear();
            switched.Clear(); targeted.Clear();
        }
    }

    // ── reflection helpers (FrontEnd keeps its pages private) ──────────────

    static void GoPage(FrontEnd fe, string page)
    {
        if (fe == null) { Note("no FrontEnd"); return; }
        var pt = typeof(FrontEnd).GetNestedType("Page", BindingFlags.NonPublic | BindingFlags.Public);
        var go = typeof(FrontEnd).GetMethod("Go", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (pt == null || go == null) { Note("no FrontEnd.Go"); return; }
        go.Invoke(fe, new[] { Enum.Parse(pt, page) });
    }

    static void SetField(object o, string field, object value)
    {
        var f = o?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        f?.SetValue(o, value);
    }

    static void SetEnum(object o, string field, string value)
    {
        var f = o?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f != null) f.SetValue(o, Enum.Parse(f.FieldType, value));
    }

    static void Invoke(object o, string method)
    {
        if (o == null) { Note("nothing to call " + method + " on"); return; }
        var m = o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
        if (m == null) { Note("no method " + method); return; }
        m.Invoke(o, null);
    }

    static void Note(string s)
    {
        notes.Add(s);
        Debug.Log("[SHOTS] " + s);
    }

    static void Quit()
    {
        EditorApplication.update -= Tick;
        try { File.WriteAllLines(Path.Combine(OutDir, "shots.txt"), notes); } catch { }
        if (rt != null) { rt.Release(); rt = null; }
        EditorApplication.Exit(0);
    }
}
#endif
