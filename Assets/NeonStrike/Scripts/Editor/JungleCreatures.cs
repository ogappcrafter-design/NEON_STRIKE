#if UNITY_EDITOR
// ─────────────────────────────────────────────────────────────────────────────
//  JungleCreatures — puts Kayla's rigged, animated creature models into the
//  jungle camps. Sets up the FBX importers (Generic rig, one clip per file,
//  looping from the pack's *_clips.json), builds Standard materials from the
//  textures (alpha = smoothness), sizes and faces each creature, and wires a
//  CreatureAnimator with Idle / Attack / Hit / Death / Spawn / Roar.
//  Models: CC0 "Creatures" pack (Models/Creatures/LICENSE-CC0.txt), plus Kayla's Emerald Blade
//  Spinosaurus and SHOGUN (Dec 20; clips authored in Blender, see tools/creatures/).
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class JungleCreatures
{
    const string Root = "Assets/NeonStrike/Models/Creatures";

    class Def
    {
        public string attack, spawn, roar, tex, normal, emit;
        public string walk, grab;          // heavy bosses only
        public float size;                 // longest side in metres
        public float height;               // > 0: size by height instead (upright creatures holding long weapons)
        public float emitStrength = 1.5f;
        public bool palette;               // flat-colour palette texture: point filter, no mipmaps, no compression
        public float flinchGap;            // > 0: seconds between flinches
        public float attackSeconds;        // > 0: attack clips play at their own speed up to this long (default 0.85 s)
        public string[] hide = new string[0];
    }

    static readonly Dictionary<string, Def> Defs = new Dictionary<string, Def>
    {
        // Maintenance Level boss (Dec 20, replaces the Iron Rhino): Kayla's Emerald Blade Spinosaurus
        { "Spino",      new Def { attack = "Bite",   spawn = "Wake",  roar = "Roar",   tex = "T_Spino",       normal = "T_Spino_Normal",
                                  emit = "T_Spino_Emit", emitStrength = 1.8f, size = 5.4f } },
        { "Rat",        new Def { attack = "Bite",   spawn = "GetUp", roar = "Threat", tex = "T_Rat_Plague",  size = 1.9f } },
        // Maintenance Level defense camp (Dec 20, replaces the Scrap Spider): Kayla's SHOGUN, katana in hand
        { "Shogun",     new Def { attack = "Slash",  spawn = "Wake",  roar = "Taunt",  tex = "T_Shogun",      emit = "T_Shogun_Emit",
                                  emitStrength = 2.2f, height = 2.5f, palette = true } },
        { "Warg",       new Def { attack = "Bite",   spawn = "GetUp", roar = "Howl",   tex = "T_Warg_Black",  normal = "T_Warg_Normal", size = 3.0f,
                                  hide = new[] { "WargTack", "WargMask" } } },
        { "ZombieWolf", new Def { attack = "Bite",   spawn = "GetUp", roar = "Howl",   tex = "T_ZombieWolf",  size = 2.1f } },
        { "Bear",       new Def { attack = "Swipe",  spawn = "Wake",  roar = "Roar",   tex = "T_Bear",        size = 2.8f } },
        // Mid-game boss (Dec 21): Kayla's RUBBLE, armored cyber-rat. The spin hits everyone around him
        { "Rubble",     new Def { attack = "Spin",   spawn = "Leap",  roar = "Guard",  tex = "T_Rubble",      emit = "T_Rubble_Emit",
                                  emitStrength = 1.6f, height = 3.4f, attackSeconds = 1.4f } },
        // Late boss (Dec 23): Kayla's GROAN, a walking heap of scrap. Slams the ground and grabs people with his claw
        { "Groan",      new Def { attack = "Slam",   spawn = "Wake",  roar = "Groan",  walk = "Walk", grab = "Grab", tex = "T_Groan",
                                  normal = "T_Groan_Normal", emit = "T_Groan_Emit", emitStrength = 2.2f, height = 4.8f,
                                  attackSeconds = 2f, flinchGap = 3f } },
    };

    [System.Serializable] class ClipInfo { public string name; public bool loop; }
    [System.Serializable] class ClipList { public ClipInfo[] clips; }

    /// <summary>Adds the creature under the camp. Returns false if its files aren't in the project.</summary>
    public static bool Attach(GameObject camp, string creature)
    {
        if (!Defs.TryGetValue(creature, out var d)) return false;
        string dir = $"{Root}/{creature}";
        string main = $"{dir}/{creature}.fbx";
        if (!File.Exists(main)) { Debug.LogWarning($"[WE WHO REMAIN] Creature missing: {main}"); return false; }

        try
        {
            // ── Import settings ──────────────────────────────────────────────
            if (AssetImporter.GetAtPath(main) is ModelImporter mi)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importCameras = false; mi.importLights = false;
                mi.isReadable = true;                                    // ModelMeasure poses the vertices to size it
                mi.SaveAndReimport();
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(main).OfType<Avatar>().FirstOrDefault();

            var loops = new Dictionary<string, bool>();
            string json = $"{dir}/{creature.ToLowerInvariant()}_clips.json";
            if (File.Exists(json))
            {
                var list = JsonUtility.FromJson<ClipList>(File.ReadAllText(json));
                if (list?.clips != null) foreach (var c in list.clips) if (c?.name != null) loops[c.name] = c.loop;
            }

            // Every bone path in the model, so clip curves can be matched to it (see WithoutRigCurves)
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(main);
            var modelPaths = new HashSet<string>();
            if (modelAsset != null)
                foreach (var t in modelAsset.GetComponentsInChildren<Transform>(true))
                    modelPaths.Add(AnimationUtility.CalculateTransformPath(t, modelAsset.transform));

            string[] names = { "Idle", d.attack, "Hit", "Death", d.spawn, d.roar, d.walk, d.grab };   // CreatureAnimator.Clip order
            var clips = new AnimationClip[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                if (string.IsNullOrEmpty(names[i])) continue;
                string path = $"{dir}/{creature}@{names[i]}.fbx";
                if (!File.Exists(path)) continue;
                if (AssetImporter.GetAtPath(path) is ModelImporter ci)
                {
                    ci.animationType = ModelImporterAnimationType.Generic;
                    if (avatar != null) { ci.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; ci.sourceAvatar = avatar; }
                    ci.importAnimation = true;
                    ci.materialImportMode = ModelImporterMaterialImportMode.None;
                    ci.importCameras = false; ci.importLights = false;
                    bool loop = loops.TryGetValue(names[i], out var l) ? l : names[i] == "Idle";
                    var ca = ci.defaultClipAnimations;
                    // Root transform: rotation, height and position all baked into the pose, based on the
                    // original. Without the rotation bake, Unity pulls the armature's axis turn out of the pose as
                    // "root motion" (which nothing applies), and the skeleton plays tipped 90° onto its tail.
                    foreach (var c in ca)
                    {
                        c.name = names[i]; c.loopTime = loop; c.loopPose = loop;
                        c.lockRootRotation = true;   c.keepOriginalOrientation = true;
                        c.lockRootHeightY = true;    c.keepOriginalPositionY = true;
                        c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                    }
                    ci.clipAnimations = ca;
                    ci.SaveAndReimport();
                }
                clips[i] = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clips[i] != null) clips[i] = WithoutRigCurves(clips[i], dir, creature, modelPaths);
            }

            // ── Material ─────────────────────────────────────────────────────
            var mat = BuildMaterial(dir, creature, d);

            // ── Instance ─────────────────────────────────────────────────────
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(main);
            if (prefab == null) return false;
            var pivot = new GameObject(creature + " Pivot").transform;
            pivot.SetParent(camp.transform, false);
            var model = (GameObject)Object.Instantiate(prefab, pivot, false);
            model.name = creature;

            foreach (var hideName in d.hide)
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name == hideName) t.gameObject.SetActive(false);

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = false; smr.quality = SkinQuality.Bone2; }
            }

            // Size: longest horizontal side = d.size metres (or height = d.height for upright creatures)
            var b = Bounds(model);
            float longest = Mathf.Max(b.size.x, b.size.z);
            if (d.height > 0f && b.size.y > 0.01f) model.transform.localScale = Vector3.one * (d.height / b.size.y);
            else if (longest > 0.01f) model.transform.localScale = Vector3.one * (d.size / longest);
            b = Bounds(model);
            Debug.Log($"[WE WHO REMAIN] Jungle: {creature} sized {b.size.x:0.0} x {b.size.y:0.0} x {b.size.z:0.0} m");
            // Feet on the floor (the camp object sits 1 m up)
            model.transform.position += Vector3.up * (camp.transform.position.y - 1f - b.min.y);

            // Face +Z: if the head is behind the root, turn the model around
            var head = model.GetComponentsInChildren<Transform>(true)
                            .FirstOrDefault(t => t.name.ToLowerInvariant().Contains("head"));
            if (head != null && model.transform.InverseTransformPoint(head.position).z < -0.05f)
                model.transform.localRotation = Quaternion.Euler(0, 180, 0);

            // Look toward the middle of the map
            Vector3 toCenter = -camp.transform.position; toCenter.y = 0f;
            if (toCenter.sqrMagnitude > 0.1f) pivot.rotation = Quaternion.LookRotation(toCenter.normalized);

            // Animation: legacy clips on an Animation component (no Animator / avatar; see CreatureAnimator)
            var animator = model.GetComponent<Animator>();
            if (animator != null) Object.DestroyImmediate(animator);
            var legacy = model.GetComponent<Animation>();
            if (legacy == null) legacy = model.AddComponent<Animation>();   // not ??: Unity's missing-component "null" isn't C# null
            legacy.playAutomatically = false;
            legacy.cullingType = AnimationCullingType.AlwaysAnimate;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) legacy.AddClip(clips[i], ((CreatureAnimator.Clip)i).ToString());
            if (clips[0] != null) legacy.clip = clips[0];
            var ca2 = model.AddComponent<CreatureAnimator>();
            ca2.clips = clips;
            if (d.flinchGap > 0f) ca2.flinchGap = d.flinchGap;
            if (d.attackSeconds > 0f) ca2.maxAttackSeconds = d.attackSeconds;

            Debug.Log($"[WE WHO REMAIN] Jungle: {creature} placed in {camp.name} (clips {clips.Count(c => c != null)}/{names.Count(n => !string.IsNullOrEmpty(n))})");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[WE WHO REMAIN] Jungle creature {creature} failed: {e}");
            return false;
        }
    }

    /// <summary>
    /// These Blender exports keep the axis turn on the armature node ("SpiderRig", "RhinoRig"…) and on its Root and
    /// Motion bones, and every clip carries those as constant keys. When a clip played, the whole skeleton tipped 90°
    /// onto its tail, nose up (Kayla's spider and rhino, Dec 19). Those keys never change, so this copies each clip
    /// without them (the armature keeps its imported rest pose and every real bone still animates), with the root
    /// transform baked into the pose so none of that turn can leak out as root motion either.
    /// </summary>
    static AnimationClip WithoutRigCurves(AnimationClip src, string dir, string creature, HashSet<string> modelPaths)
    {
        // The clip files hold only the skeleton, so Unity imports them with the armature node ("SpiderRig") as
        // their root: curve paths read "Root/Body/..." and the armature's own -90° turn sits on path "". In the
        // model the same bones are "SpiderRig/Root/Body/...". Played as-is, nothing matched except that root turn,
        // which landed on the whole creature: tipped 90° onto its tail, nose up, and no real animation (Kayla,
        // Dec 19). So every path is re-rooted under whichever top-level node makes the most of them match.
        var srcPaths = AnimationUtility.GetCurveBindings(src).Select(b => b.path).Distinct().ToList();
        string prefix = "";
        int best = srcPaths.Count(p => modelPaths.Contains(p));
        foreach (var top in modelPaths.Where(p => p.Length > 0 && !p.Contains("/")))
        {
            int hits = srcPaths.Count(p => modelPaths.Contains(p.Length == 0 ? top : top + "/" + p));
            if (hits > best) { best = hits; prefix = top; }
        }
        string Map(string p) => prefix.Length == 0 ? p : p.Length == 0 ? prefix : prefix + "/" + p;
        int unmatched = srcPaths.Count(p => !modelPaths.Contains(Map(p)));

        var settings = AnimationUtility.GetAnimationClipSettings(src);
        // Legacy, for CreatureAnimator's Animation player (see there). Loop flag comes from the pack's clips.json.
        var copy = new AnimationClip { name = src.name, frameRate = src.frameRate, legacy = true,
                                       wrapMode = settings.loopTime ? WrapMode.Loop : WrapMode.ClampForever };
        settings.loopBlendOrientation = true; settings.keepOriginalOrientation = true;   // see the import settings above
        settings.loopBlendPositionY = true;   settings.keepOriginalPositionY = true;
        settings.loopBlendPositionXZ = true;  settings.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(copy, settings);
        int kept = 0, dropped = 0;
        foreach (var b0 in AnimationUtility.GetCurveBindings(src))
        {
            var curve = AnimationUtility.GetEditorCurve(src, b0);
            if (curve == null) continue;
            var b = b0; b.path = Map(b0.path);
            string leaf = b.path.Contains("/") ? b.path.Substring(b.path.LastIndexOf('/') + 1) : b.path;
            bool structural = b.type == typeof(Transform) &&
                              (!b.path.Contains("/") || leaf == "Root" || leaf == "Motion" || leaf.EndsWith("Rig"));
            if (structural && IsConstant(curve)) { dropped++; continue; }
            AnimationUtility.SetEditorCurve(copy, b, curve);
            kept++;
        }
        foreach (var b0 in AnimationUtility.GetObjectReferenceCurveBindings(src))
        {
            var b = b0; b.path = Map(b0.path);
            AnimationUtility.SetObjectReferenceCurve(copy, b, AnimationUtility.GetObjectReferenceCurve(src, b0));
        }
        copy.EnsureQuaternionContinuity();
        string gen = $"{dir}/_Generated";
        if (!AssetDatabase.IsValidFolder(gen)) AssetDatabase.CreateFolder(dir, "_Generated");
        string path = $"{gen}/{creature}@{src.name}.anim";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(copy, path);
        var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(path) ?? copy;
        Debug.Log($"[WE WHO REMAIN] Jungle: {creature} {src.name}: kept {kept} curves, dropped {dropped} constant armature curves, " +
                  $"re-rooted under '{prefix}', {srcPaths.Count - unmatched}/{srcPaths.Count} bone paths match the model");
        return saved;
    }

    static bool IsConstant(AnimationCurve c)
    {
        if (c.length <= 1) return true;
        float v = c.keys[0].value;
        foreach (var k in c.keys) if (Mathf.Abs(k.value - v) > 1e-4f) return false;
        return true;
    }

    static Material BuildMaterial(string dir, string creature, Def d)
    {
        string path = $"{dir}/M_{creature}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Standard")) { name = "M_" + creature }; AssetDatabase.CreateAsset(mat, path); }
        mat.shader = Shader.Find("Standard");
        mat.enableInstancing = true;

        if (d.palette)
            foreach (var name in new[] { d.tex, d.emit })
                if (!string.IsNullOrEmpty(name) && AssetImporter.GetAtPath($"{dir}/{name}.png") is TextureImporter pi &&
                    (pi.filterMode != FilterMode.Point || pi.mipmapEnabled || pi.textureCompression != TextureImporterCompression.Uncompressed))
                {
                    pi.filterMode = FilterMode.Point; pi.mipmapEnabled = false;
                    pi.textureCompression = TextureImporterCompression.Uncompressed;
                    pi.SaveAndReimport();
                }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{d.tex}.png");
        if (tex != null)
        {
            mat.SetTexture("_MainTex", tex);
            // Alpha = smoothness
            mat.SetFloat("_SmoothnessTextureChannel", 1f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mat.SetFloat("_GlossMapScale", 0.65f);
        }
        if (!string.IsNullOrEmpty(d.normal))
        {
            string np = $"{dir}/{d.normal}.png";
            if (AssetImporter.GetAtPath(np) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
            if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
        }
        // Glowing parts (Spino's spines, Shogun's blade and visor) light up on the dark map
        var emit = string.IsNullOrEmpty(d.emit) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{d.emit}.png");
        if (emit != null)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", emit);
            mat.SetColor("_EmissionColor", Color.white * d.emitStrength);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else mat.DisableKeyword("_EMISSION");
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Posed skinned size (renderer bounds are empty in batch mode, see ModelMeasure)
    static Bounds Bounds(GameObject go)
    {
        return ModelMeasure.WorldBounds(go, out var b) ? b : new Bounds(go.transform.position, Vector3.one);
    }
}
#endif
