using System;
using System.Collections.Generic;
using UnityEngine;
using Ashbound.Core;

namespace Ashbound.Audio
{
    [Serializable]
    public class NamedClip
    {
        public string key;
        public AudioClip clip;
    }

    /// <summary>
    /// Управляет фоновой музыкой биомов, босса, фанфарой победы (FF7) и всеми CC0 SFX.
    /// </summary>
    public class AudioController : MonoBehaviour
    {
        public static AudioController Instance { get; private set; }

        [Header("Источники")]
        public AudioSource bgmSource;
        public AudioSource sfxSource;

        [Header("OST")]
        public AudioClip menuMusic;
        public AudioClip[] biomeMusic; // 0..3 -> Biome 1..4
        public AudioClip bossMusic;
        public AudioClip victoryFanfare;

        [Header("Звуковые эффекты (CC0)")]
        public List<NamedClip> sfxList = new List<NamedClip>();
        private readonly Dictionary<string, AudioClip> sfxLookup = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> lastPlayedTime = new Dictionary<string, float>();

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.loop = true;
            }
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.loop = false;
            }

            GameSettings.EnsureLoaded();
            ApplyVolume();

            sfxLookup.Clear();
            foreach (var nc in sfxList)
            {
                if (!string.IsNullOrEmpty(nc.key) && nc.clip != null)
                {
                    sfxLookup[nc.key] = nc.clip;
                }
            }
        }

        public void ApplyVolume()
        {
            AudioListener.volume = GameSettings.MasterVolume;
            if (bgmSource != null) bgmSource.volume = 0.60f * GameSettings.MusicVolume;
            if (sfxSource != null) sfxSource.volume = 0.90f * GameSettings.SfxVolume;
        }

        public void PlayMusic(AudioClip clip, bool loop = true)
        {
            if (bgmSource == null || clip == null) return;
            if (bgmSource.clip == clip && bgmSource.isPlaying && bgmSource.loop == loop) return;
            bgmSource.loop = loop;
            bgmSource.clip = clip;
            bgmSource.Play();
        }

        public void PauseMusic()
        {
            if (bgmSource != null && bgmSource.isPlaying) bgmSource.Pause();
        }

        public void ResumeMusic()
        {
            if (bgmSource != null && bgmSource.clip != null && !bgmSource.isPlaying) bgmSource.UnPause();
        }

        public void PlayMenuMusic() => PlayMusic(menuMusic, true);

        public void PlayBiomeMusic(int biomeIndex)
        {
            if (biomeMusic == null || biomeMusic.Length == 0) return;
            int idx = Mathf.Clamp(biomeIndex - 1, 0, biomeMusic.Length - 1);
            PlayMusic(biomeMusic[idx], true);
        }

        public void PlayBossMusic() => PlayMusic(bossMusic, true);

        public void PlayVictoryFanfare()
        {
            if (bgmSource == null) return;
            bgmSource.Stop();
            if (victoryFanfare != null)
            {
                bgmSource.loop = false;
                bgmSource.clip = victoryFanfare;
                bgmSource.Play();
            }
        }

        public void PlaySFX(string key, float volume = 0.75f, float pitchJitter = 0f, float minInterval = 0.03f)
        {
            if (sfxSource == null || !sfxLookup.TryGetValue(key, out var clip) || clip == null) return;
            float now = Time.unscaledTime;
            if (lastPlayedTime.TryGetValue(key, out float prev) && now - prev < minInterval) return;
            lastPlayedTime[key] = now;

            sfxSource.pitch = pitchJitter > 0f ? 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter) : 1f;
            sfxSource.PlayOneShot(clip, volume);
        }
    }
}
