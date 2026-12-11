using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Build Windows (build/win)
    /// Applies the game's branding (name GASLIGHT, icon, no Unity splash screen), drops scenes that no longer exist
    /// from Build Settings, then builds a clean 64-bit Windows player to &lt;project&gt;/build/win/GASLIGHT.exe.
    /// The first enabled scene (MainMenu) is the one the game starts in.
    /// </summary>
    static class GaslightingBuild
    {
        const string ProductName = "GASLIGHT";
        const string IconPath = "Assets/Gaslighting/Icons/icon.png";

        [MenuItem("Tools/Gaslighting/Build Windows (build-win)")]
        internal static void BuildWindows()
        {
            ApplyBranding();
            CleanSceneList();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("Gaslighting build: no scenes in Build Settings.");
                return;
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outDir = Path.Combine(projectRoot, "build", "win");
            // Start clean so files from older builds (e.g. under a previous product name) don't linger.
            // (A file still in use, e.g. the old game left running, is skipped rather than failing the build.)
            if (Directory.Exists(outDir))
            {
                try { Directory.Delete(outDir, true); }
                catch (System.Exception e) { Debug.LogWarning($"Gaslighting build: couldn't fully clear {outDir} ({e.Message}). Close the running game to remove old files."); }
            }
            Directory.CreateDirectory(outDir);
            string exe = Path.Combine(outDir, PlayerSettings.productName + ".exe");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            string msg = $"Gaslighting build: {s.result} in {s.totalTime.TotalSeconds:0}s, {s.totalErrors} errors, " +
                         $"{s.totalSize / (1024f * 1024f):0} MB -> {exe}\nScenes: {string.Join(", ", scenes)}";
            File.WriteAllText(Path.Combine(projectRoot, "build", "last-build.txt"), msg);
            if (s.result == BuildResult.Succeeded) Debug.Log(msg);
            else Debug.LogError(msg);
        }

        /// <summary>Game name, window/exe icon, and no "Made with Unity" splash screen.</summary>
        [MenuItem("Tools/Gaslighting/Apply Game Name, Icon And Splash Settings")]
        static void ApplyBranding()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;

            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer && (importer.textureType != TextureImporterType.Default || importer.npotScale != TextureImporterNPOTScale.None
                             || importer.textureCompression != TextureImporterCompression.Uncompressed || !importer.alphaIsTransparency))
            {
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon)
            {
                // Default icon (used by every platform) and the Windows-specific sizes.
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
                int n = PlayerSettings.GetIconSizes(standalone, IconKind.Any).Length;
                PlayerSettings.SetIcons(standalone, Enumerable.Repeat(icon, n).ToArray(), IconKind.Any);
            }
            else Debug.LogWarning($"Gaslighting: icon not found at {IconPath}.");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Remove Build Settings entries whose scene file was deleted.</summary>
        [MenuItem("Tools/Gaslighting/Remove Missing Scenes From Build Settings")]
        static void CleanSceneList()
        {
            var all = EditorBuildSettings.scenes;
            var kept = all.Where(s => !string.IsNullOrEmpty(s.path) && File.Exists(s.path)).ToArray();
            if (kept.Length == all.Length) return;
            foreach (var gone in all.Except(kept)) Debug.Log($"Gaslighting: removed missing scene '{gone.path}' from Build Settings.");
            EditorBuildSettings.scenes = kept;
            AssetDatabase.SaveAssets();
        }
    }
}
