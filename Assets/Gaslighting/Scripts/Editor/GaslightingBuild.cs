using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Build Windows (build/win)
    /// Drops scenes that no longer exist from Build Settings, then builds a 64-bit Windows player to
    /// &lt;project&gt;/build/win. The first enabled scene (MainMenu) is the one the game starts in.
    /// </summary>
    static class GaslightingBuild
    {
        [MenuItem("Tools/Gaslighting/Build Windows (build-win)")]
        static void BuildWindows()
        {
            CleanSceneList();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("Gaslighting build: no scenes in Build Settings.");
                return;
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outDir = Path.Combine(projectRoot, "build", "win");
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
