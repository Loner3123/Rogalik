using System;
using System.Collections.Generic;
using UnityEngine;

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
                bgmSource.volume = 0.42f;
            }
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.loop = false;
                sfxSource.volume = 0.72f;
            }

            sfxLookup.Clear();
            foreach (var nc in sfxList)
            {
                if (!string.IsNullOrEmpty(nc.key) && nc.clip != null)
                {
                    sfxLookup[nc.key] = nc.clip;
                }
            }
        }

        public void PlayMusic(AudioClip clip, bool loop = true)
        {
            if (bgmSource == null || clip == null) return;
            if (bgmSource.clip == clip && bgmSource.isPlaying && bgmSource.loop == loop) return;
            bgmSource.loop = loop;
            bgmSource.clip = clip;
            bgmSource.Play();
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
            if (bgmSource != null) bgmSource.Stop();
            if (victoryFanfare != null && sfxSource != null)
            {
                sfxSource.pitch = 1f;
                sfxSource.PlayOneShot(victoryFanfare, 0.9f);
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
