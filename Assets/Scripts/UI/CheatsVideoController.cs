using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Ashbound.Audio;

namespace Ashbound.UI
{
    /// <summary>
    /// Встроенный видеоплеер для фальшивой вкладки «Читы».
    /// Проигрывает локальный VideoClip на RenderTexture даже на паузе (UnscaledGameTime).
    /// </summary>
    public class CheatsVideoController : MonoBehaviour
    {
        public VideoPlayer videoPlayer;
        public AudioSource audioSource;
        public RawImage rawImage;
        public RenderTexture targetTexture;

        public bool IsOpen => gameObject.activeSelf;

        public void Open()
        {
            gameObject.SetActive(true);
            AudioController.Instance?.PauseMusic();

            if (targetTexture != null)
            {
                var prev = RenderTexture.active;
                RenderTexture.active = targetTexture;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = prev;
                if (rawImage != null) rawImage.texture = targetTexture;
            }

            if (videoPlayer != null)
            {
                videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                videoPlayer.isLooping = true;
                if (audioSource != null)
                {
                    audioSource.ignoreListenerPause = true;
                    audioSource.volume = 0.85f;
                    videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                    videoPlayer.EnableAudioTrack(0, true);
                    videoPlayer.SetTargetAudioSource(0, audioSource);
                }
                videoPlayer.Stop();
                videoPlayer.time = 0d;
                videoPlayer.Play();
            }
        }

        public void Close()
        {
            if (videoPlayer != null) videoPlayer.Stop();
            if (audioSource != null) audioSource.Stop();
            gameObject.SetActive(false);
            AudioController.Instance?.ResumeMusic();
        }
    }
}
