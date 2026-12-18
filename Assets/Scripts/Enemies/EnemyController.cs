using System.Collections.Generic;
using UnityEngine;
using Ashbound.Core;
using Ashbound.Data;
using Ashbound.Audio;
using Ashbound.Arena;
using Ashbound.Player;

namespace Ashbound.Enemies
{
    /// <summary>
    /// ИИ врагов и 4 боссов: преследование с разделением толпы, стрельба, рывки с телеграфом,
    /// мины-подрывники, босс-паттерны, белая вспышка при уроне и отбрасывание.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class EnemyController : MonoBehaviour
    {
        public static readonly List<EnemyController> ActiveEnemies = new List<EnemyController>();

        public EnemyDef def;
        public float currentHp;
        public float maxHp;

        private Rigidbody2D rb;
        private SpriteRenderer sr;
        private Sprite[] frames = new Sprite[2];
        private float animTimer;
        private float hitFlashTimer;
        private float bleedTimer;
        private float bleedTickTimer;
        private Vector2 knockbackVel;
        private float damageScale = 1f;
        private bool isDying = false;
        private int sepCursor = 0;

        // AI state
        private float aiTimer = 1.4f;
        private float chargeWindup = 0f;
        private float chargeActive = 0f;
        private Vector2 chargeDir;
        private int bossPatternIdx = 0;
        private float bossSpiralAngle = 0f;

        public bool IsAlive => !isDying && currentHp > 0f;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            sr = GetComponent<SpriteRenderer>();
        }

        void OnEnable()
        {
            if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
        }

        void OnDisable()
        {
            ActiveEnemies.Remove(this);
        }

        public void Init(EnemyDef enemyDef, float hpScale, float dmgScale)
        {
            def = enemyDef;
            maxHp = def.maxHp * hpScale;
            currentHp = maxHp;
            damageScale = Mathf.Max(0.5f, dmgScale);
            isDying = false;

            if (AssetRegistry.Instance != null)
            {
                frames[0] = AssetRegistry.Instance.Get($"{def.spriteKey}_0");
                frames[1] = AssetRegistry.Instance.Get($"{def.spriteKey}_1");
                if (sr != null && frames[0] != null) sr.sprite = frames[0];
            }

            float scale = def.isBoss ? 1.55f : 1.0f;
            transform.localScale = Vector3.one * scale;
            aiTimer = Random.Range(0.9f, 1.8f);
        }

        void Update()
        {
            if (!IsAlive || Time.timeScale == 0f) return;

            animTimer += Time.deltaTime * (def != null && def.isBoss ? 4.5f : 6.5f);
            if (sr != null && frames[0] != null)
            {
                sr.sprite = frames[((int)animTimer) % 2] ?? frames[0];
            }

            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= Time.deltaTime;
                if (sr != null) sr.color = new Color(1f, 0.35f, 0.35f, 1f);
            }
            else if (chargeWindup > 0f)
            {
                if (sr != null) sr.color = Color.Lerp(Color.white, new Color(1f, 0.25f, 0.25f), 0.5f + 0.5f * Mathf.Sin(Time.time * 24f));
            }
            else if (sr != null)
            {
                sr.color = Color.white;
            }

