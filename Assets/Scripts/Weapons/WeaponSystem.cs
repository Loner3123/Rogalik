using System.Collections.Generic;
using UnityEngine;
using Ashbound.Core;
using Ashbound.Data;
using Ashbound.Audio;
using Ashbound.Arena;
using Ashbound.Enemies;
using Ashbound.Player;

namespace Ashbound.Weapons
{
    /// <summary>
    /// Автоматическая боевая система (Vampire Survivors / Brotato):
    /// отображает парящее оружие вокруг героя, автоматически целится в ближайших врагов/бочки и применяет все модификаторы.
    /// </summary>
    public class WeaponSystem : MonoBehaviour
    {
        private class RuntimeSlot
        {
            public string weaponId;
            public float timer;
            public Transform visualPivot;
            public SpriteRenderer sr;
            public float recoil;
        }

        private readonly List<RuntimeSlot> runtimeSlots = new List<RuntimeSlot>();
        private readonly List<Transform> orbitalTransforms = new List<Transform>();
        private GameObject auraVisual;
        private float orbitalAngle = 0f;
        private float orbitalHitTick = 0f;
        private int lastWeaponCount = -1;
        private int lastOrbitalLevel = -1;

        void Start()
        {
            RebuildVisuals();
        }

        void Update()
        {
            if (Time.timeScale == 0f || PlayerController.Instance == null) return;
            var s = GameSession.EnsureExists();

            if (s.weapons.Count != lastWeaponCount)
            {
                RebuildVisuals();
            }

            UpdateOrbitals(s);
            UpdateWeaponSlots(s);
        }

        public void RebuildVisuals()
        {
            var s = GameSession.EnsureExists();
            lastWeaponCount = s.weapons.Count;

            foreach (var r in runtimeSlots)
            {
                if (r.visualPivot != null) Destroy(r.visualPivot.gameObject);
            }
            runtimeSlots.Clear();

            for (int i = 0; i < s.weapons.Count; i++)
            {
                var slotData = s.weapons[i];
                if (!GameCatalog.WeaponMap.TryGetValue(slotData.weaponId, out var def)) continue;

                var rs = new RuntimeSlot { weaponId = slotData.weaponId, timer = 0.1f * i };
                if (def.kind != WeaponKind.Orbital && def.kind != WeaponKind.Aura)
                {
                    GameObject piv = new GameObject("WpnVisual_" + def.id);
                    piv.transform.SetParent(transform, false);
                    var sr = piv.AddComponent<SpriteRenderer>();
                    sr.sprite = AssetRegistry.Instance?.Get("Wpn_" + def.spriteKey);
                    sr.sortingLayerName = "Effects";
                    sr.sortingOrder = 15;
                    piv.transform.localScale = Vector3.one * 0.85f;
                    rs.visualPivot = piv.transform;
                    rs.sr = sr;
                }
                runtimeSlots.Add(rs);
            }

            RebuildAuraAndOrbitals(s);
        }

