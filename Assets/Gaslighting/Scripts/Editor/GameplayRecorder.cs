using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Record Gameplay 4K / 1440p, and Stop Recording.
    /// Records the Game view at a resolution higher than the monitor (Unity Recorder renders at the chosen size and
    /// only shows it scaled down), with game audio, to &lt;project&gt;/Recordings/Gameplay_###.mp4.
    /// Starts Play mode if needed; leaving Play mode also stops and saves the recording.
    /// The video runs at a constant 60 fps: if the editor can't keep up, the game plays a little slower while
    /// recording but the video is still smooth and real-time.
    /// </summary>
    [InitializeOnLoad]
    static class GameplayRecorder
    {
        const string PendingKey = "Gaslighting.Recorder.PendingHeight";
        const int Fps = 60;

        static RecorderController s_Controller;

        static GameplayRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            // Entering Play mode reloads scripts; pick up a recording that was asked for just before.
            if (EditorApplication.isPlaying && SessionState.GetInt(PendingKey, 0) > 0)
                EditorApplication.delayCall += StartPending;
        }

        [MenuItem("Tools/Gaslighting/Recording/Record Gameplay 4K (3840x2160)")]
        static void Record4K() => Request(2160);

        [MenuItem("Tools/Gaslighting/Recording/Record Gameplay 1440p (2560x1440)")]
        static void Record1440() => Request(1440);

        [MenuItem("Tools/Gaslighting/Recording/Stop Recording")]
        static void StopMenu() => Stop();

        [MenuItem("Tools/Gaslighting/Recording/Stop Recording", true)]
        static bool CanStop() => IsRecording;

        [MenuItem("Tools/Gaslighting/Recording/Open Recordings Folder")]
        static void OpenFolder()
        {
            Directory.CreateDirectory(OutputDir);
            EditorUtility.RevealInFinder(OutputDir + "/");
        }

        static bool IsRecording => s_Controller != null && s_Controller.IsRecording();
        static string OutputDir => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Recordings").Replace('\\', '/');

        static void Request(int height)
        {
            if (IsRecording)
            {
                Debug.Log("Gaslighting recorder: already recording.");
                return;
            }
            SessionState.SetInt(PendingKey, height);
            if (EditorApplication.isPlaying) StartPending();
            else EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(PendingKey, 0) > 0) StartPending();
            if (change == PlayModeStateChange.ExitingPlayMode) Stop();
        }

        static void StartPending()
        {
            int height = SessionState.GetInt(PendingKey, 0);
            SessionState.EraseInt(PendingKey);
            if (height <= 0 || IsRecording || !EditorApplication.isPlaying) return;
            int width = Mathf.RoundToInt(height * 16f / 9f);

            Directory.CreateDirectory(OutputDir);
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = $"Gameplay {height}p";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
            };
            movie.CaptureAudio = true;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = width, OutputHeight = height };
            movie.OutputFile = OutputDir + "/Gameplay_" + DefaultWildcard.Take;
            movie.Take = NextTake();

            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.FrameRate = Fps;
            settings.CapFrameRate = true;

            s_Controller = new RecorderController(settings);
            s_Controller.PrepareRecording();
            if (s_Controller.StartRecording())
                Debug.Log($"Gaslighting recorder: recording {width}x{height} @ {Fps} fps to {OutputDir}/Gameplay_{movie.Take:000}.mp4 " +
                          "— Tools > Gaslighting > Recording > Stop Recording (or leave Play mode) to finish.");
            else
                Debug.LogError("Gaslighting recorder: couldn't start recording (see the Console).");
        }

        static void Stop()
        {
            if (!IsRecording) return;
            s_Controller.StopRecording();
            s_Controller = null;
            Debug.Log($"Gaslighting recorder: saved to {OutputDir}");
        }

        static int NextTake()
        {
            int take = 1;
            while (File.Exists($"{OutputDir}/Gameplay_{take:000}.mp4")) take++;
            return take;
        }
    }
}