            if (bleedTimer > 0f)
            {
                bleedTimer -= Time.deltaTime;
                bleedTickTimer -= Time.deltaTime;
                if (bleedTickTimer <= 0f)
                {
                    bleedTickTimer = 0.7f;
                    TakeDamage(6f * GameSession.EnsureExists().DamageMultiplier, Vector2.zero, false, true);
                }
            }
        }

        void FixedUpdate()
        {
            if (!IsAlive || PlayerController.Instance == null || def == null)
            {
                rb.velocity = Vector2.zero;
                return;
            }

            Vector2 toPlayer = PlayerController.Instance.transform.position - transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dir = dist > 0.001f ? toPlayer / dist : Vector2.zero;

            if (sr != null && Mathf.Abs(dir.x) > 0.08f) sr.flipX = dir.x < 0f;

            knockbackVel = Vector2.Lerp(knockbackVel, Vector2.zero, Time.fixedDeltaTime * 10f);
            Vector2 moveVel = dir * def.speed;

            if (def.behavior == EnemyBehavior.Shooter)
            {
                if (dist < 4.5f) moveVel = -dir * (def.speed * 0.65f);
                else if (dist < 7.0f) moveVel = Vector2.zero;

                aiTimer -= Time.fixedDeltaTime;
                if (aiTimer <= 0f)
                {
                    aiTimer = Random.Range(1.7f, 2.5f);
                    FireRedOrb(dir, 6.8f, def.contactDamage * damageScale);
                }
            }
            else if (def.behavior == EnemyBehavior.Charger)
            {
                if (chargeActive > 0f)
                {
                    chargeActive -= Time.fixedDeltaTime;
                    moveVel = chargeDir * (def.speed * 3.8f);
                }
                else if (chargeWindup > 0f)
                {
                    chargeWindup -= Time.fixedDeltaTime;
                    moveVel = Vector2.zero;
                    if (chargeWindup <= 0f) chargeActive = 0.45f;
                }
                else
                {
                    aiTimer -= Time.fixedDeltaTime;
                    if (aiTimer <= 0f && dist < 8.5f)
                    {
                        chargeDir = dir;
                        chargeWindup = 0.55f;
                        aiTimer = 3.2f;
                    }
                }
            }
            else if (def.isBoss)
            {
                UpdateBossAI(dir, dist, ref moveVel);
            }

            // Light O(N) horde separation using a sliding window over ActiveEnemies
            Vector2 sep = Vector2.zero;
            int total = ActiveEnemies.Count;
            if (total > 1)
            {
                int scanLimit = Mathf.Min(total, 12);
                int hits = 0;
                for (int s = 0; s < scanLimit; s++)
                {
                    sepCursor = (sepCursor + 1) % total;
                    var other = ActiveEnemies[sepCursor];
                    if (other == this || other == null) continue;
                    Vector2 diff = (Vector2)(transform.position - other.transform.position);
                    float d2 = diff.sqrMagnitude;
                    if (d2 > 0.0001f && d2 < 0.72f)
                    {
                        sep += diff.normalized * (0.9f - Mathf.Sqrt(d2));
                        if (++hits >= 4) break;
                    }
                }
            }

            rb.velocity = moveVel + sep * 2.4f + knockbackVel;
        }

        private void UpdateBossAI(Vector2 dir, float dist, ref Vector2 moveVel)
        {
            if (chargeActive > 0f)
            {
                chargeActive -= Time.fixedDeltaTime;
                moveVel = chargeDir * (def.speed * 3.6f);
                return;
            }
            if (chargeWindup > 0f)
            {
                chargeWindup -= Time.fixedDeltaTime;
                moveVel = Vector2.zero;
                if (chargeWindup <= 0f) chargeActive = 0.55f;
                return;
            }

            float dmg = def.contactDamage * damageScale;
            aiTimer -= Time.fixedDeltaTime;
            if (aiTimer <= 0f)
            {
                aiTimer = def.behavior == EnemyBehavior.Boss4 ? 1.45f : 1.9f;
                bossPatternIdx = (bossPatternIdx + 1) % 3;

                if (def.behavior == EnemyBehavior.Boss3 && bossPatternIdx == 2)
                {
                    // Blood Cathedral Giant: summons crimson acolytes/wraiths!
                    ArenaDirector.Instance?.SpawnBossMinions(transform.position, Random.value < 0.5f ? "void_wraith" : "blood_acolyte", 2);
                    chargeDir = dir;
                    chargeWindup = 0.55f;
                }
                else if (def.behavior == EnemyBehavior.Boss4 && bossPatternIdx == 0)
                {
                    // Eclipse Sovereign: rotating spiral barrage
                    int spokes = 10;
                    for (int i = 0; i < spokes; i++)
                    {
                        float ang = (bossSpiralAngle + i * (360f / spokes)) * Mathf.Deg2Rad;
                        FireRedOrb(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), 6.8f, dmg);
                    }
                    bossSpiralAngle += 21f;
                }
                else if (def.behavior == EnemyBehavior.Boss4 && bossPatternIdx == 2)
                {
                    // Eclipse Sovereign: summons rift guards + dash charge
                    ArenaDirector.Instance?.SpawnBossMinions(transform.position, Random.value < 0.5f ? "rift_stalker" : "void_horror", 2);
                    chargeDir = dir;
                    chargeWindup = 0.5f;
                }
                else if (bossPatternIdx == 0)
                {
                    int n = def.biomeIndex >= 2 ? 12 : 8;
                    for (int i = 0; i < n; i++)
                    {
                        float ang = (i * 360f / n) * Mathf.Deg2Rad;
                        FireRedOrb(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), 6.5f, dmg);
                    }
                }
                else if (bossPatternIdx == 1)
                {
                    int fan = def.biomeIndex >= 2 ? 5 : 3;
                    for (int i = 0; i < fan; i++)
                    {
                        float off = Mathf.Lerp(-26f, 26f, i / (float)(fan - 1));
                        FireRedOrb(Rotate(dir, off), 8.2f, dmg);
                    }
                }
                else
                {
                    chargeDir = dir;
                    chargeWindup = 0.6f;
                }
            }
        }

        private void FireRedOrb(Vector2 dir, float spd, float dmg)
        {
            GameObject go = new GameObject("EnemyBullet", typeof(SpriteRenderer), typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(EnemyProjectile));
            go.transform.position = transform.position + (Vector3)(dir * 0.45f);
            go.transform.localScale = Vector3.one * (def.isBoss ? 1.15f : 0.9f);
            var bsr = go.GetComponent<SpriteRenderer>();
            bsr.sprite = AssetRegistry.Instance?.Get("Proj_EnemyRed");
            bsr.sortingLayerName = "Effects";
            bsr.sortingOrder = 30;
            var col = go.GetComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.18f;
            go.GetComponent<EnemyProjectile>().Init(dir * spd, dmg);
        }

        void OnCollisionStay2D(Collision2D col)
        {
            if (!IsAlive || def == null) return;
            var player = col.collider.GetComponent<PlayerController>();
            if (player != null)
            {
                player.TakeDamage(def.contactDamage * damageScale);
            }
        }

        public void ApplyBleed(float dur) => bleedTimer = Mathf.Max(bleedTimer, dur);

        public void TakeDamage(float dmg, Vector2 knockback, bool isCrit, bool isBleedTick = false)
        {
            if (!IsAlive) return;
            currentHp -= dmg;
            hitFlashTimer = 0.08f;

            if (!isBleedTick)
            {
                knockbackVel += knockback * (def.isBoss ? 0.15f : 1.0f);
                AudioController.Instance?.PlaySFX("Hit", 0.42f, 0.1f, 0.04f);
            }

            Color col = isCrit ? new Color(1f, 0.88f, 0.22f) : (isBleedTick ? new Color(1f, 0.35f, 0.4f) : Color.white);
            string label = isCrit ? $"{Mathf.RoundToInt(dmg)}!" : Mathf.RoundToInt(dmg).ToString();
            ArenaDirector.SpawnFloatingText(transform.position + Vector3.up * 0.45f, label, col, isCrit ? 1.25f : 0.9f, isDamageNumber: true);

            if (def.isBoss) ArenaDirector.Instance?.UpdateBossUI(this);

            if (currentHp <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            if (isDying) return;
            isDying = true;
            var s = GameSession.EnsureExists();
            s.RegisterEnemyKill(def.id);
            AudioController.Instance?.PlaySFX("EnemyDie", def.isBoss ? 0.9f : 0.45f, 0.12f, 0.04f);

            bool chainBlast = s.PassiveLevel("chain_blast") > 0 && Random.value < 0.35f;
            if (def.behavior == EnemyBehavior.Bomber || chainBlast)
            {
                ArenaDirector.SpawnExplosionFX(transform.position, 2.4f, new Color(1f, 0.45f, 0.2f));
                AudioController.Instance?.PlaySFX("ExplosionShort", 0.65f, 0.1f, 0.05f);
                var cols = Physics2D.OverlapCircleAll(transform.position, 2.4f);
                foreach (var c in cols)
                {
                    var en = c.GetComponent<EnemyController>();
                    if (en != null && en != this)
                    {
                        en.TakeDamage(def.behavior == EnemyBehavior.Bomber ? 38f * damageScale : 26f * s.DamageMultiplier, Vector2.zero, false);
                    }
                    if (def.behavior == EnemyBehavior.Bomber)
                    {
                        var pl = c.GetComponent<PlayerController>();
                        if (pl != null) pl.TakeDamage(def.contactDamage * damageScale, false, true);
                    }
                }
            }
            else
            {
                ArenaDirector.SpawnExplosionFX(transform.position, def.isBoss ? 2.6f : 0.7f, def.isBoss ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.22f, 0.32f));
            }

            // Loot drops
            ArenaDirector.SpawnPickup(transform.position, PickupKind.XP, def.xpValue);
            if (Random.Range(0, 100) < def.shardChance)
            {
                int sh = def.isBoss ? (18 + s.currentBiome * 6) : 1;
                ArenaDirector.SpawnPickup(transform.position + (Vector3)Random.insideUnitCircle * 0.4f, PickupKind.Shard, sh);
            }
            if (Random.value < (def.isBoss ? 1.0f : 0.04f))
            {
                ArenaDirector.SpawnPickup(transform.position + Vector3.right * 0.35f, PickupKind.Heal, 20);
            }

            if (def.isBoss)
            {
                ArenaDirector.Instance?.OnBossDefeated(this);
            }

            Destroy(gameObject);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            return new Vector2(v.x * Mathf.Cos(rad) - v.y * Mathf.Sin(rad), v.x * Mathf.Sin(rad) + v.y * Mathf.Cos(rad));
        }
    }
}
