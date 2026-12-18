using System.Collections.Generic;
using UnityEngine;
using Ashbound.Audio;
using Ashbound.Arena;
using Ashbound.Enemies;

namespace Ashbound.Weapons
{
    /// <summary>
    /// Физический снаряд игрока (Collider2D trigger + Rigidbody2D): пробитие, взрыв, урон врагам и бочкам.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class ProjectileBehaviour : MonoBehaviour
    {
        public static readonly List<ProjectileBehaviour> ActiveProjectiles = new List<ProjectileBehaviour>();

        private Rigidbody2D rb;
        private SpriteRenderer sr;
        private float damage;
        private int pierceLeft;
        private float knockback;
        private bool explodes;
        private float explosionRadius;
        private bool appliesBleed;
        private bool isCrit;
        private float lifeTimer = 1.6f;
        private readonly HashSet<int> hitIds = new HashSet<int>();

        void OnEnable()
        {
            if (!ActiveProjectiles.Contains(this)) ActiveProjectiles.Add(this);
        }

        void OnDisable()
        {
            ActiveProjectiles.Remove(this);
        }

        public void Init(Sprite sprite, Vector2 velocity, float dmg, int pierce, float kb, bool exp, float expRadius, bool bleed, bool crit)
        {
            rb = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();
            if (sr != null && sprite != null) sr.sprite = sprite;

            damage = dmg;
            pierceLeft = Mathf.Max(1, pierce);
            knockback = kb;
            explodes = exp;
            explosionRadius = Mathf.Max(1.6f, expRadius);
            appliesBleed = bleed;
            isCrit = crit;

            rb.gravityScale = 0f;
            rb.velocity = velocity;
            float deg = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, deg);
        }

        void Update()
        {
            lifeTimer -= Time.deltaTime;
            if (lifeTimer <= 0f) Destroy(gameObject);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (pierceLeft <= 0) return;

            if (other.CompareTag("Wall"))
            {
                if (explodes) Detonate();
                Destroy(gameObject);
                return;
            }

            var inter = other.GetComponent<ArenaInteractable>();
            if (inter != null && inter.IsBreakable)
            {
                inter.TakeWeaponHit(damage);
                if (explodes) Detonate();
                pierceLeft--;
                if (pierceLeft <= 0) Destroy(gameObject);
                return;
            }

            var enemy = other.GetComponent<EnemyController>();
            if (enemy != null)
            {
                int id = enemy.GetInstanceID();
                if (hitIds.Contains(id)) return;
                hitIds.Add(id);

                if (explodes)
                {
                    Detonate();
                    Destroy(gameObject);
                    return;
                }

                Vector2 kbVec = rb != null ? rb.velocity.normalized * knockback : Vector2.zero;
                enemy.TakeDamage(damage, kbVec, isCrit);
                if (appliesBleed) enemy.ApplyBleed(3f);

                pierceLeft--;
                if (pierceLeft <= 0) Destroy(gameObject);
            }
        }

        private void Detonate()
        {
            AudioController.Instance?.PlaySFX("ExplosionShort", 0.55f, 0.1f, 0.05f);
            ArenaDirector.SpawnExplosionFX(transform.position, explosionRadius, new Color(1f, 0.52f, 0.2f));
            var cols = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
            foreach (var c in cols)
            {
                var en = c.GetComponent<EnemyController>();
                if (en != null)
                {
                    Vector2 dir = ((Vector2)(en.transform.position - transform.position)).normalized;
                    en.TakeDamage(damage * 0.9f, dir * knockback, isCrit);
                }
                var inter = c.GetComponent<ArenaInteractable>();
                if (inter != null && inter.IsBreakable)
                {
                    inter.TakeWeaponHit(damage);
                }
            }
        }
    }
}
