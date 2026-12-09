using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gaslighting
{
    /// <summary>
    /// Main menu flow (matches the Figma prototype):
    /// black screen -> fade in the menu -> player drags the key into the door -> fade out -> load the game.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Tooltip("Scene loaded once the key is in the door. Must be in Build Settings.")]
        public string gameScene = "CityLevels";

        public MainMenuKey key;
        [Tooltip("Full-screen black overlay used for the fade in / fade out.")]
        public CanvasGroup fader;

        public float startDelay = 0.4f;
        public float fadeInDuration = 1.2f;
        public float holdAfterUnlock = 0.6f;
        public float fadeOutDuration = 0.8f;

        void Start()
        {
            if (key) key.Unlocked += OnUnlocked;
            StartCoroutine(FadeIn());
        }

        void OnDestroy()
        {
            if (key) key.Unlocked -= OnUnlocked;
        }

        IEnumerator FadeIn()
        {
            if (!fader) yield break;
            fader.alpha = 1f;
            fader.blocksRaycasts = true;
            yield return new WaitForSecondsRealtime(startDelay);
            yield return Fade(1f, 0f, fadeInDuration);
            fader.blocksRaycasts = false;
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
