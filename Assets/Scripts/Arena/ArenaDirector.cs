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
using Ashbound.Weapons;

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
    /// Режиссёр арены: управляет 10-минутными биомами, ростом орды каждые 2 минуты,
    /// бесшовной зацикленной картой 84x84, боссами, драфтом наград и порталом перехода.
    /// </summary>
    public class ArenaDirector : MonoBehaviour
    {
        public const float TileSize = 28f;
        public const float WorldSize = 84f;
        public const float HalfWorld = 42f;

        public static ArenaDirector Instance { get; private set; }

        [Header("Настройки биома и зацикленной карты")]
        public int biomeIndex = 1;
        public Transform[] floorTiles = new Transform[9];

        public float WaveTimeRemaining { get; private set; }
        public float WaveElapsedSeconds => biomeDef != null ? Mathf.Max(0f, biomeDef.waveDurationSeconds - WaveTimeRemaining) : 0f;
        public int CurrentMinuteTier => Mathf.Clamp(Mathf.FloorToInt(WaveElapsedSeconds / 120f), 0, 4);
        public float WaveDurationTotal => biomeDef != null ? biomeDef.waveDurationSeconds : 600f;
        public bool BossSpawned { get; private set; }
        public bool BossDefeated { get; private set; }
        public EnemyController ActiveBoss { get; private set; }

        private float spawnTimer = 0.8f;
        private float propSpawnTimer = 14f;
        private float wrapCheckTimer = 0.25f;
        private int announcedMinuteTier = 0;
        private int pendingLevelUps = 0;
        private int pendingChestBonuses = 0;
        private bool currentDraftFromChest = false;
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
                int tier = CurrentMinuteTier;
                if (tier > announcedMinuteTier)
                {
                    announcedMinuteTier = tier;
                    AnnounceMinuteTierEscalation(tier);
                }

                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0f)
                {
                    float[] intervals = { 1.15f, 0.85f, 0.62f, 0.45f, 0.32f };
                    int[] minPacks = { 1, 2, 3, 4, 5 };
                    int[] maxPacks = { 2, 3, 5, 6, 8 };
                    int[] maxActive = { 28, 46, 70, 100, 135 };

                    float interval = intervals[tier] / (1f + s.loopCount * 0.25f);
                    spawnTimer = Mathf.Max(0.20f, interval);

                    int cap = maxActive[tier] + s.loopCount * 20;
                    if (EnemyController.ActiveEnemies.Count < cap)
                    {
                        int pack = Random.Range(minPacks[tier], maxPacks[tier] + 1);
                        for (int i = 0; i < pack; i++) SpawnWaveEnemy();
                    }
                }

                propSpawnTimer -= Time.deltaTime;
                if (propSpawnTimer <= 0f)
                {
                    propSpawnTimer = 14f;
                    SpawnPeriodicChestOrBarrel();
                }

                if (WaveTimeRemaining <= 0f)
                {
                    WaveTimeRemaining = 0f;
                    SpawnBiomeBoss();
                }
            }
            else if (!BossDefeated)
            {
                // Keep light trickle during boss fights
                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0f)
                {
                    spawnTimer = 3.0f;
                    if (EnemyController.ActiveEnemies.Count < 18) SpawnWaveEnemy();
                }
            }

            wrapCheckTimer -= Time.deltaTime;
            if (wrapCheckTimer <= 0f)
            {
                wrapCheckTimer = 0.25f;
                MaintainLoopingWorldAndEnemies();
            }
        }

        void LateUpdate()
        {
            UpdateSeamlessFloorTiles();
        }

        private void AnnounceMinuteTierEscalation(int tier)
        {
            string[] banners =
            {
                "",
                "<color=#ffbb55><b>2-я МИНУТА:</b> ОРДА СГУЩАЕТСЯ!</color> (Врагов стало больше)",
                "<color=#ff8844><b>4-я МИНУТА:</b> НАТИСК БЕЗДНЫ!</color> (Плотные волны)",
                "<color=#ff5555><b>6-я МИНУТА:</b> РОЙ ТЬМЫ!</color> (Массированные стаи)",
                "<color=#ff3366><b>8-я МИНУТА:</b> ФИНАЛЬНЫЙ ШТУРМ ПЕРЕД БОССОМ!</color>"
            };
            if (tier >= 1 && tier < banners.Length)
            {
                GameHUDController.Instance?.ShowBanner(banners[tier]);
            }
            AudioController.Instance?.PlaySFX("Portal", 0.55f);
            int burst = 4 + tier * 2;
            for (int i = 0; i < burst; i++) SpawnWaveEnemy();
        }

        private void UpdateSeamlessFloorTiles()
        {
            if (floorTiles == null || floorTiles.Length < 9) return;
            Vector3 centerPos = CameraRig2D.Instance != null
                ? CameraRig2D.Instance.transform.position
                : (PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero);

            float qx = Mathf.Round(centerPos.x / TileSize) * TileSize;
            float qy = Mathf.Round(centerPos.y / TileSize) * TileSize;

            int idx = 0;
            for (int iy = -1; iy <= 1; iy++)
            {
                for (int ix = -1; ix <= 1; ix++)
                {
                    if (floorTiles[idx] != null)
                    {
                        floorTiles[idx].position = new Vector3(qx + ix * TileSize, qy + iy * TileSize, 0f);
                    }
                    idx++;
                }
            }
        }

        private void MaintainLoopingWorldAndEnemies()
        {
            if (PlayerController.Instance == null) return;
            Vector3 pPos = PlayerController.Instance.transform.position;

            // Keep coordinates bounded cleanly inside [-WorldSize, WorldSize] without visual jump (WorldSize = 3 * TileSize!)
            if (Mathf.Abs(pPos.x) > WorldSize || Mathf.Abs(pPos.y) > WorldSize)
            {
                Vector3 shift = new Vector3(
                    Mathf.Abs(pPos.x) > WorldSize ? -Mathf.Sign(pPos.x) * WorldSize : 0f,
                    Mathf.Abs(pPos.y) > WorldSize ? -Mathf.Sign(pPos.y) * WorldSize : 0f,
                    0f);
                ShiftAllEntities(shift);
                pPos = PlayerController.Instance.transform.position;
            }

            // Wrap all pillars, props, chests, shrines & portal across the 84x84 torus
            for (int i = ArenaInteractable.AllWorldObjects.Count - 1; i >= 0; i--)
            {
                var obj = ArenaInteractable.AllWorldObjects[i];
                if (obj == null) continue;
                Vector3 pos = obj.transform.position;
                bool changed = false;
                if (pos.x - pPos.x > HalfWorld) { pos.x -= WorldSize; changed = true; }
                else if (pos.x - pPos.x < -HalfWorld) { pos.x += WorldSize; changed = true; }
                if (pos.y - pPos.y > HalfWorld) { pos.y -= WorldSize; changed = true; }
                else if (pos.y - pPos.y < -HalfWorld) { pos.y += WorldSize; changed = true; }
                if (changed) obj.transform.position = pos;
            }

            // Relocate off-screen stragglers & keep Boss within fighting range
            for (int i = EnemyController.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var en = EnemyController.ActiveEnemies[i];
                if (en == null) continue;
                float d = Vector3.Distance(en.transform.position, pPos);
                if (en.def != null && en.def.isBoss)
                {
                    if (d > 21f) en.transform.position = GetValidPerimeterSpawnPos(11f, 13f);
                }
                else if (d > 24f)
                {
                    en.transform.position = GetValidPerimeterSpawnPos(10.5f, 14f);
                }
            }

            // Cap excess pickups on 10-minute maps so FPS stays high
            if (PickupBehaviour.ActivePickups.Count > 220)
            {
                int excess = PickupBehaviour.ActivePickups.Count - 200;
                for (int i = 0; i < PickupBehaviour.ActivePickups.Count && excess > 0; i++)
                {
                    var pk = PickupBehaviour.ActivePickups[i];
                    if (pk != null && pk.kind == PickupKind.XP && Vector3.Distance(pk.transform.position, pPos) > 12f)
                    {
                        Destroy(pk.gameObject);
                        excess--;
                    }
                }
            }
        }

        private void ShiftAllEntities(Vector3 shift)
        {
            if (PlayerController.Instance != null) PlayerController.Instance.transform.position += shift;
            CameraRig2D.Instance?.SnapShift(shift);
            foreach (var obj in ArenaInteractable.AllWorldObjects) if (obj != null) obj.transform.position += shift;
            foreach (var en in EnemyController.ActiveEnemies) if (en != null) en.transform.position += shift;
            foreach (var pk in PickupBehaviour.ActivePickups) if (pk != null) pk.transform.position += shift;
            foreach (var pr in ProjectileBehaviour.ActiveProjectiles) if (pr != null) pr.transform.position += shift;
            foreach (var ep in EnemyProjectile.ActiveEnemyProjectiles) if (ep != null) ep.transform.position += shift;
        }

        private void SpawnWaveEnemy()
        {
            if (AssetRegistry.Instance == null || AssetRegistry.Instance.enemyPrefab == null) return;
            string eid = biomeDef.enemyPool[Random.Range(0, biomeDef.enemyPool.Length)];
            if (!GameCatalog.Enemies.TryGetValue(eid, out var eDef)) return;

            Vector3 pos = GetValidPerimeterSpawnPos(10.5f, 14f);
            var go = Instantiate(AssetRegistry.Instance.enemyPrefab, pos, Quaternion.identity);
            var s = GameSession.EnsureExists();
            int tier = CurrentMinuteTier;
            float progress = Mathf.Clamp01(WaveElapsedSeconds / Mathf.Max(1f, WaveDurationTotal));
            float hpScale = (1f + s.loopCount * 0.85f) * (1f + tier * 0.22f + progress * 0.20f);
            float dmgScale = (1f + s.loopCount * 0.35f) * (1f + tier * 0.10f);
            go.GetComponent<EnemyController>().Init(eDef, hpScale, dmgScale);
        }

        public void SpawnBossMinions(Vector3 center, string enemyId, int count)
        {
            if (AssetRegistry.Instance == null || AssetRegistry.Instance.enemyPrefab == null) return;
            if (EnemyController.ActiveEnemies.Count > 40) return;
            if (!GameCatalog.Enemies.TryGetValue(enemyId, out var eDef)) return;

            var s = GameSession.EnsureExists();
            for (int i = 0; i < count; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 pos = center + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * Random.Range(1.8f, 3.0f);
                var go = Instantiate(AssetRegistry.Instance.enemyPrefab, pos, Quaternion.identity);
                go.GetComponent<EnemyController>().Init(eDef, 0.7f * (1f + s.loopCount * 0.8f), 1f + s.loopCount * 0.3f);
            }
        }

        private void SpawnBiomeBoss()
        {
            BossSpawned = true;
            AudioController.Instance?.PlayBossMusic();
            CameraRig2D.Shake(0.35f, 0.3f);

            if (!GameCatalog.Enemies.TryGetValue(biomeDef.bossId, out var bDef)) return;
            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero;
            Vector3 pos = pPos + new Vector3(0f, 8.5f, 0f);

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

        private void SpawnPortal(Vector3 bossPos)
        {
            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero;
            Vector3 offset = (bossPos - pPos);
            if (offset.magnitude > 6f || offset.magnitude < 1.5f)
            {
                offset = Vector3.up * 4.2f;
            }
            if (AssetRegistry.Instance != null && AssetRegistry.Instance.portalPrefab != null)
            {
                Instantiate(AssetRegistry.Instance.portalPrefab, pPos + offset, Quaternion.identity);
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

        public void OnPlayerLevelUp(int levelsGained = 1)
        {
            pendingLevelUps += Mathf.Max(1, levelsGained);
            if (!waitingChoice) OpenDraftCardScreen(false);
        }

        public void OpenDraftCardScreen(bool chestBonus)
        {
            if (waitingChoice)
            {
                if (chestBonus) pendingChestBonuses++;
                return;
            }
            waitingChoice = true;
            currentDraftFromChest = chestBonus;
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
            BuildDraftOptions(currentDraftFromChest);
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
            PlayerController.Instance?.GetComponent<WeaponSystem>()?.RebuildVisuals();

            if (!currentDraftFromChest && pendingLevelUps > 0)
            {
                pendingLevelUps--;
            }

            waitingChoice = false;
            GameHUDController.Instance?.HideDraftCards();

            if (pendingChestBonuses > 0)
            {
                pendingChestBonuses--;
                OpenDraftCardScreen(true);
            }
            else if (pendingLevelUps > 0)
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
                else if (owned == null && s.weapons.Count < 5)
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
            int dynamicCount = 0;
            foreach (var obj in ArenaInteractable.AllWorldObjects) if (obj != null && obj.isDynamic) dynamicCount++;
            if (dynamicCount >= 40) return;

            Vector3 pos = GetValidPerimeterSpawnPos(11f, 19f);
            float roll = Random.value;
            string kind = roll < 0.30f ? "Chest" : (roll < 0.42f ? "Shrine" : (roll < 0.72f ? "Barrel" : "Crate"));
            GameObject go = new GameObject("DynProp_" + kind, typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(ArenaInteractable));
            go.transform.position = pos;
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sortingLayerName = "Interactables";
            sr.sortingOrder = 10;
            var col = go.GetComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.85f, 0.85f);
            var inter = go.GetComponent<ArenaInteractable>();
            inter.isDynamic = true;
            if (kind == "Chest")
            {
                sr.sprite = AssetRegistry.Instance.Get("Prop_Chest");
                inter.kind = ArenaObjectKind.WeaponChest;
            }
            else if (kind == "Shrine")
            {
                sr.sprite = AssetRegistry.Instance.Get("Prop_Shrine");
                inter.kind = ArenaObjectKind.BloodShrine;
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

        private Vector3 GetValidPerimeterSpawnPos(float minDist = 10.5f, float maxDist = 14f)
        {
            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(minDist, maxDist);
            return pPos + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * dist;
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
