using System.Collections.Generic;
using UnityEngine;
using Ashbound.Player;

namespace Ashbound.Enemies
{
    /// <summary>
    /// Вражеский красный снаряд (уклонение через рывок).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyProjectile : MonoBehaviour
    {
        public static readonly List<EnemyProjectile> ActiveEnemyProjectiles = new List<EnemyProjectile>();

        private Rigidbody2D rb;
        private float damage;
        private float life = 3.2f;

        void OnEnable()
        {
            if (!ActiveEnemyProjectiles.Contains(this)) ActiveEnemyProjectiles.Add(this);
        }

        void OnDisable()
        {
            ActiveEnemyProjectiles.Remove(this);
        }

        public void Init(Vector2 velocity, float dmg)
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.velocity = velocity;
            damage = dmg;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) Destroy(gameObject);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Wall"))
            {
                Destroy(gameObject);
                return;
            }
            var player = other.GetComponent<PlayerController>();
            if (player != null)
            {
                player.TakeDamage(damage);
                Destroy(gameObject);
            }
        }
    }
}
