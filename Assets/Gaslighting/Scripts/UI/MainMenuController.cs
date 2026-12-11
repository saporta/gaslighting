using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Gaslighting
{
    /// <summary>
    /// Main menu flow (matches the Figma prototype, with a title screen in front):
    /// black -> fade in on the title video's first frame, frozen, with "PRESS ANY KEY" ->
    /// any key / click / pad button plays the video and starts the sign's intro (<see cref="MainMenuIntro"/>) ->
    /// player drags the key into the door -> fade out -> load the game.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        /// <summary>True once the player has pressed a key on the title screen; the intro waits for it.</summary>
        public static bool Begun { get; private set; }

        [Tooltip("Scene loaded once the key is in the door. Must be in Build Settings.")]
        public string gameScene = "CityLevels";

        public MainMenuKey key;
        [Tooltip("Full-screen black overlay used for the fade in / fade out.")]
        public CanvasGroup fader;

        public float startDelay = 0.4f;
        public float fadeInDuration = 1.2f;
        public float holdAfterUnlock = 0.6f;
        public float fadeOutDuration = 0.8f;

        [Header("Title screen")]
        public string pressAnyKeyText = "PRESS ANY KEY";
        [Tooltip("Position of the prompt, in 1920x1080 units from the bottom of the screen.")]
        public float pressAnyKeyY = 150f;

        MainMenuTitleVideo _video;
        Text _prompt;

        void Awake()
        {
            Begun = false;
            _video = FindFirstObjectByType<MainMenuTitleVideo>();
        }

        void Start()
        {
            if (key) key.Unlocked += OnUnlocked;
            HideMenuExceptTitle();
            BuildPrompt();
            StartCoroutine(TitleScreen());
        }

        void OnDestroy()
        {
            if (key) key.Unlocked -= OnUnlocked;
        }

        IEnumerator TitleScreen()
        {
            if (fader)
            {
                fader.alpha = 1f;
                fader.blocksRaycasts = true;
                yield return new WaitForSecondsRealtime(startDelay);
                yield return Fade(1f, 0f, fadeInDuration);
                fader.blocksRaycasts = false;
            }

            // Prompt flickers in, then breathes until a key is pressed.
            float t = 0f;
            while (!AnyKeyPressed())
            {
                t += Time.unscaledDeltaTime;
                float a = t < 0.6f ? HudUi.Flicker(t, 0f, 0.6f, 2) : 0.55f + 0.45f * Mathf.Cos((t - 0.6f) * 2.2f);
                if (_prompt) _prompt.color = new Color(1f, 1f, 1f, a);
                yield return null;
            }

            if (_prompt) Destroy(_prompt.gameObject);
            if (_video) _video.Play();
            Begun = true;
        }

        /// <summary>Only the title video shows on the title screen; the sign, key and door appear with the intro.</summary>
        void HideMenuExceptTitle()
        {
            if (!_video) return;
            var stage = _video.transform.parent;
            if (!stage) return;
            foreach (Transform child in stage)
            {
                if (child == _video.transform) continue;
                if (!child.TryGetComponent<CanvasGroup>(out var g)) g = child.gameObject.AddComponent<CanvasGroup>();
                g.alpha = 0f;
            }
            StartCoroutine(RestoreOnBegin(stage));
        }

        IEnumerator RestoreOnBegin(Transform stage)
        {
            while (!Begun) yield return null;
            foreach (Transform child in stage)
                if (child != _video.transform && child.TryGetComponent<CanvasGroup>(out var g)) g.alpha = 1f;
        }

        void BuildPrompt()
        {
            var canvas = fader ? fader.transform.parent : (_video ? _video.transform.parent : transform);
            var rt = new GameObject("PressAnyKey", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(canvas, false);
            if (fader) rt.SetSiblingIndex(fader.transform.GetSiblingIndex()); // under the fader
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, pressAnyKeyY);
            rt.sizeDelta = new Vector2(800f, 60f);
            _prompt = rt.gameObject.AddComponent<Text>();
            _prompt.font = HudUi.Font;
            _prompt.fontSize = 22;
            _prompt.alignment = TextAnchor.MiddleCenter;
            _prompt.horizontalOverflow = HorizontalWrapMode.Overflow;
            _prompt.verticalOverflow = VerticalWrapMode.Overflow;
            _prompt.raycastTarget = false;
            _prompt.color = new Color(1f, 1f, 1f, 0f);
            _prompt.text = Spaced(pressAnyKeyText);
        }

        // "PRESS ANY KEY" -> "P R E S S   A N Y   K E Y" (tracked-out, like the menu sign lettering)
        static string Spaced(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s.ToUpperInvariant())
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(c == ' ' ? "  " : c.ToString());
            }
            return sb.ToString();
        }

        static bool AnyKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame)) return true;
            var g = Gamepad.current;
            if (g != null)
                foreach (var c in g.allControls)
                    if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame) return true;
            return false;
#else
            return Input.anyKeyDown;
#endif
        }

        void OnUnlocked() => StartCoroutine(LoadGame());

        IEnumerator LoadGame()
        {
            yield return new WaitForSecondsRealtime(holdAfterUnlock);
            if (fader)
            {
                fader.blocksRaycasts = true;
                yield return Fade(0f, 1f, fadeOutDuration);
            }
            SceneManager.LoadScene(gameScene);
        }

        IEnumerator Fade(float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                fader.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            fader.alpha = to;
        }
    }
}
