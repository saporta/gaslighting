using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// The one place that sets how much colour comes back into the B&amp;W picture
    /// (the noir compositor's global <c>_GaslightingSaturationBoost</c>).
    /// Several things can ask for colour at once (a cutscene, a nearby poster); the strongest wins.
    /// </summary>
    public static class ScreenSaturation
    {
        public enum Source { Cutscene, Posters }

        static readonly int ID_Boost = Shader.PropertyToID("_GaslightingSaturationBoost");
        static readonly float[] s_Values = new float[System.Enum.GetValues(typeof(Source)).Length];

        public static void Set(Source source, float value)
        {
            s_Values[(int)source] = Mathf.Max(0f, value);
            Apply();
        }

        public static float Get(Source source) => s_Values[(int)source];

        /// <summary>The colour amount currently on screen.</summary>
        public static float Current
        {
            get
            {
                float m = 0f;
                foreach (float v in s_Values) m = Mathf.Max(m, v);
                return m;
            }
        }

        static void Apply() => Shader.SetGlobalFloat(ID_Boost, Current);

        // Globals survive between Play sessions in the editor: start clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAll()
        {
            System.Array.Clear(s_Values, 0, s_Values.Length);
            Apply();
        }
    }
}
