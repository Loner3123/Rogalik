using System.Collections.Generic;
using UnityEngine;
using Ashbound.Core;
using Ashbound.Audio;
using Ashbound.Player;
using Ashbound.Enemies;

namespace Ashbound.Arena
{
    public enum ArenaObjectKind { Crate, ExplosiveBarrel, WeaponChest, BloodShrine, ExitPortal, Pillar }

    /// <summary>
    /// Интерактивные объекты и колонны на зацикленной арене.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ArenaInteractable : MonoBehaviour
    {
        public static readonly List<ArenaInteractable> Breakables = new List<ArenaInteractable>();
        public static readonly List<ArenaInteractable> AllWorldObjects = new List<ArenaInteractable>();
        public static ArenaInteractable ActivePortal { get; private set; }

        public ArenaObjectKind kind;
        public float hp = 20f;
        public bool isDynamic = false;
        private bool used = false;

        public bool IsBreakable => kind == ArenaObjectKind.Crate || kind == ArenaObjectKind.ExplosiveBarrel;

        void OnEnable()
        {
            if (!AllWorldObjects.Contains(this)) AllWorldObjects.Add(this);
            if (IsBreakable && !Breakables.Contains(this)) Breakables.Add(this);
            if (kind == ArenaObjectKind.ExitPortal) ActivePortal = this;
        }

        void OnDisable()
        {
            AllWorldObjects.Remove(this);
            Breakables.Remove(this);
            if (ActivePortal == this) ActivePortal = null;
        }

        public void TakeWeaponHit(float dmg)
        {
            if (used || !IsBreakable) return;
            hp -= dmg;
            if (hp <= 0f) BreakObject();
        }

        private void BreakObject()
        {
            used = true;
            if (kind == ArenaObjectKind.Crate)
            {
                AudioController.Instance?.PlaySFX("Hit", 0.7f);
                ArenaDirector.SpawnExplosionFX(transform.position, 0.8f, new Color(0.75f, 0.55f, 0.32f));
                ArenaDirector.SpawnPickup(transform.position, PickupKind.XP, 10);
                if (Random.value < 0.35f) ArenaDirector.SpawnPickup(transform.position + Vector3.left * 0.3f, PickupKind.Heal, 15);
                if (Random.value < 0.45f) ArenaDirector.SpawnPickup(transform.position + Vector3.right * 0.3f, PickupKind.Shard, 2);
                Destroy(gameObject);
            }
            else if (kind == ArenaObjectKind.ExplosiveBarrel)
            {
                AudioController.Instance?.PlaySFX("Explosion", 0.9f, 0.08f);
                CameraRig2D.Shake(0.32f, 0.38f);
                float rad = 3.4f * GameSession.EnsureExists().AreaMultiplier;
                ArenaDirector.SpawnExplosionFX(transform.position, rad, new Color(1f, 0.42f, 0.12f));
                float dmg = 95f * GameSession.EnsureExists().DamageMultiplier;

                Destroy(gameObject);

                var cols = Physics2D.OverlapCircleAll(transform.position, rad);
                foreach (var c in cols)
                {
                    var en = c.GetComponent<EnemyController>();
                    if (en != null)
                    {
                        Vector2 dir = ((Vector2)(en.transform.position - transform.position)).normalized;
                        en.TakeDamage(dmg, dir * 8f, true);
                    }
                    var otherInter = c.GetComponent<ArenaInteractable>();
                    if (otherInter != null && otherInter != this && otherInter.IsBreakable)
                    {
                        otherInter.TakeWeaponHit(999f);
                    }
                    var pl = c.GetComponent<PlayerController>();
                    if (pl != null && GameSession.EnsureExists().CurrentHero.id != "pyromancer")
                    {
                        pl.TakeDamage(10f, false, true);
                    }
                }
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (used) return;
            var player = other.GetComponent<PlayerController>();
            if (player == null) return;

            if (kind == ArenaObjectKind.Crate && player.IsDashing)
            {
                BreakObject();
            }
            else if (kind == ArenaObjectKind.WeaponChest)
            {
                used = true;
                AudioController.Instance?.PlaySFX("ChestOpen", 0.85f);
                ArenaDirector.Instance?.OpenDraftCardScreen(true);
                Destroy(gameObject);
            }
            else if (kind == ArenaObjectKind.BloodShrine)
            {
                used = true;
                var s = GameSession.EnsureExists();
                float cost = Mathf.Min(s.currentHp - 5f, s.MaxHp * 0.18f);
                if (cost > 1f) s.currentHp -= cost;
                s.AddPassive("dmg_up");
                s.AddShards(5);
                AudioController.Instance?.PlaySFX("ChestOpen", 0.85f);
                ArenaDirector.SpawnExplosionFX(transform.position, 2.0f, new Color(0.95f, 0.2f, 0.35f));
                ArenaDirector.SpawnFloatingText(transform.position + Vector3.up * 0.6f, "ДАР КРОВИ: +18% УРОН и +5 ОСК!", new Color(1f, 0.45f, 0.55f), 1.15f);
                Destroy(gameObject);
            }
            else if (kind == ArenaObjectKind.ExitPortal)
            {
                used = true;
                AudioController.Instance?.PlaySFX("Portal", 0.9f);
                ArenaDirector.Instance?.EnterExitPortal();
            }
        }
    }
}
