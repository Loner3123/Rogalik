using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashbound.Data
{
    public enum HeroId { Gunslinger, Pyromancer, Strider, Vanguard }
    public enum WeaponKind { Projectile, Shotgun, MeleeArc, ChainLightning, Orbital, Aura, Mortar }
    public enum EnemyBehavior { Chase, Shooter, Charger, Bomber, Boss1, Boss2, Boss3, Boss4 }

    [Serializable]
    public class HeroDef
    {
        public string id;
        public string displayName;
        public string title;
        public string perkDesc;
        public int unlockCost;
        public int baseHp;
        public float baseSpeed;
        public int armor;
        public float critBonus;
        public string startingWeaponId;
        public string spriteKey;
        public Color accentColor;
    }

    [Serializable]
    public class WeaponDef
    {
        public string id;
        public string displayName;
        public string description;
        public WeaponKind kind;
        public float baseDamage;
        public float cooldown;
        public float range;
        public float projectileSpeed;
        public int projectileCount;
        public int pierce;
        public float knockback;
        public float areaRadius;
        public bool appliesBleed;
        public bool explodes;
        public string spriteKey;
        public string projKey;
        public string sfxKey;
        public Color tint = Color.white;
    }

    [Serializable]
    public class MutationDef
    {
        public string id;
        public string displayName;
        public string description;
        public Color cardAccent;
    }

    [Serializable]
    public class EnemyDef
    {
        public string id;
        public string displayName;
        public int biomeIndex;
        public EnemyBehavior behavior;
        public float maxHp;
        public float speed;
        public float contactDamage;
        public int xpValue;
        public int shardChance; // 0..100
        public bool isBoss;
        public string spriteKey;
        public string loreNote;
    }

    [Serializable]
    public class BiomeDef
    {
        public int index;
        public string sceneName;
        public string displayName;
        public float waveDurationSeconds;
        public string bossId;
        public string[] enemyPool;
    }

    public static class GameCatalog
    {
        public static readonly List<HeroDef> Heroes = new List<HeroDef>();
        public static readonly Dictionary<string, HeroDef> HeroMap = new Dictionary<string, HeroDef>();

        public static readonly List<WeaponDef> Weapons = new List<WeaponDef>();
        public static readonly Dictionary<string, WeaponDef> WeaponMap = new Dictionary<string, WeaponDef>();

        public static readonly List<MutationDef> Passives = new List<MutationDef>();
        public static readonly Dictionary<string, EnemyDef> Enemies = new Dictionary<string, EnemyDef>();
        public static readonly List<BiomeDef> Biomes = new List<BiomeDef>();

        static GameCatalog()
        {
            InitHeroes();
            InitWeapons();
            InitPassives();
            InitEnemies();
            InitBiomes();
        }

        private static void InitHeroes()
        {
            AddHero(new HeroDef
            {
                id = "gunslinger",
                displayName = "Стрелок",
                title = "Пепельный скиталец",
                perkDesc = "+12% шанс крита. Рывок сбрасывает перезарядку оружия.",
                unlockCost = 0,
                baseHp = 100,
                baseSpeed = 5.4f,
                armor = 0,
                critBonus = 0.12f,
                startingWeaponId = "revolver",
                spriteKey = "Gunslinger",
                accentColor = new Color(0.95f, 0.35f, 0.42f)
            });
            AddHero(new HeroDef
            {
                id = "pyromancer",
                displayName = "Пиромант",
                title = "Дитя Горнила",
                perkDesc = "+40% радиус взрывов. Иммунитет к взрывам бочек.",
                unlockCost = 35,
                baseHp = 95,
                baseSpeed = 5.2f,
                armor = 1,
                critBonus = 0.05f,
                startingWeaponId = "fire_staff",
                spriteKey = "Pyromancer",
                accentColor = new Color(1f, 0.55f, 0.22f)
            });
            AddHero(new HeroDef
            {
                id = "strider",
                displayName = "Охотник",
                title = "Ловчий теней",
                perkDesc = "+2 пробития ко всем выстрелам. Быстрый рывок и высокая скорость.",
                unlockCost = 75,
                baseHp = 90,
                baseSpeed = 6.1f,
                armor = 0,
                critBonus = 0.10f,
                startingWeaponId = "crossbow",
                spriteKey = "Strider",
                accentColor = new Color(0.32f, 0.92f, 0.85f)
            });
            AddHero(new HeroDef
            {
                id = "vanguard",
                displayName = "Рыцарь Пепла",
                title = "Падший страж",
                perkDesc = "+3 Брони, 135 HP. Рывок бьёт ударной волной вокруг.",
                unlockCost = 120,
                baseHp = 135,
                baseSpeed = 4.9f,
                armor = 3,
                critBonus = 0.06f,
                startingWeaponId = "rune_blade",
                spriteKey = "Vanguard",
                accentColor = new Color(0.75f, 0.48f, 1f)
            });
        }

        private static void AddHero(HeroDef h)
        {
            Heroes.Add(h);
            HeroMap[h.id] = h;
        }

        private static void InitWeapons()
        {
            AddWpn(new WeaponDef
            {
                id = "revolver",
                displayName = "Тяжёлый Револьвер",
                description = "Точная скорострельная пуля с высоким критом.",
                kind = WeaponKind.Projectile,
                baseDamage = 22f, cooldown = 0.52f, range = 9.5f, projectileSpeed = 16f,
                projectileCount = 1, pierce = 1, knockback = 3.5f,
                spriteKey = "Revolver", projKey = "Proj_Bullet", sfxKey = "Pistol"
            });
            AddWpn(new WeaponDef
            {
                id = "shotgun",
                displayName = "Двуствольный Обрез",
                description = "Веер из 5 тяжёлых картечин с мощной отдачей.",
                kind = WeaponKind.Shotgun,
                baseDamage = 13f, cooldown = 1.05f, range = 6.5f, projectileSpeed = 14f,
                projectileCount = 5, pierce = 1, knockback = 5.5f,
                spriteKey = "Shotgun", projKey = "Proj_Bullet", sfxKey = "Shotgun"
            });
            AddWpn(new WeaponDef
            {
                id = "crossbow",
                displayName = "Пробивной Арбалет",
                description = "Скоростной болт пронзает врагов и вызывает кровоток.",
                kind = WeaponKind.Projectile,
                baseDamage = 28f, cooldown = 0.78f, range = 11f, projectileSpeed = 19f,
                projectileCount = 1, pierce = 3, knockback = 3f, appliesBleed = true,
                spriteKey = "Crossbow", projKey = "Proj_Bolt", sfxKey = "Crossbow"
            });
            AddWpn(new WeaponDef
            {
                id = "fire_staff",
                displayName = "Огненный Жезл",
                description = "Запускает огненный шар, взрывающийся при попадании.",
                kind = WeaponKind.Projectile,
                baseDamage = 26f, cooldown = 0.95f, range = 9f, projectileSpeed = 11.5f,
                projectileCount = 1, pierce = 1, knockback = 4f, areaRadius = 2.1f, explodes = true,
                spriteKey = "FireStaff", projKey = "Proj_Fire", sfxKey = "Cannon"
            });
            AddWpn(new WeaponDef
            {
                id = "lightning",
                displayName = "Грозовой Скипетр",
                description = "Мгновенная цепная молния поражает до 4 врагов подряд.",
                kind = WeaponKind.ChainLightning,
                baseDamage = 20f, cooldown = 0.90f, range = 8.5f, projectileCount = 4,
                spriteKey = "Lightning", sfxKey = "Laser"
            });
            AddWpn(new WeaponDef
            {
                id = "rune_blade",
                displayName = "Рунный Меч",
                description = "Широкий рубящий взмах уничтожает толпу и красные пули!",
                kind = WeaponKind.MeleeArc,
                baseDamage = 32f, cooldown = 0.85f, range = 3.4f, knockback = 6.5f, areaRadius = 2.6f,
                spriteKey = "RuneBlade", projKey = "Proj_Slash", sfxKey = "Sword"
            });
            AddWpn(new WeaponDef
            {
                id = "orbital",
                displayName = "Сферы Стража",
                description = "Магические кристаллы вращаются вокруг героя, рубя врагов и пули.",
                kind = WeaponKind.Orbital,
                baseDamage = 18f, cooldown = 0.15f, range = 2.4f, projectileCount = 2, knockback = 4f,
                spriteKey = "Orbital", projKey = "Orbital", sfxKey = "Hit"
            });
            AddWpn(new WeaponDef
            {
                id = "plague_aura",
                displayName = "Пепельный Саван",
                description = "Постоянная аура вокруг героя обжигает и замедляет тварей.",
                kind = WeaponKind.Aura,
                baseDamage = 10f, cooldown = 0.42f, range = 2.8f, areaRadius = 2.8f,
                spriteKey = "PlagueAura", sfxKey = "Hit"
            });
            AddWpn(new WeaponDef
            {
                id = "daggers",
                displayName = "Отравленные Клинки",
                description = "Быстрый веер из 3 кинжалов в ближайших врагов.",
                kind = WeaponKind.Shotgun,
                baseDamage = 15f, cooldown = 0.65f, range = 7.5f, projectileSpeed = 16.5f,
                projectileCount = 3, pierce = 2, knockback = 2f, appliesBleed = true,
                spriteKey = "Daggers", projKey = "Proj_Bolt", sfxKey = "Sword"
            });
            AddWpn(new WeaponDef
            {
                id = "void_cannon",
                displayName = "Пушка Бездны",
                description = "Мощный разряд тёмной материи сокрушает элиту и боссов.",
                kind = WeaponKind.Mortar,
                baseDamage = 55f, cooldown = 1.65f, range = 10f, projectileSpeed = 9.5f,
                projectileCount = 1, pierce = 1, knockback = 7f, areaRadius = 2.9f, explodes = true,
                spriteKey = "VoidCannon", projKey = "Proj_Void", sfxKey = "Cannon"
            });
        }

        private static void AddWpn(WeaponDef w)
        {
            Weapons.Add(w);
            WeaponMap[w.id] = w;
        }

        private static void InitPassives()
        {
            Passives.Add(new MutationDef { id = "dmg_up", displayName = "Кровавая Ярость", description = "+18% ко всему урону", cardAccent = new Color(0.95f, 0.28f, 0.35f) });
            Passives.Add(new MutationDef { id = "atk_spd", displayName = "Реакция Дуэлянта", description = "+15% к скорости атаки", cardAccent = new Color(1f, 0.72f, 0.25f) });
            Passives.Add(new MutationDef { id = "move_spd", displayName = "Быстрая Тень", description = "+12% скорости бега и перезарядки рывка", cardAccent = new Color(0.32f, 0.90f, 0.88f) });
            Passives.Add(new MutationDef { id = "max_hp", displayName = "Крепкая Плоть", description = "+28 Макс. HP и мгновенное лечение 30 HP", cardAccent = new Color(0.35f, 0.88f, 0.45f) });
            Passives.Add(new MutationDef { id = "crit_up", displayName = "Глаз Снайпера", description = "+12% шанс критического удара (x1.85)", cardAccent = new Color(1f, 0.85f, 0.25f) });
            Passives.Add(new MutationDef { id = "multishot", displayName = "Двойной Взвод", description = "+1 дополнительный снаряд ко всему оружию", cardAccent = new Color(0.85f, 0.45f, 1f) });
            Passives.Add(new MutationDef { id = "pierce_up", displayName = "Сквозные Раны", description = "+1 пробитие снарядов", cardAccent = new Color(0.45f, 0.75f, 1f) });
            Passives.Add(new MutationDef { id = "magnet_up", displayName = "Магнит Душ", description = "+50% радиус притяжения опыта и осколков", cardAccent = new Color(0.40f, 0.92f, 1f) });
            Passives.Add(new MutationDef { id = "vampirism", displayName = "Жажда Крови", description = "Восстанавливает 1 HP каждые 7 убийств", cardAccent = new Color(0.88f, 0.18f, 0.30f) });
            Passives.Add(new MutationDef { id = "armor_up", displayName = "Шлаковая Броня", description = "+2 Брони (снижает весь входящий урон)", cardAccent = new Color(0.65f, 0.72f, 0.85f) });
            Passives.Add(new MutationDef { id = "chain_blast", displayName = "Трупный Взрыв", description = "Враги с 35% шансом взрываются при гибели", cardAccent = new Color(1f, 0.45f, 0.18f) });
            Passives.Add(new MutationDef { id = "dash_nova", displayName = "Вспышка Рывка", description = "Рывок бьёт ударной волной и сбивает снаряды", cardAccent = new Color(0.75f, 0.52f, 1f) });
            Passives.Add(new MutationDef { id = "area_up", displayName = "Широкий Размах", description = "+22% к радиусу взрывов, клинков и аур", cardAccent = new Color(0.95f, 0.55f, 0.32f) });
            Passives.Add(new MutationDef { id = "shard_greed", displayName = "Жатва Осколков", description = "+35% опыта и шанс выпадения Осколков", cardAccent = new Color(1f, 0.82f, 0.35f) });
        }

        private static void InitEnemies()
        {
            // Biome 1
            AddEnemy(new EnemyDef { id = "bone_crawler", displayName = "Костяная гончая", biomeIndex = 1, behavior = EnemyBehavior.Chase, maxHp = 32, speed = 2.9f, contactDamage = 11, xpValue = 6, shardChance = 12, spriteKey = "bone_crawler", loreNote = "Быстрая стайная тварь пепельных пустошей." });
            AddEnemy(new EnemyDef { id = "ash_spitter", displayName = "Пепельный глаз", biomeIndex = 1, behavior = EnemyBehavior.Shooter, maxHp = 44, speed = 1.9f, contactDamage = 12, xpValue = 9, shardChance = 18, spriteKey = "ash_spitter", loreNote = "Плюётся багровыми сгустками издали." });
            AddEnemy(new EnemyDef { id = "rust_charger", displayName = "Рогатый бегун", biomeIndex = 1, behavior = EnemyBehavior.Charger, maxHp = 75, speed = 2.1f, contactDamage = 16, xpValue = 14, shardChance = 25, spriteKey = "rust_charger", loreNote = "Загорается красным и таранит игрока с разгона." });
            AddEnemy(new EnemyDef { id = "boss1", displayName = "Пожиратель Пепла", biomeIndex = 1, behavior = EnemyBehavior.Boss1, maxHp = 900, speed = 2.5f, contactDamage = 20, xpValue = 80, shardChance = 100, isBoss = true, spriteKey = "boss1", loreNote = "Владыка Пустоши. Мечет веера костей и совершает рывки." });

            // Biome 2
            AddEnemy(new EnemyDef { id = "scrap_drone", displayName = "Скрап-дрон", biomeIndex = 2, behavior = EnemyBehavior.Shooter, maxHp = 65, speed = 2.4f, contactDamage = 14, xpValue = 12, shardChance = 18, spriteKey = "scrap_drone", loreNote = "Ржавый охранный дрон бункера." });
            AddEnemy(new EnemyDef { id = "iron_brute", displayName = "Железный громила", biomeIndex = 2, behavior = EnemyBehavior.Chase, maxHp = 135, speed = 1.95f, contactDamage = 19, xpValue = 16, shardChance = 22, spriteKey = "iron_brute", loreNote = "Тяжёлый корпус плохо пробивается слабыми выстрелами." });
            AddEnemy(new EnemyDef { id = "bomber_mite", displayName = "Мина-клещ", biomeIndex = 2, behavior = EnemyBehavior.Bomber, maxHp = 48, speed = 3.25f, contactDamage = 22, xpValue = 12, shardChance = 20, spriteKey = "bomber_mite", loreNote = "Детонирует при смерти — задевая и других врагов!" });
            AddEnemy(new EnemyDef { id = "boss2", displayName = "Железный Надзиратель", biomeIndex = 2, behavior = EnemyBehavior.Boss2, maxHp = 1750, speed = 2.3f, contactDamage = 24, xpValue = 130, shardChance = 100, isBoss = true, spriteKey = "boss2", loreNote = "Механический палач. Стреляет круговыми залпами пил и пуль." });

            // Biome 3
            AddEnemy(new EnemyDef { id = "blood_acolyte", displayName = "Кровавый аколит", biomeIndex = 3, behavior = EnemyBehavior.Shooter, maxHp = 95, speed = 2.2f, contactDamage = 17, xpValue = 16, shardChance = 24, spriteKey = "blood_acolyte", loreNote = "Ведёт прицельный огонь тройными проклятыми сферами." });
            AddEnemy(new EnemyDef { id = "void_wraith", displayName = "Призрак аббатства", biomeIndex = 3, behavior = EnemyBehavior.Chase, maxHp = 110, speed = 3.35f, contactDamage = 18, xpValue = 18, shardChance = 24, spriteKey = "void_wraith", loreNote = "Стремительный дух, преследующий героя без устали." });
            AddEnemy(new EnemyDef { id = "stone_gargoyle", displayName = "Каменная горгулья", biomeIndex = 3, behavior = EnemyBehavior.Charger, maxHp = 210, speed = 2.0f, contactDamage = 23, xpValue = 22, shardChance = 32, spriteKey = "stone_gargoyle", loreNote = "Бронированный страж собора с сокрушительным рывком." });
            AddEnemy(new EnemyDef { id = "boss3", displayName = "Кровавый Исполин", biomeIndex = 3, behavior = EnemyBehavior.Boss3, maxHp = 2800, speed = 2.4f, contactDamage = 28, xpValue = 200, shardChance = 100, isBoss = true, spriteKey = "boss3", loreNote = "Повелитель собора. Вызывает кольца крови и призывает прислужников." });

            // Biome 4
            AddEnemy(new EnemyDef { id = "rift_stalker", displayName = "Ловец Разлома", biomeIndex = 4, behavior = EnemyBehavior.Chase, maxHp = 155, speed = 3.65f, contactDamage = 22, xpValue = 22, shardChance = 30, spriteKey = "rift_stalker", loreNote = "Неуловимая тень Бездны." });
            AddEnemy(new EnemyDef { id = "void_horror", displayName = "Ужас Бездны", biomeIndex = 4, behavior = EnemyBehavior.Shooter, maxHp = 205, speed = 2.1f, contactDamage = 24, xpValue = 26, shardChance = 35, spriteKey = "void_horror", loreNote = "Выпускает смертоносные заградительные веера." });
            AddEnemy(new EnemyDef { id = "eclipse_knight", displayName = "Рыцарь Затмения", biomeIndex = 4, behavior = EnemyBehavior.Charger, maxHp = 290, speed = 2.35f, contactDamage = 27, xpValue = 30, shardChance = 40, spriteKey = "eclipse_knight", loreNote = "Элитный воин финальной цитадели." });
            AddEnemy(new EnemyDef { id = "boss4", displayName = "Владыка Затмения", biomeIndex = 4, behavior = EnemyBehavior.Boss4, maxHp = 4500, speed = 2.65f, contactDamage = 32, xpValue = 500, shardChance = 100, isBoss = true, spriteKey = "boss4", loreNote = "Финальный босс. Комбинирует спиральные залпы, таран и призыв стражи." });
        }

        private static void AddEnemy(EnemyDef e) => Enemies[e.id] = e;

        private static void InitBiomes()
        {
            Biomes.Add(new BiomeDef { index = 1, sceneName = "Stage_1", displayName = "I. Пепельная Пустошь", waveDurationSeconds = 55f, bossId = "boss1", enemyPool = new[] { "bone_crawler", "ash_spitter", "rust_charger" } });
            Biomes.Add(new BiomeDef { index = 2, sceneName = "Stage_2", displayName = "II. Ржавый Бункер", waveDurationSeconds = 65f, bossId = "boss2", enemyPool = new[] { "scrap_drone", "iron_brute", "bomber_mite" } });
            Biomes.Add(new BiomeDef { index = 3, sceneName = "Stage_3", displayName = "III. Мёртвый Собор", waveDurationSeconds = 75f, bossId = "boss3", enemyPool = new[] { "blood_acolyte", "void_wraith", "stone_gargoyle" } });
            Biomes.Add(new BiomeDef { index = 4, sceneName = "Stage_4", displayName = "IV. Разлом Конца", waveDurationSeconds = 85f, bossId = "boss4", enemyPool = new[] { "rift_stalker", "void_horror", "eclipse_knight" } });
        }
    }
}
