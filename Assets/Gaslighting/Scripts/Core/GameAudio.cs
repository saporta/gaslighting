using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// The game's sounds (Assets/Gaslighting/Audio/Resources/GaslightingAudio) and a few helpers.
    /// Components use these as defaults when their own clip fields are left empty.
    ///
    /// Also moves the audio listener from the camera (30 m away in the isometric view, which would make every
    /// 3D sound faint) to the point the camera looks at, so sounds near the player / cutscene focus are heard
    /// at a natural level and distant lamps fade out.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        const string Dir = "GaslightingAudio/";

        public static AudioClip LightSwitch => Load(ref s_Switch, "Sfx_LightSwitch");
        public static AudioClip LightBuzz => Load(ref s_Buzz, "Sfx_LightBuzz");
        public static AudioClip Footstep => Load(ref s_Step, "Sfx_Footstep");
        public static AudioClip DoorOpen => Load(ref s_Door, "Sfx_DoorOpen");
        public static AudioClip KeyPickup => Load(ref s_Key, "Sfx_KeyPickup");
        public static AudioClip CourtyardAmbience => Load(ref s_Courtyard, "Amb_Courtyard");
        public static AudioClip WarAmbience => Load(ref s_War, "Amb_War");
        public static AudioClip BackgroundMusic => Load(ref s_Music, "Mus_Background");
        public static AudioClip HumLayer => Load(ref s_Hum, "Mus_HumLayer");

        /// <summary>Background music level outside cutscenes.</summary>
        public static float MusicVolume = 0.35f;
        /// <summary>Energy hum layered under the music (same fades).</summary>
        public static float HumVolume = 0.12f;
        /// <summary>Seconds to fade the music out when a cutscene starts / back in after.</summary>
        public static float MusicFadeOut = 1.2f, MusicFadeIn = 2.5f;
        /// <summary>Music and hum both start silent and only fade in after this many seconds (the music track opens
        /// with a few seconds of silence, so this keeps the two layers arriving together).</summary>
        public static float MusicStartDelay = 5f;

        static AudioClip s_Switch, s_Buzz, s_Step, s_Door, s_Key, s_Courtyard, s_War, s_Music, s_Hum;

        static AudioClip Load(ref AudioClip cache, string name)
        {
            if (!cache) cache = Resources.Load<AudioClip>(Dir + name);
            return cache;
        }

        /// <summary>One-shot 3D sound at a position (heard around the camera focus).</summary>
        /// <param name="spatialBlend">1 = fully positional, 0 = flat (keeps playing at full level when the camera jumps).</param>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitchJitter = 0f, float spatialBlend = 1f)
        {
            if (!clip) return;
            var go = new GameObject("OneShot " + clip.name);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            Setup3D(src, 1.5f, 25f);
            src.clip = clip;
            src.volume = volume;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.spatialBlend = spatialBlend;
            src.Play();
            DontDestroyOnLoad(go);
            Destroy(go, clip.length / Mathf.Max(0.1f, src.pitch) + 0.1f);
        }

        /// <summary>3D settings shared by the game's positional sounds.</summary>
        public static void Setup3D(AudioSource src, float minDistance, float maxDistance)
        {
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
        }

        // ------------------------------------------------------------------ listener at the camera focus

        AudioListener _listener;
        IsometricCameraFollow _rig;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            SetUpListener();
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => SetUpListener();

        static void SetUpListener()
        {
            var rig = FindFirstObjectByType<IsometricCameraFollow>();
            if (!rig) return; // e.g. the main menu: keep its own listener
            if (FindFirstObjectByType<GameAudio>()) return;

            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;
            var go = new GameObject("AudioListener (runtime)");
            var ga = go.AddComponent<GameAudio>();
            ga._rig = rig;
            ga._listener = go.AddComponent<AudioListener>();
            ga.StartMusic();
            ga.LateUpdate();
        }

        // ------------------------------------------------------------------ background music

        // Music plus a hum layered on top; each has its own level, all fade together.
        readonly System.Collections.Generic.List<(AudioSource src, System.Func<float> volume)> _layers = new();
        float _musicLevel; // 0..1 overall fade
        float _musicClock; // seconds since the music started (unscaled, so menus/pauses don't hold it back)

        void StartMusic()
        {
            AddLayer(BackgroundMusic, () => MusicVolume);
            AddLayer(HumLayer, () => HumVolume);
        }

        void AddLayer(AudioClip clip, System.Func<float> volume)
        {
            if (!clip) return;
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = true;
            src.clip = clip;
            src.volume = 0f; // fades in with the scene
            src.priority = 0;
            src.Play();
            _layers.Add((src, volume));
        }

        void Update()
        {
            if (_layers.Count == 0) return;
            // Silent during cutscenes (they have their own ambience); picks up where it left off afterwards.
            _musicClock += Time.unscaledDeltaTime;
            bool waiting = _musicClock < MusicStartDelay;
            bool cutscene = LampCutscene.Playing;
            float rate = 1f / Mathf.Max(0.05f, cutscene ? MusicFadeOut : MusicFadeIn);
            _musicLevel = waiting ? 0f : Mathf.MoveTowards(_musicLevel, cutscene ? 0f : 1f, rate * Time.unscaledDeltaTime);

            foreach (var (src, volume) in _layers)
            {
                if (!src) continue;
                src.volume = volume() * _musicLevel;
                if (_musicLevel <= 0f && cutscene) { if (src.isPlaying) src.Pause(); }
                else if (!src.isPlaying) src.UnPause();
            }
        }

        void LateUpdate()
        {
            if (!_rig) return;
            // Slightly above the ground at the camera's focus, facing the way the camera faces (left/right stay correct).
            transform.position = _rig.CurrentFocus + Vector3.up * 1.5f;
            Vector3 fwd = Vector3.ProjectOnPlane(_rig.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }
    }
}
