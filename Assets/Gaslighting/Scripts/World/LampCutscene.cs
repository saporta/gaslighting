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

        [Header("Events (hook the animation here)")]
        public UnityEvent onCutsceneStart;
        public UnityEvent onCutsceneEnd;

        public static bool Playing { get; private set; }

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
            StartCoroutine(FadeSaturation(saturation, saturationFadeTime));
            yield return new WaitForSeconds(duration);
            onCutsceneEnd?.Invoke();

            if (!string.IsNullOrEmpty(loadSceneAfter))
            {
                // Final scene: fade to black and leave; the player stays locked until the scene changes.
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
