using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Build Windows / Build macOS / Build All For itch.io.
    /// Applies the game's branding (name GASLIGHT, icon, no Unity splash screen), drops scenes that no longer exist
    /// from Build Settings, then builds a clean player:
    ///   Windows: &lt;project&gt;/build/win/GASLIGHT.exe
    ///   macOS:   &lt;project&gt;/build/mac/GASLIGHT.app (needs Unity's Mac Build Support module)
    /// and zips it for itch.io to &lt;project&gt;/build/itch/GASLIGHT-windows.zip / GASLIGHT-macos.zip.
    /// The first enabled scene (MainMenu) is the one the game starts in.
    /// </summary>
    static class GaslightingBuild
    {
        const string ProductName = "GASLIGHT";
        const string IconPath = "Assets/Gaslighting/Icons/icon.png";

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        static string ResultFile => Path.Combine(ProjectRoot, "build", "last-build.txt");

        [MenuItem("Tools/Gaslighting/Build Windows (build-win)")]
        internal static void BuildWindows() => Report(Build(BuildTarget.StandaloneWindows64));

        [MenuItem("Tools/Gaslighting/Build macOS (build-mac)")]
        internal static void BuildMac() => Report(Build(BuildTarget.StandaloneOSX));

        [MenuItem("Tools/Gaslighting/Build All For itch.io (Windows + macOS zips)")]
        internal static void BuildAll()
        {
            string a = Build(BuildTarget.StandaloneWindows64);
            string b = Build(BuildTarget.StandaloneOSX);
            Report(a + "\n" + b);
        }

        static void Report(string msg)
        {
            File.WriteAllText(ResultFile, msg);
            if (msg.Contains("Succeeded") && !msg.Contains("Failed")) Debug.Log(msg);
            else Debug.LogError(msg);
        }

        /// <summary>Builds one platform and zips it for itch.io; returns a one-line result.</summary>
        static string Build(BuildTarget target)
        {
            bool mac = target == BuildTarget.StandaloneOSX;
            string platform = mac ? "macOS" : "Windows";
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                return $"Gaslighting build ({platform}): Failed - this Unity install has no {platform} build support " +
                       "(Unity Hub > Installs > 6000.3.30f1 > Add modules).";

            ApplyBranding();
            CleanSceneList();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) return $"Gaslighting build ({platform}): Failed - no scenes in Build Settings.";

            string outDir = Path.Combine(ProjectRoot, "build", mac ? "mac" : "win");
            // Start clean so files from older builds (e.g. under a previous product name) don't linger.
            // (A file still in use, e.g. the old game left running, is skipped rather than failing the build.)
            if (Directory.Exists(outDir))
            {
                try { Directory.Delete(outDir, true); }
                catch (System.Exception e) { Debug.LogWarning($"Gaslighting build: couldn't fully clear {outDir} ({e.Message}). Close the running game to remove old files."); }
            }
            Directory.CreateDirectory(outDir);
            string player = Path.Combine(outDir, PlayerSettings.productName + (mac ? ".app" : ".exe"));

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = player,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var s = report.summary;
            string msg = $"Gaslighting build ({platform}): {s.result} in {s.totalTime.TotalSeconds:0}s, {s.totalErrors} errors, " +
                         $"{s.totalSize / (1024f * 1024f):0} MB -> {player}";
            if (s.result != BuildResult.Succeeded) return msg;

            string zip = Path.Combine(ProjectRoot, "build", "itch", $"{ProductName}-{(mac ? "macos" : "windows")}.zip");
            try
            {
                ZipForItch(outDir, zip, mac);
                msg += $"; zipped {new FileInfo(zip).Length / (1024f * 1024f):0} MB -> {zip}";
            }
            catch (System.Exception e) { msg += $"; zip Failed: {e.Message}"; }
            return msg;
        }

        /// <summary>
        /// Zips a build folder for upload. Skips Unity's *_DoNotShip debug folders. For macOS, marks every file as
        /// Unix-made with its permission bits (executables 755), so the .app still launches after a Mac unzips it.
        /// </summary>
        static void ZipForItch(string dir, string zipPath, bool mac)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(zipPath));
            if (File.Exists(zipPath)) File.Delete(zipPath);
            using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(dir, file).Replace('\\', '/');
                if (rel.Split('/').Any(p => p.EndsWith("_DoNotShip"))) continue;
                var entry = zip.CreateEntryFromFile(file, rel, System.IO.Compression.CompressionLevel.Optimal);
                if (mac)
                {
                    bool exec = rel.Contains("/Contents/MacOS/") || rel.EndsWith(".dylib") || rel.EndsWith(".bundle");
                    int mode = exec ? 0x81ED /* -rwxr-xr-x */ : 0x81A4 /* -rw-r--r-- */;
                    entry.ExternalAttributes = mode << 16;
                }
            }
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