        private void RebuildAuraAndOrbitals(GameSession s)
        {
            var auraSlot = s.weapons.Find(w => w.weaponId == "plague_aura");
            if (auraSlot != null && auraVisual == null)
            {
                auraVisual = new GameObject("PlagueAuraRing");
                auraVisual.transform.SetParent(transform, false);
                var sr = auraVisual.AddComponent<SpriteRenderer>();
                sr.sprite = AssetRegistry.Instance?.Get("AuraRing");
                sr.sortingLayerName = "Floor";
                sr.sortingOrder = 20;
                sr.color = new Color(0.55f, 0.95f, 0.45f, 0.42f);
            }
            if (auraSlot != null && auraVisual != null)
            {
                float r = 2.8f * s.AreaMultiplier * (1f + (auraSlot.level - 1) * 0.15f);
                auraVisual.transform.localScale = Vector3.one * (r * 2f);
            }

            var orbSlot = s.weapons.Find(w => w.weaponId == "orbital");
            int orbCount = orbSlot != null ? (2 + orbSlot.level - 1 + s.BonusProjectiles) : 0;
            if (orbCount != lastOrbitalLevel)
            {
                lastOrbitalLevel = orbCount;
                foreach (var t in orbitalTransforms) if (t != null) Destroy(t.gameObject);
                orbitalTransforms.Clear();
                for (int i = 0; i < orbCount; i++)
                {
                    GameObject go = new GameObject("OrbitalBlade_" + i);
                    go.transform.SetParent(transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = AssetRegistry.Instance?.Get("Wpn_Orbital");
                    sr.sortingLayerName = "Effects";
                    sr.sortingOrder = 25;
                    orbitalTransforms.Add(go.transform);
                }
            }
        }

        public void ReduceAllCooldowns(float fraction)
        {
            foreach (var r in runtimeSlots)
            {
                r.timer *= (1f - fraction);
            }
        }

        private void UpdateOrbitals(GameSession s)
        {
            var orbSlot = s.weapons.Find(w => w.weaponId == "orbital");
            int expectedCount = orbSlot != null ? (2 + orbSlot.level - 1 + s.BonusProjectiles) : 0;
            if (expectedCount != lastOrbitalLevel) RebuildAuraAndOrbitals(s);

            if (orbitalTransforms.Count == 0 || orbSlot == null) return;

            orbitalAngle += Time.deltaTime * (195f + orbSlot.level * 22f);
            float rad = 2.2f * s.AreaMultiplier;
            orbitalHitTick -= Time.deltaTime;
            bool checkDamage = orbitalHitTick <= 0f;
            if (checkDamage) orbitalHitTick = 0.22f;

            float dmg = GameCatalog.WeaponMap["orbital"].baseDamage * (1f + (orbSlot.level - 1) * 0.28f) * s.DamageMultiplier;

            for (int i = 0; i < orbitalTransforms.Count; i++)
            {
                float ang = (orbitalAngle + i * (360f / orbitalTransforms.Count)) * Mathf.Deg2Rad;
                Vector3 localPos = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * rad;
                orbitalTransforms[i].localPosition = localPos;
                orbitalTransforms[i].Rotate(0f, 0f, 360f * Time.deltaTime);

                if (checkDamage)
                {
                    Vector3 worldPos = orbitalTransforms[i].position;
                    var cols = Physics2D.OverlapCircleAll(worldPos, 0.55f);
                    foreach (var c in cols)
                    {
                        var en = c.GetComponent<EnemyController>();
                        if (en != null)
                        {
                            en.TakeDamage(dmg, (en.transform.position - transform.position).normalized * 3.5f, RollCrit(s));
                        }
                        var ep = c.GetComponent<EnemyProjectile>();
                        if (ep != null) Destroy(ep.gameObject);
                        var inter = c.GetComponent<ArenaInteractable>();
                        if (inter != null) inter.TakeWeaponHit(dmg);
                    }
                }
            }
        }

        private void UpdateWeaponSlots(GameSession s)
        {
            int visualIdx = 0;
            int visualTotal = runtimeSlots.FindAll(r => r.visualPivot != null).Count;

            foreach (var r in runtimeSlots)
            {
                var slotData = s.weapons.Find(w => w.weaponId == r.weaponId);
                if (slotData == null || !GameCatalog.WeaponMap.TryGetValue(r.weaponId, out var def)) continue;

                Transform target = FindNearestTarget(def.range);

                if (r.visualPivot != null)
                {
                    float orbitAng = (Time.time * 0.6f + visualIdx * (Mathf.PI * 2f / Mathf.Max(1, visualTotal)));
                    Vector3 anchor = new Vector3(Mathf.Cos(orbitAng), Mathf.Sin(orbitAng), 0f) * 0.72f;
                    r.recoil = Mathf.Lerp(r.recoil, 0f, Time.deltaTime * 14f);

                    Vector2 aimDir = target != null ? ((Vector2)(target.position - transform.position)).normalized : Vector2.right;
                    r.visualPivot.localPosition = anchor - (Vector3)(aimDir * r.recoil);
                    float deg = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
                    r.visualPivot.rotation = Quaternion.Euler(0f, 0f, deg);
                    if (r.sr != null) r.sr.flipY = Mathf.Abs(deg) > 90f;
                    visualIdx++;
                }

                r.timer -= Time.deltaTime * s.AttackSpeedMultiplier;
                if (r.timer <= 0f)
                {
                    if (def.kind == WeaponKind.Aura)
                    {
                        FireAura(def, slotData.level, s);
                        r.timer = def.cooldown;
                    }
                    else if (def.kind != WeaponKind.Orbital && target != null)
                    {
                        FireWeapon(def, slotData.level, s, target);
                        r.recoil = 0.22f;
                        float lvScale = 1f - (slotData.level - 1) * 0.07f;
                        r.timer = Mathf.Max(0.14f, def.cooldown * lvScale);
                    }
                }
            }
        }

        private Transform FindNearestTarget(float range)
        {
            float bestDist = range * range;
            Transform best = null;

            foreach (var e in EnemyController.ActiveEnemies)
            {
                if (e == null || !e.gameObject.activeInHierarchy) continue;
                float d2 = (e.transform.position - transform.position).sqrMagnitude;
                if (d2 < bestDist)
                {
                    bestDist = d2;
                    best = e.transform;
                }
            }

            if (best == null)
            {
                foreach (var obj in ArenaInteractable.Breakables)
                {
                    if (obj == null) continue;
                    float d2 = (obj.transform.position - transform.position).sqrMagnitude;
                    if (d2 < bestDist)
                    {
                        bestDist = d2;
                        best = obj.transform;
                    }
                }
            }
            return best;
        }

        private bool RollCrit(GameSession s) => Random.value < s.CritChance;

        private void FireWeapon(WeaponDef def, int lv, GameSession s, Transform target)
        {
            float lvDmg = 1f + (lv - 1) * 0.30f;
            bool evolved = lv >= 5;
            float dmg = def.baseDamage * lvDmg * s.DamageMultiplier;
            Vector2 baseDir = (target.position - transform.position).normalized;
            int count = def.projectileCount + s.BonusProjectiles + (evolved ? 1 : 0);
            int pierce = def.pierce + s.BonusPierce;

            AudioController.Instance?.PlaySFX(def.sfxKey, 0.58f, 0.08f, 0.05f);

            if (def.kind == WeaponKind.Projectile || def.kind == WeaponKind.Shotgun || def.kind == WeaponKind.Mortar)
            {
                float spread = def.kind == WeaponKind.Shotgun ? 34f : (count > 1 ? 14f : 0f);
                for (int i = 0; i < count; i++)
                {
                    float offset = count > 1 ? Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1)) : 0f;
                    Vector2 dir = Rotate(baseDir, offset);
                    bool crit = RollCrit(s);
                    SpawnProjectile(def, dir, crit ? dmg * 1.85f : dmg, pierce, crit, s.AreaMultiplier * (evolved ? 1.2f : 1f));
                }
            }
            else if (def.kind == WeaponKind.MeleeArc)
            {
                float rad = def.areaRadius * s.AreaMultiplier * (evolved ? 1.3f : 1f);
                Vector3 slashPos = transform.position + (Vector3)(baseDir * (rad * 0.55f));
                SpawnSlashVisual(slashPos, baseDir, rad * 0.65f);

                var cols = Physics2D.OverlapCircleAll(slashPos, rad * 0.72f);
                foreach (var c in cols)
                {
                    var en = c.GetComponent<EnemyController>();
                    if (en != null)
                    {
                        bool crit = RollCrit(s);
                        en.TakeDamage(crit ? dmg * 1.85f : dmg, baseDir * def.knockback, crit);
                    }
                    var ep = c.GetComponent<EnemyProjectile>();
                    if (ep != null) Destroy(ep.gameObject);
                    var inter = c.GetComponent<ArenaInteractable>();
                    if (inter != null) inter.TakeWeaponHit(dmg);
                }
            }
            else if (def.kind == WeaponKind.ChainLightning)
            {
                FireChainLightning(target.GetComponent<EnemyController>(), dmg, count, s);
            }
        }

