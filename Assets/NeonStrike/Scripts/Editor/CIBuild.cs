#if UNITY_EDITOR
// ─────────────────────────────────────────────────────────────────────────────
//  CIBuild — the cloud build entry point.
//
//  GitHub Actions (GameCI) opens this project with no screen, calls
//  CIBuild.BuildAndroid, and gets a phone-installable APK back.
//  You never need to call this yourself; on a laptop just use
//  WE WHO REMAIN ▸ Build Everything and press Play.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CIBuild
{
    const string ScenePath = "Assets/NeonStrike/Scenes/TheStrip.unity";

    public static void BuildAndroid()
    {
        try
        {
            ImportTmpEssentials();

            int heroes = NeonStrikeSetup.BuildAll();
            Debug.Log($"[WE WHO REMAIN] Generated {heroes} hero prefabs, scene and HUD.");

            // Test build: plain APK you can install straight onto a phone.
            // (Play Store builds stay .aab, which Build Everything sets on a laptop.)
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
            PlayerSettings.Android.useCustomKeystore = false;   // debug signing is fine for sideloading

            string path = Arg("-customBuildPath");
            if (string.IsNullOrEmpty(path)) path = "build/Android/WeWhoRemain.apk";
            if (!path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) path = Path.Combine(path, "WeWhoRemain.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "NEON_PLAYTEST" },   // store unlocks are free in test APKs (NeonStore)
            });

            var s = report.summary;
            Debug.Log($"[WE WHO REMAIN] Build {s.result}: {s.totalErrors} errors, {s.totalSize / (1024 * 1024)} MB, {s.totalTime}");
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// TextMeshPro needs its fonts imported once, or every label is invisible.
    /// AssetDatabase.ImportPackage is asynchronous and never finishes inside a
    /// one-shot batch run, so we unpack the .unitypackage (a gzipped tar) ourselves.
    /// </summary>
    static void ImportTmpEssentials()
    {
        if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
        {
            Debug.Log("[WE WHO REMAIN] TMP Essentials already present.");
            return;
        }
        var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.textmeshpro");
        if (info == null) { Debug.LogError("[WE WHO REMAIN] TextMeshPro package not found."); return; }
        string pkg = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
        if (!File.Exists(pkg)) { Debug.LogError("[WE WHO REMAIN] Missing " + pkg); return; }

        int written = ExtractUnityPackage(pkg, Directory.GetCurrentDirectory());
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"[WE WHO REMAIN] Unpacked TMP Essentials ({written} assets). Present: {AssetDatabase.IsValidFolder("Assets/TextMesh Pro")}");
    }

    /// <summary>Unpacks a .unitypackage: entries are &lt;guid&gt;/pathname, &lt;guid&gt;/asset, &lt;guid&gt;/asset.meta.</summary>
    static int ExtractUnityPackage(string packagePath, string projectRoot)
    {
        var paths = new System.Collections.Generic.Dictionary<string, string>();
        var assets = new System.Collections.Generic.Dictionary<string, byte[]>();
        var metas = new System.Collections.Generic.Dictionary<string, byte[]>();

        using (var fs = File.OpenRead(packagePath))
        using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress))
        {
            var header = new byte[512];
            string longName = null;
            while (ReadFull(gz, header, 512))
            {
                if (IsZero(header)) break;
                string name = longName ?? CStr(header, 0, 100);
                longName = null;
                string prefix = CStr(header, 345, 155);
                if (!string.IsNullOrEmpty(prefix)) name = prefix + "/" + name;
                long size = Convert.ToInt64(CStr(header, 124, 12).Trim().Length == 0 ? "0" : CStr(header, 124, 12).Trim(), 8);
                char type = (char)header[156];
                var data = new byte[size];
                if (size > 0 && !ReadFull(gz, data, (int)size)) break;
                long pad = (512 - size % 512) % 512;
                if (pad > 0) ReadFull(gz, new byte[pad], (int)pad);

                if (type == 'L') { longName = System.Text.Encoding.UTF8.GetString(data).TrimEnd('\0'); continue; }
                if (type != '0' && type != '\0') continue;

                name = name.TrimStart('.', '/');
                int slash = name.IndexOf('/');
                if (slash < 0) continue;
                string guid = name.Substring(0, slash), leaf = name.Substring(slash + 1);
                if (leaf == "pathname") paths[guid] = System.Text.Encoding.UTF8.GetString(data).Split('\n')[0].Trim();
                else if (leaf == "asset") assets[guid] = data;
                else if (leaf == "asset.meta") metas[guid] = data;
            }
        }

        int count = 0;
        foreach (var kv in paths)
        {
            string full = Path.Combine(projectRoot, kv.Value);
            if (assets.TryGetValue(kv.Key, out var bytes))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllBytes(full, bytes);
                count++;
            }
            else Directory.CreateDirectory(full);   // folder entry
            if (metas.TryGetValue(kv.Key, out var meta)) File.WriteAllBytes(full + ".meta", meta);
        }
        return count;
    }

    static bool ReadFull(Stream s, byte[] buf, int len)
    {
        int off = 0;
        while (off < len) { int n = s.Read(buf, off, len - off); if (n <= 0) return false; off += n; }
        return true;
    }
    static bool IsZero(byte[] b) { foreach (var x in b) if (x != 0) return false; return true; }
    static string CStr(byte[] b, int off, int len)
    {
        int end = off; while (end < off + len && b[end] != 0) end++;
        return System.Text.Encoding.ASCII.GetString(b, off, end - off);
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
