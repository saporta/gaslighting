using System.IO;
using UnityEditor;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Lets tools outside Unity start a Windows build: create the file &lt;project&gt;/build/request-build and the
    /// editor runs Tools > Gaslighting > Build Windows on its next update (only while not in Play mode).
    /// The result is written to build/last-build.txt as usual.
    /// </summary>
    [InitializeOnLoad]
    static class BuildRequestWatcher
    {
        static readonly string RequestFile = Path.Combine(Path.GetDirectoryName(Application.dataPath), "build", "request-build");
        static double s_NextCheck;

        static BuildRequestWatcher() => EditorApplication.update += Poll;

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < s_NextCheck) return;
            s_NextCheck = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) return;
            if (!File.Exists(RequestFile)) return;

            File.Delete(RequestFile);
            Debug.Log("Gaslighting: build requested from outside the editor.");
            EditorApplication.delayCall += GaslightingBuild.BuildWindows;
        }
    }
}