        private void FireAura(WeaponDef def, int lv, GameSession s)
        {
            float r = def.areaRadius * s.AreaMultiplier * (1f + (lv - 1) * 0.15f);
            if (auraVisual != null) auraVisual.transform.localScale = Vector3.one * (r * 2f);
            float dmg = def.baseDamage * (1f + (lv - 1) * 0.25f) * s.DamageMultiplier;

            var cols = Physics2D.OverlapCircleAll(transform.position, r);
            foreach (var c in cols)
            {
                var en = c.GetComponent<EnemyController>();
                if (en != null)
                {
                    en.TakeDamage(dmg, Vector2.zero, RollCrit(s));
                }
            }
        }

        private void FireChainLightning(EnemyController first, float dmg, int hops, GameSession s)
        {
            if (first == null) return;
            var hitSet = new HashSet<EnemyController>();
            var points = new List<Vector3> { transform.position };
            EnemyController cur = first;

            for (int i = 0; i < hops && cur != null; i++)
            {
                hitSet.Add(cur);
                points.Add(cur.transform.position);
                bool crit = RollCrit(s);
                cur.TakeDamage(crit ? dmg * 1.85f : dmg, Vector2.zero, crit);

                EnemyController next = null;
                float best = 25f;
                foreach (var e in EnemyController.ActiveEnemies)
                {
                    if (e == null || hitSet.Contains(e)) continue;
                    float d2 = (e.transform.position - cur.transform.position).sqrMagnitude;
                    if (d2 < best)
                    {
                        best = d2;
                        next = e;
                    }
                }
                cur = next;
                dmg *= 0.9f;
            }

            GameObject lrObj = new GameObject("LightningArc", typeof(LineRenderer));
            var lr = lrObj.GetComponent<LineRenderer>();
            lr.positionCount = points.Count;
            lr.SetPositions(points.ToArray());
            lr.startWidth = 0.11f;
            lr.endWidth = 0.05f;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = new Color(0.55f, 0.92f, 1f, 1f);
            lr.endColor = new Color(0.85f, 0.98f, 1f, 0.9f);
            lr.sortingLayerName = "Effects";
            lr.sortingOrder = 40;
            Destroy(lrObj, 0.12f);
        }

