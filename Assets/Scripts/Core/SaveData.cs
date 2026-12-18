using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Ashbound.Data;

namespace Ashbound.Core
{
    [Serializable]
    public class MetaUpgradeLevels
    {
        public int vitality = 0; // +15 HP per lv
        public int might = 0;    // +10% dmg per lv
        public int haste = 0;    // +8% atk speed per lv
        public int speed = 0;    // +6% move speed per lv
        public int crit = 0;     // +4% crit per lv
        public int magnet = 0;   // +25% magnet per lv
        public int greed = 0;    // +15% shard gain per lv
        public int rerolls = 0;  // +1 starting reroll per lv
    }

    [Serializable]
    public class PersistentProfile
    {
        public int shards = 0;
        public string selectedHeroId = "gunslinger";
        public List<string> unlockedHeroes = new List<string> { "gunslinger" };
        public List<string> discoveredEnemies = new List<string>();
        public MetaUpgradeLevels meta = new MetaUpgradeLevels();
        public int totalKills = 0;
        public int totalRuns = 0;
        public int runsWon = 0;
        public int bestBiome = 1;
        public int bestLoop = 0;
    }

    [Serializable]
    public class ActiveWeaponSlot
    {
        public string weaponId;
        public int level = 1;
    }

    /// <summary>
    /// Хранит постоянный мета-прогресс игрока (Осколки, открытые герои, алтарь улучшений, бестиарий)
    /// и состояние текущего забега между биомами и Loop-режимом.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }
        public PersistentProfile Profile { get; private set; }

        [Header("Текущий забег")]
        public bool runActive = false;
        public int currentBiome = 1;
        public int loopCount = 0;
        public float runTimeSeconds = 0f;
        public int runKills = 0;
        public int runShardsEarned = 0;

        public int playerLevel = 1;
        public int playerXp = 0;
        public int xpToNext = 24;
        public float currentHp = 100f;
        public int rerollsLeft = 1;
        public int killHealCounter = 0;

        public List<ActiveWeaponSlot> weapons = new List<ActiveWeaponSlot>();
        public Dictionary<string, int> passives = new Dictionary<string, int>();

        private string SavePath => Path.Combine(Application.persistentDataPath, "ashbound_save.json");

