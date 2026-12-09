using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Shows the "{E} LABEL" interaction prompt (see <see cref="PromptUI"/>) above the player while called every frame.
    /// Text like "[E] Activate lamp" becomes key "{E}" + label "ACTIVATE LAMP". Safe to call from OnGUI or Update.
    /// </summary>
    public static class InteractionPrompt
    {
        public static void Draw(Vector3 worldPos, string text)
        {
            if (GameInput.Blocked) return;
            if (Event.current != null && Event.current.type != EventType.Repaint) return;
            PromptUI.Request(worldPos, text);
        }
    }
}