        private void SpawnProjectile(WeaponDef def, Vector2 dir, float dmg, int pierce, bool isCrit, float areaScale)
        {
            if (AssetRegistry.Instance == null || AssetRegistry.Instance.projectilePrefab == null) return;
            var go = Instantiate(AssetRegistry.Instance.projectilePrefab, transform.position + (Vector3)(dir * 0.45f), Quaternion.identity);
            var proj = go.GetComponent<ProjectileBehaviour>();
            proj.Init(
                AssetRegistry.Instance.Get(def.projKey),
                dir * def.projectileSpeed,
                dmg,
                pierce,
                def.knockback,
                def.explodes,
                def.areaRadius * areaScale,
                def.appliesBleed,
                isCrit);
        }

        private void SpawnSlashVisual(Vector3 pos, Vector2 dir, float scale)
        {
            GameObject go = new GameObject("SlashFX", typeof(SpriteRenderer), typeof(FadeAndDestroy));
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * scale;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = AssetRegistry.Instance?.Get("Proj_Slash");
            sr.sortingLayerName = "Effects";
            sr.sortingOrder = 35;
            go.GetComponent<FadeAndDestroy>().Init(0.14f);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float ca = Mathf.Cos(rad);
            float sa = Mathf.Sin(rad);
            return new Vector2(v.x * ca - v.y * sa, v.x * sa + v.y * ca);
        }
    }
}
