using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Gaslighting
{
    /// <summary>
    /// Intro timeline for the main menu sign.
    /// Draw   – a line image traces itself in (Image fill, like a trim path), ease in-out.
    /// Reveal – text wipes in from the left, ease in-out.
    /// Flicker – blinks on/off a few times, then stays on.
    /// Fade   – alpha 0 -> 1, ease in-out.
    /// Times are seconds from when the player presses a key on the title screen (<see cref="MainMenuController.Begun"/>).
    /// </summary>
    public class MainMenuIntro : MonoBehaviour
    {
        public enum Kind { Draw, Reveal, Flicker, Fade }

        [Serializable]
        public class Step
        {
            public Image target;
            public Kind kind = Kind.Draw;
            public float start;
            public float duration = 0.5f;
            [Tooltip("Flicker only: number of off-blinks before staying on.")]
            public int flickers = 2;
        }

        public List<Step> steps = new();
        [Tooltip("Optional: becomes draggable only once the intro is over.")]
        public MainMenuKey key;

        public bool IsDone { get; private set; }

        void Awake()
        {
            // Hide everything before the first frame renders.
            foreach (var s in steps)
            {
                if (!s.target) continue;
                if (s.kind is Kind.Draw or Kind.Reveal) s.target.fillAmount = 0f;
                else SetAlpha(s.target, 0f);
            }
            SetKeyInteractable(false);
        }

        IEnumerator Start()
        {
            while (!MainMenuController.Begun) yield return null;
            float end = 0f;
            foreach (var s in steps)
            {
                if (!s.target) continue;
                StartCoroutine(Run(s));
                end = Mathf.Max(end, s.start + s.duration);
            }
            yield return new WaitForSecondsRealtime(end);
            IsDone = true;
            SetKeyInteractable(true);
        }

        IEnumerator Run(Step s)
        {
            if (s.start > 0f) yield return new WaitForSecondsRealtime(s.start);

            if (s.kind == Kind.Flicker)
            {
                yield return Flicker(s);
                yield break;
            }

            for (float t = 0f; t < s.duration; t += Time.unscaledDeltaTime)
            {
                Apply(s, EaseInOut(t / s.duration));
                yield return null;
            }
            Apply(s, 1f);
        }

        static void Apply(Step s, float v)
        {
            if (s.kind is Kind.Draw or Kind.Reveal) s.target.fillAmount = v;
            else SetAlpha(s.target, v);
        }

        static IEnumerator Flicker(Step s)
        {
            // on / off pattern, with the gaps getting shorter, then it stays lit
            int blinks = Mathf.Max(1, s.flickers);
            float slot = s.duration / (blinks * 2 + 1);
            for (int i = 0; i < blinks; i++)
            {
                SetAlpha(s.target, 1f);
                yield return new WaitForSecondsRealtime(slot * (i == 0 ? 0.6f : 1f));
                SetAlpha(s.target, 0.08f);
                yield return new WaitForSecondsRealtime(slot);
            }
            SetAlpha(s.target, 1f);
        }

        // Cubic ease in-out
        static float EaseInOut(float x)
        {
            x = Mathf.Clamp01(x);
            return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
        }

        static void SetAlpha(Graphic g, float a)
        {
            var c = g.color;
            c.a = a;
            g.color = c;
        }

        void SetKeyInteractable(bool on)
        {
            if (!key) return;
            if (key.TryGetComponent<Graphic>(out var g)) g.raycastTarget = on;
        }
    }
}
