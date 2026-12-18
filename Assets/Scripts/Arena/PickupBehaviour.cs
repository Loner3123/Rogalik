using System.Collections.Generic;
using UnityEngine;
using Ashbound.Core;
using Ashbound.Audio;
using Ashbound.Player;

namespace Ashbound.Arena
{
    public enum PickupKind { XP, Shard, Heal }

    /// <summary>
    /// Кристаллы опыта, Осколки Бездны и Аптечки: плавно притягиваются к герою в радиусе магнита.
    /// </summary>
    public class PickupBehaviour : MonoBehaviour
    {
        public static readonly List<PickupBehaviour> ActivePickups = new List<PickupBehaviour>();

        public PickupKind kind;
        public int value = 5;
        private bool magnetized = false;
        private float spawnAge = 0f;

        void OnEnable()
        {
            if (!ActivePickups.Contains(this)) ActivePickups.Add(this);
        }

        void OnDisable()
        {
            ActivePickups.Remove(this);
        }

        public void Init(PickupKind k, int val)
        {
            kind = k;
            value = val;
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null && AssetRegistry.Instance != null)
            {
                string key = k == PickupKind.XP ? "Pickup_XP" : (k == PickupKind.Shard ? "Pickup_Shard" : "Pickup_Heal");
                sr.sprite = AssetRegistry.Instance.Get(key);
            }
        }

        void Update()
        {
            if (Time.timeScale == 0f || PlayerController.Instance == null) return;
            spawnAge += Time.deltaTime;
            transform.position += new Vector3(0f, Mathf.Sin(Time.time * 4f + spawnAge) * 0.0015f, 0f);

            Vector3 pPos = PlayerController.Instance.transform.position;
            float dist = Vector3.Distance(transform.position, pPos);
            float magnetR = GameSession.EnsureExists().MagnetRadius;

            if (dist < magnetR) magnetized = true;
            if (magnetized)
            {
                transform.position = Vector3.MoveTowards(transform.position, pPos, Time.deltaTime * 13.5f);
            }

            if (dist < 0.55f)
            {
                Collect();
            }
        }

        private void Collect()
        {
            var s = GameSession.EnsureExists();
            if (kind == PickupKind.XP)
            {
                AudioController.Instance?.PlaySFX("PickupXP", 0.35f, 0.1f, 0.04f);
                int levels = s.AddXp(value);
                if (levels > 0)
                {
                    ArenaDirector.Instance?.OnPlayerLevelUp(levels);
                }
            }
            else if (kind == PickupKind.Shard)
            {
                AudioController.Instance?.PlaySFX("PickupShard", 0.65f, 0.06f, 0.04f);
                s.AddShards(value);
                ArenaDirector.SpawnFloatingText(transform.position, $"+{value} ОСК", new Color(1f, 0.72f, 0.35f), 0.9f);
            }
            else if (kind == PickupKind.Heal)
            {
                AudioController.Instance?.PlaySFX("ChestOpen", 0.6f);
                s.currentHp = Mathf.Min(s.MaxHp, s.currentHp + value);
                ArenaDirector.SpawnFloatingText(transform.position, $"+{value} HP", new Color(0.45f, 1f, 0.55f), 1.0f);
            }
            Destroy(gameObject);
        }
    }
}
