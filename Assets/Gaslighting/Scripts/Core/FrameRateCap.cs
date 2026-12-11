using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Caps the frame rate so the game doesn't run the GPU flat out (which also starves screen recorders like OBS).
    /// Default: vsync (the monitor's refresh rate). Launch with <c>-fps 60</c> to lock to a fixed rate instead,
    /// e.g. for recording: <c>gaslighting.exe -fps 60</c>.
    /// </summary>
    static class FrameRateCap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.isEditor) return; // leave the editor's own settings alone

            int fps = 0;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-fps" && int.TryParse(args[i + 1], out int v)) fps = v;

            if (fps > 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = fps;
            }
            else
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
            }
        }
    }
}
