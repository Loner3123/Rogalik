using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Ashbound.Core;
using Ashbound.Audio;

namespace Ashbound.UI
{
    /// <summary>
    /// Управляет окном настроек (громкость, экран, VSync, тряска камеры, цифры урона)
    /// в главном меню и в меню паузы.
    /// </summary>
    public class SettingsPanelController : MonoBehaviour
    {
        [Header("Аудио")]
        public Slider masterSlider;
        public TextMeshProUGUI masterValueText;
        public Slider musicSlider;
        public TextMeshProUGUI musicValueText;
        public Slider sfxSlider;
        public TextMeshProUGUI sfxValueText;

        [Header("Видео и игровой процесс")]
        public TextMeshProUGUI fullscreenValueText;
        public TextMeshProUGUI vsyncValueText;
        public TextMeshProUGUI shakeValueText;
        public TextMeshProUGUI damageTextValueText;

        private bool suppressingCallbacks = false;

        void OnEnable()
        {
            RefreshUI();
        }

        public void RefreshUI()
        {
            GameSettings.EnsureLoaded();
            suppressingCallbacks = true;

            if (masterSlider != null) masterSlider.value = GameSettings.MasterVolume;
            if (musicSlider != null) musicSlider.value = GameSettings.MusicVolume;
            if (sfxSlider != null) sfxSlider.value = GameSettings.SfxVolume;

            suppressingCallbacks = false;
            UpdateValueLabels();
        }

        private void UpdateValueLabels()
        {
            if (masterValueText != null)
                masterValueText.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
            if (musicValueText != null)
                musicValueText.text = $"{Mathf.RoundToInt(GameSettings.MusicVolume * 100f)}%";
            if (sfxValueText != null)
                sfxValueText.text = $"{Mathf.RoundToInt(GameSettings.SfxVolume * 100f)}%";

            if (fullscreenValueText != null)
                fullscreenValueText.text = GameSettings.Fullscreen ? "<color=#88ee99>НА ВЕСЬ ЭКРАН</color>" : "<color=#ffdd88>В ОКНЕ (1280×720)</color>";
            if (vsyncValueText != null)
                vsyncValueText.text = GameSettings.VSync ? "<color=#88ee99>ВКЛ</color>" : "<color=#bbbbcc>ВЫКЛ</color>";
            if (shakeValueText != null)
                shakeValueText.text = GameSettings.ScreenShake ? "<color=#88ee99>ВКЛ</color>" : "<color=#bbbbcc>ВЫКЛ</color>";
            if (damageTextValueText != null)
                damageTextValueText.text = GameSettings.DamageNumbers ? "<color=#88ee99>ВКЛ</color>" : "<color=#bbbbcc>ВЫКЛ</color>";
        }

        public void OnMasterChanged(float val)
        {
            if (suppressingCallbacks) return;
            GameSettings.SetMasterVolume(val);
            UpdateValueLabels();
        }

        public void OnMusicChanged(float val)
        {
            if (suppressingCallbacks) return;
            GameSettings.SetMusicVolume(val);
            UpdateValueLabels();
        }

        public void OnSfxChanged(float val)
        {
            if (suppressingCallbacks) return;
            GameSettings.SetSfxVolume(val);
            UpdateValueLabels();
            AudioController.Instance?.PlaySFX("UIClick", 0.65f, 0f, 0.16f);
        }

        public void OnToggleFullscreen()
        {
            GameSettings.SetFullscreen(!GameSettings.Fullscreen);
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            UpdateValueLabels();
        }

        public void OnToggleVSync()
        {
            GameSettings.SetVSync(!GameSettings.VSync);
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            UpdateValueLabels();
        }

        public void OnToggleShake()
        {
            GameSettings.SetScreenShake(!GameSettings.ScreenShake);
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            UpdateValueLabels();
        }

        public void OnToggleDamageNumbers()
        {
            GameSettings.SetDamageNumbers(!GameSettings.DamageNumbers);
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            UpdateValueLabels();
        }

        public void OnResetDefaultsClicked()
        {
            GameSettings.ResetDefaults();
            AudioController.Instance?.PlaySFX("UIConfirm", 0.75f);
            RefreshUI();
        }
    }
}
