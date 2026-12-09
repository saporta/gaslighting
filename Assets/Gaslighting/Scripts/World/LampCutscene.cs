using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Gaslighting
{
    /// <summary>
    /// Placeholder cutscene when the player switches on this lamp: the player is locked, the camera moves to a
    /// framing for <see cref="duration"/> seconds, then control returns. Hook the real animation to
    /// <see cref="onCutsceneStart"/> / <see cref="onCutsceneEnd"/> (or replace the wait) when it's ready.
    /// </summary>
    [DisallowMultipleComponent]
    public class LampCutscene : MonoBehaviour
    {
        public enum Framing
        {
            [Tooltip("Centre the area the lamp lights (plus the screen shift).")]
            LitArea,
            [Tooltip("Keep the camera where it is and only apply the screen shift.")]
            ShiftFromPlayer,
            [Tooltip("Centre a custom transform (plus the screen shift).")]
            CustomPoint,
        }

        public StreetLamp lamp;

        [Header("Camera")]
        public Framing framing = Framing.LitArea;
        public Transform customPoint;
        [Tooltip("Moves the camera on screen, in metres: x = right, y = up (negative = down).")]
        public Vector2 screenShift;
        [Tooltip("Seconds the camera takes to move to the framing and back.")]
        public float cameraMoveTime = 0.6f;

        [Header("Colour")]
        [Tooltip("Colour saturation during the cutscene (0 = black & white, 1 = full colour). Back to B&W after.")]
        [Range(0f, 1f)] public float saturation = 0.35f;
        [Tooltip("Seconds to fade the colour in and out.")]
        public float saturationFadeTime = 0.8f;

        [Header("Ambience (plays only during the cutscene)")]
        [Tooltip("Background sound for the cutscene. Empty = the game's default for this lamp " +
                 "(garden_light: courtyard at dawn, final_light: war).")]
        public AudioClip ambience;
        [Range(0f, 1f)] public float ambienceVolume = 0.7f;
        public float ambienceFadeIn = 1.5f;
        public float ambienceFadeOut = 2f;
        [Tooltip("Start this many seconds into the recording.")]
        public float ambienceStartTime = 0f;

        [Header("Timing")]
        [Tooltip("How long the player is locked (seconds).")]
        public float duration = 15f;
        public bool playOnce = true;

        [Header("Ending")]
        [Tooltip("If set, the screen fades to black after the cutscene and this scene is loaded (e.g. MainMenu) " +
                 "instead of handing control back. Must be in Build Settings.")]
        public string loadSceneAfter = "";
        [Tooltip("Seconds of the fade to black before the scene loads.")]
        public float endFadeTime = 2f;

        [Header("Notification")]
        [Tooltip("Shown during the cutscene (Figma notification style). Leave empty for none.")]
        [TextArea] public string notificationText = "But what do you mean\nit\u2019s not working";
        [Tooltip("Seconds after the cutscene starts before the notification appears.")]
        public float notificationDelay = 2f;
        [Tooltip("Seconds the notification stays on screen.")]
        public float notificationDuration = 4f;

        [Header("Events (hook the animation here)")]
        public UnityEvent onCutsceneStart;
        public UnityEvent onCutsceneEnd;

        public static bool Playing { get; private set; }

        /// <summary>Raised when this cutscene starts (extras like runners hook in here).</summary>
        public event System.Action<LampCutscene> Started;

        static readonly int ID_SaturationBoost = Shader.PropertyToID("_GaslightingSaturationBoost");
        static float s_Saturation;

        // Globals survive between Play sessions in the editor: start clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Playing = false;
            SetSaturation(0f);
        }

        static void SetSaturation(float s)
        {
            s_Saturation = s;
            Shader.SetGlobalFloat(ID_SaturationBoost, s);
        }

        IEnumerator FadeSaturation(float to, float seconds)
        {
            float from = s_Saturation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetSaturation(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            SetSaturation(to);
        }

        bool _played;

        void Reset()
        {
            lamp = GetComponentInParent<StreetLamp>();
            if (!lamp) lamp = GetComponentInChildren<StreetLamp>();
        }

        void OnEnable()
        {
            if (!lamp) Reset();
            if (lamp) lamp.PlayerSwitchedOn += OnLampSwitchedOn;
        }

        void OnDisable()
        {
            if (lamp) lamp.PlayerSwitchedOn -= OnLampSwitchedOn;
        }

        void OnLampSwitchedOn(StreetLamp _)
        {
            if (Playing || (playOnce && _played)) return;
            StartCoroutine(Play());
        }

        public IEnumerator Play()
        {
            _played = true;
            Playing = true;
            var player = IsometricPlayerController.Instance;
            var cam = FindFirstObjectByType<IsometricCameraFollow>();
            if (player) player.InputEnabled = false;

            if (cam)
            {
                Vector3 focus = framing switch
                {
                    Framing.LitArea when lamp => lamp.LitAreaCenter,
                    Framing.CustomPoint when customPoint => customPoint.position,
                    _ => cam.CurrentFocus,
                };
                focus += cam.transform.right * screenShift.x + cam.transform.up * screenShift.y;
                cam.SetFocusOverride(focus, cameraMoveTime);
            }

            onCutsceneStart?.Invoke();
            Started?.Invoke(this);
            StartCoroutine(FadeSaturation(saturation, saturationFadeTime));
            if (!string.IsNullOrWhiteSpace(notificationText)) StartCoroutine(ShowNotification());

            bool ending = !string.IsNullOrEmpty(loadSceneAfter);
            var amb = StartAmbience();
            if (amb && !ending)
            {
                // Fade the sound out so it's gone exactly when the cutscene ends.
                float fadeOut = Mathf.Min(ambienceFadeOut, duration * 0.5f);
                yield return new WaitForSeconds(Mathf.Max(0f, duration - fadeOut));
                StartCoroutine(FadeAudio(amb, 0f, fadeOut, stopAndDestroy: true));
                yield return new WaitForSeconds(fadeOut);
            }
            else
                yield return new WaitForSeconds(duration);
            onCutsceneEnd?.Invoke();

            if (ending)
            {
                // Final scene: fade to black and leave; the player stays locked until the scene changes.
                // The sound fades out together with the picture.
                if (amb) StartCoroutine(FadeAudio(amb, 0f, endFadeTime, stopAndDestroy: true));
                ScreenFade.FadeTo(1f, endFadeTime);
                yield return new WaitForSecondsRealtime(endFadeTime + 0.3f);
                SetSaturation(0f);
                Playing = false;
                KeyInventory.Clear(); // a fresh run starts with empty pockets
                UnityEngine.SceneManagement.SceneManager.LoadScene(loadSceneAfter);
                yield break;
            }

            StartCoroutine(FadeSaturation(0f, saturationFadeTime));

            if (cam) cam.ClearFocusOverride(cameraMoveTime);
            if (player) player.InputEnabled = true;
            Playing = false;
        }

        IEnumerator ShowNotification()
        {
            yield return new WaitForSeconds(notificationDelay);
            NotificationUI.Show(notificationText, notificationDuration);
        }

        AudioClip AmbienceClip()
        {
            if (ambience) return ambience;
            string n = name.ToLowerInvariant();
            if (n.Contains("garden")) return GameAudio.CourtyardAmbience;
            if (n.Contains("final")) return GameAudio.WarAmbience;
            return null;
        }

        AudioSource StartAmbience()
        {
            var clip = AmbienceClip();
            if (!clip || ambienceVolume <= 0f) return null;
            var go = new GameObject("CutsceneAmbience (runtime)");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f; // all around you
            src.loop = true;
            src.clip = clip;
            src.volume = 0f;
            src.Play();
            if (ambienceStartTime > 0f && ambienceStartTime < clip.length) src.time = ambienceStartTime;
            StartCoroutine(FadeAudio(src, ambienceVolume, ambienceFadeIn, stopAndDestroy: false));
            return src;
        }

        static IEnumerator FadeAudio(AudioSource src, float to, float seconds, bool stopAndDestroy)
        {
            if (!src) yield break;
            float from = src.volume;
            for (float t = 0f; t < seconds && src; t += Time.unscaledDeltaTime)
            {
                // Equal-power-ish curve: sounds smoother than a straight line.
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                src.volume = Mathf.Lerp(from, to, k);
                yield return null;
            }
            if (!src) yield break;
            src.volume = to;
            if (stopAndDestroy)
            {
                src.Stop();
                Destroy(src.gameObject);
            }
        }

        void OnDestroy()
        {
            if (Playing)
            {
                Playing = false;
                SetSaturation(0f);
            }
        }
    }
}
