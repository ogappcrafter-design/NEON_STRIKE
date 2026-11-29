#if UNITY_EDITOR
// ─────────────────────────────────────────────────────────────────────────────
//  CIBuild — the cloud build entry point.
//
//  GitHub Actions (GameCI) opens this project with no screen, calls
//  CIBuild.BuildAndroid, and gets a phone-installable APK back.
//  You never need to call this yourself; on a laptop just use
//  NEON STRIKE ▸ Build Everything and press Play.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CIBuild
{
    const string TmpEssentials =
        "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage";
    const string ScenePath = "Assets/NeonStrike/Scenes/TheStrip.unity";

    public static void BuildAndroid()
    {
        try
        {
            ImportTmpEssentials();

            int heroes = NeonStrikeSetup.BuildAll();
            Debug.Log($"[NEON STRIKE] Generated {heroes} hero prefabs, scene and HUD.");

            // Test build: plain APK you can install straight onto a phone.
            // (Play Store builds stay .aab, which Build Everything sets on a laptop.)
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
            PlayerSettings.Android.useCustomKeystore = false;   // debug signing is fine for sideloading

            string path = Arg("-customBuildPath");
            if (string.IsNullOrEmpty(path)) path = "build/Android/NeonStrike.apk";
            if (!path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) path = Path.Combine(path, "NeonStrike.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });

            var s = report.summary;
            Debug.Log($"[NEON STRIKE] Build {s.result}: {s.totalErrors} errors, {s.totalSize / (1024 * 1024)} MB, {s.totalTime}");
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>TextMeshPro needs its fonts imported once, or every label is invisible.</summary>
    static void ImportTmpEssentials()
    {
        if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
        {
            Debug.Log("[NEON STRIKE] TMP Essentials already present.");
            return;
        }
        Debug.Log("[NEON STRIKE] Importing TMP Essential Resources.");
        AssetDatabase.ImportPackage(TmpEssentials, false);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            Debug.LogWarning("[NEON STRIKE] TMP Essentials did not import; text may be invisible in this build.");
    }

    static string Arg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
#endif
