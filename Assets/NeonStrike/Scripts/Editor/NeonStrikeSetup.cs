// Assets/NeonStrike/Scripts/Editor/NeonStrikeSetup.cs
// We Who Remain — ONE-CLICK PROJECT BUILDER
//
//   Menu:  WE WHO REMAIN ▸ Build Everything
//
// Creates, from nothing:
//   • 50 hero prefabs (greybox capsules, one color each) with every component wired
//   • Melee / ranged / siege minion prefabs
//   • The Strip greybox: 3 lanes, The Channel, 18 Structural Nodes, 2 Nexus cores,
//     jungle camps, the Cathedral Signal, Lullaby's Corner, Kuro's, Nana's Two Blocks
//   • NetworkManager + transport + prefab registration, all match managers
//   • Mobile HUD (joystick, attack + Q/W/E/R, bars, timer, kill feed) + launcher menu
//   • Baked NavMesh, camera, lighting, Android/Play Store player settings
//
// Safe to run again: it rebuilds the scene and overwrites generated prefabs.
// Real art replaces the capsules later — scripts don't care what the mesh looks like.

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;

public static partial class NeonStrikeSetup
{
    const string Root       = "Assets/NeonStrike";
    const string PrefabDir  = Root + "/Prefabs";
    const string HeroDir    = PrefabDir + "/Heroes";
    const string MatDir     = Root + "/Materials";
    const string SceneDir   = Root + "/Scenes";
    const string ScenePath  = SceneDir + "/TheStrip.unity";
    const string MapArtDir  = Root + "/Models/Map";   // one folder per map prop slot (see AttachProp)

    // Design palette (#080810 base, neon accents)
    static readonly Color Base     = Hex("080810");
    static readonly Color Cyan     = Hex("00F0FF");
    static readonly Color Pink     = Hex("FF2D78");
    static readonly Color Acid     = Hex("39FF14");
    static readonly Color Gold     = Hex("FFD700");
    static readonly Color Purple   = Hex("BF00FF");
    static readonly Color Orange   = Hex("FF6A00");
    static readonly Color ArchBlue = new Color(0.55f, 0.8f, 1f);

    // Map: Strip base bottom-left, Architecture base top-right, 120 x 120 units
    static readonly Vector3 StripNexus = new Vector3(-50, 0, -50);
    static readonly Vector3 ArchNexus  = new Vector3( 50, 0,  50);

