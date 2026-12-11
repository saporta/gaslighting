using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Gaslighting
{
    /// <summary>
    /// Shows the GASLIGHT title clip's first frame until <see cref="Play"/> is called (the main menu's
    /// "press any key"), then plays it once into a RawImage and holds its last frame (freeze frame).
    /// </summary>
    [RequireComponent(typeof(VideoPlayer), typeof(RawImage))]
    public class MainMenuTitleVideo : MonoBehaviour
    {
        public int width = 1920;
        public int height = 1080;

        VideoPlayer m_Player;
        RenderTexture m_Texture;
        bool m_PlayRequested;

        public bool IsPlaying => m_PlayRequested;

        void Awake()
        {
            m_Texture = new RenderTexture(width, height, 0) { name = "TitleVideoRT" };
            m_Texture.Create();
            // Start black so nothing flashes before the first frame is decoded.
            var prev = RenderTexture.active;
            RenderTexture.active = m_Texture;
            GL.Clear(false, true, Color.black);
            RenderTexture.active = prev;

            GetComponent<RawImage>().texture = m_Texture;

            m_Player = GetComponent<VideoPlayer>();
            m_Player.renderMode = VideoRenderMode.RenderTexture;
            m_Player.targetTexture = m_Texture;
            m_Player.isLooping = false;
            m_Player.audioOutputMode = VideoAudioOutputMode.None;
            m_Player.loopPointReached += Freeze;

            // Decode just the first frame and hold it there until Play().
            m_Player.sendFrameReadyEvents = true;
            m_Player.frameReady += OnFirstFrame;
            m_Player.Play();
        }

        void OnFirstFrame(VideoPlayer vp, long frame)
        {
            vp.frameReady -= OnFirstFrame;
            vp.sendFrameReadyEvents = false;
            if (!m_PlayRequested) vp.Pause();
        }

        /// <summary>Start the clip from its first frame.</summary>
        public void Play()
        {
            if (m_PlayRequested) return;
            m_PlayRequested = true;
            if (m_Player) m_Player.Play();
        }

        // Pausing on the end keeps the last decoded frame in the texture.
        void Freeze(VideoPlayer vp) => vp.Pause();

        void OnDestroy()
        {
            if (m_Player)
            {
                m_Player.loopPointReached -= Freeze;
                m_Player.frameReady -= OnFirstFrame;
            }
            if (m_Texture) m_Texture.Release();
        }
    }
}
