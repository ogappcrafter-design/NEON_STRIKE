#if UNITY_EDITOR
// ─────────────────────────────────────────────────────────────────────────────
//  RiggedHero — heroes that come with their own skeleton and animations.
//
//  Kayla's rigged exports (GLB with a skin + clips, e.g. Nana's 12 animations) are converted offline
//  (bin_convert_rigged.py → bin_rig_bundle.py) into  Models/Heroes/<Hero>/<Hero>.rig.bytes : bones, the
//  skinned mesh and every clip, already in Unity's left-handed space and resampled at 30 fps. This builds the
//  bone hierarchy, the SkinnedMeshRenderer and legacy AnimationClips from it, and hands them to
//  HeroClipAnimator, which plays them from what the hero is doing. rig.json next to it says which clip is which.
//  No glTF/FBX importer involved, so nothing in the import chain can mangle the skin or the clips.
//  Heroes without a .rig.bytes keep the AutoRigger + ProceduralRigAnimator path.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class RiggedHero
{
    public static string BundlePath(string heroName) => $"{AutoRigger.ModelRoot}/{heroName}/{heroName}.rig.bytes";

    public static bool Exists(string heroName) => File.Exists(BundlePath(heroName));

    class Curve { public int bone, prop; public float[] t, v; }
    class Clip { public string name; public float length; public List<Curve> curves = new List<Curve>(); }

    /// <summary>Builds the rigged model under <paramref name="hero"/>. False (and nothing changed) when the hero
    /// has no bundle or it can't be read.</summary>
    public static bool TryAttach(GameObject hero, Material fallback)
    {
        string path = BundlePath(hero.name);
        if (!File.Exists(path)) return false;
        string dir = $"{AutoRigger.ModelRoot}/{hero.name}";
        string genDir = $"{dir}/_Generated";

        string[] names; int[] parents; Vector3[] lp, ls; Quaternion[] lr;
        Vector3[] verts, normals; Vector2[] uvs; BoneWeight[] weights; int[] tris; Matrix4x4[] bind; List<Clip> clips;
        try
        {
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "NSRG" || r.ReadInt32() != 1) throw new IOException("not a v1 rig bundle");
                int nb = r.ReadInt32();
                names = new string[nb]; parents = new int[nb]; lp = new Vector3[nb]; lr = new Quaternion[nb]; ls = new Vector3[nb];
                for (int i = 0; i < nb; i++)
                {
                    names[i] = Str(r); parents[i] = r.ReadInt32();
                    lp[i] = V3(r); lr[i] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); ls[i] = V3(r);
                }
                int nv = r.ReadInt32();
                verts = new Vector3[nv]; normals = new Vector3[nv]; uvs = new Vector2[nv]; weights = new BoneWeight[nv];
                for (int i = 0; i < nv; i++) verts[i] = V3(r);
                for (int i = 0; i < nv; i++) normals[i] = V3(r);
                for (int i = 0; i < nv; i++) uvs[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                var jo = new int[nv * 4]; var jw = new float[nv * 4];
                for (int i = 0; i < nv * 4; i++) jo[i] = r.ReadInt32();
                for (int i = 0; i < nv * 4; i++) jw[i] = r.ReadSingle();
                for (int i = 0; i < nv; i++) weights[i] = Weight(jo, jw, i);
                int ni = r.ReadInt32();
                tris = new int[ni];
                for (int i = 0; i < ni; i++) tris[i] = r.ReadInt32();
                int nj = r.ReadInt32();
                bind = new Matrix4x4[nj];
                for (int j = 0; j < nj; j++)
                {
                    var m = new Matrix4x4();
                    for (int row = 0; row < 4; row++) for (int col = 0; col < 4; col++) m[row, col] = r.ReadSingle();
                    bind[j] = m;
                }
                int nc = r.ReadInt32();
                clips = new List<Clip>();
                for (int c = 0; c < nc; c++)
                {
                    var clip = new Clip { name = Str(r), length = r.ReadSingle() };
                    int ncv = r.ReadInt32();
                    for (int k = 0; k < ncv; k++)
                    {
                        var cv = new Curve { bone = r.ReadInt32(), prop = r.ReadInt32() };
                        int nk = r.ReadInt32(), comps = cv.prop == 1 ? 4 : 3;
                        cv.t = new float[nk]; cv.v = new float[nk * comps];
                        for (int i = 0; i < nk; i++) cv.t[i] = r.ReadSingle();
                        for (int i = 0; i < nk * comps; i++) cv.v[i] = r.ReadSingle();
                        clip.curves.Add(cv);
                    }
                    clips.Add(clip);
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[RiggedHero] {hero.name}: can't read {path}: {e.Message}. Falling back to the auto-rig.");
            return false;
        }
        var hints = ReadHints(dir);

        // ── Bones (same names as Kayla's rig; the clips address them by path) ──
        var modelRoot = new GameObject("Model").transform;
        modelRoot.SetParent(hero.transform, false);
        var bones = new Transform[names.Length];
        for (int i = 0; i < names.Length; i++) bones[i] = new GameObject(names[i]).transform;
        for (int i = 0; i < names.Length; i++)
        {
            bones[i].SetParent(parents[i] < 0 ? modelRoot : bones[parents[i]], false);
            bones[i].localPosition = lp[i]; bones[i].localRotation = lr[i]; bones[i].localScale = ls[i];
        }

        // ── Skinned mesh ──
        var mesh = new Mesh { name = hero.name + "_Rig" };
        if (verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = verts; mesh.normals = normals; mesh.uv = uvs; mesh.triangles = tris;
        mesh.boneWeights = weights; mesh.bindposes = bind;
        mesh.RecalculateBounds();
        AutoRiggerFolders(genDir);
        Save(mesh, $"{genDir}/{hero.name}_Rig.asset");

        var skinGo = new GameObject("Skin");
        skinGo.transform.SetParent(modelRoot, false);
        var smr = skinGo.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = bones.Take(bind.Length).ToArray();
        smr.rootBone = bones[0];
        smr.quality = SkinQuality.Bone4;
        smr.updateWhenOffscreen = false;
        Bounds mb = mesh.bounds;
        smr.localBounds = new Bounds(mb.center, mb.size * 1.8f);   // room for jabs, spins and the knock-back fall
        smr.sharedMaterial = SkinMaterial(hero.name, dir, genDir, fallback);

        // ── Size: rig.json height (metres), feet on the controller's floor ──
        float height = hints != null && hints.height > 0f ? hints.height : 1.8f;
        float fit = height / Mathf.Max(0.01f, mb.size.y);
        modelRoot.localScale = Vector3.one * fit;
        modelRoot.localPosition = new Vector3(0f, -1f - mb.min.y * fit, 0f);   // controller: 2 m tall, centred on the hero

        // ── Clips ──
        var anim = modelRoot.gameObject.AddComponent<Animation>();
        anim.playAutomatically = false;
        anim.cullingType = AnimationCullingType.AlwaysAnimate;
        var paths = new string[names.Length];
        for (int i = 0; i < names.Length; i++) paths[i] = parents[i] < 0 ? names[i] : paths[parents[i]] + "/" + names[i];
        string[] loops = { hints?.idle, hints?.move };
        foreach (var c in clips)
        {
            var ac = new AnimationClip { name = c.name, legacy = true, frameRate = 30f };
            ac.wrapMode = loops.Contains(c.name) ? WrapMode.Loop : WrapMode.Once;
            foreach (var cv in c.curves)
            {
                string p = paths[cv.bone];
                string[] props = cv.prop == 0 ? new[] { "localPosition.x", "localPosition.y", "localPosition.z" }
                               : cv.prop == 1 ? new[] { "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w" }
                               : new[] { "localScale.x", "localScale.y", "localScale.z" };
                for (int comp = 0; comp < props.Length; comp++)
                    ac.SetCurve(p, typeof(Transform), props[comp], Linear(cv.t, cv.v, comp, props.Length));
            }
            ac.EnsureQuaternionContinuity();
            // The asset's file name becomes the clip's name, and the Animation component looks clips up by that
            // name after the prefab reloads, so the file is named exactly like the clip (rig.json uses these names)
            Save(ac, $"{genDir}/{c.name}.anim");
            anim.AddClip(ac, ac.name);
        }

        // ── Hand over to the clip player; the capsule and its facing arrow go ──
        var player = hero.AddComponent<HeroClipAnimator>();
        player.anim = anim;
        player.model = modelRoot;
        if (hints != null)
        {
            player.idle = hints.idle; player.move = hints.move; player.spawn = hints.spawn; player.death = hints.death; player.hit = hints.hit;
            player.attacks = hints.attacks; player.casts = hints.casts;
            if (hints.castSeconds != null && hints.castSeconds.Length > 0) player.castSeconds = hints.castSeconds;
        }
        var first = anim.GetClip(player.idle ?? "") ?? clips.Select(c => anim.GetClip(c.name)).FirstOrDefault();
        if (first != null) { anim.clip = first; first.SampleAnimation(modelRoot.gameObject, 0f); }

        var capsuleRenderer = hero.GetComponent<MeshRenderer>();
        if (capsuleRenderer != null) capsuleRenderer.enabled = false;
        var facing = hero.transform.Find("Facing");
        if (facing != null) Object.DestroyImmediate(facing.gameObject);
        Debug.Log($"[RiggedHero] {hero.name}: {verts.Length} verts, {tris.Length / 3} tris, {names.Length} bones, {clips.Count} clips, {height:0.00} m");
        return true;
    }

    static string Str(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
    static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    /// <summary>The 4 influences, heaviest first, summing to 1.</summary>
    static BoneWeight Weight(int[] jo, float[] jw, int v)
    {
        var pairs = Enumerable.Range(0, 4).Select(i => (j: jo[v * 4 + i], w: jw[v * 4 + i])).OrderByDescending(p => p.w).ToArray();
        float sum = pairs.Sum(p => p.w);
        if (sum <= 1e-6f) { pairs[0] = (pairs[0].j, 1f); sum = 1f; }
        return new BoneWeight
        {
            boneIndex0 = pairs[0].j, weight0 = pairs[0].w / sum, boneIndex1 = pairs[1].j, weight1 = pairs[1].w / sum,
            boneIndex2 = pairs[2].j, weight2 = pairs[2].w / sum, boneIndex3 = pairs[3].j, weight3 = pairs[3].w / sum,
        };
    }

    /// <summary>One component of a sampled track as a curve with straight lines between keys.</summary>
    static AnimationCurve Linear(float[] t, float[] v, int comp, int comps)
    {
        int n = t.Length;
        var keys = new Keyframe[n];
        for (int i = 0; i < n; i++) keys[i] = new Keyframe(t[i], v[i * comps + comp]);
        for (int i = 0; i < n; i++)
        {
            float inT = i > 0 ? (keys[i].value - keys[i - 1].value) / Mathf.Max(1e-5f, keys[i].time - keys[i - 1].time) : 0f;
            float outT = i < n - 1 ? (keys[i + 1].value - keys[i].value) / Mathf.Max(1e-5f, keys[i + 1].time - keys[i].time) : 0f;
            keys[i].inTangent = i > 0 ? inT : outT;
            keys[i].outTangent = i < n - 1 ? outT : inT;
        }
        return new AnimationCurve(keys);
    }

    static Material SkinMaterial(string heroName, string dir, string genDir, Material fallback)
    {
        Texture2D tex = null;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string tp = AssetDatabase.GUIDToAssetPath(guid);
            if (tp.Contains("/_Generated/") || tp.ToLowerInvariant().Contains("emit")) continue;
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            if (tex != null) break;
        }
        if (tex == null) return fallback;
        var mat = new Material(Shader.Find("Standard")) { name = heroName + "_Skin", mainTexture = tex };
        mat.SetFloat("_Glossiness", 0.15f);   // matte skin and cloth, like the auto-rigged heroes
        mat.SetFloat("_Metallic", 0f);
        Save(mat, $"{genDir}/{heroName}_Skin.mat");
        return mat;
    }

    static AutoRigger.RigHints ReadHints(string dir)
    {
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/rig.json");
        return json != null ? JsonUtility.FromJson<AutoRigger.RigHints>(json.text) : null;
    }

    static void AutoRiggerFolders(string genDir)
    {
        if (AssetDatabase.IsValidFolder(genDir)) return;
        int slash = genDir.LastIndexOf('/');
        AssetDatabase.CreateFolder(genDir.Substring(0, slash), genDir.Substring(slash + 1));
    }

    static void Save(Object asset, string path)
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
    }
}
#endif
