using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Ashbound.Core;
using Ashbound.Data;
using Ashbound.Audio;

namespace Ashbound.UI
{
    /// <summary>
    /// Главное меню ASHBOUND: выбор и открытие 4 героев, Алтарь мета-прокачки за Осколки,
    /// Бестиарий врагов/оружия и старт забега.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        public TextMeshProUGUI profileSummaryText;
        public TextMeshProUGUI selectedHeroText;

        [Header("Вкладки меню")]
        public GameObject altarPanel;
        public GameObject bestiaryPanel;
        public GameObject guidePanel;
        public GameObject settingsPanel;
        public CheatsVideoController cheatsVideoPanel;

        [Header("Контейнеры динамических списков")]
        public Transform heroesContainer;
        public Transform metaContainer;
        public TextMeshProUGUI bestiaryBodyText;
        public GameObject listButtonPrefab;

        void Start()
        {
            Time.timeScale = 1f;
            GameSession.EnsureExists();
            GameSettings.ApplyAudio();
            AudioController.Instance?.PlayMenuMusic();
            CloseAllSubPanels();
            RefreshMenu();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if ((altarPanel != null && altarPanel.activeSelf) ||
                    (bestiaryPanel != null && bestiaryPanel.activeSelf) ||
                    (guidePanel != null && guidePanel.activeSelf) ||
                    (settingsPanel != null && settingsPanel.activeSelf) ||
                    (cheatsVideoPanel != null && cheatsVideoPanel.IsOpen))
                {
                    AudioController.Instance?.PlaySFX("UIClick", 0.7f);
                    CloseAllSubPanels();
                }
            }
        }

        public void RefreshMenu()
        {
            var s = GameSession.EnsureExists();
            var h = s.CurrentHero;
            if (profileSummaryText != null)
            {
                profileSummaryText.text = $"<color=#ffbb55><b>ОСКОЛКИ БЕЗДНЫ: {s.Profile.shards}</b></color>   |   Рекорд: Биом {s.Profile.bestBiome}, Loop {s.Profile.bestLoop}   |   Убийств: {s.Profile.totalKills}";
            }
            if (selectedHeroText != null)
            {
                selectedHeroText.text = $"Выбран герой: <b><color=#ffdd88>{h.displayName}</color></b> ({h.title}) — {h.perkDesc}";
            }
        }

        public void OnPlayClicked()
        {
            AudioController.Instance?.PlaySFX("UIConfirm", 0.85f);
            GameSession.EnsureExists().StartNewRun();
            SceneManager.LoadScene("Stage_1");
        }

        public void OnOpenAltarClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            CloseAllSubPanels();
            if (altarPanel != null)
            {
                altarPanel.SetActive(true);
                RebuildAltar();
            }
        }

        public void OnOpenBestiaryClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            CloseAllSubPanels();
            if (bestiaryPanel != null)
            {
                bestiaryPanel.SetActive(true);
                PopulateBestiary();
            }
        }

        public void OnOpenGuideClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            CloseAllSubPanels();
            if (guidePanel != null) guidePanel.SetActive(true);
        }

        public void OnOpenSettingsClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            CloseAllSubPanels();
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void OnCheatsClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.75f);
            CloseAllSubPanels();
            cheatsVideoPanel?.Open();
        }

        public void CloseAllSubPanels()
        {
            if (altarPanel != null) altarPanel.SetActive(false);
            if (bestiaryPanel != null) bestiaryPanel.SetActive(false);
            if (guidePanel != null) guidePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (cheatsVideoPanel != null && cheatsVideoPanel.IsOpen) cheatsVideoPanel.Close();
        }

        private void RebuildAltar()
        {
            var s = GameSession.EnsureExists();
            RefreshMenu();

            foreach (Transform c in heroesContainer) Destroy(c.gameObject);
            foreach (var h in GameCatalog.Heroes)
            {
                bool unlocked = s.Profile.unlockedHeroes.Contains(h.id);
                bool selected = s.Profile.selectedHeroId == h.id;
                string status = selected ? "<color=#ffdd55>[ВЫБРАН]</color>" : (unlocked ? "[Выбрать]" : $"<color=#ff8855>[Открыть: {h.unlockCost} Оск.]</color>");
                string label = $"{status} <b>{h.displayName}</b> — {h.baseHp} HP | {h.perkDesc}";
                string cid = h.id;
                SpawnListBtn(heroesContainer, label, () =>
                {
                    if (s.TryUnlockOrSelectHero(cid))
                    {
                        AudioController.Instance?.PlaySFX("UIConfirm", 0.8f);
                        RebuildAltar();
                    }
                    else
                    {
                        AudioController.Instance?.PlaySFX("UIError", 0.7f);
                    }
                });
            }

            foreach (Transform c in metaContainer) Destroy(c.gameObject);
            var upgrades = new (string key, string title, string bonus)[]
            {
                ("vitality", "Живучесть", "+15 Макс. HP"),
                ("might", "Мощь", "+10% ко всему урону"),
                ("haste", "Темп", "+8% скорострельности"),
                ("speed", "Проворство", "+6% скорости бега"),
                ("crit", "Меткость", "+4% шанс крита"),
                ("magnet", "Притяжение", "+25% радиус магнита"),
                ("greed", "Алчность", "+15% Осколков"),
                ("rerolls", "Судьба", "+1 переброс карт")
            };

            foreach (var (key, title, bonus) in upgrades)
            {
                int lv = s.GetMetaLevel(key);
                int cost = s.GetMetaCost(key);
                string txt = lv >= 5
                    ? $"<color=#ffdd55>[МАКС]</color> <b>{title}</b> ({bonus})"
                    : $"<b>{title}</b> [Ур.{lv}/5] — {bonus}   <color=#ffbb55>({cost} Оск.)</color>";
                string ck = key;
                SpawnListBtn(metaContainer, txt, () =>
                {
                    if (s.TryBuyMeta(ck))
                    {
                        AudioController.Instance?.PlaySFX("LevelUp", 0.75f);
                        RebuildAltar();
                    }
                    else
                    {
                        AudioController.Instance?.PlaySFX("UIError", 0.7f);
                    }
                });
            }
        }

        private void PopulateBestiary()
        {
            if (bestiaryBodyText == null) return;
            var s = GameSession.EnsureExists();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"<b>ПОБЕД В ЗАБЕГАХ:</b> {s.Profile.runsWon}   |   <b>ВСЕГО ЗАБЕГОВ:</b> {s.Profile.totalRuns}\n");
            sb.AppendLine("<b>ВРАГИ И БОССЫ (открываются по мере встреч):</b>");
            foreach (var kv in GameCatalog.Enemies)
            {
                var e = kv.Value;
                bool seen = s.Profile.discoveredEnemies.Contains(e.id);
                if (seen)
                    sb.AppendLine($"• <b>{(e.isBoss ? "<color=#ff6666>[БОСС]</color> " : "")}{e.displayName}</b> (Биом {e.biomeIndex}, HP {e.maxHp}) — {e.loreNote}");
                else
                    sb.AppendLine($"• <color=#777788>??? (Биом {e.biomeIndex} — ещё не встречен)</color>");
            }
            bestiaryBodyText.text = sb.ToString();
        }

        private void SpawnListBtn(Transform parent, string text, UnityEngine.Events.UnityAction onClick)
        {
            if (parent == null || listButtonPrefab == null) return;
            GameObject go = Instantiate(listButtonPrefab, parent);
            go.SetActive(true);
            var tmp = go.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.text = text;
            go.GetComponent<Button>().onClick.AddListener(onClick);
        }

        public void OnQuitClicked()
        {
            AudioController.Instance?.PlaySFX("UIClick", 0.7f);
            Application.Quit();
        }
    }
}