        public static GameSession EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameSession");
            return go.AddComponent<GameSession>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadProfile();
        }

        public void LoadProfile()
        {
            if (File.Exists(SavePath))
            {
                try
                {
                    Profile = JsonUtility.FromJson<PersistentProfile>(File.ReadAllText(SavePath));
                }
                catch
                {
                    Profile = null;
                }
            }
            if (Profile == null) Profile = new PersistentProfile();
            if (Profile.unlockedHeroes == null || Profile.unlockedHeroes.Count == 0)
                Profile.unlockedHeroes = new List<string> { "gunslinger" };
            if (!Profile.unlockedHeroes.Contains(Profile.selectedHeroId))
                Profile.selectedHeroId = "gunslinger";
            if (Profile.discoveredEnemies == null) Profile.discoveredEnemies = new List<string>();
            if (Profile.meta == null) Profile.meta = new MetaUpgradeLevels();
        }

        public void SaveProfile()
        {
            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(Profile, true));
            }
            catch { }
        }

        public HeroDef CurrentHero => GameCatalog.HeroMap.TryGetValue(Profile.selectedHeroId, out var h) ? h : GameCatalog.Heroes[0];

        public float MaxHp
        {
            get
            {
                passives.TryGetValue("max_hp", out int pHp);
                return CurrentHero.baseHp + Profile.meta.vitality * 15f + pHp * 28f;
            }
        }

        public float DamageMultiplier
        {
            get
            {
                passives.TryGetValue("dmg_up", out int pDmg);
                return 1f + Profile.meta.might * 0.10f + pDmg * 0.18f;
            }
        }

        public float AttackSpeedMultiplier
        {
            get
            {
                passives.TryGetValue("atk_spd", out int pAtk);
                return 1f + Profile.meta.haste * 0.08f + pAtk * 0.15f;
            }
        }

        public float MoveSpeed
        {
            get
            {
                passives.TryGetValue("move_spd", out int pSpd);
                return CurrentHero.baseSpeed * (1f + Profile.meta.speed * 0.06f + pSpd * 0.12f);
            }
        }

        public float CritChance
        {
            get
            {
                passives.TryGetValue("crit_up", out int pCrit);
                return Mathf.Clamp(CurrentHero.critBonus + Profile.meta.crit * 0.04f + pCrit * 0.12f, 0.05f, 0.75f);
            }
        }

        public float MagnetRadius
        {
            get
            {
                passives.TryGetValue("magnet_up", out int pMag);
                return 2.6f * (1f + Profile.meta.magnet * 0.25f + pMag * 0.50f);
            }
        }

        public float AreaMultiplier
        {
            get
            {
                passives.TryGetValue("area_up", out int pArea);
                float pyro = CurrentHero.id == "pyromancer" ? 0.40f : 0f;
                return 1f + pyro + pArea * 0.22f;
            }
        }

        public int BonusProjectiles => passives.TryGetValue("multishot", out int m) ? m : 0;
        public int BonusPierce => (CurrentHero.id == "strider" ? 2 : 0) + (passives.TryGetValue("pierce_up", out int p) ? p : 0);
        public int TotalArmor => CurrentHero.armor + (passives.TryGetValue("armor_up", out int a) ? a * 2 : 0);
        public int PassiveLevel(string id) => passives.TryGetValue(id, out int v) ? v : 0;

        public void StartNewRun()
        {
            runActive = true;
            currentBiome = 1;
            loopCount = 0;
            runTimeSeconds = 0f;
            runKills = 0;
            runShardsEarned = 0;

            playerLevel = 1;
            playerXp = 0;
            xpToNext = 22;
            rerollsLeft = 1 + Profile.meta.rerolls;
            killHealCounter = 0;

            weapons.Clear();
            passives.Clear();
            weapons.Add(new ActiveWeaponSlot { weaponId = CurrentHero.startingWeaponId, level = 1 });
            currentHp = MaxHp;

            Profile.totalRuns++;
            SaveProfile();
        }

        public void AdvanceBiomeOrLoop()
        {
            if (currentBiome < 4)
            {
                currentBiome++;
            }
            else
            {
                loopCount++;
                currentBiome = 1;
                if (loopCount > Profile.bestLoop) Profile.bestLoop = loopCount;
            }
            if (currentBiome > Profile.bestBiome) Profile.bestBiome = currentBiome;
            if (runActive)
            {
                currentHp = Mathf.Min(MaxHp, currentHp + MaxHp * 0.30f);
            }
            SaveProfile();
        }

        public void AddWeaponOrUpgrade(string weaponId)
        {
            var slot = weapons.Find(w => w.weaponId == weaponId);
            if (slot != null)
            {
                slot.level = Mathf.Min(5, slot.level + 1);
            }
            else if (weapons.Count < 5)
            {
                weapons.Add(new ActiveWeaponSlot { weaponId = weaponId, level = 1 });
            }
        }

        public void AddPassive(string passiveId)
        {
            passives.TryGetValue(passiveId, out int cur);
            passives[passiveId] = cur + 1;
            if (passiveId == "max_hp")
            {
                currentHp = Mathf.Min(MaxHp, currentHp + 30f);
            }
        }

        public void AddShards(int amount)
        {
            float mult = 1f + Profile.meta.greed * 0.15f + PassiveLevel("shard_greed") * 0.35f;
            int finalAmt = Mathf.Max(1, Mathf.RoundToInt(amount * mult));
            runShardsEarned += finalAmt;
            Profile.shards += finalAmt;
        }

        public void RegisterEnemyKill(string enemyId)
        {
            runKills++;
            Profile.totalKills++;
            if (!string.IsNullOrEmpty(enemyId) && !Profile.discoveredEnemies.Contains(enemyId))
            {
                Profile.discoveredEnemies.Add(enemyId);
            }
            int vamp = PassiveLevel("vampirism");
            if (vamp > 0)
            {
                killHealCounter++;
                int threshold = Mathf.Max(3, 8 - vamp);
                if (killHealCounter >= threshold)
                {
                    killHealCounter = 0;
                    currentHp = Mathf.Min(MaxHp, currentHp + 1f);
                }
            }
        }

        public int AddXp(int amount)
        {
            float mult = 1f + PassiveLevel("shard_greed") * 0.35f;
            playerXp += Mathf.Max(1, Mathf.RoundToInt(amount * mult));
            int gained = 0;
            while (playerXp >= xpToNext)
            {
                playerXp -= xpToNext;
                playerLevel++;
                xpToNext = Mathf.RoundToInt(xpToNext * 1.17f + 14f);
                gained++;
            }
            return gained;
        }

        public int GetMetaLevel(string key)
        {
            switch (key)
            {
                case "vitality": return Profile.meta.vitality;
                case "might": return Profile.meta.might;
                case "haste": return Profile.meta.haste;
                case "speed": return Profile.meta.speed;
                case "crit": return Profile.meta.crit;
                case "magnet": return Profile.meta.magnet;
                case "greed": return Profile.meta.greed;
                case "rerolls": return Profile.meta.rerolls;
                default: return 0;
            }
        }

        public int GetMetaCost(string key) => (GetMetaLevel(key) + 1) * 15;

        public bool TryBuyMeta(string key)
        {
            int lv = GetMetaLevel(key);
            if (lv >= 5) return false;
            int cost = GetMetaCost(key);
            if (Profile.shards < cost) return false;
            Profile.shards -= cost;
            switch (key)
            {
                case "vitality": Profile.meta.vitality++; break;
                case "might": Profile.meta.might++; break;
                case "haste": Profile.meta.haste++; break;
                case "speed": Profile.meta.speed++; break;
                case "crit": Profile.meta.crit++; break;
                case "magnet": Profile.meta.magnet++; break;
                case "greed": Profile.meta.greed++; break;
                case "rerolls": Profile.meta.rerolls++; break;
            }
            SaveProfile();
            return true;
        }

        public bool TryUnlockOrSelectHero(string heroId)
        {
            if (!GameCatalog.HeroMap.TryGetValue(heroId, out var h)) return false;
            if (Profile.unlockedHeroes.Contains(heroId))
            {
                Profile.selectedHeroId = heroId;
                SaveProfile();
                return true;
            }
            if (Profile.shards < h.unlockCost) return false;
            Profile.shards -= h.unlockCost;
            Profile.unlockedHeroes.Add(heroId);
            Profile.selectedHeroId = heroId;
            SaveProfile();
            return true;
        }
    }
}
