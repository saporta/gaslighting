using UnityEngine;

namespace Gaslighting
{
    /// <summary>The camera's three set zoom levels (sizes are on the camera rig), or a custom size.</summary>
    public enum ZoomLevel { FullyIn, Mid, FullyOut, Custom }

    /// <summary>
    /// "When this happens, smoothly zoom the camera." Shown as a Camera Zoom section on doors, lamps and switches;
    /// tick Change Zoom and pick a level.
    /// </summary>
    [System.Serializable]
    public class CameraZoomChange
    {
        [Tooltip("Zoom the camera when this happens.")]
        public bool changeZoom = false;
        [Tooltip("Fully In / Mid / Fully Out use the sizes set on the camera rig (IsometricCameraFollow).")]
        public ZoomLevel level = ZoomLevel.Custom;
        [Tooltip("Camera size for Custom: smaller = closer in, bigger = further out.")]
        [Range(3f, 30f)] public float size = 9f;
        [Tooltip("Seconds for the smooth zoom (doors always zoom instantly, while the screen is black).")]
        [Min(0f)] public float seconds = 1.5f;

        /// <param name="instant">Jump straight to the new zoom (e.g. while the screen is black going through a door).</param>
        public void Apply(bool instant = false)
        {
            if (!changeZoom) return;
            var cam = Object.FindFirstObjectByType<IsometricCameraFollow>();
            if (!cam) return;
            cam.ZoomTo(level == ZoomLevel.Custom ? size : cam.SizeFor(level), instant ? 0f : seconds);
        }

        public void Set(ZoomLevel level, float seconds = 1.5f)
        {
            changeZoom = true;
            this.level = level;
            this.seconds = seconds;
        }
    }
}
