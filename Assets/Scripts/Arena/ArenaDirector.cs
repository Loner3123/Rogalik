using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Ashbound.Core;
using Ashbound.Data;
using Ashbound.Audio;
using Ashbound.Enemies;
using Ashbound.Player;
using Ashbound.UI;

namespace Ashbound.Arena
{
    public class DraftOption
    {
        public bool isWeapon;
        public string id;
        public string tagText;
        public string title;
        public string description;
        public Color accentColor;
    }

    /// <summary>
    /// Режиссёр арены: управляет волнами врагов, боссами, спавном бочек/сундуков/алтарей,
    /// повышением уровня, порталом перехода и исходом забега (Победа / Поражение / Loop).
    /// </summary>
    public class ArenaDirector : MonoBehaviour
    {
        public static ArenaDirector Instance { get; private set; }

        [Header("Настройки биома")]
        public int biomeIndex = 1;
        public Vector2 arenaHalfExtents = new Vector2(12f, 11.2f);

        public float WaveTimeRemaining { get; private set; }
        public bool BossSpawned { get; private set; }
        public bool BossDefeated { get; private set; }
        public EnemyController ActiveBoss { get; private set; }

        private float spawnTimer = 0.8f;
        private float propSpawnTimer = 9f;
        private int pendingLevelUps = 0;
        private bool waitingChoice = false;
        private readonly List<DraftOption> currentOptions = new List<DraftOption>();
        private BiomeDef biomeDef;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            Time.timeScale = 1f;
            var s = GameSession.EnsureExists();
            if (!s.runActive) s.StartNewRun();
            s.currentBiome = biomeIndex;

            biomeDef = GameCatalog.Biomes[Mathf.Clamp(biomeIndex - 1, 0, GameCatalog.Biomes.Count - 1)];
            WaveTimeRemaining = biomeDef.waveDurationSeconds;

            AudioController.Instance?.PlayBiomeMusic(biomeIndex);
            GameHUDController.Instance?.ShowBanner($"<b>БИОМ {biomeIndex}{(s.loopCount > 0 ? $" (LOOP +{s.loopCount})" : "")}:</b> {biomeDef.displayName}");
            GameHUDController.Instance?.HideBossBar();
        }

