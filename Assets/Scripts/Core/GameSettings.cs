using UnityEngine;
using Ashbound.Audio;

namespace Ashbound.Core
{
    /// <summary>
    /// Хранит и применяет пользовательские настройки звука, экрана и визуальных эффектов (через PlayerPrefs).
    /// </summary>
    public static class GameSettings
    {
        private const string KeyMaster = "ash_set_master";
        private const string KeyMusic = "ash_set_music";
        private const string KeySfx = "ash_set_sfx";
        private const string KeyFullscreen = "ash_set_fullscreen";
        private const string KeyVSync = "ash_set_vsync";
        private const string KeyShake = "ash_set_shake";
        private const string KeyDamageText = "ash_set_dmgtext";

        private static bool loaded = false;

        public static float MasterVolume { get; private set; } = 1.0f;
        public static float MusicVolume { get; private set; } = 0.70f;
        public static float SfxVolume { get; private set; } = 0.80f;
        public static bool Fullscreen { get; private set; } = true;
        public static bool VSync { get; private set; } = true;
        public static bool ScreenShake { get; private set; } = true;
        public static bool DamageNumbers { get; private set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeOnBoot()
        {
            EnsureLoaded();
            ApplyAudio();
            ApplyGraphics(applyDisplayMode: PlayerPrefs.HasKey(KeyFullscreen));
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, 1.0f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, 0.70f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 0.80f));
            Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;
            VSync = PlayerPrefs.GetInt(KeyVSync, 1) == 1;
            ScreenShake = PlayerPrefs.GetInt(KeyShake, 1) == 1;
            DamageNumbers = PlayerPrefs.GetInt(KeyDamageText, 1) == 1;
        }

        public static void SetMasterVolume(float val)
        {
            EnsureLoaded();
            MasterVolume = Mathf.Clamp01(val);
            PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
            PlayerPrefs.Save();
            ApplyAudio();
        }

        public static void SetMusicVolume(float val)
        {
            EnsureLoaded();
            MusicVolume = Mathf.Clamp01(val);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            PlayerPrefs.Save();
            ApplyAudio();
        }

        public static void SetSfxVolume(float val)
        {
            EnsureLoaded();
            SfxVolume = Mathf.Clamp01(val);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.Save();
            ApplyAudio();
        }

        public static void SetFullscreen(bool enabled)
        {
            EnsureLoaded();
            Fullscreen = enabled;
            PlayerPrefs.SetInt(KeyFullscreen, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphics(applyDisplayMode: true);
        }

        public static void SetVSync(bool enabled)
        {
            EnsureLoaded();
            VSync = enabled;
            PlayerPrefs.SetInt(KeyVSync, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphics(applyDisplayMode: false);
        }

        public static void SetScreenShake(bool enabled)
        {
            EnsureLoaded();
            ScreenShake = enabled;
            PlayerPrefs.SetInt(KeyShake, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetDamageNumbers(bool enabled)
        {
            EnsureLoaded();
            DamageNumbers = enabled;
            PlayerPrefs.SetInt(KeyDamageText, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void ResetDefaults()
        {
            MasterVolume = 1.0f;
            MusicVolume = 0.70f;
            SfxVolume = 0.80f;
            Fullscreen = true;
            VSync = true;
            ScreenShake = true;
            DamageNumbers = true;

            PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.SetInt(KeyFullscreen, 1);
            PlayerPrefs.SetInt(KeyVSync, 1);
            PlayerPrefs.SetInt(KeyShake, 1);
            PlayerPrefs.SetInt(KeyDamageText, 1);
            PlayerPrefs.Save();

            ApplyAudio();
            ApplyGraphics(applyDisplayMode: true);
        }

        public static void ApplyAudio()
        {
            AudioListener.volume = MasterVolume;
            AudioController.Instance?.ApplyVolume();
        }

        private static void ApplyGraphics(bool applyDisplayMode)
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : 144;

            if (applyDisplayMode)
            {
                if (Fullscreen)
                {
                    int w = Display.main != null ? Display.main.systemWidth : Screen.currentResolution.width;
                    int h = Display.main != null ? Display.main.systemHeight : Screen.currentResolution.height;
                    Screen.SetResolution(Mathf.Max(1280, w), Mathf.Max(720, h), FullScreenMode.FullScreenWindow);
                }
                else
                {
                    Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                }
            }
        }

        public static void OpenFakeCheats()
        {
            AudioController.Instance?.PlaySFX("UIConfirm", 0.8f);
            Application.OpenURL("https://www.youtube.com/watch?v=t_k_UDMNVEo");
        }
    }
}
