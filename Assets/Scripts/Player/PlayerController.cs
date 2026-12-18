using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Ashbound.Core;
using Ashbound.Audio;
using Ashbound.Arena;
using Ashbound.Weapons;

namespace Ashbound.Player
{
    /// <summary>
    /// Управление героем в стиле Vampire Survivors / Brotato + рывок (Celeste):
    /// ходьба WASD/Стрелки, рывок с кадрами неуязвимости и шлейфом, получение урона и анимация.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Компоненты")]
        public SpriteRenderer spriteRenderer;
        public Animator animator;
        public ParticleSystem dustParticles;

        [Header("Рывок (Dash)")]
        public float dashDuration = 0.16f;
        public float dashSpeed = 16.5f;
        public float baseDashCooldown = 1.20f;

        private Rigidbody2D rb;
        private Vector2 moveInput;
        private Vector2 lastDir = Vector2.right;
        private float dashTimer = 0f;
        private float dashCooldownTimer = 0f;
        private float invulnTimer = 0f;
        private float walkAnimTimer = 0f;
        private float afterimageTimer = 0f;
        private Sprite[] heroFrames = new Sprite[3];
        private bool isDead = false;

        public bool IsDashing => dashTimer > 0f;
        public bool IsInvulnerable => invulnTimer > 0f || dashTimer > 0f;
        public float DashReadyRatio => 1f - Mathf.Clamp01(dashCooldownTimer / EffectiveDashCooldown);
        private float EffectiveDashCooldown => baseDashCooldown / (1f + GameSession.EnsureExists().PassiveLevel("move_spd") * 0.15f + (GameSession.EnsureExists().CurrentHero.id == "strider" ? 0.25f : 0f));

        void Awake()
        {
            Instance = this;
            gameObject.tag = "Player";
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (animator == null) animator = GetComponent<Animator>();
        }