        void Update()
        {
            if (Time.timeScale == 0f || waitingChoice) return;
            var s = GameSession.EnsureExists();
            s.runTimeSeconds += Time.deltaTime;

            if (!BossSpawned)
            {
                WaveTimeRemaining -= Time.deltaTime;
                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0f)
                {
                    float progress = 1f - Mathf.Clamp01(WaveTimeRemaining / biomeDef.waveDurationSeconds);
                    float interval = Mathf.Lerp(1.15f, 0.42f, progress) / (1f + s.loopCount * 0.25f);
                    spawnTimer = Mathf.Max(0.24f, interval);
                    int pack = Random.value < (0.25f + progress * 0.4f) ? 2 : 1;
                    for (int i = 0; i < pack; i++) SpawnWaveEnemy();
                }

                propSpawnTimer -= Time.deltaTime;
                if (propSpawnTimer <= 0f)
                {
                    propSpawnTimer = 11f;
                    SpawnPeriodicChestOrBarrel();
                }

                if (WaveTimeRemaining <= 0f)
                {
                    SpawnBiomeBoss();
                }
            }
            else if (!BossDefeated)
            {
                // Keep light trickle during boss fights
                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0f)
                {
                    spawnTimer = 3.2f;
                    if (EnemyController.ActiveEnemies.Count < 14) SpawnWaveEnemy();
                }
            }
        }

        private void SpawnWaveEnemy()
        {
            if (AssetRegistry.Instance == null || AssetRegistry.Instance.enemyPrefab == null) return;
            string eid = biomeDef.enemyPool[Random.Range(0, biomeDef.enemyPool.Length)];
            if (!GameCatalog.Enemies.TryGetValue(eid, out var eDef)) return;

            Vector3 pos = GetValidPerimeterSpawnPos();
            var go = Instantiate(AssetRegistry.Instance.enemyPrefab, pos, Quaternion.identity);
            var s = GameSession.EnsureExists();
            float hpScale = (1f + s.loopCount * 0.85f) * (1f + (1f - Mathf.Clamp01(WaveTimeRemaining / biomeDef.waveDurationSeconds)) * 0.35f);
            go.GetComponent<EnemyController>().Init(eDef, hpScale, 1f + s.loopCount * 0.3f);
        }

        private void SpawnBiomeBoss()
        {
            BossSpawned = true;
            AudioController.Instance?.PlayBossMusic();
            CameraRig2D.Shake(0.35f, 0.3f);

            if (!GameCatalog.Enemies.TryGetValue(biomeDef.bossId, out var bDef)) return;
            Vector3 pos = new Vector3(0f, 6.5f, 0f);
            if (PlayerController.Instance != null && Vector3.Distance(PlayerController.Instance.transform.position, pos) < 4f)
            {
                pos = new Vector3(0f, -6.5f, 0f);
            }

            var go = Instantiate(AssetRegistry.Instance.enemyPrefab, pos, Quaternion.identity);
            var ec = go.GetComponent<EnemyController>();
            float hpScale = 1f + GameSession.EnsureExists().loopCount * 1.1f;
            ec.Init(bDef, hpScale, 1f + GameSession.EnsureExists().loopCount * 0.35f);
            ActiveBoss = ec;

            GameHUDController.Instance?.ShowBanner($"<color=#ff4455><b>ПОЯВИЛСЯ БОСС:</b> {bDef.displayName}</color>");
            GameHUDController.Instance?.UpdateBossBar(ec);
        }

        public void UpdateBossUI(EnemyController boss)
        {
            GameHUDController.Instance?.UpdateBossBar(boss);
        }

        public void OnBossDefeated(EnemyController boss)
        {
            BossDefeated = true;
            GameHUDController.Instance?.HideBossBar();
            StartCoroutine(MicroHitStop(0.055f));
            CameraRig2D.Shake(0.45f, 0.45f);

            if (biomeIndex >= 4)
            {
                // Stage 4 Clear! Play FF7 Victory Fanfare & offer Victory OR Loop +1!
                var s = GameSession.EnsureExists();
                s.Profile.runsWon++;
                s.SaveProfile();
                AudioController.Instance?.PlayVictoryFanfare();
                GameHUDController.Instance?.ShowVictoryChoiceScreen();
            }
            else
            {
                // Spawn Exit Portal + celebration chest
                AudioController.Instance?.PlaySFX("Portal", 0.85f);
                SpawnPortal(boss.transform.position);
                GameHUDController.Instance?.ShowBanner("<color=#66eeff>БОСС ПОВЕРЖЕН! Войдите в открывшийся портал!</color>");
            }
        }

        private void SpawnPortal(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, -arenaHalfExtents.x + 2f, arenaHalfExtents.x - 2f);
            pos.y = Mathf.Clamp(pos.y, -arenaHalfExtents.y + 2f, arenaHalfExtents.y - 2f);
            if (AssetRegistry.Instance != null && AssetRegistry.Instance.portalPrefab != null)
            {
                Instantiate(AssetRegistry.Instance.portalPrefab, pos, Quaternion.identity);
            }
        }

        public void EnterExitPortal()
        {
            var s = GameSession.EnsureExists();
            s.AdvanceBiomeOrLoop();
            SceneManager.LoadScene($"Stage_{s.currentBiome}");
        }

        public void StartNextLoop()
        {
            Time.timeScale = 1f;
            var s = GameSession.EnsureExists();
            s.AdvanceBiomeOrLoop();
            SceneManager.LoadScene($"Stage_{s.currentBiome}");
        }

        public void OnPlayerLevelUp()
        {
            pendingLevelUps++;
            if (!waitingChoice) OpenDraftCardScreen(false);
        }

        public void OpenDraftCardScreen(bool chestBonus)
        {
            if (waitingChoice) return;
            waitingChoice = true;
            Time.timeScale = 0f;
            AudioController.Instance?.PlaySFX("LevelUp", 0.78f);
            BuildDraftOptions(chestBonus);
            GameHUDController.Instance?.ShowDraftCards(currentOptions, chestBonus ? "ЗОЛОТОЙ СУНДУК! Выберите награду:" : $"УРОВЕНЬ {GameSession.EnsureExists().playerLevel}! Выберите мутацию:");
        }

        public void RerollDraft()
        {
            var s = GameSession.EnsureExists();
            if (s.rerollsLeft <= 0)
            {
                AudioController.Instance?.PlaySFX("UIError", 0.65f);
                return;
            }
            s.rerollsLeft--;
            AudioController.Instance?.PlaySFX("UIClick", 0.8f);
            BuildDraftOptions(false);
            GameHUDController.Instance?.ShowDraftCards(currentOptions, $"ПЕРЕБРОС (осталось {s.rerollsLeft}): выберите награду:");
        }

        public void SelectDraftOption(int idx)
        {
            if (idx < 0 || idx >= currentOptions.Count) return;
            var opt = currentOptions[idx];
            var s = GameSession.EnsureExists();
            if (opt.isWeapon) s.AddWeaponOrUpgrade(opt.id);
            else s.AddPassive(opt.id);

            AudioController.Instance?.PlaySFX("UIConfirm", 0.8f);
            PlayerController.Instance?.GetComponent<Weapons.WeaponSystem>()?.RebuildVisuals();

            if (!opt.isWeapon && pendingLevelUps > 0) pendingLevelUps--;
            else if (opt.isWeapon && pendingLevelUps > 0) pendingLevelUps--;

            waitingChoice = false;
            GameHUDController.Instance?.HideDraftCards();

            if (pendingLevelUps > 0)
            {
                OpenDraftCardScreen(false);
            }
            else
            {
                Time.timeScale = 1f;
            }
        }

        private void BuildDraftOptions(bool preferWeapon)
        {
            currentOptions.Clear();
            var s = GameSession.EnsureExists();
            var pool = new List<DraftOption>();

            foreach (var w in GameCatalog.Weapons)
            {
                var owned = s.weapons.Find(sl => sl.weaponId == w.id);
                if (owned != null && owned.level < 5)
                {
                    string tag = owned.level == 4 ? "<color=#ffdd55>[ПРОБУЖДЕНИЕ Ур.5!]</color>" : $"[ОРУЖИЕ Ур.{owned.level}->{owned.level + 1}]";
                    pool.Add(new DraftOption
                    {
                        isWeapon = true,
                        id = w.id,
                        tagText = tag,
                        title = w.displayName,
                        description = w.description + "\n(+30% урона и ускорение перезарядки)",
                        accentColor = new Color(0.95f, 0.72f, 0.25f)
                    });
                }
                else if (owned == null && s.weapons.Count < 4)
                {
                    pool.Add(new DraftOption
                    {
                        isWeapon = true,
                        id = w.id,
                        tagText = "<color=#66e6ff>[НОВОЕ ОРУЖИЕ]</color>",
                        title = w.displayName,
                        description = w.description,
                        accentColor = new Color(0.32f, 0.82f, 1f)
                    });
                }
            }

            if (!preferWeapon || pool.Count < 3)
            {
                foreach (var p in GameCatalog.Passives)
                {
                    int curLv = s.PassiveLevel(p.id);
                    pool.Add(new DraftOption
                    {
                        isWeapon = false,
                        id = p.id,
                        tagText = curLv > 0 ? $"[МУТАЦИЯ Ур.{curLv + 1}]" : "[МУТАЦИЯ]",
                        title = p.displayName,
                        description = p.description,
                        accentColor = p.cardAccent
                    });
                }
            }

            for (int i = 0; i < pool.Count; i++)
            {
                int r = Random.Range(i, pool.Count);
                (pool[i], pool[r]) = (pool[r], pool[i]);
            }

            for (int i = 0; i < Mathf.Min(3, pool.Count); i++)
            {
                currentOptions.Add(pool[i]);
            }
        }

        private void SpawnPeriodicChestOrBarrel()
        {
            if (AssetRegistry.Instance == null) return;
            Vector3 pos = new Vector3(Random.Range(-8f, 8f), Random.Range(-7.5f, 7.5f), 0f);
            string kind = Random.value < 0.35f ? "Chest" : (Random.value < 0.55f ? "Barrel" : "Crate");
            GameObject go = new GameObject("DynProp_" + kind, typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(ArenaInteractable));
            go.transform.position = pos;
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sortingLayerName = "Interactables";
            sr.sortingOrder = 10;
            var col = go.GetComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.85f, 0.85f);
            var inter = go.GetComponent<ArenaInteractable>();
            if (kind == "Chest")
            {
                sr.sprite = AssetRegistry.Instance.Get("Prop_Chest");
                inter.kind = ArenaObjectKind.WeaponChest;
            }
            else if (kind == "Barrel")
            {
                sr.sprite = AssetRegistry.Instance.Get("Prop_Barrel");
                inter.kind = ArenaObjectKind.ExplosiveBarrel;
                inter.hp = 12f;
            }
            else
            {
                sr.sprite = AssetRegistry.Instance.Get("Prop_Crate");
                inter.kind = ArenaObjectKind.Crate;
                inter.hp = 15f;
            }
        }

        private Vector3 GetValidPerimeterSpawnPos()
        {
            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(8.5f, 11.5f);
                Vector3 candidate = pPos + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * dist;
                candidate.x = Mathf.Clamp(candidate.x, -arenaHalfExtents.x, arenaHalfExtents.x);
                candidate.y = Mathf.Clamp(candidate.y, -arenaHalfExtents.y, arenaHalfExtents.y);
                if (Vector3.Distance(candidate, pPos) >= 5.5f) return candidate;
            }
            return new Vector3(Random.Range(-10f, 10f), Random.Range(-9f, 9f), 0f);
        }

        public void TriggerGameOver()
        {
            var s = GameSession.EnsureExists();
            s.runActive = false;
            s.SaveProfile();
            Time.timeScale = 0f;
            AudioController.Instance?.PlaySFX("GameOver", 0.85f);
            GameHUDController.Instance?.ShowGameOverScreen();
        }

        private IEnumerator MicroHitStop(float seconds)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(seconds);
            if (!waitingChoice) Time.timeScale = 1f;
        }

        public static void SpawnPickup(Vector3 pos, PickupKind kind, int val)
        {
            if (AssetRegistry.Instance == null || AssetRegistry.Instance.pickupPrefab == null) return;
            var go = Instantiate(AssetRegistry.Instance.pickupPrefab, pos, Quaternion.identity);
            go.GetComponent<PickupBehaviour>().Init(kind, val);
        }

        public static void SpawnFloatingText(Vector3 pos, string text, Color color, float scale = 1f, bool isDamageNumber = false)
        {
            if (isDamageNumber && !Ashbound.Core.GameSettings.DamageNumbers) return;
            if (AssetRegistry.Instance == null || AssetRegistry.Instance.floatingTextPrefab == null) return;
            var go = Instantiate(AssetRegistry.Instance.floatingTextPrefab, pos, Quaternion.identity);
            go.GetComponent<FloatingTextFX>().Init(text, color, scale);
        }

        public static void SpawnExplosionFX(Vector3 pos, float scale, Color color)
        {
            if (AssetRegistry.Instance != null && AssetRegistry.Instance.explosionFxPrefab != null)
            {
                var go = Instantiate(AssetRegistry.Instance.explosionFxPrefab, pos, Quaternion.identity);
                go.transform.localScale = Vector3.one * Mathf.Max(0.6f, scale * 0.65f);
                var ps = go.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    var m = ps.main;
                    m.startColor = color;
                    ps.Play();
                }
                Destroy(go, 1.0f);
            }
        }
    }
}
