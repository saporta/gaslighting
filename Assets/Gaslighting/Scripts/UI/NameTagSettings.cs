using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// What the name-tag card shows and how it swings. The asset lives at Resources/NameTagSettings
    /// (select it in the Project window to edit it in the Inspector).
    /// </summary>
    [CreateAssetMenu(menuName = "Gaslighting/Name Tag Settings", fileName = "NameTagSettings")]
    public class NameTagSettings : ScriptableObject
    {
        [Header("When")]
        [Tooltip("Show the card once per session, when the first level with a player loads (after the main menu).")]
        public bool showOnGameStart = true;

        [Header("Card content")]
        [Tooltip("Picture for the empty square on the card (181 x 206 in the design).")]
        public Sprite photo;
        public string role = "Electrician";
        [TextArea] public string company = "Services provided\nby GSLtR Corp";
        public string idLabel = "Identity number";
        public string idNumber = "0030011933";

        [Header("Look")]
        [Tooltip("How dark the frozen game behind the card gets (1 = fully black like the Figma frame).")]
        [Range(0f, 1f)] public float backgroundOpacity = 0.9f;

        [Header("Swing")]
        [Tooltip("Angle (degrees) the card arrives at before it swings to rest.")]
        public float startAngle = 24f;
        [Tooltip("Swings per second.")]
        public float swingFrequency = 0.75f;
        [Tooltip("How quickly the swing settles (0 = forever, 1 = no swing).")]
        [Range(0.02f, 1f)] public float swingDamping = 0.13f;
        [Tooltip("Seconds the card takes to drop in from above the screen.")]
        public float dropTime = 0.55f;
    }
}
