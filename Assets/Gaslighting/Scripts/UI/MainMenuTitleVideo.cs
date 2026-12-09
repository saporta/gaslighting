using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Gaslighting
{
    /// <summary>
    /// Plays the GASLIGHT title clip once into a RawImage, then holds its last frame (freeze frame).
    /// </summary>
    [RequireComponent(typeof(VideoPlayer), typeof(RawImage))]
    public class MainMenuTitleVideo : MonoBehaviour
    {
        public int width = 1920;
        public int height = 1080;

        VideoPlayer m_Player;
        RenderTexture m_Texture;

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
            m_Player.Play();
        }

        // Pausing on the end keeps the last decoded frame in the texture.
        void Freeze(VideoPlayer vp) => vp.Pause();

        void OnDestroy()
        {
            if (m_Player) m_Player.loopPointReached -= Freeze;
            if (m_Texture) m_Texture.Release();
        }
    }
}
