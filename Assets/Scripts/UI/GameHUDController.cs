using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Ashbound.Core;
using Ashbound.Data;
using Ashbound.Audio;
using Ashbound.Arena;
using Ashbound.Enemies;
using Ashbound.Player;

namespace Ashbound.UI
{
    /// <summary>
    /// Внутриигровой интерфейс: XP-шкала, HP/Dash/Оружие/Таймер, карточки мутаций, пауза, поражение и победа.
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        public static GameHUDController Instance { get; private set; }

        [Header("Верхний HUD")]
        public Image xpFill;
        public TextMeshProUGUI levelText;
        public TextMeshProUGUI biomeTimerText;
        public TextMeshProUGUI statsCounterText;
        public Image hpFill;
        public TextMeshProUGUI hpText;
        public Image dashFill;
        public TextMeshProUGUI weaponsSummaryText;
        public TextMeshProUGUI bannerText;

        [Header("Панель Босса")]
        public GameObject bossBarRoot;
        public TextMeshProUGUI bossNameText;
        public Image bossHpFill;

        [Header("Выбор мутации (Level-Up)")]
        public GameObject draftPanel;
        public TextMeshProUGUI draftTitleText;
        public Button[] draftButtons = new Button[3];
        public TextMeshProUGUI[] draftTexts = new TextMeshProUGUI[3];
        public Button rerollBtn;
        public TextMeshProUGUI rerollBtnText;

        [Header("Пауза / Настройки / Поражение / Победа")]
        public GameObject pausePanel;
        public GameObject settingsPanel;
        public CheatsVideoController cheatsVideoPanel;
        public GameObject gameOverPanel;
        public TextMeshProUGUI gameOverStatsText;
        public GameObject victoryPanel;
        public TextMeshProUGUI victoryStatsText;