    [MenuItem("WE WHO REMAIN/Build Everything", priority = 0)]
    public static void BuildEverything()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            int heroCount = BuildAll();
            EditorUtility.DisplayDialog("WE WHO REMAIN",
                $"Built {heroCount} heroes, minions, The Strip, HUD and managers.\n\n" +
                "Press PLAY, pick a hero, tap SOLO VS BOTS.\n\n" +
                "If text is invisible: Window ▸ TextMeshPro ▸ Import TMP Essential Resources, then run this again.", "Let's go");
        }
        catch (Exception e)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogException(e);
            EditorUtility.DisplayDialog("WE WHO REMAIN — build failed", e.Message + "\n\nFull details are in the Console.", "OK");
        }
    }

    /// <summary>
    /// Does the whole build with no dialogs, so the cloud build (CIBuild) can call it too.
    /// Throws on failure. Returns the number of hero prefabs made.
    /// </summary>
    public static int BuildAll()
    {
        try
        {
            Step("Folders", 0.02f);       EnsureFolders();
            Step("Materials", 0.05f);     var mats = BuildMaterials();
            Step("UI fonts", 0.07f);      UiFontBuilder.Build();
            Step("Effects", 0.08f);       FXImporter.Build();
            Step("Hero prefabs", 0.10f);  var heroes = BuildHeroPrefabs(mats);
            Step("Store skins", 0.42f);  var skins = BuildSkinPrefabs(mats, heroes);
            Step("Minion prefabs", 0.45f);var minions = BuildMinionPrefabs();
            Step("Projectile", 0.50f);    var projectile = BuildProjectilePrefab(mats);
            AssignMissingPrefabRefs(heroes, projectile);
            AssignMissingPrefabRefs(skins.Select(s => s.prefab).ToList(), projectile);
            Step("Scene", 0.55f);         BuildScene(mats, heroes, minions, projectile, skins);
            Step("Player settings", 0.95f); ConfigurePlayerSettings(); ConfigureIcons();
            return heroes.Count;
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void Step(string what, float p)
    {
        if (Application.isBatchMode) Debug.Log("[WE WHO REMAIN] " + what);
        else EditorUtility.DisplayProgressBar("WE WHO REMAIN", what, p);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  FOLDERS + MATERIALS
    // ─────────────────────────────────────────────────────────────────────────

    static void EnsureFolders()
    {
        foreach (var path in new[] { Root, PrefabDir, HeroDir, MatDir, SceneDir })
        {
            if (AssetDatabase.IsValidFolder(path)) continue;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }

    class Mats { public Material ground, lane, archSide, stripSide, channel, arch, strip, neutral, wall, glow; }

    static Mats BuildMaterials() => new Mats
    {
        ground    = Mat("Ground",    new Color(0.06f, 0.06f, 0.09f)),
        lane      = Mat("Lane",      new Color(0.16f, 0.15f, 0.20f)),
        archSide  = Mat("ArchFloor", new Color(0.10f, 0.14f, 0.20f)),
        stripSide = Mat("StripFloor",new Color(0.18f, 0.06f, 0.14f)),
        channel   = Mat("Channel",   Acid, emissive: true),
        arch      = Mat("TeamArchitecture", ArchBlue, emissive: true),
        strip     = Mat("TeamStrip", Pink, emissive: true),
        neutral   = Mat("Neutral",   Purple, emissive: true),
        wall      = Mat("Wall",      new Color(0.12f, 0.12f, 0.16f)),
        glow      = Mat("Glow",      Gold, emissive: true),
    };

    static Material Mat(string name, Color c, bool emissive = false)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.6f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HERO PREFABS — every non-abstract BaseHero subclass in the project
    // ─────────────────────────────────────────────────────────────────────────

    static List<GameObject> BuildHeroPrefabs(Mats mats)
    {
        var types = TypeCache.GetTypesDerivedFrom<BaseHero>()
            .Where(t => !t.IsAbstract && t.IsClass)
            .Where(t => !HiddenHeroes.Contains(t.Name.Replace("Hero", "")))
            .OrderBy(t => t.Name).ToList();

        // Only operatives that have their 3D model are in the game: menu, hero select, featured rotation and bots.
        // Dropping a model in Models/Heroes/<Name>/ unlocks that hero on the next build. (If no hero has a model
        // yet, everyone stays in so the game is still playable.)
        if (OnlyHeroesWithModels)
        {
            var ready = types.Where(t => AssetDatabase.IsValidFolder($"{AutoRigger.ModelRoot}/{t.Name.Replace("Hero", "")}")).ToList();
            if (ready.Count > 0) types = ready;
        }

        var prefabs = new List<GameObject>();
        for (int i = 0; i < types.Count; i++)
        {
            Type t = types[i];
            EditorUtility.DisplayProgressBar("WE WHO REMAIN", $"Hero {i + 1}/{types.Count}: {t.Name}", 0.10f + 0.35f * i / types.Count);

            prefabs.Add(MakeHeroPrefab(t, mats, null));
        }
        return prefabs;
    }

    const string SkinDir = Root + "/Models/Skins";

    /// <summary>One prefab per store skin (NeonStore.Items) whose model is in Models/Skins/&lt;id&gt;/: the same hero script and
    /// kit as the original, wearing the skin's model. The server spawns it in place of the original.</summary>
    static List<MatchSpawner.SkinPrefab> BuildSkinPrefabs(Mats mats, List<GameObject> heroes)
    {
        var list = new List<MatchSpawner.SkinPrefab>();
        foreach (var item in NeonStore.Items)
        {
            if (item.kind != NeonStore.Kind.Skin) continue;
            int hero = heroes.FindIndex(h => h.GetComponent<BaseHero>().heroDisplayName == item.hero);
            if (hero < 0) { Debug.LogWarning($"[WE WHO REMAIN] Skin {item.id}: {item.hero} isn't in this build"); continue; }
            var prefab = MakeHeroPrefab(heroes[hero].GetComponent<BaseHero>().GetType(), mats, item);
            if (prefab != null) list.Add(new MatchSpawner.SkinPrefab { id = item.id, heroIndex = hero, prefab = prefab });
        }
        Debug.Log($"[WE WHO REMAIN] Built {list.Count} skins: {string.Join(", ", list.Select(s => s.id))}");
        return list;
    }

    static GameObject MakeHeroPrefab(Type t, Mats mats, NeonStore.Item skin)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = t.Name.Replace("Hero", "");
        UnityEngine.Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());

        // Unique neon color per hero so you can tell them apart before real art
        float hue = (Mathf.Abs(t.Name.GetHashCode()) % 1000) / 1000f;
        var heroMat = Mat("Hero_" + go.name, Color.HSVToRGB(hue, 0.75f, 1f), emissive: true);
        go.GetComponent<Renderer>().sharedMaterial = heroMat;

        // Facing indicator
        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Facing";
        UnityEngine.Object.DestroyImmediate(nose.GetComponent<BoxCollider>());
        nose.transform.SetParent(go.transform, false);
        nose.transform.localPosition = new Vector3(0, 0.4f, 0.45f);
        nose.transform.localScale    = new Vector3(0.25f, 0.15f, 0.3f);
        nose.GetComponent<Renderer>().sharedMaterial = mats.glow;

        var cc = go.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = 0.45f; cc.center = Vector3.zero; cc.slopeLimit = 50f; cc.stepOffset = 0.4f;

        go.AddComponent<NetworkObject>();
        go.AddComponent<NetworkTransform>();
        var hero = (BaseHero)go.AddComponent(t);
        hero.heroDisplayName = Pretty(go.name);
        AddIfMissing<StatusEffectSystem>(go);
        AddIfMissing<HeroFX>(go);                     // Kayla's effects on every move, status and death
        AddIfMissing<BuffManager>(go);
        AddIfMissing<CorruptionSystem>(go);
        AddIfMissing<NeonCurrency>(go);
        AddIfMissing<RespawnSystem>(go);
        AddIfMissing<AbilitySystem>(go);
        AddIfMissing<HeroController>(go);

        // Real model? Kayla's own rig + animations first (Models/Heroes/<Name>/<Name>.rig.bytes), otherwise
        // any T-pose OBJ/FBX + texture in that folder gets the auto-rig
        if (skin != null)
        {
            string dir = $"{SkinDir}/{skin.id}";
            if (!AutoRigger.TryFindModelIn(dir, out var skinMesh, out var skinTex, out var skinHints) ||
                !AutoRigger.Attach(go, skinMesh, skinTex, heroMat, dir + "/_Generated", skinHints))
            { Debug.LogWarning($"[WE WHO REMAIN] Skin {skin.id}: no usable model in {dir}"); UnityEngine.Object.DestroyImmediate(go); return null; }
        }
        else if (RiggedHero.TryAttach(go, heroMat)) { }
        else if (AutoRigger.TryFindModel(go.name, out var heroMesh, out var heroTex, out var rigHints))
            AutoRigger.Attach(go, heroMesh, heroTex, heroMat, $"{AutoRigger.ModelRoot}/{go.name}/_Generated", rigHints);

        string file = skin == null ? go.name : $"{go.name}_skin_{skin.id}";
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{HeroDir}/{file}.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    static T AddIfMissing<T>(GameObject go) where T : Component
        => go.GetComponent<T>() != null ? go.GetComponent<T>() : go.AddComponent<T>();

    static string Pretty(string s)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) sb.Append(' ');
            sb.Append(s[i]);
        }
        string pretty = sb.ToString();
        return pretty.StartsWith("Dr ") ? "Dr. " + pretty.Substring(3) : pretty;   // DrRot → "Dr. Rot"
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  MINIONS + PROJECTILE
    // ─────────────────────────────────────────────────────────────────────────

    static GameObject[] BuildMinionPrefabs()
    {
        // Heights in metres. Heroes stand ~1.8 m; at half that the minions were specks from the game camera
        // (Kayla, Dec 19), so they're about 70% of a hero now, the siege unit nearly hero height.
        minionTeamMats.Clear();
        minionArtConfigured = false;
        return new[]
        {
            Minion("Minion_Melee",  MinionType.Melee,  1.3f,  450f, 14f, 1.8f, 1.2f, 1f),
            Minion("Minion_Ranged", MinionType.Ranged, 1.2f,  300f, 22f, 5.5f, 1.4f, 1f),
            Minion("Minion_Siege",  MinionType.Siege,  1.65f, 800f, 40f, 6.5f, 2.0f, 2.5f),
        };
    }

    static GameObject Minion(string name, MinionType type, float height, float hp, float dmg, float range, float cd, float structMult)
    {
        // Root: physics + networking (never animated, so NetworkTransform stays clean)
        var go = new GameObject(name);
        var col = go.AddComponent<CapsuleCollider>();
        col.height = height; col.radius = Mathf.Max(0.22f, height * 0.3f); col.center = Vector3.up * (height * 0.5f);
        var agent = go.AddComponent<NavMeshAgent>();
        agent.speed = 3.3f; agent.radius = 0.35f; agent.height = height; agent.angularSpeed = 540f; agent.acceleration = 14f;
        agent.baseOffset = 0f;
        go.AddComponent<NetworkObject>();
        go.AddComponent<NetworkTransform>();
        var m = go.AddComponent<Minion>();
        m.type = type; m.maxHealth = hp; m.attackDamage = dmg; m.attackRange = range;
        m.attackCooldown = cd; m.structureDamageMult = structMult;
        m.visualHeight = height;
        m.boltMaterial = TowerBeamMat();

        // Rig: everything you see hangs off this, so walking bob / attack lunge / death fall can move it
        var rig = new GameObject("Rig").transform;
        rig.SetParent(go.transform, false);
        m.rig = rig;

        m.stripModel = MinionRig(rig, true, height);
        m.architectureModel = MinionRig(rig, false, height);

        if (m.stripModel == null || m.architectureModel == null)
        {
            // No art yet: a team-tinted capsule
            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            cap.name = "Capsule";
            UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.transform.SetParent(rig, false);
            cap.transform.localScale = new Vector3(height * 0.55f, height * 0.5f, height * 0.55f);
            cap.transform.localPosition = Vector3.up * (height * 0.5f);
            m.teamTintRenderers = new[] { cap.GetComponent<Renderer>() };
            if (m.stripModel != null) UnityEngine.Object.DestroyImmediate(m.stripModel);
            if (m.architectureModel != null) UnityEngine.Object.DestroyImmediate(m.architectureModel);
            m.stripModel = m.architectureModel = null;
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    // ── Minion models (Kayla's, animated) ──────────────────────────────────────
    // The Strip:        a little red demon (Mixamo rig) in Models/Minions/Demon/: Demon_Hover.fbx is the model and
    //                   its hover loop; Demon_Taunt / Demon_Backhand / Demon_Punch hold one clip each.
    // The Architecture: the LongLegs knight in Models/Minions/Knight/Knight.fbx (all clips in one file) + ChibiKnight.png.
    // Both import as Legacy animation, so each minion carries an Animation component with named clips
    // (move, idle, attack1, attack2, death, taunt) that MinionVisual plays. A team-colour shader adds the hue and a
    // neon rim. Both models face +Z as imported (checked from the knight's toes/plume and Mixamo's convention).
    const string MinionDir = Root + "/Models/Minions";
    static readonly Color MinionTeamStrip = new Color(0.72f, 0.36f, 1f);   // purple
    static readonly Color MinionTeamArch  = new Color(0.35f, 0.78f, 1f);   // blue

    struct ClipPick
    {
        public string take, name; public WrapMode wrap;
        public ClipPick(string t, string n, WrapMode w) { take = t; name = n; wrap = w; }
    }

    static readonly ClipPick[] KnightClips =
    {
        new ClipPick("LongLegsKnight_Rig|Knight_Armed_RunningA", "move", WrapMode.Loop),
        new ClipPick("IdleArmed", "idle", WrapMode.Loop),
        new ClipPick("LongLegsKnight_Rig|Knight_BasicAttack_2(Single)", "attack1", WrapMode.Once),
        new ClipPick("Attack_Slice_1", "attack2", WrapMode.Once),
        new ClipPick("LongLegsKnight_Rig|Knight_DeathA", "death", WrapMode.ClampForever),
    };

    static bool minionArtConfigured;

    /// <summary>Sets the minion FBX files to Legacy animation, keeps only the clips the game uses, and names them.</summary>
    static void ConfigureMinionArt()
    {
        if (minionArtConfigured) return;
        minionArtConfigured = true;
        ConfigureClips($"{MinionDir}/Knight/Knight.fbx", KnightClips);
        ConfigureClips($"{MinionDir}/Demon/Demon_Hover.fbx",    new[] { new ClipPick("mixamo.com", "move", WrapMode.Loop) });
        ConfigureClips($"{MinionDir}/Demon/Demon_Taunt.fbx",    new[] { new ClipPick("mixamo.com", "taunt", WrapMode.Once) });
        ConfigureClips($"{MinionDir}/Demon/Demon_Backhand.fbx", new[] { new ClipPick("mixamo.com", "attack1", WrapMode.Once) });
        ConfigureClips($"{MinionDir}/Demon/Demon_Punch.fbx",    new[] { new ClipPick("mixamo.com", "attack2", WrapMode.Once) });
    }

    static void ConfigureClips(string path, ClipPick[] picks)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) return;
        imp.animationType = ModelImporterAnimationType.Legacy;
        imp.importAnimation = true;
        imp.isReadable = true;                                           // ModelMeasure poses the vertices to size it
        imp.materialImportMode = ModelImporterMaterialImportMode.None;   // the game makes its own team materials
        imp.clipAnimations = new ModelImporterClipAnimation[0];
        imp.SaveAndReimport();

        var takes = imp.defaultClipAnimations;
        var chosen = new List<ModelImporterClipAnimation>();
        foreach (var pick in picks)
        {
            var c = takes.FirstOrDefault(t => t.takeName == pick.take)
                 ?? takes.FirstOrDefault(t => t.takeName.EndsWith(pick.take))
                 ?? takes.FirstOrDefault(t => t.takeName.Contains(pick.take))
                 ?? takes.FirstOrDefault(t => t.takeName.EndsWith(pick.take.Split('|').Last()));   // rig prefix dropped
            if (c == null) { Debug.LogWarning($"[WE WHO REMAIN] {path}: no animation take '{pick.take}'"); continue; }
            c.name = pick.name;
            c.wrapMode = pick.wrap;
            c.loopTime = pick.wrap == WrapMode.Loop;
            chosen.Add(c);
        }
        imp.clipAnimations = chosen.ToArray();
        imp.SaveAndReimport();
    }

    static IEnumerable<AnimationClip> ClipsIn(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__"));

    /// <summary>One team's animated minion under the rig: scaled to height metres, feet on the floor, team material,
    /// and an Animation component holding its named clips. Null when the art isn't in the project.</summary>
    static GameObject MinionRig(Transform rig, bool strip, float height)
    {
        ConfigureMinionArt();
        string modelPath = strip ? $"{MinionDir}/Demon/Demon_Hover.fbx" : $"{MinionDir}/Knight/Knight.fbx";
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (asset == null) return null;

        var go = (GameObject)UnityEngine.Object.Instantiate(asset);
        go.name = strip ? "Model_Strip" : "Model_Architecture";
        go.transform.SetParent(rig, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        // Animation clips
        var anim = go.GetComponent<Animation>();
        if (anim == null) anim = go.AddComponent<Animation>();
        anim.playAutomatically = false;
        anim.cullingType = AnimationCullingType.AlwaysAnimate;   // never freezes from a bad bounds guess
        IEnumerable<string> clipFiles = strip
            ? new[] { "Demon_Hover", "Demon_Taunt", "Demon_Backhand", "Demon_Punch" }.Select(n => $"{MinionDir}/Demon/{n}.fbx")
            : new[] { modelPath };
        foreach (var path in clipFiles)
            foreach (var clip in ClipsIn(path))
                if (anim.GetClip(clip.name) == null) anim.AddClip(clip, clip.name);
        var first = anim.GetClip("idle") ?? anim.GetClip("move");
        if (first != null) { anim.clip = first; first.SampleAnimation(go, 0f); }   // stand in the first pose

        // Team material on everything; the knight's sheathed spare sword stays hidden
        var mat = MinionTeamMaterial(strip);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.Contains("(Pocket)")) { r.enabled = false; continue; }
            int n = 1;
            if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) n = Mathf.Max(1, smr.sharedMesh.subMeshCount);
            else
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) n = Mathf.Max(1, mf.sharedMesh.subMeshCount);
            }
            r.sharedMaterials = Enumerable.Repeat(mat, n).ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // dozens of minions: no shadows on phones
            if (r is SkinnedMeshRenderer s2) { s2.updateWhenOffscreen = false; s2.quality = SkinQuality.Bone2; }
        }

        // Size: height metres tall, feet on the floor, centred on the root
        if (!ModelMeasure.WorldBounds(go, out Bounds b) || b.size.y < 0.0001f)
        {
            Debug.LogWarning($"[WE WHO REMAIN] {modelPath}: couldn't measure the model, using it as imported");
            return go;
        }
        float k = height / b.size.y;
        go.transform.localScale = Vector3.one * k;
        ModelMeasure.WorldBounds(go, out b);
        go.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        Debug.Log($"[WE WHO REMAIN] minion {go.name}: {b.size.y:0.00} m tall after scale {k:0.####}, {anim.GetClipCount()} clips");
        return go;
    }

    static bool ModelBounds(GameObject go, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            Bounds rb = r.bounds;
            if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null && rb.size.sqrMagnitude < 1e-8f)
            {
                var mb = smr.sharedMesh.bounds;   // no live bounds yet: use the mesh's own, in world space
                rb = new Bounds(smr.transform.TransformPoint(mb.center), Vector3.Scale(mb.size, smr.transform.lossyScale));
            }
            if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
        }
        return any;
    }

    static readonly Dictionary<bool, Material> minionTeamMats = new Dictionary<bool, Material>();

    static Material MinionTeamMaterial(bool strip)
    {
        if (minionTeamMats.TryGetValue(strip, out var cached) && cached != null) return cached;
        string path = $"{MatDir}/{(strip ? "MinionStrip" : "MinionArchitecture")}.mat";
        AssetDatabase.DeleteAsset(path);
        var shader = Shader.Find("NeonStrike/MinionTeam");
        if (shader == null) { Debug.LogWarning("[WE WHO REMAIN] MinionTeam shader missing, using Standard"); shader = Shader.Find("Standard"); }
        var mat = new Material(shader) { name = strip ? "MinionStrip" : "MinionArchitecture", enableInstancing = true };
        mat.SetColor("_TeamColor", strip ? MinionTeamStrip : MinionTeamArch);
        mat.SetFloat("_Brightness", 1.45f);   // they read almost black from the camera (Kayla, Dec 19)
        mat.SetFloat("_SelfLit", 0.35f);
        mat.SetFloat("_RimStrength", 1.15f);
        mat.SetFloat("_RimPower", 2f);
        if (strip)
        {
            mat.SetFloat("_UseVertexColor", 1f);       // the demon's colours live in its vertices
            mat.SetFloat("_HueAmount", 0.55f);         // red demon pulled toward Strip purple
        }
        else
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MinionDir}/Knight/ChibiKnight.png");
            if (tex != null) mat.mainTexture = tex;
            mat.SetFloat("_UseVertexColor", 0f);
            mat.SetFloat("_HueAmount", 0.35f);         // knight pulled toward Architecture blue
        }
        AssetDatabase.CreateAsset(mat, path);
        minionTeamMats[strip] = mat;
        return mat;
    }

    static GameObject BuildProjectilePrefab(Mats mats)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Projectile_Generic";
        go.transform.localScale = Vector3.one * 0.35f;
        go.GetComponent<SphereCollider>().isTrigger = true;
        var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
        go.GetComponent<Renderer>().sharedMaterial = mats.glow;
        go.AddComponent<NetworkObject>();
        go.AddComponent<NetworkTransform>();
        go.AddComponent<ProjectileMover>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Projectile_Generic.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>Heroes with empty GameObject slots (projectiles, traps, turrets) get the generic projectile so nothing silently fails.</summary>
    static void AssignMissingPrefabRefs(List<GameObject> heroes, GameObject projectile)
    {
        foreach (var prefab in heroes)
        {
            var hero = prefab.GetComponent<BaseHero>();
            bool changed = false;
            foreach (var f in hero.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (f.FieldType != typeof(GameObject) || f.GetValue(hero) as GameObject != null) continue;
                f.SetValue(hero, projectile);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(prefab);
        }
        AssetDatabase.SaveAssets();
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  THE STRIP — scene
    // ─────────────────────────────────────────────────────────────────────────

    static void BuildScene(Mats mats, List<GameObject> heroes, GameObject[] minions, GameObject projectile, List<MatchSpawner.SkinPrefab> skins)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        hideAfterBake.Clear();
        propMats.Clear();
        archPlateauLoaded = false;
        cityBlocksLoaded = false;
        zoneRingMat = null;
        InitWallPool();

        // Lighting. The painted floor is unlit (it carries its own neon), so these lights only touch the 3D
        // models: heroes, minions, monsters, towers, walls. The old 0.35 blue moonlight + near-black ambient
        // turned every textured model into a dark-blue silhouette and the small minions into nothing at all.
        //   Key:  warm white from above-left, full strength
        //   Fill: cool, pointing the same way as the camera, so the side of every model you actually see is lit
        //   Ambient: soft three-colour sky/horizon/ground so shadowed sides keep their colours
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor     = new Color(0.50f, 0.52f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.40f, 0.38f, 0.46f);
        RenderSettings.ambientGroundColor  = new Color(0.22f, 0.20f, 0.26f);
        RenderSettings.reflectionIntensity = 0.35f;              // less chrome sheen on matte models
        var sun = new GameObject("Key Light").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.15f; sun.color = new Color(1f, 0.95f, 0.9f);
        sun.shadows = LightShadows.None;                          // phones: no realtime shadows
        sun.transform.rotation = Quaternion.Euler(52, -35, 0);
        var fill = new GameObject("Camera Fill Light").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = 0.5f; fill.color = new Color(0.75f, 0.85f, 1f);
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(CameraFollow.LeaguePitch, 0, 0);

        // Ground + floors
        var world = new GameObject("WORLD").transform;
        var ground = Block("Ground", world, new Vector3(0, -0.5f, 0), new Vector3(130, 1, 130), mats.ground, navStatic: true);
        // Kayla's painted map is the floor: 120 x 120 m, top of the image = +Z = Architecture side
        const string paintPath = "Assets/NeonStrike/Art/Map/the_strip_ground.jpg";
        // The camera looks at the floor at a slant: trilinear + 8x anisotropic keeps the painting crisp instead of
        // smearing it, and a 4096 cap means a bigger painting dropped in later isn't shrunk back down.
        if (AssetImporter.GetAtPath(paintPath) is TextureImporter paintImp &&
            (paintImp.anisoLevel < 8 || paintImp.filterMode != FilterMode.Trilinear || paintImp.maxTextureSize < 4096 ||
             paintImp.textureCompression != TextureImporterCompression.CompressedHQ))
        {
            paintImp.anisoLevel = 8;
            paintImp.filterMode = FilterMode.Trilinear;
            paintImp.maxTextureSize = 4096;
            paintImp.textureCompression = TextureImporterCompression.CompressedHQ;
            paintImp.SaveAndReimport();
        }
        var paintTex = AssetDatabase.LoadAssetAtPath<Texture2D>(paintPath);
        if (paintTex != null)
        {
            var paintMat = new Material(Shader.Find("Unlit/Texture")) { name = "TheStripGround", mainTexture = paintTex };
            AssetDatabase.CreateAsset(paintMat, $"{Root}/Materials/TheStripGround.mat");
            var paint = GameObject.CreatePrimitive(PrimitiveType.Quad);
            paint.name = "Map Painting";
            UnityEngine.Object.DestroyImmediate(paint.GetComponent<Collider>());
            paint.transform.SetParent(world);
            // Just above the Ground block's top face (y = 0, where heroes stand). At -0.46 it sat inside the
            // block and the dark ground drew over it, so the painting never showed.
            paint.transform.position = new Vector3(0, 0.02f, 0);
            paint.transform.rotation = Quaternion.Euler(90, 0, 0);
            paint.transform.localScale = new Vector3(120, 120, 1);
            paint.GetComponent<MeshRenderer>().sharedMaterial = paintMat;
        }
        else
        {
            Block("Architecture Floor", world, new Vector3(30, -0.48f, 30), new Vector3(60, 0.02f, 60), mats.archSide, rotY: 0, navStatic: false, collider: false);
            Block("Strip Floor",        world, new Vector3(-30, -0.48f, -30), new Vector3(60, 0.02f, 60), mats.stripSide, navStatic: false, collider: false);
        }

        // The Mainframe's painted octagon, raised, with real stairs where the painting draws them
        ArchPlateau(world, paintTex, mats.arch);
        CityBlocks(world, paintTex);

        // Lanes (Strip end → Architecture end)
        var top = new[] { new Vector3(-46, 0, -36), new Vector3(-46, 0, 46), new Vector3(36, 0, 46) };   // The Elevated
        var mid = new[] { new Vector3(-38, 0, -38), new Vector3(38, 0, 38) };                             // Grid 9
        var bot = new[] { new Vector3(-36, 0, -46), new Vector3(46, 0, -46), new Vector3(46, 0, 36) };    // The Strip Floor
        if (paintTex == null)   // the painting already shows the roads
        {
            DrawLane("Lane_Top (The Elevated)",    world, top, 9f, mats.lane);
            DrawLane("Lane_Mid (Grid 9)",          world, mid, 7f, mats.lane);
            DrawLane("Lane_Bot (The Strip Floor)", world, bot, 10f, mats.lane);
        }

        // Jungle walls — break sightlines inside the jungles. Each half of the map gets its own team's crystals:
        // purple on the Strip half (lower-left), blue on the Architecture half (upper-right). The two walls
        // sitting on the centre line take the colour painted under them. (Lane and border walls: ArenaWalls.)
        var walls = new GameObject("Jungle Walls").transform; walls.SetParent(world);
        var jungleDir = new Vector2(0.7071f, -0.7071f);   // same 45° turn these walls always had
        var wallSpots = new (Vector3 pos, NeonTeam side)[]
        {
            (new Vector3(-22, 0, 10),  NeonTeam.TheStrip),     (new Vector3(-10, 0, 22), NeonTeam.Architecture),
            (new Vector3(2, 0, -18),   NeonTeam.TheStrip),
            (new Vector3(-30, 0, 28),  NeonTeam.Architecture), (new Vector3(28, 0, -30), NeonTeam.TheStrip),
            (new Vector3(16, 0, 30),   NeonTeam.Architecture),
            (new Vector3(-30, 0, -16), NeonTeam.TheStrip),
        };
        foreach (var spot in wallSpots)
            WallPiece(walls, spot.pos, jungleDir, spot.side == NeonTeam.TheStrip, mats.wall);
        // Dec 21 (Kayla: "a rock wall cuts through the Strike River... a river will be cut off and not keep flowing"):
        // three of these sat in the water. The one at (30,-8) poked straight into the river from its east bank; it now
        // lies along that bank instead. (30,16) sat in the pink branch and (-16,-30) across the river's west end;
        // both are gone, because neither bank there has room for a rock.
        WallPiece(walls, new Vector3(30.8f, 0, -8.8f), new Vector2(0.73f, 0.69f).normalized, false, mats.wall);

        // The Channel — follows the rainbow river in the painting (traced from the image, metres)
        var channelPath = ChannelLine;
        var channels = new List<TheChannel>();
        var channelRoot = new GameObject("THE CHANNEL").transform; channelRoot.SetParent(world);
        for (int i = 0; i < channelPath.Length - 1; i++)
        {
            Vector3 a0 = channelPath[i], b0 = channelPath[i + 1];
            float segYaw = Mathf.Atan2(b0.x - a0.x, b0.z - a0.z) * Mathf.Rad2Deg;
            float segLen = Vector3.Distance(a0, b0);   // no overlap, so leaving one segment never cancels the next one's slow
            var seg = new GameObject($"The Channel {i + 1}");
            seg.transform.SetParent(channelRoot);
            seg.transform.position = (a0 + b0) * 0.5f + Vector3.up;
            seg.transform.rotation = Quaternion.Euler(0, segYaw, 0);
            var col = seg.AddComponent<BoxCollider>(); col.isTrigger = true;
            col.size = new Vector3(8f, 3f, segLen);
            seg.AddComponent<NetworkObject>();
            channels.Add(seg.AddComponent<TheChannel>());
            if (paintTex == null)
                Block("Channel (visual)", world, (a0 + b0) * 0.5f + Vector3.down * 0.45f, new Vector3(8f, 0.05f, segLen), mats.channel, rotY: segYaw, collider: false);
        }
        // Kayla's 3D river, already bent along this path in world metres (so the root stays at the origin).
        // Heroes wade ~30 cm deep; both ends dip under the floor into the painted river.
        var river = AttachProp(channelRoot.gameObject, "Channel");
        if (river != null) GameObjectUtility.SetStaticEditorFlags(river, StaticEditorFlags.BatchingStatic);

        // Managers
        var managers = new GameObject("MANAGERS").transform;
        // NetworkManager MUST be a root object: Netcode refuses to start when it's nested,
        // which is exactly what froze LOCK IN (HostServerInitialize NullReference).
        var nmGo = new GameObject("NetworkManager");
        var nm = nmGo.AddComponent<NetworkManager>();
        var utp = nmGo.AddComponent<UnityTransport>();
        if (nm.NetworkConfig == null) nm.NetworkConfig = new NetworkConfig();
        nm.NetworkConfig.NetworkTransport = utp;
        nm.NetworkConfig.PlayerPrefab = null;     // MatchSpawner spawns the hero you picked
        var registrar = nmGo.AddComponent<NetworkPrefabRegistrar>();
        registrar.prefabs = heroes.Concat(skins.Select(s => s.prefab)).Concat(minions).Concat(new[] { projectile }).ToArray();

        var teamGo  = NetObj("TeamManager", managers);  var teams = teamGo.AddComponent<TeamManager>();
        var gmGo    = NetObj("GameManager", managers);  var gm    = gmGo.AddComponent<GameManager>();
        gmGo.AddComponent<SurrenderVote>();                                  // League-style team surrender vote
        gm.channelZones = channels.ToArray();
        NetObj("MapEvents", managers).AddComponent<MapEvents>();
        NetObj("ShopManager", managers).AddComponent<ShopManager>();
        new GameObject("ItemDatabase").AddComponent<ItemDatabase>().transform.SetParent(managers);
        var spawnerGo = NetObj("MatchSpawner", managers);
        var matchSpawner = spawnerGo.AddComponent<MatchSpawner>();
        matchSpawner.heroPrefabs = heroes;
        matchSpawner.skins = skins;

        // Fountains (spawn points)
        teams.stripSpawnPoints        = Fountain("Strip Fountain", world, OnGround(StripNexus + new Vector3(-6, 0, -6)), mats.strip, NeonTeam.TheStrip);
        teams.architectureSpawnPoints = Fountain("Architecture Fountain", world, OnGround(ArchNexus + new Vector3(6, 0, 6)), mats.arch, NeonTeam.Architecture);

        // Nexus cores
        Nexus("THE SIGNAL TOWER (Strip Nexus)", world, OnGround(StripNexus), NeonTeam.TheStrip, mats.strip);
        Nexus("THE MAINFRAME (Architecture Nexus)", world, OnGround(ArchNexus), NeonTeam.Architecture, mats.arch);

        // Structural Nodes: Tier1 / Tier2 / Inhibitor per lane per team
        var lanes = new Dictionary<LaneID, Vector3[]> { { LaneID.Top, top }, { LaneID.Mid, mid }, { LaneID.Bot, bot } };
        foreach (var kv in lanes)
        {
            Towers(kv.Key, kv.Value, NeonTeam.TheStrip, world, mats.strip);
            Towers(kv.Key, kv.Value.Reverse().ToArray(), NeonTeam.Architecture, world, mats.arch);
        }

        // Minion spawners (waypoints from own base to enemy base)
        MinionSpawnerFor(NeonTeam.TheStrip, lanes, false, managers, world, minions);
        MinionSpawnerFor(NeonTeam.Architecture, lanes, true, managers, world, minions);

        // Neutral objectives
        var obj = new GameObject("OBJECTIVES").transform;
        var cath = NetObjPrim("THE CATHEDRAL SIGNAL", obj, PrimitiveType.Cylinder, OnGround(new Vector3(-14, 2, 14)), new Vector3(4, 2, 4), mats.neutral);
        cath.AddComponent<CathedralSignalObjective>();
        int c = 0;
        // Camp 1 sits 2.4 m further off the (-30, 28) jungle wall than the old rhino did: the Emerald Blade is 5.4 m long
        foreach (var p in new[] { new Vector3(-28.3f,0,31.7f), new Vector3(-36,0,12), new Vector3(-12,0,36) })
            Camp($"Maintenance Level Camp {++c}", obj, p, NeonTeam.Architecture, mats.neutral, c == 1 ? CampBuff.ArchitectureBuff : CampBuff.None);
        c = 0;
        foreach (var p in new[] { new Vector3(29,0,-35), new Vector3(36,0,-18), new Vector3(25,0,-21) })
            Camp($"Dead Zone Camp {++c}", obj, p, NeonTeam.TheStrip, mats.neutral, c == 1 ? CampBuff.StripBuff : CampBuff.None);

        var lullaby = Zone<LullabyCorner>("LULLABY'S CORNER", obj, new Vector3(-37, 0, -3), 6f, mats.glow);
        var kuros   = Zone<ChefKuros>("KURO'S RESTAURANT",   obj, new Vector3(20, 0, -38), 6f, mats.glow);
        Landmark(lullaby, "LullabysCorner", new Vector3(6f, 3f, 6f), mats.wall);      // 7.5 m stage, stalls ~6 m
        Landmark(kuros,   "KurosRestaurant", new Vector3(5.6f, 6f, 5.6f), mats.wall); // 7 m with lanterns, walls ~5.6 m
        var nanaA = Zone<NanaBlock>("NANA'S BLOCK (west)", obj, new Vector3(-26, 0, 14), 5f, mats.glow);
        var nanaB = Zone<NanaBlock>("NANA'S BLOCK (east)", obj, new Vector3(-14, 0, 26), 5f, mats.glow);
        nanaA.siblingBlock = nanaB; nanaB.siblingBlock = nanaA;
        Zone<SupplyDrop>("SUPPLY DROP", obj, new Vector3(4, 0, -10), 3f, mats.glow);
        // Mid-game boss (Kayla, Dec 21): RUBBLE wakes by The Channel at 8:00. (11, -11) sits on the line between the
        // two bases, so both teams walk the same distance to him, 1.5 m off the river bank and 7 m from the supply drop.
        RubblePit(obj, new Vector3(11, 0, -11), mats.neutral);
        // Late boss (Kayla, Dec 23): GROAN wakes beside mid lane at 12:00, on the same fair line on the other side.
        // 8.5 m from the lane's centre and 11 m from the Cathedral Signal, whose own attack reaches 6 m.
        GroanPit(obj, new Vector3(-6, 0, 6), mats.neutral);

        // Rock walls along every lane and around the map edge (needs the objectives above to keep clear of)
        ArenaWalls(world, mats.wall, top, mid, bot, channelPath, obj);

        // Kayla's decor (Dec 20): street lamps, beacons, terminals, crates, crystals — each spot checked against
        // lanes, river, camps, zones and every wall before it's placed. Then the city skyline outside the border.
        MapDecor(world, obj, top, mid, bot, channelPath);
        Skyline(world);

        // Neon accent lights at each base
        PointLight("Strip Neon", world, OnGround(StripNexus) + Vector3.up * 6, Pink, 40);
        PointLight("Architecture Neon", world, OnGround(ArchNexus) + Vector3.up * 6, Cyan, 40);
        PointLight("Channel Glow", world, new Vector3(35, 4, 7.5f), Acid, 14);   // over the river's green end. It hung over mid (0, 0) and turned everyone there green

        // Camera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = CameraFollow.LeagueFov; cam.farClipPlane = 300f; cam.backgroundColor = Base;
        camGo.AddComponent<AudioListener>();
        var follow = camGo.AddComponent<CameraFollow>();   // League angle: 56° down, 40° FOV, never turns
        camGo.transform.rotation = CameraFollow.Rotation;
        camGo.transform.position = OnGround(StripNexus) + follow.Offset;

        // HUD + launcher
        BuildHud();

        // NavMesh for minions. The scene has to be saved first: the bake stores its data next to the scene file,
        // and on a never-saved scene it fails with "No asset directory" (minions then can't walk).
        EditorSceneManager.SaveScene(scene, ScenePath);
        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
        // Greybox shapes that real art replaced: hidden only now, so they still shaped the NavMesh above
        foreach (var r in hideAfterBake) if (r != null) r.enabled = false;

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    // ── scene helpers ────────────────────────────────────────────────────────

    static GameObject Block(string name, Transform parent, Vector3 pos, Vector3 size, Material m,
                            float rotY = 0, bool navStatic = false, bool collider = true, bool carve = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0, rotY, 0);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        if (navStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.NavigationStatic | StaticEditorFlags.BatchingStatic);
        if (carve) GameObjectUtility.SetNavMeshArea(go, 1);   // Not Walkable
        return go;
    }

    static void DrawLane(string name, Transform parent, Vector3[] pts, float width, Material m)
    {
        var laneRoot = new GameObject(name).transform; laneRoot.SetParent(parent);
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1], mid = (a + b) * 0.5f;
            float len = Vector3.Distance(a, b) + width;
            float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
            Block("Segment", laneRoot, mid + Vector3.up * -0.47f, new Vector3(width, 0.04f, len), m, rotY: yaw, collider: false);
        }
    }

    static GameObject NetObj(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.AddComponent<NetworkObject>();
        return go;
    }

    static GameObject NetObjPrim(string name, Transform parent, PrimitiveType prim, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(prim);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        go.AddComponent<NetworkObject>();
        return go;
    }

    static Transform[] Fountain(string name, Transform parent, Vector3 pos, Material m, NeonTeam team)
    {
        var root = new GameObject(name).transform; root.SetParent(parent); root.position = pos;
        root.gameObject.AddComponent<Fountain>().team = team;        // heals its team, burns enemies
        var pad = Block("Pad", root, pos + Vector3.up * -0.45f, new Vector3(8, 0.1f, 8), m, collider: false);
        pad.transform.SetParent(root);

        // Architecture: Kayla's Boardroom platform (slot ArchFountain). Its json carries the layout measured off
        // the model: solid rooms/tower/crystal pad (heroes walk round them) and five open-floor spawn spots.
        string slot = team == NeonTeam.Architecture ? "ArchFountain" : null;
        PropInfo info = null;
        if (slot != null && PlaceProp(slot, root, pos, 0f) != null)
        {
            info = PropInfoFor(slot);
            hideAfterBake.Add(pad.GetComponent<Renderer>());
            if (info?.solids != null)
                for (int i = 0; i + 4 < info.solids.Length; i += 5)
                {
                    float h = Mathf.Max(info.solids[i + 4], 1f);
                    var solid = Block($"Boardroom solid {i / 5 + 1}", root,
                                      pos + new Vector3(info.solids[i], h * 0.5f, info.solids[i + 1]),
                                      new Vector3(info.solids[i + 2], h, info.solids[i + 3]), m, navStatic: true, carve: true);
                    hideAfterBake.Add(solid.GetComponent<Renderer>());
                }
        }

        var points = new List<Transform>();
        for (int i = 0; i < 5; i++)
        {
            var p = new GameObject("Spawn " + (i + 1)).transform;
            p.SetParent(root);
            if (info?.spawns != null && info.spawns.Length >= 10)
                p.position = pos + new Vector3(info.spawns[i * 2], 1f, info.spawns[i * 2 + 1]);
            else
            {
                float a = i * 72f * Mathf.Deg2Rad;
                Vector3 flat = new Vector3(pos.x, 0f, pos.z) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.5f;
                p.position = OnGround(flat) + Vector3.up;   // each spot on its own floor (sidewalk or street)
            }
            points.Add(p);
        }
        return points.ToArray();
    }

    static void Nexus(string name, Transform parent, Vector3 pos, NeonTeam team, Material m)
    {
        // Strip: Kayla's purple castle is the base you destroy. Architecture: the Mainframe.
        string slot = team == NeonTeam.TheStrip ? "StripCastle" : "ArchNexus";
        // With real art the hitbox grows to 6.5 m (both nexus models are ~7 m across); same size both sides for fairness
        float w = PropExists(slot) ? 6.5f : 5f;
        var go = NetObjPrim(name, parent, PrimitiveType.Cylinder, pos + Vector3.up * 3f, new Vector3(w, 3, w), m);
        var n = go.AddComponent<NexusCore>();
        n.owningTeam = team;
        n.displayName = team == NeonTeam.TheStrip ? "The Signal Tower" : "The Mainframe";
        // The Mainframe faces its round plaza toward mid lane, which leaves the corner behind it for The Boardroom
        AttachProp(go, slot, team == NeonTeam.Architecture ? 180f : 0f);
    }

    // ── map art ───────────────────────────────────────────────────────────────
    // Drop a model in Assets/NeonStrike/Models/Map/<Slot>/ and it replaces that slot's greybox shape:
    //   <Slot>.obj          levelled, Y up, metres, base centred on (0, 0, 0)
    //   <Slot>.jpg          colour texture
    //   <Slot>_normal.jpg   optional normal map
    //   <Slot>_emit.jpg     optional glow map (the neon parts)
    //   <Slot>.json         optional {"size":[x,y,z]} in metres, so import scale can never shrink it
    // Slots the scene asks for: StripCastle, ArchNexus, ArchFountain, TowerStrip, TowerArchitecture, WallStrip,
    // WallArchitecture, Channel, KurosRestaurant, LullabysCorner,
    // WallCornerStrip/WallCornerArchitecture, plus numbered variants (WallStrip2, WallCornerStrip3 ...).
    // The greybox keeps its collider and scripts; only its mesh is hidden.
    // Slot notes:
    //   StripCastle      Kayla's purple castle = the Strip nexus (the base you destroy to win)
    //   TowerStrip       her purple spire: every Strip turret (Tier 1, Tier 2, Inhibitor in all three lanes)
    //   TowerArchitecture   her blue crystal turret: every Architecture turret (crossed preview cards removed).
    //   ArchNexus        Kayla's full-quality crystal base (Dec 18). Origin = the Mainframe tower (on the nexus). In the
    //                    file its round plaza points toward the corner; the scene turns it 180° so the plaza faces mid
    //                    lane and the corner is free for The Boardroom. The plaza top is level with the floor.
    //   ArchFountain     The Boardroom, the Architecture spawn/healing platform: her silver tech platform, origin =
    //                    footprint centre, interior floor at 0, front stairs face the nexus (south-west). Its json
    //                    lists the solid rooms and the five spawn spots (see Fountain).
    //   Channel          world-space: already bent along THE CHANNEL path, so it is placed at the origin.
    //   KurosRestaurant, LullabysCorner   stand in the middle of their zone with a solid footprint (see Landmark).
    // OBJ files are right-handed; Unity negates X on import. A Unity position (x, z) is (-x, z) in the file.

    /// <summary>Stands a landmark building in the middle of its zone. The zone stays the capture circle; the
    /// building gets a solid footprint so heroes and minions walk around it, leaving a ring to stand in.
    /// Does nothing until art has been dropped in for the slot.</summary>
    static void Landmark(Component zone, string slot, Vector3 footprint, Material m)
    {
        if (!PropExists(slot)) return;
        Vector3 p = zone.transform.position;
        var solid = Block(slot + " (solid)", zone.transform.parent, new Vector3(p.x, footprint.y * 0.5f, p.z), footprint, m,
                          navStatic: true, carve: true);
        var art = AttachProp(solid, slot);
        if (art != null) GameObjectUtility.SetStaticEditorFlags(art, StaticEditorFlags.BatchingStatic);
    }

    static readonly List<Renderer> hideAfterBake = new List<Renderer>();
    static readonly Dictionary<string, Material> propMats = new Dictionary<string, Material>();

    [Serializable] class PropInfo
    {
        public float[] size; public float yaw;
        public float[] solids;   // optional: [centreX, centreZ, sizeX, sizeZ, height] per block, metres from the art's origin
        public float[] spawns;   // optional: [x, z] per spawn spot, metres from the art's origin
        public bool palette;     // flat-colour palette PNG: point filter, no mipmaps (Dec 20 decor + skyline)
        public float gloss;      // smoothness (0 = the old 0.55 default)
        public float emit;       // emission strength (0 = the old 2.2 default)
    }

    static PropInfo PropInfoFor(string slot)
    {
        var infoAsset = AssetDatabase.LoadAssetAtPath<TextAsset>($"{MapArtDir}/{slot}/{slot}.json");
        return infoAsset != null ? JsonUtility.FromJson<PropInfo>(infoAsset.text) : null;
    }

    static string PropObjPath(string slot) => $"{MapArtDir}/{slot}/{slot}.obj";

    static bool PropExists(string slot) => AssetDatabase.LoadAllAssetsAtPath(PropObjPath(slot)).OfType<Mesh>().Any();

    /// <summary>Puts the slot's model on <paramref name="host"/> (standing on the floor, metre scale,
    /// facing the host's yaw + <paramref name="yaw"/>) and hides the host's greybox mesh.
    /// Returns the model, or null when no art has been dropped in for this slot yet.</summary>
    static GameObject AttachProp(GameObject host, string slot, float yaw = 0f, float scale = 1f)
    {
        string dir = $"{MapArtDir}/{slot}";
        var mesh = PropMesh(slot, out float fix);
        if (mesh == null) return null;

        var go = new GameObject(slot + " (art)");
        go.transform.SetParent(host.transform, false);
        // Undo the host's scale so the art keeps its own metre size. Exact because the extra yaw is only ever
        // 0/180 on non-square hosts (walls) and the nexus host is square in X/Z.
        Vector3 hs = host.transform.lossyScale;
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        go.transform.localScale = new Vector3(fix * scale / hs.x, fix * scale / hs.y, fix * scale / hs.z);
        Vector3 hp = host.transform.position;
        go.transform.position = new Vector3(hp.x, GroundAt(hp), hp.z);   // base on the floor (the Arch plateau is 1.2 m up)
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = PropMaterial(dir, slot);

        var greybox = host.GetComponent<Renderer>();
        if (greybox != null) hideAfterBake.Add(greybox);
        return go;
    }

    static Material PropMaterial(string dir, string slot)
    {
        if (propMats.TryGetValue(slot, out var cached) && cached != null) return cached;
        var mat = new Material(Shader.Find("Standard")) { name = slot, enableInstancing = true };
        var info = PropInfoFor(slot);
        if (info != null && info.palette)
            foreach (var path in new[] { $"{dir}/{slot}.png", $"{dir}/{slot}_emit.png" })
                if (AssetImporter.GetAtPath(path) is TextureImporter pi &&
                    (pi.filterMode != FilterMode.Point || pi.mipmapEnabled || pi.textureCompression != TextureImporterCompression.Uncompressed))
                {
                    pi.filterMode = FilterMode.Point; pi.mipmapEnabled = false;
                    pi.textureCompression = TextureImporterCompression.Uncompressed;
                    pi.SaveAndReimport();
                }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{slot}.jpg") ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{slot}.png");
        if (tex != null) mat.mainTexture = tex;
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Glossiness", info != null && info.gloss > 0f ? info.gloss : 0.55f);   // crystal sheen without turning into a mirror

        string normalPath = $"{dir}/{slot}_normal.jpg";
        if (AssetImporter.GetAtPath(normalPath) is TextureImporter ni)
        {
            if (ni.textureType != TextureImporterType.NormalMap)
            {
                ni.textureType = TextureImporterType.NormalMap;
                ni.SaveAndReimport();
            }
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.EnableKeyword("_NORMALMAP");
        }
        var emit = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{slot}_emit.jpg") ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{slot}_emit.png");
        if (emit != null)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", emit);
            mat.SetColor("_EmissionColor", Color.white * (info != null && info.emit > 0f ? info.emit : 2.2f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        string genDir = $"{dir}/_Generated";
        if (!AssetDatabase.IsValidFolder(genDir)) AssetDatabase.CreateFolder(dir, "_Generated");
        string matPath = $"{genDir}/{slot}.mat";
        AssetDatabase.DeleteAsset(matPath);
        AssetDatabase.CreateAsset(mat, matPath);
        propMats[slot] = mat;
        return mat;
    }

    /// <summary>Material for the turret shot beam: vertex-coloured, so each team tints its own beam.
    /// Saved as an asset so the build keeps its shader.</summary>
    static Material TowerBeamMat()
    {
        string path = $"{MatDir}/TowerBeam.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Sprites/Default")) { name = "TowerBeam" };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    const float TowerWidth = 4.2f;   // turret models are scaled to this many metres across (≈ 4.8 m tall)

    /// <summary>Widest side of the slot's model on the ground, in metres (0 when the slot has no art).</summary>
    static float PropFootprint(string slot)
    {
        var mesh = PropMesh(slot, out float fix);
        if (mesh == null) return 0f;
        return Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z) * fix;
    }

    /// <summary>The slot's mesh (largest one in the OBJ), plus the scale that undoes any unit scale the importer
    /// applied (checked against the converter's size in the .json). Null when no art is in the slot.</summary>
    static Mesh PropMesh(string slot, out float fix)
    {
        fix = 1f;
        var mesh = AssetDatabase.LoadAllAssetsAtPath(PropObjPath(slot)).OfType<Mesh>()
                                .OrderByDescending(x => x.vertexCount).FirstOrDefault();
        if (mesh == null) return null;
        var infoAsset = AssetDatabase.LoadAssetAtPath<TextAsset>($"{MapArtDir}/{slot}/{slot}.json");
        if (infoAsset != null)
        {
            var info = JsonUtility.FromJson<PropInfo>(infoAsset.text);
            if (info?.size != null && info.size.Length == 3 && info.size[0] > 0f && mesh.bounds.size.x > 0.0001f)
                fix = info.size[0] / mesh.bounds.size.x;
        }
        return mesh;
    }

    /// <summary>Stands the slot's model on the floor at <paramref name="pos"/>, turned <paramref name="yaw"/> degrees.
    /// <paramref name="parent"/> must be unscaled. Returns null when the slot has no art.
    /// <paramref name="staticBatch"/> false = leave it to GPU instancing (right for the 100+ repeated wall rocks:
    /// static batching would copy every rock's mesh into memory again).</summary>
    static GameObject PlaceProp(string slot, Transform parent, Vector3 pos, float yaw, float scale = 1f, bool staticBatch = true,
                                float heightScale = 1f, bool onSidewalks = true)
    {
        var mesh = PropMesh(slot, out float fix);
        if (mesh == null) return null;
        var go = new GameObject(slot + " (art)");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, GroundAt(pos, onSidewalks), pos.z);
        go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        go.transform.localScale = new Vector3(fix * scale, fix * scale * heightScale, fix * scale);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = PropMaterial($"{MapArtDir}/{slot}", slot);
        if (staticBatch) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    // ── the Architecture plateau ───────────────────────────────────────────────
    // Kayla's painting draws the Mainframe on an octagon with stairs on its west, south-west and south sides, right
    // where the three lanes arrive, framed by a glowing console (north end) and pillar (east end). Flat, you walked
    // straight over painted steps (Kayla, Dec 19: "the stairs from the base ... where you won't walk down it weird
    // because it's flat"). Now the octagon stands 1.2 m up and those stairs are real: 5 steps on the painted lines
    // with cyan neon nosings, the console and pillar are raised blocks, and the octagon's other sides are walls.
    // The shapes are traced off the painting (tools/arch_plateau.py → Art/Map/ArchPlateau.json); this only loads them.
    // Walking: heroes (CharacterController) and minions (NavMesh) never touch the visible steps. A hidden ramp runs
    // through the middle of every tread, so feet stay within 10 cm of each step and nobody bumps or hops down.
    // The Strip side is streets in the painting (no stairs drawn), so it stays at street level.
    const string ArchPlateauPath = Root + "/Art/Map/ArchPlateau.json";

    [Serializable] class PlateauMesh { public float[] v, uv, col; public int[] paint, flat, shadow; }
    [Serializable] class PlateauData { public float height; public float[] plateau, solids; public PlateauMesh look, walk; }
    static PlateauData archPlateau;
    static bool archPlateauLoaded;

    static PlateauData ArchPlateauData()
    {
        if (!archPlateauLoaded)
        {
            archPlateauLoaded = true;
            archPlateau = System.IO.File.Exists(ArchPlateauPath) ? JsonUtility.FromJson<PlateauData>(System.IO.File.ReadAllText(ArchPlateauPath)) : null;
        }
        return archPlateau;
    }

    /// <summary>Height of the floor you stand on at <paramref name="p"/>: the Arch plateau top, or 0 on the streets.
    /// (Stair edges count as street; nothing is placed on the steps themselves.)</summary>
    static float GroundAt(Vector3 p, bool sidewalks = true)
    {
        var d = ArchPlateauData();
        if (d?.plateau != null && d.plateau.Length >= 6 && InsideOutline(d.plateau, 0, d.plateau.Length / 2, p)) return d.height;
        var b = sidewalks ? CityBlocksData() : null;   // the raised sidewalks (Art/Map/CityBlocks.json)
        if (b?.areaXZ != null && b.areaStart != null)
            for (int i = 0; i < b.areaStart.Length; i++)
            {
                int start = b.areaStart[i], end = i + 1 < b.areaStart.Length ? b.areaStart[i + 1] : b.areaXZ.Length / 2;
                if (InsideOutline(b.areaXZ, start, end, p))
                    return b.areaHeight != null && i < b.areaHeight.Length ? b.areaHeight[i] : b.height;
            }
        return 0f;
    }

    /// <summary>Is <paramref name="p"/> (x, z) inside the outline made of points start..end-1 of xz (x0, z0, x1, z1 ...)?</summary>
    static bool InsideOutline(float[] xz, int start, int end, Vector3 p)
    {
        bool inside = false;
        for (int i = start, j = end - 1; i < end; j = i++)
        {
            float xi = xz[i * 2], zi = xz[i * 2 + 1], xj = xz[j * 2], zj = xz[j * 2 + 1];
            if ((zi > p.z) != (zj > p.z) && p.x < (xj - xi) * (p.z - zi) / (zj - zi) + xi) inside = !inside;
        }
        return inside;
    }

    /// <summary><paramref name="p"/> lifted onto the floor (keeps its own height above it).</summary>
    static Vector3 OnGround(Vector3 p) => p + Vector3.up * GroundAt(p);

    static Mesh PlateauMeshFrom(PlateauMesh m, string name)
    {
        var mesh = new Mesh { name = name };
        int n = m.v.Length / 3;
        var v = new Vector3[n]; var uv = new Vector2[n]; var col = new Color[n];
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector3(m.v[i * 3], m.v[i * 3 + 1], m.v[i * 3 + 2]);
            if (m.uv != null && m.uv.Length >= n * 2) uv[i] = new Vector2(m.uv[i * 2], m.uv[i * 2 + 1]);
            col[i] = m.col != null && m.col.Length >= n * 4 ? new Color(m.col[i * 4], m.col[i * 4 + 1], m.col[i * 4 + 2], m.col[i * 4 + 3]) : Color.white;
        }
        if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = v; mesh.uv = uv; mesh.colors = col;
        // Submeshes in this order, empty ones left out: paint, flat (steps), shadow (multiplied onto the street)
        var subs = new List<int[]> { m.paint ?? new int[0] };
        if (m.flat != null && m.flat.Length > 0) subs.Add(m.flat);
        if (m.shadow != null && m.shadow.Length > 0) subs.Add(m.shadow);
        mesh.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    // ── raised sidewalks ──────────────────────────────────────────────────────────
    // Kayla, Dec 19: "Raise the map and make it look better". The city blocks painted on the map (the paved squares
    // between the streets) stand 0.35 m up as real sidewalks: tops wearing the painting, curb faces in shade, and a
    // soft shadow on the street along every curb. Traced off the painting by tools/city_blocks/ into
    // Art/Map/CityBlocks.json; this only loads it. Walking: a hidden walk surface ramps smoothly over every curb
    // (street level 0.35 m out, full height 0.35 m in), so heroes and minions roll on and off without a bump, and
    // the NavMesh follows it. GroundAt knows the blocks, so camps, zones, towers and props stand on top.
    const string CityBlocksPath = Root + "/Art/Map/CityBlocks.json";
    [Serializable] class CityBlocksFile { public float height; public PlateauMesh look, walk; public float[] areaXZ, areaHeight; public int[] areaStart; }
    static CityBlocksFile cityBlocks;
    static bool cityBlocksLoaded;

    static CityBlocksFile CityBlocksData()
    {
        if (!cityBlocksLoaded)
        {
            cityBlocksLoaded = true;
            cityBlocks = System.IO.File.Exists(CityBlocksPath) ? JsonUtility.FromJson<CityBlocksFile>(System.IO.File.ReadAllText(CityBlocksPath)) : null;
        }
        return cityBlocks;
    }

    static void CityBlocks(Transform world, Texture paint)
    {
        var d = CityBlocksData();
        if (d?.look == null || d.walk == null || paint == null) { Debug.LogWarning("WE WHO REMAIN: no Art/Map/CityBlocks.json (or no painting), the city blocks stay flat"); return; }
        var root = new GameObject("CITY BLOCKS (raised sidewalks)").transform;
        root.SetParent(world);

        var paintMat = new Material(Shader.Find("NeonStrike/PaintedSteps")) { name = "CityBlocksPaint", mainTexture = paint };
        SaveAsset(paintMat, $"{MatDir}/CityBlocksPaint.mat");
        var shadowShader = Shader.Find("NeonStrike/ContactShadow");
        Material shadowMat = null;
        if (shadowShader != null)
        {
            shadowMat = new Material(shadowShader) { name = "CityBlocksShadow" };
            SaveAsset(shadowMat, $"{MatDir}/CityBlocksShadow.mat");
        }

        var lookMesh = PlateauMeshFrom(d.look, "CityBlocks");
        SaveAsset(lookMesh, $"{MatDir}/CityBlocks.asset");
        var look = new GameObject("Sidewalks");
        look.transform.SetParent(root, false);
        look.AddComponent<MeshFilter>().sharedMesh = lookMesh;
        var lr = look.AddComponent<MeshRenderer>();
        bool hasShadow = d.look.shadow != null && d.look.shadow.Length > 0;
        lr.sharedMaterials = hasShadow ? new[] { paintMat, shadowMat ?? paintMat } : new[] { paintMat };
        if (hasShadow && shadowMat == null) lookMesh.subMeshCount = 1;   // no shadow shader: drop the shadow rather than paint it
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(look, StaticEditorFlags.BatchingStatic);

        var walkMesh = PlateauMeshFrom(d.walk, "CityBlocksWalk");
        SaveAsset(walkMesh, $"{MatDir}/CityBlocksWalk.asset");
        var floor = new GameObject("Sidewalk walk surface");
        floor.transform.SetParent(root, false);
        floor.layer = 2;   // Ignore Raycast: wall checks don't take a curb ramp for a wall
        floor.AddComponent<MeshFilter>().sharedMesh = walkMesh;
        var fr = floor.AddComponent<MeshRenderer>();
        fr.sharedMaterial = paintMat;
        floor.AddComponent<MeshCollider>().sharedMesh = walkMesh;
        GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.NavigationStatic);
        hideAfterBake.Add(fr);
    }

    static void ArchPlateau(Transform world, Texture paint, Material greybox)
    {
        var d = ArchPlateauData();
        if (d?.look == null || d.walk == null) { Debug.LogWarning("WE WHO REMAIN: no Art/Map/ArchPlateau.json, the Arch base stays flat"); return; }
        var root = new GameObject("ARCHITECTURE PLATEAU").transform;
        root.SetParent(world);

        // Unlit like the painted floor, so the plateau top matches the ground round it exactly. The steps,
        // risers and neon edges carry their own colours (white texture); everything else wears the painting.
        var shader = Shader.Find("NeonStrike/PaintedSteps");
        var paintMat = new Material(shader) { name = "ArchPlateauPaint" };
        if (paint != null) paintMat.mainTexture = paint;
        SaveAsset(paintMat, $"{MatDir}/ArchPlateauPaint.mat");
        var flatMat = new Material(shader) { name = "ArchPlateauSteps" };
        SaveAsset(flatMat, $"{MatDir}/ArchPlateauSteps.mat");

        var lookMesh = PlateauMeshFrom(d.look, "ArchPlateau");
        SaveAsset(lookMesh, $"{MatDir}/ArchPlateau.asset");
        var look = new GameObject("Plateau + stairs");
        look.transform.SetParent(root, false);
        look.AddComponent<MeshFilter>().sharedMesh = lookMesh;
        var lr = look.AddComponent<MeshRenderer>();
        lr.sharedMaterials = new[] { paintMat, flatMat };
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(look, StaticEditorFlags.BatchingStatic);

        var walkMesh = PlateauMeshFrom(d.walk, "ArchPlateauWalk");
        SaveAsset(walkMesh, $"{MatDir}/ArchPlateauWalk.asset");
        var floor = new GameObject("Plateau walk surface");
        floor.transform.SetParent(root, false);
        floor.layer = 2;   // Ignore Raycast: wall checks (dashes, wall runs) don't take the ramp for a wall
        floor.AddComponent<MeshFilter>().sharedMesh = walkMesh;
        var fr = floor.AddComponent<MeshRenderer>();
        fr.sharedMaterial = paintMat;
        floor.AddComponent<MeshCollider>().sharedMesh = walkMesh;
        GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.NavigationStatic);
        hideAfterBake.Add(fr);   // shapes the NavMesh, then only its collider is left

        // Plateau sides without stairs, the console and the pillar: solid, and taller than they look so nobody climbs them
        if (d.solids != null)
            for (int i = 0; i + 5 < d.solids.Length; i += 6)
            {
                var solid = Block($"Plateau solid {i / 6 + 1}", root, new Vector3(d.solids[i], d.solids[i + 1], d.solids[i + 2]),
                                  new Vector3(d.solids[i + 3], d.solids[i + 4], d.solids[i + 5]), greybox, navStatic: true, carve: true);
                hideAfterBake.Add(solid.GetComponent<Renderer>());
            }
    }

    static void SaveAsset(UnityEngine.Object asset, string path)
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
    }

    // ── rock walls ─────────────────────────────────────────────────────────────
    // Every wall is a row of crystal-rock pieces set side by side: purple on the Strip half (x + z < 0), blue on
    // the Architecture half. Each piece is picked at random from that team's variants — WallStrip, WallStrip2 …
    // WallStrip9 and WallArchitecture, WallArchitecture2 … — then flipped, nudged and resized a touch so a row
    // never reads as copy-paste. Drop a new variant in Models/Map/WallStrip3/ (etc.) and it joins the mix on the
    // next build. The seed is fixed, so the same art always builds the same map.
    // Dec 14: the old rock (WallStrip/WallArchitecture) and wallB (…3) pieces were scrambled low-poly copies and
    // were removed; the straight walls are Kayla's full-quality crystal wall (…2) until more of hers come in.

    const float WallStep    = 6.5f;   // metres between piece centres; pieces are ~9 m long, so neighbours overlap
    const float WallDepth   = 3f;     // collider thickness
    const float WallHeight  = 3f;
    const float BorderEdge  = 61.5f;  // centre line of the border wall, just outside the 120 m painting
    const float BaseClear   = 16f;    // no lane walls this close to a nexus: the base stays open (clears the Arch stairs too)
    const float ChannelClear = 11f;   // ...or this close to The Channel's centre line (the river is ~14 m wide)

    /// <summary>The Channel's centre line: follows the rainbow river in the painting (traced from the image, metres).</summary>
    internal static readonly Vector3[] ChannelLine =
    {
        new Vector3(-11, 0, -33), new Vector3(3, 0, -31), new Vector3(11, 0, -29), new Vector3(15, 0, -24),
        new Vector3(14.5f, 0, -16), new Vector3(21, 0, -5), new Vector3(30, 0, 3.5f), new Vector3(39, 0, 9.5f),
    };
    internal const float ChannelHalfWidth = 7f;
    /// <summary>The painting's second, pink branch: leaves the river at (21,-5) and runs up to the edge of mid near the
    /// Architecture side. The 3D river follows the main line, but walls must stay out of this water too.</summary>
    internal static readonly Vector3[] ChannelArm = { new Vector3(21, 0, -5), new Vector3(23, 0, 7), new Vector3(27.5f, 0, 18.5f) };
    internal const float ChannelArmHalfWidth = 4.5f;

    /// <summary>Would a ~9 m wall piece centred at <paramref name="p"/> and running along <paramref name="d"/> sit in
    /// the water? Tests the piece's whole length and its 1.5 m half-thickness against both river branches.</summary>
    static bool InTheRiver(Vector3 p, Vector2 d)
    {
        Vector2 c = new Vector2(p.x, p.z), h = d.normalized * 4.5f;
        float PathDist(Vector3[] path)
        {
            float best = float.MaxValue;
            for (int i = 0; i < path.Length - 1; i++)
                best = Mathf.Min(best, SegSegDistance(c - h, c + h, new Vector2(path[i].x, path[i].z), new Vector2(path[i + 1].x, path[i + 1].z)));
            return best;
        }
        return PathDist(ChannelLine) < ChannelHalfWidth + WallDepth * 0.5f
            || PathDist(ChannelArm) < ChannelArmHalfWidth + WallDepth * 0.5f;
    }
    static int riverTrimmed;

    static System.Random wallRng;
    static List<string> stripWalls, archWalls, stripCorners, archCorners;
    static float stripCornerReach, archCornerReach;

    static void InitWallPool()
    {
        wallRng = new System.Random(8128);
        stripWalls = WallVariants("WallStrip");
        archWalls = WallVariants("WallArchitecture");
        // Corner pieces (from Kayla's stone wall ring): same naming, WallCornerStrip … WallCornerStrip9 etc.
        stripCorners = WallVariants("WallCornerStrip");
        archCorners = WallVariants("WallCornerArchitecture");
        stripCornerReach = CornerReach(stripCorners);
        archCornerReach = CornerReach(archCorners);
    }

    /// <summary>How far a corner piece's legs run from the corner (longest of the set), 0 when there are none.
    /// Corner art is posed with its legs along local +X and +Z and its rounded outside toward -X/-Z.</summary>
    static float CornerReach(List<string> pool)
    {
        float reach = 0f;
        foreach (var slot in pool)
        {
            var mesh = PropMesh(slot, out float fix);
            if (mesh != null) reach = Mathf.Max(reach, Mathf.Min(mesh.bounds.max.x, mesh.bounds.max.z) * fix);
        }
        return reach;
    }

    /// <summary>Where a straight run of rocks should start when a stone corner sits at its end: just short of
    /// the corner's leg, so the first rock overlaps the leg's cut end by under a metre.</summary>
    static float CornerTrim(Vector3 corner)
    {
        float reach = StripSide(corner) ? stripCornerReach : archCornerReach;
        return reach > 0f ? reach + 0.75f : 0f;
    }

    /// <summary>A rounded stone corner where a wall turns 90°. <paramref name="back"/> and <paramref name="fwd"/>
    /// are the two directions the wall leaves the corner in. Returns false (and places nothing) when there is no
    /// corner art for that side, so the straight rocks simply run on into the corner as before.</summary>
    static bool WallCorner(Transform parent, Vector3 corner, Vector2 back, Vector2 fwd, Material m)
    {
        bool strip = StripSide(corner);
        var pool = strip ? stripCorners : archCorners;
        if (pool == null || pool.Count == 0) return false;
        string slot = pool[wallRng.Next(pool.Count)];
        var mesh = PropMesh(slot, out float fix);
        if (mesh == null) return false;

        // Local +Z is always local +X turned by -90° of yaw, so exactly one of the two legs can take +X.
        float yaw = Mathf.Atan2(-back.y, back.x) * Mathf.Rad2Deg;
        var zDir = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
        if (Vector2.Dot(zDir, fwd) < 0.5f) yaw = Mathf.Atan2(-fwd.y, fwd.x) * Mathf.Rad2Deg;
        if (PlaceProp(slot, parent, corner, yaw, 1f, staticBatch: false) == null) return false;

        // Solid legs: each runs from just behind the corner (covering the corner square) to the end of its leg
        float leg = Mathf.Min(mesh.bounds.max.x, mesh.bounds.max.z) * fix;
        foreach (var d in new[] { back, fwd })
        {
            float legYaw = Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;
            Vector3 dir = new Vector3(d.x, 0f, d.y);
            var solid = Block(strip ? "Wall Corner (Strip)" : "Wall Corner (Architecture)", parent,
                              corner + dir * ((leg - WallDepth * 0.5f) * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                              new Vector3(leg + WallDepth * 0.5f, WallHeight, WallDepth), m, rotY: legYaw, navStatic: true, carve: true);
            hideAfterBake.Add(solid.GetComponent<Renderer>());
        }
        return true;
    }

    static List<string> WallVariants(string baseSlot)
    {
        var list = new List<string>();
        for (int i = 1; i <= 9; i++)
        {
            string slot = i == 1 ? baseSlot : baseSlot + i;
            if (PropExists(slot)) list.Add(slot);
        }
        return list;
    }

    /// <summary>One solid wall piece at <paramref name="pos"/> with its long side along <paramref name="dir"/> (x, z).
    /// The collider matches the rock's length, so a gap you can see is a gap you can walk through.</summary>
    static void WallPiece(Transform parent, Vector3 pos, Vector2 dir, bool strip, Material m, bool border = false)
    {
        float yaw = Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg;   // turns local +X onto dir
        var pool = strip ? stripWalls : archWalls;
        string slot = null;
        if (pool != null && pool.Count > 0)
            // The border keeps mostly to the first variant (3 in 4); lane and jungle walls mix every variant evenly
            slot = border && pool.Count > 1 && wallRng.NextDouble() < 0.75 ? pool[0] : pool[wallRng.Next(pool.Count)];
        float flip = wallRng.Next(2) * 180f;
        float jitter = (float)(wallRng.NextDouble() * 12.0 - 6.0);
        float scale = 0.9f + (float)wallRng.NextDouble() * 0.2f;
        float height = 0.7f + (float)wallRng.NextDouble() * 0.65f;   // 0.7x - 1.35x tall: a skyline, not a fence

        float length = 8f;
        if (slot != null)
        {
            var mesh = PropMesh(slot, out float fix);
            if (mesh != null) length = mesh.bounds.size.x * fix * scale;
        }
        var solid = Block(strip ? "Wall (Strip)" : "Wall (Architecture)", parent, pos + Vector3.up * (WallHeight * 0.5f),
                          new Vector3(length, WallHeight, WallDepth), m, rotY: yaw, navStatic: true, carve: true);
        if (slot == null) return;   // no art yet: the greybox block stays visible
        // Rock walls stay at street level even where they cross a raised sidewalk: a 9 m rock lifted onto a block
        // would float over the street at its ends, set at street level its foot just disappears into the block.
        if (PlaceProp(slot, parent, pos, yaw + flip + jitter, scale, staticBatch: false, heightScale: height, onSidewalks: false) != null)
            hideAfterBake.Add(solid.GetComponent<Renderer>());
    }

    static void ArenaWalls(Transform world, Material m, Vector3[] top, Vector3[] mid, Vector3[] bot,
                           Vector3[] channelPath, Transform objectives)
    {
        var root = new GameObject("ARENA WALLS").transform; root.SetParent(world);

        // Keep walls off every objective (zones, landmarks, camps, Cathedral, supply drop) with walking room around it
        var keepClear = new List<(Vector3 p, float r)>();
        foreach (Transform t in objectives)
            keepClear.Add((t.position, Mathf.Max(t.lossyScale.x, t.lossyScale.z) * 0.5f + 3.5f));
        keepClear.Add((StripNexus, BaseClear));
        keepClear.Add((ArchNexus, BaseClear));

        // 1) Border all the way round
        var border = new GameObject("Border").transform; border.SetParent(root);
        float e = BorderEdge;
        var ring = new[] { new Vector3(-e, 0, -e), new Vector3(e, 0, -e), new Vector3(e, 0, e), new Vector3(-e, 0, e) };
        var ringCorner = new bool[4];
        for (int i = 0; i < 4; i++)
        {
            Vector3 c = ring[i], prev = ring[(i + 3) % 4], next = ring[(i + 1) % 4];
            ringCorner[i] = WallCorner(border, c, Flat(prev - c), Flat(next - c), m);
        }
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % 4];
            var d = Flat(b - a);
            Vector3 dir = new Vector3(d.x, 0f, d.y);
            if (ringCorner[i]) a += dir * CornerTrim(ring[i]);
            if (ringCorner[(i + 1) % 4]) b -= dir * CornerTrim(ring[(i + 1) % 4]);
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / WallStep));
            for (int k = 0; k < n; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, (k + 0.5f) / n);
                WallPiece(border, p, d, StripSide(p), m, border: true);
            }
        }

        // 2) Lanes: the jungle side of the outer lanes (the border closes their outer side), both sides of mid.
        //    Every 4th piece is left out as a jungle entrance.
        var lanes = new GameObject("Lane Walls").transform; lanes.SetParent(root);
        // Base exits (Dec 21, Kayla: "nothing can come through the entrance of the middle lane, not even minions"):
        // the top and bottom lanes' inner walls ran right up to the mouth of mid at each base, leaving a ~2 m slot
        // between their ends that minions couldn't get through. Every lane's walk from its nexus to the lane's first
        // point (plus 4 m into the lane) is now kept clear for the lane's width + 2 m each side.
        var exits = new List<(Vector2 a, Vector2 b, float half)>();
        foreach (var (lane, width) in new[] { (top, 9f), (mid, 7f), (bot, 10f) })
        {
            int n = lane.Length;
            Vector3 s0 = lane[0], s1 = lane[0] + (lane[1] - lane[0]).normalized * 4f;
            Vector3 e0 = lane[n - 1], e1 = lane[n - 1] + (lane[n - 2] - lane[n - 1]).normalized * 4f;
            exits.Add((new Vector2(StripNexus.x, StripNexus.z), new Vector2(s1.x, s1.z), width * 0.5f + 2f));
            exits.Add((new Vector2(ArchNexus.x, ArchNexus.z), new Vector2(e1.x, e1.z), width * 0.5f + 2f));
        }
        LaneWall(lanes, top, 9f,  +1, 0, m, keepClear, channelPath, exits);
        LaneWall(lanes, mid, 7f,  +1, 0, m, keepClear, channelPath, exits);
        LaneWall(lanes, mid, 7f,  -1, 2, m, keepClear, channelPath, exits);
        LaneWall(lanes, bot, 10f, -1, 0, m, keepClear, channelPath, exits);
        Debug.Log($"[WE WHO REMAIN] Lane walls: {exitTrimmed} pieces left out to keep the base exits open, {riverTrimmed} left out of the river");
        exitTrimmed = 0; riverTrimmed = 0;
    }

    /// <summary>Closest distance between segments ab and cd on the floor.</summary>
    static float SegSegDistance(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float PointSeg(Vector2 p, Vector2 s0, Vector2 s1)
        {
            var e = s1 - s0;
            float t = Mathf.Clamp01(Vector2.Dot(p - s0, e) / Mathf.Max(e.sqrMagnitude, 1e-6f));
            return (p - (s0 + e * t)).magnitude;
        }
        // crossing segments touch
        float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;
        float d1 = Cross(b - a, c - a), d2 = Cross(b - a, d - a), d3 = Cross(d - c, a - c), d4 = Cross(d - c, b - c);
        if (d1 * d2 < 0f && d3 * d4 < 0f) return 0f;
        return Mathf.Min(Mathf.Min(PointSeg(a, c, d), PointSeg(b, c, d)), Mathf.Min(PointSeg(c, a, b), PointSeg(d, a, b)));
    }

    /// <summary>A row of wall pieces running beside a lane. <paramref name="side"/> +1 = right of the walking
    /// direction, -1 = left. Corners are mitred so the two legs of an outer lane meet cleanly.</summary>
    static int exitTrimmed;

    static void LaneWall(Transform parent, Vector3[] lane, float width, int side, int phase, Material m,
                         List<(Vector3 p, float r)> keepClear, Vector3[] channelPath,
                         List<(Vector2 a, Vector2 b, float half)> exits = null)
    {
        float off = width * 0.5f + 2.5f;   // wall's inner face sits 1 m outside the lane's edge (clears the towers)
        int count = lane.Length;
        var right = new Vector3[count - 1];
        for (int i = 0; i < count - 1; i++)
        {
            Vector3 d = (lane[i + 1] - lane[i]).normalized;
            right[i] = new Vector3(d.z, 0, -d.x);
        }
        var line = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 n;
            if (i == 0) n = right[0];
            else if (i == count - 1) n = right[count - 2];
            else n = (right[i - 1] + right[i]) / (1f + Vector3.Dot(right[i - 1], right[i]));   // mitre
            line[i] = lane[i] + n * (off * side);
        }

        // Stone corners where the wall turns (the outer lanes turn 90°)
        var cornerAt = new bool[count];
        for (int i = 1; i < count - 1; i++)
        {
            Vector3 c = line[i];
            Vector2 back = Flat(line[i - 1] - c), fwd = Flat(line[i + 1] - c);
            if (Mathf.Abs(Vector2.Dot(back, fwd)) > 0.3f) continue;
            if (keepClear.Any(kc => (new Vector2(c.x - kc.p.x, c.z - kc.p.z)).magnitude < kc.r)) continue;
            cornerAt[i] = WallCorner(parent, c, back, fwd, m);
        }

        int piece = 0;
        for (int i = 0; i < count - 1; i++)
        {
            Vector3 a = line[i], b = line[i + 1];
            var d = Flat(b - a);
            Vector3 dir = new Vector3(d.x, 0f, d.y);
            if (cornerAt[i]) a += dir * CornerTrim(line[i]);
            if (cornerAt[i + 1]) b -= dir * CornerTrim(line[i + 1]);
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / WallStep));
            for (int k = 0; k < n; k++, piece++)
            {
                if ((piece + phase) % 4 == 3) continue;   // jungle entrance
                Vector3 p = Vector3.Lerp(a, b, (k + 0.5f) / n);
                if (keepClear.Any(c => (new Vector2(p.x - c.p.x, p.z - c.p.z)).magnitude < c.r)) continue;
                if (DistanceToPath(p, channelPath) < ChannelClear) continue;
                if (InTheRiver(p, d)) { riverTrimmed++; continue; }   // a wall across the water would dam the river
                if (exits != null)
                {
                    // the piece is ~9 m long: test its whole length against every base exit
                    Vector2 pc = new Vector2(p.x, p.z), h = d * 4.5f;
                    if (exits.Any(x => SegSegDistance(pc - h, pc + h, x.a, x.b) < x.half + 0.25f)) { exitTrimmed++; continue; }
                }
                WallPiece(parent, p, d, StripSide(p), m);
            }
        }
    }

    /// <summary>Purple (Strip) or blue (Architecture) for a wall at <paramref name="p"/>. The map splits on the
    /// diagonal x + z = 0. Corners sitting right on that line go with the jungle they belong to: the Dead Zone side
    /// (bottom-right, the Strip's jungle) is purple, the Maintenance Level side (top-left) is blue.</summary>
    static bool StripSide(Vector3 p)
    {
        float s = p.x + p.z;
        return Mathf.Abs(s) < 0.5f ? p.x > p.z : s < 0f;
    }

    /// <summary>Direction of <paramref name="v"/> on the floor, as (x, z).</summary>
    static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z).normalized;

    static float DistanceToPath(Vector3 p, Vector3[] path)
    {
        float best = float.MaxValue;
        var q = new Vector2(p.x, p.z);
        for (int i = 0; i < path.Length - 1; i++)
        {
            var a = new Vector2(path[i].x, path[i].z);
            var ab = new Vector2(path[i + 1].x, path[i + 1].z) - a;
            float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            best = Mathf.Min(best, (q - (a + ab * t)).magnitude);
        }
        return best;
    }

    static void Towers(LaneID lane, Vector3[] path, NeonTeam team, Transform parent, Material m)
    {
        // Distances measured from this team's base along the lane
        var tiers = new[] { (NodeType.Inhibitor, 0.10f), (NodeType.Tier2, 0.24f), (NodeType.Tier1, 0.40f) };
        foreach (var (type, frac) in tiers)
        {
            Vector3 p = PointAlong(path, frac);
            Vector3 dir = Direction(path, frac);
            // Kayla's turret models: ~4.2 m across, so they stand just off the lane's centre line (a 2 m greybox
            // could sit at the edge; the real turret there would run into the lane walls). Minions walk round them.
            string slot = team == NeonTeam.TheStrip ? "TowerStrip" : "TowerArchitecture";
            bool art = PropExists(slot);
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized * (art ? 1.2f : 3.2f);
            Vector3 box = art ? new Vector3(3f, 5f, 3f) : new Vector3(2, 5, 2);
            var go = NetObjPrim($"{team} {lane} {type}", parent, PrimitiveType.Cube, OnGround(p + side) + Vector3.up * 2.5f, box, m);
            if (art)
            {
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                float footprint = PropFootprint(slot);
                AttachProp(go, slot, yaw, footprint > 0.01f ? TowerWidth / footprint : 1f);
            }
            // Minions path round a standing turret; the hole closes when it falls (StructuralNode turns this off)
            var obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one;          // the cube's own scale makes it 3 x 5 x 3
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            var node = go.AddComponent<StructuralNode>();
            node.owningTeam = team; node.lane = lane; node.nodeType = type;
            node.displayName = team == NeonTeam.TheStrip
                ? (type == NodeType.Tier1 ? "Corner Post" : type == NodeType.Tier2 ? "Block Wall" : "Checkpoint Gate")
                : (type == NodeType.Tier1 ? "Security Node" : type == NodeType.Tier2 ? "Enforcement Pillar" : "Containment Field");
            node.range = 9f;
            node.damage = type == NodeType.Inhibitor ? 140f : type == NodeType.Tier2 ? 120f : 100f;
            node.beamMaterial = TowerBeamMat();
        }
    }

    static void MinionSpawnerFor(NeonTeam team, Dictionary<LaneID, Vector3[]> lanes, bool reverse, Transform managers, Transform world, GameObject[] minions)
    {
        var go = NetObj($"MinionSpawner ({team})", managers);
        var sp = go.AddComponent<MinionSpawner>();
        sp.team = team;
        sp.meleePrefab = minions[0]; sp.rangedPrefab = minions[1]; sp.siegePrefab = minions[2];
        var wpRoot = new GameObject($"Waypoints ({team})").transform; wpRoot.SetParent(world);
        foreach (var kv in lanes)
        {
            var pts = reverse ? kv.Value.Reverse().ToArray() : kv.Value;
            var list = new List<Transform>();
            for (int i = 0; i < pts.Length; i++)
            {
                var w = new GameObject($"{kv.Key} WP{i}").transform; w.SetParent(wpRoot); w.position = OnGround(pts[i]);
                list.Add(w);
            }
            // Final waypoint: the enemy Nexus
            var end = new GameObject($"{kv.Key} WP_Nexus").transform; end.SetParent(wpRoot);
            end.position = OnGround(team == NeonTeam.TheStrip ? ArchNexus : StripNexus);
            list.Add(end);
            var spawn = new GameObject($"{kv.Key} Spawn").transform; spawn.SetParent(wpRoot);
            spawn.position = OnGround(Vector3.MoveTowards(team == NeonTeam.TheStrip ? StripNexus : ArchNexus, pts[0], 6f));
            sp.lanes.Add(new MinionSpawner.Lane { lane = kv.Key, spawnPoint = spawn, waypoints = list.ToArray() });
        }
    }

    // Jungle line-up: [side][camp] = creature, name, reward. Camp 1 on each side is the boss.
    static readonly (string creature, string title, CampReward reward)[][] JungleLineup =
    {
        // Dec 23: the Mech Deer (SIGNAL STAG) is out: its licence doesn't allow its files in a public repo. The Plague Rat
        // holds the camp until Kayla's replacement arrives, so both jungles keep an attack buff.
        new[] { ("Spino", "EMERALD BLADE", CampReward.Both), ("Rat", "PLAGUE RAT", CampReward.Attack), ("Shogun", "SHOGUN UNIT", CampReward.Defense) },  // Maintenance Level
        new[] { ("Warg", "ALPHA WARG", CampReward.Both),  ("ZombieWolf", "DEAD ZONE WOLF", CampReward.Attack), ("Bear", "BLACKOUT BEAR", CampReward.Defense) }, // Dead Zone
    };

    static void Camp(string name, Transform parent, Vector3 pos, NeonTeam side, Material m, CampBuff buff)
    {
        bool boss = buff != CampBuff.None;
        int index = int.TryParse(name.Substring(name.LastIndexOf(' ') + 1), out var n) ? Mathf.Clamp(n - 1, 0, 2) : 0;
        var pick = JungleLineup[side == NeonTeam.Architecture ? 0 : 1][index];

        var go = NetObjPrim(name, parent, PrimitiveType.Capsule, OnGround(pos) + Vector3.up, Vector3.one, m);
        var cap = go.GetComponent<CapsuleCollider>();
        if (cap != null) { cap.radius = boss ? 1.5f : 1.0f; cap.height = boss ? 3f : 2.2f; cap.center = new Vector3(0, boss ? 0.5f : 0.1f, 0); }

        go.AddComponent<NetworkTransform>();   // monsters pounce and hop home, so every client needs their position
        var camp = go.AddComponent<JungleCamp>();
        camp.campName = name; camp.associatedTeam = side; camp.buffOnKill = buff;
        camp.monsterName = pick.title;
        camp.reward = pick.reward;
        camp.difficulty = boss ? CampDifficulty.Hard : CampDifficulty.Standard;
        camp.teamWideBuff = boss;
        camp.respawnTime = boss ? 150f : 75f;
        camp.buffDuration = boss ? 90f : 60f;
        camp.neonRewardMin = boss ? 90f : 40f;
        camp.neonRewardMax = boss ? 110f : 55f;
        camp.xpReward = boss ? 150f : 60f;
        camp.attackRange = boss ? 4.2f : 3.4f;
        camp.grantStrikeExposure = boss;

        // The real monster replaces the placeholder capsule
        if (JungleCreatures.Attach(go, pick.creature))
        {
            var mr = go.GetComponent<MeshRenderer>(); if (mr != null) mr.enabled = false;
        }
    }

    /// <summary>RUBBLE's pit: a neutral boss, empty until 8:00, whose kill buffs the killer's whole team.</summary>
    static void RubblePit(Transform parent, Vector3 pos, Material m)
    {
        var go = NetObjPrim("RUBBLE'S PIT", parent, PrimitiveType.Capsule, OnGround(pos) + Vector3.up, Vector3.one, m);
        var cap = go.GetComponent<CapsuleCollider>();
        if (cap != null) { cap.radius = 1.4f; cap.height = 3.2f; cap.center = new Vector3(0, 0.6f, 0); }
        go.AddComponent<NetworkTransform>();
        var camp = go.AddComponent<JungleCamp>();
        camp.campName = "Rubble's Pit"; camp.associatedTeam = NeonTeam.None; camp.monsterName = "RUBBLE";
        camp.difficulty = CampDifficulty.Hard; camp.reward = CampReward.Both; camp.teamWideBuff = true;
        camp.firstSpawnAt = 480f; camp.respawnTime = 300f; camp.announce = true; camp.buffId = "Rubble";
        camp.hpOverride = 4200f; camp.damageOverride = 85f; camp.aoeRadius = 4.2f; camp.hitDelay = 0.5f;
        camp.attackRange = 3.8f; camp.leashRadius = 10f; camp.attackInterval = 1.7f; camp.pounceCooldown = 1.6f;
        camp.buffDuration = 150f; camp.attackBuff = 0.25f; camp.defenseBuff = 0.4f;
        camp.neonRewardMin = 240f; camp.neonRewardMax = 280f; camp.xpReward = 320f;
        camp.corruptionPointsOnKill = 40f; camp.grantStrikeExposure = true;
        if (JungleCreatures.Attach(go, "Rubble"))
        {
            var mr = go.GetComponent<MeshRenderer>(); if (mr != null) mr.enabled = false;
        }
        ZoneRing("RUBBLE'S PIT", parent, OnGround(pos), 6f);
    }

    /// <summary>GROAN's pit: Kayla's scrap robot, the biggest fight on the map. Empty until 12:00.</summary>
    static void GroanPit(Transform parent, Vector3 pos, Material m)
    {
        var go = NetObjPrim("GROAN'S PIT", parent, PrimitiveType.Capsule, OnGround(pos) + Vector3.up, Vector3.one, m);
        var cap = go.GetComponent<CapsuleCollider>();
        if (cap != null) { cap.radius = 1.7f; cap.height = 4.8f; cap.center = new Vector3(0, 1.4f, 0); }
        go.AddComponent<NetworkTransform>();
        var camp = go.AddComponent<JungleCamp>();
        camp.campName = "Groan's Pit"; camp.associatedTeam = NeonTeam.None; camp.monsterName = "GROAN";
        camp.difficulty = CampDifficulty.Hard; camp.reward = CampReward.Both; camp.teamWideBuff = true;
        camp.firstSpawnAt = 720f; camp.respawnTime = 360f; camp.announce = true; camp.buffId = "Groan";
        camp.pitPlace = "beside mid lane"; camp.wakeLine = "Dodge the rings. Team gets ATK + DEF, the killer gets the Extraction Charge";
        camp.hpOverride = 9000f; camp.damageOverride = 150f; camp.aoeRadius = 4f; camp.hitDelay = 1f;
        camp.attackRange = 5f; camp.leashRadius = 5f; camp.attackInterval = 3f;
        camp.walkSpeed = 2.6f; camp.slamAhead = 3f; camp.slamSlow = 0.4f;
        camp.grabInterval = 9f; camp.overdriveBelow = 0.35f; camp.extractionCharge = true;
        camp.buffDuration = 180f; camp.attackBuff = 0.30f; camp.defenseBuff = 0.5f;
        camp.neonRewardMin = 360f; camp.neonRewardMax = 420f; camp.xpReward = 500f;
        camp.corruptionPointsOnKill = 60f; camp.grantStrikeExposure = true;
        if (JungleCreatures.Attach(go, "Groan"))
        {
            var mr = go.GetComponent<MeshRenderer>(); if (mr != null) mr.enabled = false;
        }
        ZoneRing("GROAN'S PIT", parent, OnGround(pos), 5.5f);
    }

    static T Zone<T>(string name, Transform parent, Vector3 pos, float radius, Material m) where T : Component
    {
        var go = NetObjPrim(name, parent, PrimitiveType.Cylinder, OnGround(pos) + Vector3.up * 0.05f, new Vector3(radius * 2, 0.05f, radius * 2), m);
        UnityEngine.Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
        var col = go.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 0.5f;
        // The solid glowing disc was a greybox marker: big bright-yellow puddles on the street and under Kuro's and
        // Lullaby's buildings (Kayla, Dec 19). The zone keeps its trigger; what you see is a thin gold ring at its edge.
        var disc = go.GetComponent<MeshRenderer>();
        if (disc != null) disc.enabled = false;
        ZoneRing(name, parent, OnGround(pos), radius);
        return go.AddComponent<T>();
    }

    static Material zoneRingMat;

    /// <summary>A thin flat ring on the floor marking a zone's edge (unlit, like the painted map).</summary>
    static void ZoneRing(string name, Transform parent, Vector3 centre, float radius)
    {
        const int seg = 128; const float half = 0.07f;
        var v = new Vector3[seg * 2]; var tris = new int[seg * 6];
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v[i * 2] = d * (radius - half); v[i * 2 + 1] = d * (radius + half);
            int j = (i + 1) % seg;
            // inner i, outer i, outer j / inner i, outer j, inner j — clockwise seen from above (faces up)
            tris[i * 6] = i * 2; tris[i * 6 + 1] = j * 2 + 1; tris[i * 6 + 2] = i * 2 + 1;
            tris[i * 6 + 3] = i * 2; tris[i * 6 + 4] = j * 2; tris[i * 6 + 5] = j * 2 + 1;
        }
        var mesh = new Mesh { name = "ZoneRing " + name, vertices = v, triangles = tris };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string safe = new string(name.Where(char.IsLetterOrDigit).ToArray());
        SaveAsset(mesh, $"{MatDir}/ZoneRing{safe}.asset");
        if (zoneRingMat == null)
        {
            zoneRingMat = new Material(Shader.Find("NeonStrike/PaintedSteps")) { name = "ZoneRing", color = new Color(0.95f, 0.78f, 0.25f) };
            SaveAsset(zoneRingMat, $"{MatDir}/ZoneRing.mat");
        }
        var ring = new GameObject(name + " ring");
        ring.transform.SetParent(parent, false);
        ring.transform.position = centre + Vector3.up * 0.04f;
        ring.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = ring.AddComponent<MeshRenderer>();
        r.sharedMaterial = zoneRingMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    static void PointLight(string name, Transform parent, Vector3 pos, Color c, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent); l.transform.position = pos;
        l.type = LightType.Point; l.color = c; l.range = range; l.intensity = 2.2f;
    }

    static Vector3 PointAlong(Vector3[] path, float frac)
    {
        float total = 0; for (int i = 0; i < path.Length - 1; i++) total += Vector3.Distance(path[i], path[i + 1]);
        float want = total * frac;
        for (int i = 0; i < path.Length - 1; i++)
        {
            float seg = Vector3.Distance(path[i], path[i + 1]);
            if (want <= seg) return Vector3.Lerp(path[i], path[i + 1], want / seg);
            want -= seg;
        }
        return path[path.Length - 1];
    }

    static Vector3 Direction(Vector3[] path, float frac)
    {
        Vector3 a = PointAlong(path, Mathf.Max(0, frac - 0.01f)), b = PointAlong(path, Mathf.Min(1, frac + 0.01f));
        return (b - a).normalized;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  HUD + LAUNCHER (built in code so it exists without any art)
    // ─────────────────────────────────────────────────────────────────────────

    static void BuildHud()
    {
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();

        var canvasGo = new GameObject("UI", typeof(RectTransform));
        var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var ui = canvasGo.GetComponent<RectTransform>();

        // ── HUD root ──
        var hud = Rect("HUD", ui, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var hm  = hud.gameObject.AddComponent<HUDManager>();

        // Screen effects overlay (blind / damage flash)
        var fx = Rect("ScreenEffects", hud, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        fx.gameObject.AddComponent<Image>();
        fx.gameObject.AddComponent<ScreenEffects>();

        // Joystick (bottom-left)
        var joyBg = Rect("Joystick", hud, new Vector2(0, 0), new Vector2(0, 0), new Vector2(260, 260), new Vector2(320, 320));
        Img(joyBg, new Color(1, 1, 1, 0.08f));
        var handle = Rect("Handle", joyBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 130));
        Img(handle, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f)).raycastTarget = false;
        var joy = joyBg.gameObject.AddComponent<VirtualJoystick>();
        joy.joystickBackground = joyBg; joy.joystickHandle = handle;

        // Attack + abilities (bottom-right cluster)
        var atk = Rect("Attack", hud, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-230, 220), new Vector2(210, 210));
        Img(atk, new Color(Pink.r, Pink.g, Pink.b, 0.85f));
        atk.gameObject.AddComponent<AttackButton>();
        Label(atk, "ATTACK", 34);

        var abilityPos = new[] { new Vector2(-480, 140), new Vector2(-440, 330), new Vector2(-290, 450), new Vector2(-110, 470) };
        string[] keys = { "Q", "W", "E", "R" };
        var icons = new Image[4];
        var cdTexts = new TMP_Text[4];
        for (int i = 0; i < 4; i++)
        {
            var b = Rect("Ability " + keys[i], hud, new Vector2(1, 0), new Vector2(1, 0), abilityPos[i], new Vector2(i == 3 ? 150 : 130, i == 3 ? 150 : 130));
            var bg = Img(b, new Color(0.08f, 0.08f, 0.14f, 0.9f));
            var fill = Rect("Ready", b, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            icons[i] = Img(fill, i == 3 ? Gold : Cyan);
            icons[i].type = Image.Type.Filled; icons[i].fillMethod = Image.FillMethod.Radial360; icons[i].raycastTarget = false;
            Label(b, keys[i], 44);
            cdTexts[i] = Label(b, "", 26, new Vector2(0, -42));
            var ab = b.gameObject.AddComponent<AbilityButton>();
            ab.slot = i;
            ab.maxAimRange = i == 3 ? 12f : 9f;
        }
        hm.qIcon = icons[0]; hm.wIcon = icons[1]; hm.eIcon = icons[2]; hm.rIcon = icons[3];
        hm.qCDText = cdTexts[0]; hm.wCDText = cdTexts[1]; hm.eCDText = cdTexts[2]; hm.rCDText = cdTexts[3];

        // Bars (top-left)
        hm.hpBar = Bar(hud, "HP", new Vector2(40, -40), Acid, out hm.hpText);
        hm.mpBar = Bar(hud, "MP", new Vector2(40, -90), Cyan, out hm.mpText);
        hm.corruptionBar     = Bar(hud, "CORRUPTION", new Vector2(40, -140), Purple, out hm.corruptionStageText);
        hm.corruptionDebtBar = Bar(hud, "DEBT", new Vector2(40, -190), Orange, out _);
        hm.neonText = Label(Rect("Neon", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(200, -250), new Vector2(320, 50)), "NEON 0", 36);
        hm.neonText.color = Gold;

        // Top center: clock + team; top-right: kill feed; center: toast
        hm.gameTimerText = Label(Rect("Clock", hud, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -45), new Vector2(240, 60)), "00:00", 44);
        hm.teamNameText  = Label(Rect("Team", hud, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -95), new Vector2(500, 40)), "", 26);
        hm.killFeedText  = Label(Rect("KillFeed", hud, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-260, -110), new Vector2(480, 200)), "", 24);
        hm.killFeedText.alignment = TextAlignmentOptions.TopLeft;
        hm.toastText     = Label(Rect("Toast", hud, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 160), new Vector2(900, 80)), "", 52);
        hm.toastText.gameObject.SetActive(false);
        var brk = Rect("BreakIndicator", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(380, -190), new Vector2(120, 40));
        hm.breakIndicator = Img(brk, Pink); Label(brk, "BREAK", 24);
        brk.gameObject.SetActive(false);

        // Respawn panel
        var resp = Rect("RespawnPanel", hud, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Img(resp, new Color(0, 0, 0, 0.55f)).raycastTarget = false;
        hm.respawnPanel = resp.gameObject;
        hm.respawnTimerText = Label(resp, "RESPAWNING", 60);
        resp.gameObject.SetActive(false);

        // ── Front end: animated title → main menu → game type → hero select ──
        // Built at runtime by FrontEnd from Resources/FrontEnd (key art + lobby music).
        var launch = Rect("FrontEnd", ui, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Img(launch, Base);
        var fe = launch.gameObject.AddComponent<FrontEnd>();
        fe.hudRoot = hud.gameObject;
        ConfigureFrontEndAudio();
        ConfigurePortraits();
        ConfigureKit();
    }

    static RectTransform Rect(string name, RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static Image Img(RectTransform rt, Color c) { var i = rt.gameObject.AddComponent<Image>(); i.color = c; return i; }

    static TMP_Text Label(RectTransform parent, string text, float size, Vector2? offset = null)
    {
        var rt = Rect("Label", parent, Vector2.zero, Vector2.one, offset ?? Vector2.zero, Vector2.zero);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false;
        return t;
    }

    static Image Bar(RectTransform parent, string name, Vector2 pos, Color c, out TMP_Text label)
    {
        var bg = Rect(name + " Bar", parent, new Vector2(0, 1), new Vector2(0, 1), pos + new Vector2(230, 0), new Vector2(460, 38));
        Img(bg, new Color(1, 1, 1, 0.08f));
        var fill = Rect("Fill", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var img = Img(fill, c); img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal; img.raycastTarget = false;
        label = Label(bg, name, 22);
        return img;
    }

    static Button Btn(RectTransform parent, string text, Vector2 pos, Vector2 size)
    {
        var rt = Rect(text, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(rt, new Color(Cyan.r * 0.25f, Cyan.g * 0.25f, Cyan.b * 0.3f, 1f));
        var b = rt.gameObject.AddComponent<Button>();
        Label(rt, text, size.y * 0.42f);
        return b;
    }

    static TMP_InputField Input(RectTransform parent, Vector2 pos, Vector2 size)
    {
        var rt = Rect("Host IP", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(rt, new Color(1, 1, 1, 0.1f));
        var textRt = Rect("Text", rt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30, 0));
        var text = textRt.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = 40; text.alignment = TextAlignmentOptions.Center; text.color = Color.white;
        var field = rt.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = rt; field.textComponent = text; field.text = "127.0.0.1";
        return field;
    }

    /// <summary>Heroes left out of this build (code kept, not selectable, no bots). Remove a name to bring them back.</summary>
    static readonly HashSet<string> HiddenHeroes = new HashSet<string> { "Static" };

    /// <summary>true = heroes without a 3D model yet are left out of the build (their code stays).</summary>
    const bool OnlyHeroesWithModels = true;

    /// <summary>App icon: the square art everywhere, plus Android adaptive/round layers.</summary>
    static void ConfigureIcons()
    {
        const string dir = "Assets/NeonStrike/Art/Icon";
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/icon.png");
        if (icon == null) return;
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
#if UNITY_ANDROID
        var bg = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/icon_adaptive_bg.png");
        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/icon_adaptive_fg.png");
        var android = BuildTargetGroup.Android;
        void Fill(UnityEditor.PlatformIconKind kind, params Texture2D[] layers)
        {
            var icons = PlayerSettings.GetPlatformIcons(android, kind);
            foreach (var pi in icons) pi.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(android, kind, icons);
        }
        var round = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/icon_round.png");
        if (bg != null && fg != null) Fill(UnityEditor.Android.AndroidPlatformIconKind.Adaptive, bg, fg);
        Fill(UnityEditor.Android.AndroidPlatformIconKind.Round, round != null ? round : icon);
        Fill(UnityEditor.Android.AndroidPlatformIconKind.Legacy, icon);
#endif
    }

    /// <summary>Hero select portraits (Resources/Portraits): keep their real size (no power-of-two squash),
    /// smooth when shrunk onto the cards, and high-quality compression so they stay sharp.</summary>
    static void ConfigurePortraits()
    {
        // Portraits and Dr. Rot's tutorial busts: keep their real size (no power-of-two squash), keep alpha
        var folders = new List<string> { "Assets/NeonStrike/Resources/Portraits" };
        if (AssetDatabase.IsValidFolder("Assets/NeonStrike/Resources/Tutorial")) folders.Add("Assets/NeonStrike/Resources/Tutorial");
        foreach (var extra in new[] { "Store", "Avatars" })   // skin card art, profile icons sold in the store
            if (AssetDatabase.IsValidFolder("Assets/NeonStrike/Resources/" + extra)) folders.Add("Assets/NeonStrike/Resources/" + extra);
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", folders.ToArray()))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            if (ti.npotScale == TextureImporterNPOTScale.None && ti.mipmapEnabled && ti.filterMode == FilterMode.Trilinear &&
                ti.textureCompression == TextureImporterCompression.CompressedHQ && ti.maxTextureSize == 1024) continue;
            ti.textureType        = TextureImporterType.Default;
            ti.npotScale          = TextureImporterNPOTScale.None;
            ti.mipmapEnabled      = true;
            ti.filterMode         = FilterMode.Trilinear;
            ti.anisoLevel         = 2;
            ti.wrapMode           = TextureWrapMode.Clamp;
            ti.maxTextureSize     = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
    }

    /// <summary>Kayla's UI kit (Resources/UI/Kit): sprites, full size, no mipmaps or compression (smooth glows),
    /// with 9-slice borders on the pieces that stretch (the slanted button's ends, the ribbon's fades).</summary>
    static void ConfigureKit()
    {
        const string dir = "Assets/NeonStrike/Resources/UI/Kit";
        if (!AssetDatabase.IsValidFolder(dir)) return;
        var borders = new Dictionary<string, Vector4>
        {
            { "Slant",  new Vector4(110, 0, 95, 0) },      // left, bottom, right, top
            { "Ribbon", new Vector4(150, 0, 150, 0) },
        };
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            Vector4 border = borders.TryGetValue(name, out var b) ? b : Vector4.zero;
            if (ti.textureType == TextureImporterType.Sprite && ti.spriteBorder == border && !ti.mipmapEnabled &&
                ti.textureCompression == TextureImporterCompression.Uncompressed) continue;
            ti.textureType         = TextureImporterType.Sprite;
            ti.spriteImportMode    = SpriteImportMode.Single;
            ti.spriteBorder        = border;
            ti.spritePixelsPerUnit = 100;
            ti.npotScale           = TextureImporterNPOTScale.None;
            ti.mipmapEnabled       = false;
            ti.alphaIsTransparency = true;
            ti.filterMode          = FilterMode.Bilinear;
            ti.wrapMode            = TextureWrapMode.Clamp;
            ti.maxTextureSize      = 1024;
            ti.textureCompression  = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
    }

    /// <summary>Stream the lobby song instead of decompressing all of it into memory.</summary>
    static void ConfigureFrontEndAudio()
    {
        const string path = "Assets/NeonStrike/Resources/FrontEnd/lobby_theme.ogg";
        if (AssetImporter.GetAtPath(path) is AudioImporter ai)
        {
            var settings = ai.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            ai.defaultSampleSettings = settings;
            ai.SaveAndReimport();
        }
        // The animated title's textures: true size (no power-of-two stretch), mipmaps for its soft glows, masks uncompressed
        foreach (var f in new[] { "title_full.jpg", "title_side.jpg", "title_mask.png", "title_noise.png", "logo.png" })
            if (AssetImporter.GetAtPath("Assets/NeonStrike/Resources/FrontEnd/" + f) is TextureImporter ti)
            {
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 4096;
                ti.wrapMode = f == "title_noise.png" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.alphaIsTransparency = f == "logo.png";
                ti.textureCompression = f == "title_side.jpg" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ANDROID / GOOGLE PLAY SETTINGS
    // ─────────────────────────────────────────────────────────────────────────

    static void ConfigurePlayerSettings()
    {
        PlayerSettings.companyName = "FloatSkyward";
        PlayerSettings.productName = "We Who Remain";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.floatskyward.wewhoremain");   // locked forever by Play after the first upload
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToLandscapeLeft  = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);   // required for ARM64 / Play
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;   // Android 16: what Play requires of new apps since Aug 31, 2026 (Unity offers to install it)
        EditorUserBuildSettings.buildAppBundle = true;                                             // .aab for Play Console
        EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;                // symbols zip = crash deobfuscation
        if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1") PlayerSettings.bundleVersion = "0.1.0";
    }

    static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }
}
#endif