        void Start()
        {
            var s = GameSession.EnsureExists();
            string key = s.CurrentHero.spriteKey;
            if (AssetRegistry.Instance != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    heroFrames[i] = AssetRegistry.Instance.Get($"Hero_{key}_{i}");
                }
                if (heroFrames[0] != null && spriteRenderer != null)
                {
                    spriteRenderer.sprite = heroFrames[0];
                }
            }
        }

        void Update()
        {
            if (isDead || Time.timeScale == 0f)
            {
                moveInput = Vector2.zero;
                return;
            }

            if (invulnTimer > 0f) invulnTimer -= Time.deltaTime;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;

            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            moveInput = new Vector2(x, y).normalized;

            if (moveInput.sqrMagnitude > 0.01f)
            {
                lastDir = moveInput;
                if (spriteRenderer != null && Mathf.Abs(moveInput.x) > 0.05f)
                {
                    spriteRenderer.flipX = moveInput.x < 0f;
                }
            }

            if ((Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift)) && dashCooldownTimer <= 0f && dashTimer <= 0f)
            {
                StartDash();
            }

            if (dashTimer > 0f)
            {
                dashTimer -= Time.deltaTime;
                afterimageTimer -= Time.deltaTime;
                if (afterimageTimer <= 0f)
                {
                    afterimageTimer = 0.032f;
                    SpawnAfterimage();
                }
            }

            UpdateAnimationAndTint();
        }

        void FixedUpdate()
        {
            if (isDead)
            {
                rb.velocity = Vector2.zero;
                return;
            }

            if (dashTimer > 0f)
            {
                rb.velocity = lastDir * dashSpeed;
            }
            else
            {
                rb.velocity = moveInput * GameSession.EnsureExists().MoveSpeed;
            }
        }

        private void StartDash()
        {
            dashTimer = dashDuration;
            invulnTimer = dashDuration + 0.12f;
            dashCooldownTimer = EffectiveDashCooldown;
            afterimageTimer = 0f;
            AudioController.Instance?.PlaySFX("Dash", 0.72f, 0.08f);

            var s = GameSession.EnsureExists();
            if (s.CurrentHero.id == "gunslinger")
            {
                GetComponent<WeaponSystem>()?.ReduceAllCooldowns(0.85f);
            }

            int novaLv = s.PassiveLevel("dash_nova");
            if (s.CurrentHero.id == "vanguard" || novaLv > 0)
            {
                float dmg = (24f + novaLv * 18f) * s.DamageMultiplier;
                TriggerDashShockwave(2.9f * s.AreaMultiplier, dmg);
            }
        }

        private void TriggerDashShockwave(float radius, float damage)
        {
            ArenaDirector.SpawnExplosionFX(transform.position, radius * 0.55f, GameSession.EnsureExists().CurrentHero.accentColor);
            var cols = Physics2D.OverlapCircleAll(transform.position, radius);
            foreach (var c in cols)
            {
                var enemy = c.GetComponent<Enemies.EnemyController>();
                if (enemy != null)
                {
                    enemy.TakeDamage(damage, (enemy.transform.position - transform.position).normalized * 6f, false);
                }
                var ep = c.GetComponent<Enemies.EnemyProjectile>();
                if (ep != null) Destroy(ep.gameObject);
            }
        }

        private void SpawnAfterimage()
        {
            if (spriteRenderer == null || spriteRenderer.sprite == null) return;
            GameObject go = new GameObject("DashGhost");
            go.transform.position = transform.position;
            var gsr = go.AddComponent<SpriteRenderer>();
            gsr.sprite = spriteRenderer.sprite;
            gsr.flipX = spriteRenderer.flipX;
            gsr.sortingLayerName = spriteRenderer.sortingLayerName;
            gsr.sortingOrder = spriteRenderer.sortingOrder - 1;
            Color ac = GameSession.EnsureExists().CurrentHero.accentColor;
            gsr.color = new Color(ac.r, ac.g, ac.b, 0.55f);
            go.AddComponent<FadeAndDestroy>().Init(0.22f);
        }

        private void UpdateAnimationAndTint()
        {
            bool moving = moveInput.sqrMagnitude > 0.01f || dashTimer > 0f;
            if (animator != null) animator.SetBool("IsMoving", moving);

            if (dustParticles != null)
            {
                var em = dustParticles.emission;
                em.enabled = moving;
            }

            if (spriteRenderer != null && heroFrames[0] != null)
            {
                if (moving)
                {
                    walkAnimTimer += Time.deltaTime * 9f;
                    int idx = 1 + ((int)walkAnimTimer % 2);
                    spriteRenderer.sprite = heroFrames[idx] != null ? heroFrames[idx] : heroFrames[0];
                }
                else
                {
                    spriteRenderer.sprite = heroFrames[0];
                }

                if (dashTimer > 0f)
                {
                    spriteRenderer.color = new Color(0.7f, 0.95f, 1f, 0.85f);
                }
                else if (invulnTimer > 0f)
                {
                    float blink = Mathf.Sin(Time.time * 42f) > 0f ? 1f : 0.35f;
                    spriteRenderer.color = new Color(1f, 0.45f, 0.45f, blink);
                }
                else
                {
                    spriteRenderer.color = Color.white;
                }
            }
        }

        public void TakeDamage(float rawDmg, bool bypassArmor = false, bool isExplosion = false)
        {
            if (isDead || IsInvulnerable) return;
            var s = GameSession.EnsureExists();
            if (isExplosion && s.CurrentHero.id == "pyromancer")
            {
                rawDmg *= 0.5f;
            }

            float dmg = bypassArmor ? rawDmg : Mathf.Max(1f, rawDmg - s.TotalArmor);
            s.currentHp = Mathf.Max(0f, s.currentHp - dmg);
            invulnTimer = 0.58f;

            AudioController.Instance?.PlaySFX("PlayerHurt", 0.85f, 0.05f, 0.1f);
            CameraRig2D.Shake(0.24f, 0.25f);
            ArenaDirector.SpawnFloatingText(transform.position + Vector3.up * 0.6f, $"-{Mathf.RoundToInt(dmg)}", new Color(1f, 0.22f, 0.30f), 1.15f);

            if (s.currentHp <= 0f)
            {
                isDead = true;
                rb.velocity = Vector2.zero;
                ArenaDirector.Instance?.TriggerGameOver();
            }
        }
    }

    public class FadeAndDestroy : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float dur = 0.25f;
        private float t = 0f;
        private Color startCol;

        public void Init(float duration)
        {
            dur = duration;
            sr = GetComponent<SpriteRenderer>();
            if (sr != null) startCol = sr.color;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (sr != null)
            {
                float a = Mathf.Lerp(startCol.a, 0f, t / dur);
                sr.color = new Color(startCol.r, startCol.g, startCol.b, a);
            }
            if (t >= dur) Destroy(gameObject);
        }
    }
}
