using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashbound.Core
{
    [Serializable]
    public class SpriteEntry
    {
        public string key;
        public Sprite sprite;
    }

    /// <summary>
    /// Реестр пиксель-арт спрайтов и префабов, гарантирующий наличие всех ассетов в сборке.
    /// </summary>
    public class AssetRegistry : MonoBehaviour
    {
        public static AssetRegistry Instance { get; private set; }

        public List<SpriteEntry> sprites = new List<SpriteEntry>();
        public GameObject projectilePrefab;
        public GameObject enemyPrefab;
        public GameObject pickupPrefab;
        public GameObject floatingTextPrefab;
        public GameObject explosionFxPrefab;
        public GameObject portalPrefab;

        private readonly Dictionary<string, Sprite> map = new Dictionary<string, Sprite>();

        void Awake()
        {
            Instance = this;
            map.Clear();
            foreach (var e in sprites)
            {
                if (!string.IsNullOrEmpty(e.key) && e.sprite != null)
                {
                    map[e.key] = e.sprite;
                }
            }
        }

        public Sprite Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            return map.TryGetValue(key, out var sp) ? sp : null;
        }
    }
}
