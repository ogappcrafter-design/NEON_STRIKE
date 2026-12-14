// Assets/NeonStrike/Scripts/Editor/FXImporter.cs
// ─────────────────────────────────────────────────────────────────────────────
//  Turns every Resources/FX/<Name>/ folder (sheet.png + def.json, made from
//  Kayla's effect folders) into a ready material, so NeonFX can play it and the
//  Flipbook shader is included in the phone build. Runs inside Build Everything.
//
//  Sheets are premultiplied, so "Alpha Is Transparency" stays OFF (it would
//  bleed colour into the clear areas and add dark fringes).
// ─────────────────────────────────────────────────────────────────────────────
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class FXImporter
{
    public const string Root = "Assets/NeonStrike/Resources/FX";

    public static int Build()
    {
        if (!AssetDatabase.IsValidFolder(Root)) { Debug.LogWarning("[FX] no Resources/FX folder"); return 0; }
        var shader = Shader.Find("NeonStrike/Flipbook");
        if (shader == null) { Debug.LogError("[FX] NeonStrike/Flipbook shader missing"); return 0; }
        int n = 0;
        foreach (var dir in Directory.GetDirectories(Root))
        {
            string d = dir.Replace('\\', '/');
            string sheetPath = d + "/sheet.png", defPath = d + "/def.json", matPath = d + "/mat.mat";
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(defPath);
            if (json == null || !File.Exists(sheetPath)) continue;
            var def = JsonUtility.FromJson<NeonFX.Def>(json.text);

            if (AssetImporter.GetAtPath(sheetPath) is TextureImporter ti)
            {
                bool dirty = ti.textureType != TextureImporterType.Default || ti.alphaIsTransparency || !ti.mipmapEnabled ||
                             ti.wrapMode != TextureWrapMode.Clamp || ti.npotScale != TextureImporterNPOTScale.None || ti.maxTextureSize != 2048;
                ti.textureType = TextureImporterType.Default;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 2048;
                if (dirty) ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(sheetPath);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(shader) { name = "FX_" + def.name }; AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = shader;
            mat.mainTexture = tex;
            mat.SetFloat("_Cols", def.cols);
            mat.SetFloat("_Rows", def.rows);
            mat.SetFloat("_Frames", def.frames);
            mat.SetFloat("_Fps", Mathf.Max(1f, def.fps));
            mat.SetFloat("_Loop", def.loop ? 1f : 0f);
            mat.renderQueue = 3000 + (def.blend == "alpha" ? 0 : 10);   // glow draws over smoke
            EditorUtility.SetDirty(mat);
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[FX] {n} effects ready (Kayla's effect folders)");
        return n;
    }
}
#endif
