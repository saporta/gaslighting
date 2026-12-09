using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Gaslighting
{
    /// <summary>Tiny input wrapper: WASD / arrows / left stick to move, E / gamepad South to interact, mouse wheel to zoom.</summary>
    public static class GameInput
    {
        /// <summary>True while a full-screen UI (e.g. the name tag) is open: movement, interact and zoom read as idle.</summary>
        public static bool Blocked { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Blocked = false;

        public static Vector2 Move()
        {
            Vector2 v = Vector2.zero;
            if (Blocked) return v;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1;
            }
            var gp = Gamepad.current;
            if (gp != null) v += gp.leftStick.ReadValue();
#else
            v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            return Vector2.ClampMagnitude(v, 1f);
        }

        public static bool InteractPressed()
        {
            if (Blocked || LampCutscene.Playing) return false; // no interacting during cutscenes / full-screen UI
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }

        /// <summary>-1 zoom in, +1 zoom out, 0 none.</summary>
        public static float ZoomDelta()
        {
            if (Blocked) return 0f;
#if ENABLE_INPUT_SYSTEM
            float y = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
            float y = Input.mouseScrollDelta.y;
#endif
            return Mathf.Approximately(y, 0f) ? 0f : -Mathf.Sign(y);
        }
    }
}
