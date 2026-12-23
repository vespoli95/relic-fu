using System.Collections.Generic;
using RelicFu.Combat;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Combat
{
    public enum HazardType
    {
        BrambleSnare,
        FireEmber,
        WraithDecoy
    }

    /// <summary>
    /// Persistent arena effects spawned by class abilities (Druid thorns, Pyromancer embers, Necromancer wraith decoys).
    /// </summary>
    public class HazardZone : MonoBehaviour
    {
        private static readonly List<HazardZone> _activeZones = new List<HazardZone>();

        private HazardType _type;
        private FighterController _owner;
        private float _radius;
        private float _duration;
        private float _power;
        private float _elapsed;
        private Transform _animRoot;
        private readonly List<Transform> _animatedParts = new List<Transform>();

        public static void ClearAll()
        {
            for (int i = _activeZones.Count - 1; i >= 0; i--)
            {
                if (_activeZones[i] != null) Destroy(_activeZones[i].gameObject);
            }
            _activeZones.Clear();
        }

        public static HazardZone SpawnBrambleSnare(Vector3 pos, FighterController owner, float radius, float duration, float slowFactor)
        {
            var go = new GameObject("Hazard_BrambleSnare");
            go.transform.position = new Vector3(pos.x, 0.04f, pos.z);

            var outerRingMat = VisualFactory.CreateTransparentMaterial(new Color(0.35f, 0.96f, 0.42f, 0.65f));
            var innerZoneMat = VisualFactory.CreateTransparentMaterial(new Color(0.14f, 0.50f, 0.22f, 0.36f));
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "ThornOuterRim", Vector3.zero, new Vector3(radius * 2.04f, 0.04f, radius * 2.04f), outerRingMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "ThornInnerFloor", new Vector3(0f, 0.01f, 0f), new Vector3(radius * 1.84f, 0.04f, radius * 1.84f), innerZoneMat);

            var animRoot = new GameObject("BriarCrown").transform;
            animRoot.SetParent(go.transform, false);
            animRoot.localScale = new Vector3(1f, 0.05f, 1f);

            var barkMat = VisualFactory.CreateLitMaterial(new Color(0.28f, 0.21f, 0.14f), 0.05f, 0.25f);
            var vineMat = VisualFactory.CreateLitMaterial(new Color(0.22f, 0.68f, 0.28f), 0.1f, 0.4f, new Color(0.10f, 0.42f, 0.14f));
            var budMat = VisualFactory.CreateLitMaterial(new Color(0.55f, 1.0f, 0.48f), 0.2f, 0.8f, new Color(0.35f, 0.95f, 0.35f) * 1.2f);

            int thornCount = 14;
            for (int i = 0; i < thornCount; i++)
            {
                float a = (i / (float)thornCount) * Mathf.PI * 2f;
                float r = radius * (i % 2 == 0 ? 0.92f : 0.72f);
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0.34f, Mathf.Sin(a) * r);
                var thorn = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, animRoot, $"BriarThorn_{i}", p, new Vector3(0.18f, 0.74f, 0.18f), i % 2 == 0 ? barkMat : vineMat);
                // Tilt thorns inward like a snapping bramble cage
                thorn.transform.rotation = Quaternion.LookRotation(-new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), Vector3.up) * Quaternion.Euler(26f, 0f, Random.Range(-12f, 12f));
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, thorn.transform, "ThornBud", new Vector3(0f, 0.48f, 0f), Vector3.one * 0.75f, budMat);
            }

            var zone = go.AddComponent<HazardZone>();
            zone._animRoot = animRoot;
            zone.Init(HazardType.BrambleSnare, owner, radius, duration, slowFactor);
            return zone;
        }

        public static HazardZone SpawnFireEmber(Vector3 pos, FighterController owner, float radius, float duration)
        {
            var go = new GameObject("Hazard_FireEmber");
            go.transform.position = new Vector3(pos.x, 0.05f, pos.z);

            var poolMat = VisualFactory.CreateTransparentMaterial(new Color(0.95f, 0.28f, 0.05f, 0.58f));
            var coreMat = VisualFactory.CreateLitMaterial(new Color(1f, 0.78f, 0.18f), 0.1f, 0.85f, new Color(1f, 0.55f, 0.1f) * 1.6f);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "FirePool", Vector3.zero, new Vector3(radius * 2f, 0.05f, radius * 2f), poolMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "LavaCore", new Vector3(0f, 0.02f, 0f), new Vector3(radius * 1.15f, 0.06f, radius * 1.15f), coreMat);

            var zone = go.AddComponent<HazardZone>();
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.094f + Random.Range(0f, 0.5f);
                Vector3 fp = new Vector3(Mathf.Cos(a) * radius * 0.35f, 0.26f, Mathf.Sin(a) * radius * 0.35f);
                var flame = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, go.transform, $"EmberFlame_{i}", fp, new Vector3(.45f, .76f, .45f), VisualFactory.Elemental(new Color(1f, .45f, .02f), false, i * 2));
                flame.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                zone._animatedParts.Add(flame.transform);
            }

            zone.Init(HazardType.FireEmber, owner, radius, duration, 1f);
            return zone;
        }

        public static HazardZone SpawnWraithDecoy(Vector3 pos, FighterController owner, float duration)
        {
            var go = new GameObject("Hazard_WraithDecoy");
            go.transform.position = new Vector3(pos.x, 0f, pos.z);

            float scale = owner != null ? owner.FighterScale : 1f;
            var cloakMat = VisualFactory.CreateTransparentMaterial(new Color(0.46f, 0.22f, 0.88f, 0.58f));
            var glowMat = VisualFactory.CreateLitMaterial(new Color(0.84f, 0.58f, 1.0f), 0.2f, 0.9f, new Color(0.76f, 0.42f, 1.0f) * 1.8f);
            var ringMat = VisualFactory.CreateTransparentMaterial(new Color(0.64f, 0.34f, 1.0f, 0.45f));

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "WraithFloorRing", new Vector3(0f, 0.04f, 0f), new Vector3(1.5f * scale, 0.03f, 1.5f * scale), ringMat);

            var spirit = new GameObject("WraithSpirit").transform;
            spirit.SetParent(go.transform, false);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Capsule, spirit, "WraithBody", new Vector3(0f, 0.82f * scale, 0f), new Vector3(0.82f, 0.72f, 0.82f) * scale, cloakMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, spirit, "WraithHood", new Vector3(0f, 1.48f * scale, 0f), Vector3.one * (0.62f * scale), cloakMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, spirit, "WraithEyeL", new Vector3(-0.12f, 1.50f, 0.27f) * scale, Vector3.one * (0.12f * scale), glowMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, spirit, "WraithEyeR", new Vector3(0.12f, 1.50f, 0.27f) * scale, Vector3.one * (0.12f * scale), glowMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, spirit, "PhantomScythe", new Vector3(0.55f, 1.05f, 0.15f) * scale, new Vector3(0.10f, 1.15f, 0.10f) * scale, glowMat);

            if (owner != null)
            {
                go.transform.rotation = owner.transform.rotation;
            }

            var zone = go.AddComponent<HazardZone>();
            zone._animRoot = spirit;
            zone.Init(HazardType.WraithDecoy, owner, 2.8f, duration, 2f);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "Danger", Vector3.up * .055f,
                new Vector3(5.6f, .02f, 5.6f), VisualFactory.CreateTransparentMaterial(new Color(.64f, .3f, 1f, .24f)));
            return zone;
        }

        private void Init(HazardType type, FighterController owner, float radius, float duration, float power)
        {
            _type = type;
            _owner = owner;
            _radius = radius;
            _duration = Mathf.Max(0.2f, duration);
            _power = power;
            _activeZones.Add(this);
        }

        private void Update()
        {
            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive) return;
            _elapsed += Time.deltaTime;
            if (_type == HazardType.WraithDecoy)
            {
                float fuse = _elapsed / Mathf.Max(.01f, _duration);
                _animRoot.localPosition = Vector3.up * (Mathf.Sin(_elapsed * (6 + fuse * 14)) * .16f);
                _animRoot.Rotate(0f, (45 + fuse * 220) * Time.deltaTime, 0f);
                if (fuse < 1 && (_elapsed < .3f || !EnemyNearby())) return;
                VisualFactory.SpawnRingPulse(transform.position, new Color(.76f, .38f, 1), .3f, _radius, .34f);
                VisualFactory.SpawnBurst(transform.position, Color.magenta, 18, 8, .36f, .24f);
                Classes.ClassAbilityRunner.Blast(_owner, transform.position, _radius, 2, "Wraith Bomb", 5);
                Destroy(gameObject);
                return;
            }
            if (_elapsed >= _duration)
            {
                Destroy(gameObject);
                return;
            }

            if (_type == HazardType.BrambleSnare && _animRoot != null)
            {
                float sprout = Mathf.Clamp01(_elapsed / 0.22f);
                float ease = 1f - (1f - sprout) * (1f - sprout);
                float shrinkOut = _elapsed > (_duration - 0.35f) ? Mathf.Clamp01((_duration - _elapsed) / 0.35f) : 1f;
                _animRoot.localScale = new Vector3(1f, Mathf.Max(0.05f, ease * shrinkOut), 1f);
                _animRoot.Rotate(0f, 12f * Time.deltaTime, 0f, Space.Self);
            }
            else if (_type == HazardType.FireEmber)
            {
                float fade = _elapsed > (_duration - 0.3f) ? Mathf.Clamp01((_duration - _elapsed) / 0.3f) : 1f;
                for (int i = 0; i < _animatedParts.Count; i++)
                {
                    if (_animatedParts[i] == null) continue;
                    float flicker = 0.7f + 0.45f * Mathf.Abs(Mathf.Sin(_elapsed * (11f + i * 3.5f) + i));
                    _animatedParts[i].localScale = new Vector3(.55f * fade, .88f * flicker * fade, .55f * fade);
                    _animatedParts[i].Rotate(0f, 140f * Time.deltaTime, 0f, Space.Self);
                }
            }

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;

            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive || f == _owner) continue;
                if (_owner != null && _owner.IsProtectedAlly(f)) continue;

                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= _radius)
                {
                    if (_type == HazardType.BrambleSnare)
                    {
                        f.ApplySlow(_power, 0.25f);
                    }
                    else if (_type == HazardType.FireEmber)
                    {
                        f.ReceiveHit(_owner, diff.normalized, 1, "Cinder Ember");
                    }
                }
            }
        }

        private bool EnemyNearby()
        {
            foreach (var fighter in MatchManager.Instance.Fighters)
            {
                if (!fighter.IsAlive || fighter == _owner || _owner.IsProtectedAlly(fighter)) continue;
                var delta = fighter.transform.position - transform.position;
                if (delta.x * delta.x + delta.z * delta.z <= 2.15f * 2.15f) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            _activeZones.Remove(this);
        }
    }
}
