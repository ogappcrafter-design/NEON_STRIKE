#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Bakes the UI typefaces into TextMeshPro font assets plus the word-art materials
/// (outline + drop shadow + glow) under Resources/UIFonts, where NeonStyle finds them.
/// The materials are saved as assets on purpose: Unity strips the glow and shadow
/// shader variants from a phone build unless an included material uses them.
/// </summary>
public static class UiFontBuilder
{
    const string FontDir = "Assets/NeonStrike/Fonts";
    const string OutDir  = "Assets/NeonStrike/Resources/UIFonts";
    const string Chars =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
        "•–—‘’“”…×©®°±·¢›‹▲▼▸✓";

    public static void Build()
    {
        try
        {
            if (!AssetDatabase.IsValidFolder("Assets/NeonStrike/Resources")) AssetDatabase.CreateFolder("Assets/NeonStrike", "Resources");
            if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/NeonStrike/Resources", "UIFonts");

            var title = Bake("Orbitron-Black.ttf", "Title", 96, 12, 2048);
            var body  = Bake("Rajdhani-SemiBold.ttf", "Body", 72, 9, 1024);
            var bold  = Bake("Rajdhani-Bold.ttf", "BodyBold", 72, 9, 1024);

            if (title != null) SaveMaterial(title, "Title_Glow", glow: true);
            if (body  != null) SaveMaterial(body,  "Body_Edge",  glow: false);
            if (bold  != null) SaveMaterial(bold,  "BodyBold_Edge", glow: false);
            AssetDatabase.SaveAssets();
            Debug.Log($"[WE WHO REMAIN] UI fonts baked: title={title != null} body={body != null} bold={bold != null}");
        }
        catch (System.Exception e)
        {
            // Never block a build over typography: the game falls back to the default face
            Debug.LogWarning("[WE WHO REMAIN] UI font bake failed, using default font: " + e);
        }
    }

    static TMP_FontAsset Bake(string file, string name, int samplePt, int padding, int atlas)
    {
        string src = $"{FontDir}/{file}";
        var font = AssetDatabase.LoadAssetAtPath<Font>(src);
        if (font == null) { AssetDatabase.ImportAsset(src); font = AssetDatabase.LoadAssetAtPath<Font>(src); }
        if (font == null) { Debug.LogWarning("[WE WHO REMAIN] Missing font " + src); return null; }

        string path = $"{OutDir}/{name}.asset";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

        var fa = TMP_FontAsset.CreateFontAsset(font, samplePt, padding, GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, false);
        if (fa == null) { Debug.LogWarning("[WE WHO REMAIN] Could not create font asset for " + file); return null; }
        fa.name = name;
        fa.TryAddCharacters(Chars, out string missing);
        if (!string.IsNullOrEmpty(missing)) Debug.Log($"[WE WHO REMAIN] {name}: no glyphs for '{missing}' (falls back)");
        fa.atlasPopulationMode = AtlasPopulationMode.Static;   // everything is baked; no source font needed on the phone

        AssetDatabase.CreateAsset(fa, path);
        var tex = fa.atlasTextures != null && fa.atlasTextures.Length > 0 ? fa.atlasTextures[0] : null;
        if (tex != null) { tex.name = name + " Atlas"; AssetDatabase.AddObjectToAsset(tex, fa); }
        if (fa.material != null) { fa.material.name = name + " Material"; AssetDatabase.AddObjectToAsset(fa.material, fa); }
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
    }

    static void SaveMaterial(TMP_FontAsset fa, string name, bool glow)
    {
        var shader = Shader.Find("TextMeshPro/Distance Field");
        if (shader == null) { Debug.LogWarning("[WE WHO REMAIN] TMP Distance Field shader missing"); return; }
        string path = $"{OutDir}/{name}.mat";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

        var m = new Material(shader) { name = name };
        m.CopyPropertiesFromMaterial(fa.material);
        m.shader = shader;
        m.SetTexture("_MainTex", fa.atlasTexture);
        m.SetFloat("_TextureWidth", fa.atlasWidth);
        m.SetFloat("_TextureHeight", fa.atlasHeight);
        m.SetFloat("_GradientScale", fa.atlasPadding + 1);
        m.SetFloat("_WeightNormal", fa.normalStyle);
        m.SetFloat("_WeightBold", fa.boldStyle);

        // Dark ink edge: keeps every label readable over busy art
        m.SetColor("_OutlineColor", new Color(0.02f, 0.02f, 0.06f, 1f));
        m.SetFloat("_OutlineWidth", glow ? 0.16f : 0.13f);
        m.SetFloat("_OutlineSoftness", 0.02f);

        // Drop shadow: the "3D" lift
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, glow ? 0.85f : 0.7f));
        m.SetFloat("_UnderlayOffsetX", 0.35f);
        m.SetFloat("_UnderlayOffsetY", -0.6f);
        m.SetFloat("_UnderlayDilate", 0.25f);
        m.SetFloat("_UnderlaySoftness", 0.25f);

        if (glow)
        {
            // Neon halo; NeonStyle tints a copy per text colour at runtime
            m.EnableKeyword("GLOW_ON");
            m.SetColor("_GlowColor", new Color(0f, 0.94f, 1f, 0.6f));
            m.SetFloat("_GlowOffset", 0.1f);
            m.SetFloat("_GlowInner", 0.05f);
            m.SetFloat("_GlowOuter", 0.32f);
            m.SetFloat("_GlowPower", 0.85f);
        }
        AssetDatabase.CreateAsset(m, path);
    }
}
#endif