        private float bannerTimer = 0f;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            if (draftPanel != null) draftPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (cheatsVideoPanel != null) cheatsVideoPanel.gameObject.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
        }

        void Update()
        {
            RefreshHUD();

            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.unscaledDeltaTime;
                if (bannerTimer <= 0f && bannerText != null) bannerText.gameObject.SetActive(false);
            }

            if (draftPanel != null && draftPanel.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) ArenaDirector.Instance?.SelectDraftOption(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) ArenaDirector.Instance?.SelectDraftOption(1);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) ArenaDirector.Instance?.SelectDraftOption(2);
                else if (Input.GetKeyDown(KeyCode.R)) ArenaDirector.Instance?.RerollDraft();
                return;
            }

            if ((gameOverPanel == null || !gameOverPanel.activeSelf) && (victoryPanel == null || !victoryPanel.activeSelf))
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
                {
                    if (cheatsVideoPanel != null && cheatsVideoPanel.IsOpen)
                    {
                        OnCloseCheatsClicked();
                    }
                    else if (settingsPanel != null && settingsPanel.activeSelf)
                    {
                        OnCloseSettingsClicked();
                    }
                    else
                    {
                        TogglePause();
                    }
                }
            }
        }

        private void RefreshHUD()
        {
            var s = GameSession.EnsureExists();
            if (xpFill != null) xpFill.fillAmount = (float)s.playerXp / Mathf.Max(1, s.xpToNext);
            if (levelText != null) levelText.text = $"УР. {s.playerLevel}";

            if (hpFill != null) hpFill.fillAmount = s.currentHp / Mathf.Max(1f, s.MaxHp);
            if (hpText != null) hpText.text = $"HP {Mathf.CeilToInt(s.currentHp)}/{Mathf.RoundToInt(s.MaxHp)}";

            if (dashFill != null && PlayerController.Instance != null)
            {
                dashFill.fillAmount = PlayerController.Instance.DashReadyRatio;
            }

            if (statsCounterText != null)
            {
                statsCounterText.text = $"Убито: {s.runKills}  |  <color=#ffbb55>Осколки: +{s.runShardsEarned}</color>";
            }

            if (weaponsSummaryText != null)
            {
                var parts = new List<string>();
                foreach (var w in s.weapons)
                {
                    if (GameCatalog.WeaponMap.TryGetValue(w.weaponId, out var def))
                    {
                        string lvCol = w.level >= 5 ? "#ffdd55" : "#ccddee";
                        parts.Add($"<color={lvCol}>{def.displayName} (Ур.{w.level})</color>");
                    }
                }
                weaponsSummaryText.text = string.Join("  •  ", parts);
            }

            var dir = ArenaDirector.Instance;
            if (dir != null && biomeTimerText != null)
            {
                string loop = s.loopCount > 0 ? $" [LOOP +{s.loopCount}]" : "";
                if (dir.BossDefeated)
                {
                    string hint = "";
                    if (ArenaInteractable.ActivePortal != null && PlayerController.Instance != null)
                    {
                        Vector2 d = ArenaInteractable.ActivePortal.transform.position - PlayerController.Instance.transform.position;
                        if (d.magnitude > 4f) hint = $" ({GetCompassArrow(d)} {Mathf.RoundToInt(d.magnitude)}м)";
                    }
                    biomeTimerText.text = $"<color=#66eeff>ПОРТАЛ ОТКРЫТ{loop}{hint}</color>";
                }
                else if (dir.BossSpawned)
                {
                    string hint = "";
                    if (dir.ActiveBoss != null && PlayerController.Instance != null)
                    {
                        Vector2 d = dir.ActiveBoss.transform.position - PlayerController.Instance.transform.position;
                        if (d.magnitude > 7f) hint = $" ({GetCompassArrow(d)} {Mathf.RoundToInt(d.magnitude)}м)";
                    }
                    biomeTimerText.text = $"<color=#ff4455>БОСС БИОМА {dir.biomeIndex}{loop}{hint}</color>";
                }
                else
                {
                    int el = Mathf.FloorToInt(dir.WaveElapsedSeconds);
                    int tot = Mathf.RoundToInt(dir.WaveDurationTotal);
                    int tier = dir.CurrentMinuteTier + 1;
                    biomeTimerText.text = $"БИОМ {dir.biomeIndex}{loop}  —  {el / 60:00}:{el % 60:00} / {tot / 60:00}:{tot % 60:00}  <color=#ffbb55>[Орда {tier}/5]</color>";
                }
            }
        }

        private static string GetCompassArrow(Vector2 v)
        {
            float deg = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
            if (deg < 0f) deg += 360f;
            string[] arrows = { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" };
            int idx = Mathf.RoundToInt(deg / 45f) % 8;
            return arrows[idx];
        }

        public void ShowBanner(string text)
        {
            if (bannerText == null) return;
            bannerText.gameObject.SetActive(true);
            bannerText.text = text;
            bannerTimer = 3.2f;
        }

        public void UpdateBossBar(EnemyController boss)
        {
            if (bossBarRoot == null || boss == null) return;
            bossBarRoot.SetActive(true);
            if (bossNameText != null && boss.def != null) bossNameText.text = boss.def.displayName.ToUpper();
            if (bossHpFill != null) bossHpFill.fillAmount = Mathf.Clamp01(boss.currentHp / Mathf.Max(1f, boss.maxHp));
        }

        public void HideBossBar()
        {
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
        }

        public void ShowDraftCards(List<DraftOption> options, string title)
        {
            if (draftPanel == null) return;
            draftPanel.SetActive(true);
            if (draftTitleText != null) draftTitleText.text = title;

            for (int i = 0; i < 3; i++)
            {
                bool has = i < options.Count;
                if (draftButtons[i] != null) draftButtons[i].gameObject.SetActive(has);
                if (has && draftTexts[i] != null)
                {
                    var o = options[i];
                    draftTexts[i].text = $"<size=14>{o.tagText}</size>\n\n<b><size=20>{o.title}</size></b>\n\n{o.description}\n\n<color=#aaaaaa>[Клавиша {i + 1}]</color>";
                }
            }

            if (rerollBtn != null && rerollBtnText != null)
            {
                int left = GameSession.EnsureExists().rerollsLeft;
                rerollBtn.interactable = left > 0;
                rerollBtnText.text = $"ПЕРЕБРОСИТЬ [R] ({left})";
            }
        }

        public void HideDraftCards()
        {
            if (draftPanel != null) draftPanel.SetActive(false);
        }

        public void OnDraftCardClicked(int idx) => ArenaDirector.Instance?.SelectDraftOption(idx);
        public void OnRerollClicked() => ArenaDirector.Instance?.RerollDraft();

        public void TogglePause()
        {
            if (pausePanel == null) return;
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (cheatsVideoPanel != null && cheatsVideoPanel.IsOpen) cheatsVideoPanel.Close();
            bool next = !pausePanel.activeSelf;
            pausePanel.SetActive(next);
            Time.timeScale = next ? 0f : 1f;
            AudioController.Instance?.PlaySFX("UIClick", 0.7f);
        }

        public void OnOpenSettingsClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.7f);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void OnCloseSettingsClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.7f);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(true);
        }

        public void OnCheatsClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.7f);
            if (pausePanel != null) pausePanel.SetActive(false);
            cheatsVideoPanel?.Open();
        }

        public void OnCloseCheatsClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.7f);
            if (cheatsVideoPanel != null) cheatsVideoPanel.Close();
            if (pausePanel != null) pausePanel.SetActive(true);
        }

        public void ShowGameOverScreen()
        {
            if (gameOverPanel == null) return;
            gameOverPanel.SetActive(true);
            var s = GameSession.EnsureExists();
            int mins = Mathf.FloorToInt(s.runTimeSeconds / 60f);
            int secs = Mathf.FloorToInt(s.runTimeSeconds % 60f);
            if (gameOverStatsText != null)
            {
                gameOverStatsText.text =
                    $"Биом: {s.currentBiome}/4{(s.loopCount > 0 ? $" (Loop +{s.loopCount})" : "")}\n" +
                    $"Уровень: {s.playerLevel}  |  Убито врагов: {s.runKills}\n" +
                    $"Время: {mins:00}:{secs:00}  |  Собрано Осколков: <color=#ffbb55>+{s.runShardsEarned}</color>";
            }
        }

        public void ShowVictoryChoiceScreen()
        {
            Time.timeScale = 0f;
            if (victoryPanel == null) return;
            victoryPanel.SetActive(true);
            var s = GameSession.EnsureExists();
            int mins = Mathf.FloorToInt(s.runTimeSeconds / 60f);
            int secs = Mathf.FloorToInt(s.runTimeSeconds % 60f);
            if (victoryStatsText != null)
            {
                victoryStatsText.text =
                    $"Владыка Затмения повержен! Трон Разлома пал!\n\n" +
                    $"Уровень: {s.playerLevel}  |  Убито: {s.runKills}  |  Время: {mins:00}:{secs:00}\n" +
                    $"Заработано Осколков: <color=#ffdd55>+{s.runShardsEarned}</color> (всего: {s.Profile.shards})\n\n" +
                    "<i>Вы можете завершить забег или войти в бесконечный <b>LOOP</b> с усиленными врагами и наградами!</i>";
            }
        }

        public void OnEnterLoopClicked()
        {
            AudioController.Instance?.PlaySFX("Portal", 0.85f);
            ArenaDirector.Instance?.StartNextLoop();
        }

        public void OnRetryClicked()
        {
            Time.timeScale = 1f;
            AudioController.Instance?.PlaySFX("UIConfirm", 0.8f);
            GameSession.EnsureExists().StartNewRun();
            SceneManager.LoadScene("Stage_1");
        }

        public void OnMainMenuClicked()
        {
            Time.timeScale = 1f;
            AudioController.Instance?.PlaySFX("UIClick", 0.7f);
            SceneManager.LoadScene("MainMenu");
        }
    }
}
