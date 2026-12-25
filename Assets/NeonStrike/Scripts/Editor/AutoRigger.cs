#if UNITY_EDITOR
// ─────────────────────────────────────────────────────────────────────────────
//  AutoRigger — turns a static T-pose character model into an animated one.
//
//  Drop an AI-generated model (OBJ/FBX, T-pose, facing the camera) plus its
//  texture into  Assets/NeonStrike/Models/Heroes/<HeroName>/  and run
//  WE WHO REMAIN ▸ Build Everything. This finds the joints from the body's
//  proportions, builds a 17-bone skeleton, paints skin weights, and swaps the
//  hero's capsule for the skinned model driven by ProceduralRigAnimator.
//  No Mixamo, no Blender. When a properly rigged model arrives later, it can
//  replace this without touching gameplay code.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class AutoRigger
{
    public const string ModelRoot = "Assets/NeonStrike/Models/Heroes";
    const float TargetHeight = 2.0f;   // matches the hero CharacterController (height 2, centered)

    // Bone order is the skinning index order.
    public static readonly string[] BoneNames =
    {
        "Hips", "Spine", "Chest", "Neck", "Head",
        "UpperArm.R", "Forearm.R", "Hand.R", "UpperArm.L", "Forearm.L", "Hand.L",
        "Thigh.R", "Shin.R", "Foot.R", "Thigh.L", "Shin.L", "Foot.L",
    };
    static readonly int[] Parent = { -1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15 };

    /// <summary>Finds a model for this hero, if one has been dropped in.</summary>
    public static bool TryFindModel(string heroName, out Mesh mesh, out Texture2D texture, out RigHints hints)
        => TryFindModelIn($"{ModelRoot}/{heroName}", out mesh, out texture, out hints);

    /// <summary>Same, from any folder (store skins live in Models/Skins/&lt;id&gt;).</summary>
    public static bool TryFindModelIn(string dir, out Mesh mesh, out Texture2D texture, out RigHints hints)
    {
        mesh = null; texture = null; hints = null;
        if (!AssetDatabase.IsValidFolder(dir)) return false;

        foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".asset")) continue;   // our own rigged output
            if (AssetImporter.GetAtPath(path) is ModelImporter mi && !mi.isReadable)
            {
                mi.isReadable = true;            // we need the vertices to rig it
                mi.SaveAndReimport();
            }
            var meshes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToList();
            mesh = meshes.OrderByDescending(m => m.vertexCount).FirstOrDefault();
            if (mesh != null) break;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string tp = AssetDatabase.GUIDToAssetPath(guid);
            if (tp.ToLowerInvariant().Contains("emit")) continue;   // glow map, picked up in Attach
            if (tp.ToLowerInvariant().Contains("_normal")) continue; // bump map, picked up in Attach
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            if (texture != null) break;
        }
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/rig.json");
        if (json != null) hints = JsonUtility.FromJson<RigHints>(json.text);
        return mesh != null;
    }

    /// <summary>Optional per-model hand-placed joints (normalized model space, 2 m tall unless height says otherwise).</summary>
    [System.Serializable]
    public class RigHints
    {
        public bool tPose = true;
        public float limbScale = 1f;     // how far arms/legs swing (robes and heavy armor want less)
        public float height = 0f;        // in-game height in metres; 0 = default
        public string[] names;
        public float[] values;           // x,y,z per name, measured on a 2 m-tall copy of the model
        // Parts that must move as one piece with a single bone (wings, a floating pet, a mechanical arm): boxes of 7
        // numbers, x0,y0,z0, x1,y1,z1 (2 m-tall copy of the model, in the OBJ file's own axes) and a bone index.
        public float[] rigid;
        public bool splitLegs;           // legs touch in the T-pose: each vertex follows only the leg on its own side
        // Rigged heroes (RiggedHero): which of the model's own clips plays when
        public string idle, move, spawn, death, hit;
        public string[] attacks;         // basic attacks take turns
        public string[] casts;           // Q, W, E, R
        public float[] castSeconds;      // how long each cast animation may take on screen (sped up to fit)
    }

    /// <summary>
    /// Builds the rigged model under <paramref name="hero"/> and hides the capsule.
    /// Returns false if the model doesn't look like a T-pose humanoid.
    /// </summary>
    public static bool Attach(GameObject hero, Mesh source, Texture2D texture, Material fallback, string assetDir, RigHints hints = null)
    {
        // ── Normalize: feet on the floor, centered, facing +Z, 2 m tall ──
        var src = source.vertices;
        if (src.Length < 100) return false;
        var bounds = new Bounds(src[0], Vector3.zero);
        foreach (var v in src) bounds.Encapsulate(v);
        float scale = TargetHeight / Mathf.Max(0.01f, bounds.size.y);
        var verts = new Vector3[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            var v = src[i] - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            verts[i] = v * scale;
        }
        // Rigid parts, found before the model may be turned round. Unity mirrors X when it imports an OBJ.
        int[] rigidBone = null;
        if (hints != null && hints.rigid != null && hints.rigid.Length >= 7)
        {
            rigidBone = new int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                rigidBone[i] = -1;
                float x = -verts[i].x, y = verts[i].y, z = verts[i].z;
                for (int k = 0; k + 6 < hints.rigid.Length; k += 7)
                    if (x >= hints.rigid[k] && y >= hints.rigid[k + 1] && z >= hints.rigid[k + 2] &&
                        x <= hints.rigid[k + 3] && y <= hints.rigid[k + 4] && z <= hints.rigid[k + 5])
                    { rigidBone[i] = Mathf.Clamp((int)hints.rigid[k + 6], 0, BoneNames.Length - 1); break; }
            }
        }
        // Toes stick out in front of the shins: if the feet sit behind the lower legs, the model faces backwards.
        float footZ = 0, shinZ = 0; int footN = 0, shinN = 0;
        foreach (var v in verts)
        {
            if (v.y < 0.04f * TargetHeight) { footZ += v.z; footN++; }
            else if (v.y > 0.12f * TargetHeight && v.y < 0.22f * TargetHeight && Mathf.Abs(v.x) < 0.25f * TargetHeight) { shinZ += v.z; shinN++; }
        }
        bool flip = footN > 0 && shinN > 0 && footZ / footN < shinZ / shinN;
        var normals = source.normals;
        if (flip)
        {
            for (int i = 0; i < verts.Length; i++) verts[i] = new Vector3(-verts[i].x, verts[i].y, -verts[i].z);
            if (normals != null && normals.Length == verts.Length)
                for (int i = 0; i < normals.Length; i++) normals[i] = new Vector3(-normals[i].x, normals[i].y, -normals[i].z);
        }

        // ── Joints from proportions ──
        float H = TargetHeight;
        var torsoXs = new List<float>(); var armXs = new List<float>(); var armYs = new List<float>(); var armZs = new List<float>();
        foreach (var v in verts) if (v.y > 0.55f * H && v.y < 0.65f * H) torsoXs.Add(Mathf.Abs(v.x));
        if (torsoXs.Count < 20) return false;
        float torsoHalf = Percentile(torsoXs, 0.95f);
        // Body depth and a torso width that isn't fooled by arms, hair or coats beside the body
        var torsoBand = new List<float>(); var torsoZs = new List<float>();
        foreach (var v in verts) if (v.y > 0.55f * H && v.y < 0.75f * H) torsoZs.Add(v.z);
        float zc = torsoZs.Count > 0 ? Percentile(torsoZs, 0.5f) : 0f;
        float torsoA = float.MaxValue;
        foreach (float a0 in new[] { 0.56f, 0.60f, 0.64f, 0.68f })
        {
            torsoBand.Clear();
            foreach (var v in verts)
                if (v.y > a0 * H && v.y < (a0 + 0.04f) * H && Mathf.Abs(v.z - zc) < 0.15f * H) torsoBand.Add(Mathf.Abs(v.x));
            if (torsoBand.Count > 10) torsoA = Mathf.Min(torsoA, Percentile(torsoBand, 0.6f));
        }
        torsoA = torsoA == float.MaxValue ? torsoHalf : torsoA * 1.25f;

        // T-pose test: body mass far out to the sides at shoulder height. Hanging hair, capes and
        // A-pose arms never reach that far out that high up.
        foreach (var v in verts)
            if (Mathf.Abs(v.x) > torsoA * 2.6f && v.y > 0.62f * H && v.y < 0.90f * H)
            { armYs.Add(v.y); armZs.Add(v.z); }
        bool tPose = armYs.Count > 60;
        float armY = tPose ? Percentile(armYs, 0.5f) : 0.80f * H;
        float armZ = armZs.Count > 0 ? Percentile(armZs, 0.5f) : zc;   // arms' real depth (long hair behind them stays off)
        if (tPose)
            foreach (var v in verts)
                if (Mathf.Abs(v.x) > torsoA * 1.6f && Mathf.Abs(v.y - armY) < 0.08f * H) armXs.Add(Mathf.Abs(v.x));
        float handTip = armXs.Count > 0 ? Percentile(armXs, 0.995f) : torsoA * 3f;
        float shoulderX = torsoA * 0.95f;

        Vector3 ArmTip(int side, Vector3 shoulder)
        {
            var cand = new List<(float d, Vector3 p)>();
            foreach (var v in verts)
                if (side * v.x > torsoA * 1.25f && v.y > 0.38f * H && v.y < 0.92f * H && Mathf.Abs(v.z - zc) < 0.15f * H)
                    cand.Add((Vector2.Distance(new Vector2(v.x, v.y), new Vector2(shoulder.x, shoulder.y)), v));
            if (cand.Count < 20) return shoulder + new Vector3(side * 0.1f * H, -0.35f * H, 0);
            cand.Sort((p1, p2) => p2.d.CompareTo(p1.d));
            int n = Mathf.Max(1, cand.Count / 50);
            Vector3 sum = Vector3.zero; for (int i = 0; i < n; i++) sum += cand[i].p;
            var tip = sum / n; tip.z = zc;
            return tip;
        }
        if (!tPose) Debug.Log($"[AutoRigger] {hero.name}: arms-down pose detected; rigging hanging arms.");

        float LegX(float lo, float hi, int side)
        {
            var xs = new List<float>();
            foreach (var v in verts) if (v.y > lo * H && v.y < hi * H && Mathf.Sign(v.x) == side) xs.Add(v.x);
            return xs.Count > 0 ? Percentile(xs, 0.5f) : side * 0.1f * H;
        }

        var J = new Dictionary<string, Vector3>
        {
            ["Hips"]  = new Vector3(0, 0.52f * H, 0),
            ["Spine"] = new Vector3(0, 0.62f * H, 0),
            ["Chest"] = new Vector3(0, 0.72f * H, 0),
            ["Neck"]  = new Vector3(0, armY + 0.05f * H, 0),
            ["Head"]  = new Vector3(0, armY + 0.12f * H, 0),
        };
        J["HeadTop"] = J["Head"] + new Vector3(0, 0.15f * H, 0);
        foreach (var (side, s) in new[] { ("R", 1), ("L", -1) })
        {
            if (tPose)
            {
                J["UpperArm." + side] = new Vector3(s * shoulderX, armY, armZ);
                J["Forearm." + side]  = new Vector3(s * (shoulderX + (handTip - shoulderX) * 0.45f), armY, armZ);
                J["Hand." + side]     = new Vector3(s * (shoulderX + (handTip - shoulderX) * 0.82f), armY, armZ);
                J["HandTip." + side]  = new Vector3(s * handTip, armY, armZ);
            }
            else
            {
                var sh = new Vector3(s * torsoA * 0.95f, 0.80f * H, zc);
                var tip = ArmTip(s, sh);
                J["UpperArm." + side] = sh;
                J["Forearm." + side]  = Vector3.Lerp(sh, tip, 0.45f);
                J["Hand." + side]     = Vector3.Lerp(sh, tip, 0.82f);
                J["HandTip." + side]  = tip;
            }
            J["Thigh." + side]    = new Vector3(LegX(0.40f, 0.46f, s), 0.48f * H, 0);
            J["Shin." + side]     = new Vector3(LegX(0.24f, 0.30f, s), 0.27f * H, 0);
            J["Foot." + side]     = new Vector3(LegX(0.04f, 0.08f, s), 0.06f * H, 0);
            J["Toe." + side]      = J["Foot." + side] + new Vector3(0, -0.05f * H * 0.5f, 0.08f * H);
        }

        // ── Hand-placed joints win over the guesses ──
        if (hints != null && hints.names != null && hints.names.Length > 0 && hints.values != null && hints.values.Length >= hints.names.Length * 3)
        {
            tPose = hints.tPose;
            // Mesh importers may mirror X; pick whichever sign puts the hands inside the model.
            float Score(float sign)
            {
                int n = 0;
                for (int k = 0; k < hints.names.Length; k++)
                {
                    if (!hints.names[k].StartsWith("Hand")) continue;
                    var j = new Vector3(hints.values[k * 3] * sign, hints.values[k * 3 + 1], hints.values[k * 3 + 2]);
                    if (flip) j = new Vector3(-j.x, j.y, -j.z);
                    foreach (var v in verts) if ((v - j).sqrMagnitude < 0.03f) n++;
                }
                return n;
            }
            float sx = Score(-1f) > Score(1f) ? -1f : 1f;
            for (int k = 0; k < hints.names.Length; k++)
            {
                var j = new Vector3(hints.values[k * 3] * sx, hints.values[k * 3 + 1], hints.values[k * 3 + 2]);
                if (flip) j = new Vector3(-j.x, j.y, -j.z);
                J[hints.names[k]] = j;
            }
            // Joints were authored left/right in file space; if mirrored, swap the side labels.
            if (sx < 0f)
                foreach (var part in new[] { "UpperArm", "Forearm", "Hand", "HandTip", "Thigh", "Shin", "Foot", "Toe" })
                {
                    var a = J[part + ".R"]; J[part + ".R"] = J[part + ".L"]; J[part + ".L"] = a;
                }
            // Bones on the +X side are always ".R"; make sure that holds after hints.
            if (J["Hand.R"].x < J["Hand.L"].x)
                foreach (var part in new[] { "UpperArm", "Forearm", "Hand", "HandTip", "Thigh", "Shin", "Foot", "Toe" })
                {
                    var a = J[part + ".R"]; J[part + ".R"] = J[part + ".L"]; J[part + ".L"] = a;
                }
            Debug.Log($"[AutoRigger] {hero.name}: using hand-placed joints (mirror {sx})");
        }

        // ── Skin weights: distance to bone segments, gated so limbs don't bleed ──
        // segment (from, to, bone index, side, kind)
        var segs = new List<(Vector3 a, Vector3 b, int bone, int side, int kind)>
        {
            (J["Hips"], J["Spine"], 0, 0, 0), (J["Spine"], J["Chest"], 1, 0, 0), (J["Chest"], J["Neck"], 2, 0, 0),
            (J["Neck"], J["Head"], 3, 0, 0), (J["Head"], J["HeadTop"], 4, 0, 0),
        };
        foreach (var (side, s, b0, l0) in new[] { ("R", 1, 5, 11), ("L", -1, 8, 14) })
        {
            segs.Add((J["Chest"], J["UpperArm." + side], 2, s, 1));                 // collarbone → chest
            segs.Add((J["UpperArm." + side], J["Forearm." + side], b0, s, 2));
            segs.Add((J["Forearm." + side], J["Hand." + side], b0 + 1, s, 2));
            segs.Add((J["Hand." + side], J["HandTip." + side], b0 + 2, s, 2));
            segs.Add((J["Thigh." + side], J["Shin." + side], l0, s, 3));
            segs.Add((J["Shin." + side], J["Foot." + side], l0 + 1, s, 3));
            segs.Add((J["Foot." + side], J["Toe." + side], l0 + 2, s, 3));
        }

        var weights = new BoneWeight[verts.Length];
        var boneScore = new float[BoneNames.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            var p = verts[i];
            float cxBody = J["Hips"].x;
            int vSide = p.x > cxBody + 0.02f ? 1 : p.x < cxBody - 0.02f ? -1 : 0;
            System.Array.Clear(boneScore, 0, boneScore.Length);
            foreach (var sg in segs)
            {
                if (sg.side != 0 && vSide != 0 && sg.side != vSide) continue;
                if (sg.kind == 2 && hints == null && Mathf.Abs(p.x) < torsoA * 0.9f) continue;
                if (sg.kind == 2 && !tPose && (p.y > 0.84f * H || p.z < -0.10f * H)) continue;   // wings / capes stay on the torso
                // Long hair behind the arms stays on the body, but out past the shoulders everything is arm: thick
                // sleeves and charms (Nine's dice) used to fall onto the chest and streak out when the arms came down.
                if (sg.kind == 2 && tPose && Mathf.Abs(p.z - sg.a.z) > 0.10f * H && Mathf.Abs(p.x) < torsoA * 1.6f) continue;
                if (sg.kind == 0 && sg.bone >= 3 && Mathf.Abs(p.x) > torsoA * 1.2f) continue;          // head doesn't drag wings
                if (sg.kind == 3 && p.y > J["Hips"].y) continue;
                if (sg.kind == 3 && hints != null && hints.splitLegs && (p.x >= 0f) != (sg.side > 0)) continue;   // legs pressed together
                float d = SegDist(p, sg.a, sg.b) + 0.01f;
                float w = 1f / (d * d * d * d);
                if (w > boneScore[sg.bone]) boneScore[sg.bone] = w;
            }
            weights[i] = Top4(boneScore);
        }
        bool skirt = SkirtWeights(verts, weights, J);
        if (rigidBone != null)
        {
            int moved = 0;
            for (int i = 0; i < weights.Length; i++)
                if (rigidBone[i] >= 0) { weights[i] = new BoneWeight { boneIndex0 = rigidBone[i], weight0 = 1f }; moved++; }
            Debug.Log($"[AutoRigger] {hero.name}: {moved} vertices in rigid parts");
        }

        // ── Mesh asset ──
        var mesh = new Mesh { name = hero.name + "_Rigged" };
        mesh.indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = verts;
        if (normals != null && normals.Length == verts.Length) mesh.normals = normals;
        var uv = source.uv; if (uv != null && uv.Length == verts.Length) mesh.uv = uv;
        mesh.subMeshCount = source.subMeshCount;
        for (int sm = 0; sm < source.subMeshCount; sm++) mesh.SetTriangles(source.GetTriangles(sm), sm);
        if (normals == null || normals.Length != verts.Length) mesh.RecalculateNormals();
        if (mesh.uv != null && mesh.uv.Length == verts.Length) mesh.RecalculateTangents();   // for bump maps
        mesh.boneWeights = weights;

        // ── Skeleton ──
        var modelRoot = new GameObject("Model").transform;
        modelRoot.SetParent(hero.transform, false);
        modelRoot.localPosition = new Vector3(0, -TargetHeight * 0.5f, 0);   // controller is centered on the hero

        var bones = new Transform[BoneNames.Length];
        for (int b = 0; b < BoneNames.Length; b++)
        {
            bones[b] = new GameObject(BoneNames[b]).transform;
            bones[b].SetParent(Parent[b] < 0 ? modelRoot : bones[Parent[b]], false);
            bones[b].position = modelRoot.TransformPoint(J[BoneNames[b]]);
        }
        var skinGo = new GameObject("Skin");
        skinGo.transform.SetParent(modelRoot, false);
        var smr = skinGo.AddComponent<SkinnedMeshRenderer>();
        var bind = new Matrix4x4[bones.Length];
        for (int b = 0; b < bones.Length; b++) bind[b] = bones[b].worldToLocalMatrix * skinGo.transform.localToWorldMatrix;
        mesh.bindposes = bind;
        mesh.RecalculateBounds();

        EnsureFolder(assetDir);
        string meshPath = $"{assetDir}/{hero.name}_Rigged.asset";
        AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh, meshPath);

        smr.sharedMesh = mesh;
        smr.bones = bones;
        smr.rootBone = bones[0];
        smr.updateWhenOffscreen = false;
        smr.localBounds = new Bounds(new Vector3(0, TargetHeight * 0.5f, 0), new Vector3(2.2f, TargetHeight * 1.2f, 2.2f));

        // ── Material: the texture if we have it, otherwise the hero's neon color ──
        Material mat;
        if (texture != null)
        {
            mat = new Material(Shader.Find("Standard")) { name = hero.name + "_Skin", mainTexture = texture };
            mat.SetFloat("_Glossiness", 0.15f);   // matte skin/cloth, not chrome
            mat.SetFloat("_Metallic", 0f);
            // Optional neon glow map: any texture with "emit" in its name next to the model
            string srcDir = Path.GetDirectoryName(assetDir).Replace('\\', '/');
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { srcDir }))
            {
                string tp = AssetDatabase.GUIDToAssetPath(guid);
                if (!tp.ToLowerInvariant().Contains("emit")) continue;
                var emitTex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                if (emitTex == null) continue;
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emitTex);
                mat.SetColor("_EmissionColor", Color.white * 1.6f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                break;
            }
            // Optional bump map: "<anything>_normal" next to the model
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { srcDir }))
            {
                string tp = AssetDatabase.GUIDToAssetPath(guid);
                if (!tp.ToLowerInvariant().Contains("_normal")) continue;
                if (AssetImporter.GetAtPath(tp) is TextureImporter ni && ni.textureType != TextureImporterType.NormalMap)
                {
                    ni.textureType = TextureImporterType.NormalMap;
                    ni.SaveAndReimport();
                }
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
                mat.EnableKeyword("_NORMALMAP");
                break;
            }
            string matPath = $"{assetDir}/{hero.name}_Skin.mat";
            AssetDatabase.DeleteAsset(matPath);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else mat = fallback;
        smr.sharedMaterial = mat;

        // ── Hide the capsule, keep the collider/controller ──
        var capsuleRenderer = hero.GetComponent<MeshRenderer>();
        if (capsuleRenderer != null) capsuleRenderer.enabled = false;
        var facing = hero.transform.Find("Facing");
        if (facing != null) Object.DestroyImmediate(facing.gameObject);

        var anim = hero.AddComponent<ProceduralRigAnimator>();
        anim.Setup(bones, modelRoot, tPose, hints != null ? hints.limbScale : 1f,
                   (J["Hand.R"] - J["UpperArm.R"]).normalized, (J["Hand.L"] - J["UpperArm.L"]).normalized, skirt);
        if (hints != null && hints.height > 0f)
        {
            float k = hints.height / TargetHeight;
            modelRoot.localScale = Vector3.one * k;
        }
        Debug.Log($"[AutoRigger] {hero.name}: rigged {verts.Length} verts, {bones.Length} bones, tPose={tPose}, texture={(texture != null)}, flipped={flip}");
        return true;
    }

    /// <summary>
    /// Dresses, robes and long coats. Split straight down the middle between the two thigh bones (the default), a
    /// skirt tears open at every step. Here the cloth between the hips and the hem follows the hips at the top and
    /// a soft mix of both legs lower down, so the hem swings with each step and the cloth stays in one piece.
    /// Bare legs and feet inside the skirt keep their own leg weights, so the feet still step.
    /// Returns true if the model wears one.
    /// </summary>
    static bool SkirtWeights(Vector3[] verts, BoneWeight[] weights, Dictionary<string, Vector3> J)
    {
        float H = TargetHeight, hipY = J["Hips"].y;
        var xs = new List<float>();
        foreach (var v in verts) if (v.y > 0.1f * H && v.y < hipY) xs.Add(Mathf.Abs(v.x));
        if (xs.Count < 50) return false;
        float w95 = Mathf.Max(0.01f, Percentile(xs, 0.95f));

        // Share of a height band's vertices in the middle strip between the legs: legs leave it empty, cloth fills it
        float Share(float lo, float hi)
        {
            int n = 0, mid = 0;
            foreach (var v in verts) if (v.y > lo && v.y < hi) { n++; if (Mathf.Abs(v.x) < 0.15f * w95) mid++; }
            return n > 20 ? (float)mid / n : 0f;
        }
        if (Share(0.20f * H, 0.36f * H) <= 0.08f) return false;

        float hem = hipY;
        for (float y = hipY - 0.03f * H; y > 0.06f * H && Share(y - 0.03f * H, y) > 0.06f; y -= 0.03f * H) hem = y - 0.03f * H;
        hem = Mathf.Max(hem, 0.10f * H);
        if (hem <= 0.121f * H) hem = 0f;                      // floor-length: the whole hem is cloth, only the feet step

        var legSegs = new List<(Vector3 a, Vector3 b)>();
        foreach (var sd in new[] { "R", "L" })
        {
            legSegs.Add((J["Thigh." + sd], J["Shin." + sd]));
            legSegs.Add((J["Shin." + sd], J["Foot." + sd]));
            legSegs.Add((J["Foot." + sd], J["Toe." + sd]));
        }
        float top = hipY - Mathf.Max(hem, 0.1f * H);
        int changed = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            var p = verts[i];
            if (p.y >= hipY || p.y <= hem) continue;
            int dom = weights[i].boneIndex0;
            if (dom != 0 && (dom < 11 || dom > 16)) continue;   // hands hanging beside the hips stay on the arms
            bool nearLeg = false;
            foreach (var sg in legSegs) if (SegDist(p, sg.a, sg.b) < 0.05f * H) { nearLeg = true; break; }
            if (nearLeg) continue;
            float t = Mathf.Clamp01((hipY - p.y) / Mathf.Max(1e-3f, top));
            float infl = 0.55f * Mathf.Pow(t, 1.2f);
            float right = 0.5f + 0.5f * (float)System.Math.Tanh(p.x / (0.35f * w95));   // +X side is ".R"
            // Unity wants the biggest weight first
            var bw = new[] { (0, 1f - infl), (11, infl * right), (14, infl * (1f - right)) };
            System.Array.Sort(bw, (x, y) => y.Item2.CompareTo(x.Item2));
            weights[i] = new BoneWeight
            {
                boneIndex0 = bw[0].Item1, weight0 = bw[0].Item2,
                boneIndex1 = bw[1].Item1, weight1 = bw[1].Item2,
                boneIndex2 = bw[2].Item1, weight2 = bw[2].Item2,
                boneIndex3 = 0,           weight3 = 0f,
            };
            changed++;
        }
        Debug.Log($"[AutoRigger] skirt/robe found: hem at {hem / H:0.00} of height, {changed} cloth vertices now swing with the legs");
        return true;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static float Percentile(List<float> xs, float p)
    {
        xs.Sort();
        int i = Mathf.Clamp(Mathf.RoundToInt(p * (xs.Count - 1)), 0, xs.Count - 1);
        return xs[i];
    }

    static float SegDist(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        return Vector3.Distance(p, a + ab * t);
    }

    static BoneWeight Top4(float[] score)
    {
        int i0 = -1, i1 = -1, i2 = -1, i3 = -1;
        for (int i = 0; i < score.Length; i++)
        {
            if (score[i] <= 0) continue;
            if (i0 < 0 || score[i] > score[i0]) { i3 = i2; i2 = i1; i1 = i0; i0 = i; }
            else if (i1 < 0 || score[i] > score[i1]) { i3 = i2; i2 = i1; i1 = i; }
            else if (i2 < 0 || score[i] > score[i2]) { i3 = i2; i2 = i; }
            else if (i3 < 0 || score[i] > score[i3]) { i3 = i; }
        }
        float w0 = i0 >= 0 ? score[i0] : 0, w1 = i1 >= 0 ? score[i1] : 0, w2 = i2 >= 0 ? score[i2] : 0, w3 = i3 >= 0 ? score[i3] : 0;
        float sum = w0 + w1 + w2 + w3;
        if (sum <= 0) return new BoneWeight { boneIndex0 = 0, weight0 = 1 };
        return new BoneWeight
        {
            boneIndex0 = Mathf.Max(0, i0), weight0 = w0 / sum,
            boneIndex1 = Mathf.Max(0, i1), weight1 = w1 / sum,
            boneIndex2 = Mathf.Max(0, i2), weight2 = w2 / sum,
            boneIndex3 = Mathf.Max(0, i3), weight3 = w3 / sum,
        };
    }
}
#endif
