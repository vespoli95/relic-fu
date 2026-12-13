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
            go.transform.position = new Vector3(pos.x, 0.06f, pos.z);

            var mat = VisualFactory.CreateTransparentMaterial(new Color(0.18f, 0.72f, 0.28f, 0.42f));
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "ThornRing", Vector3.zero, new Vector3(radius * 2f, 0.06f, radius * 2f), mat);

            var spikeMat = VisualFactory.CreateLitMaterial(new Color(0.24f, 0.52f, 0.2f), 0.1f, 0.3f, new Color(0.1f, 0.45f, 0.14f));
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 p = new Vector3(Mathf.Cos(a) * radius * 0.78f, 0.22f, Mathf.Sin(a) * radius * 0.78f);
                var spike = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "BriarSpike", p, new Vector3(0.22f, 0.55f, 0.22f), spikeMat);
                spike.transform.localRotation = Quaternion.Euler(Random.Range(-18f, 18f), a * Mathf.Rad2Deg, Random.Range(-18f, 18f));
            }

            var zone = go.AddComponent<HazardZone>();
            zone.Init(HazardType.BrambleSnare, owner, radius, duration, slowFactor);
            return zone;
        }

        public static HazardZone SpawnFireEmber(Vector3 pos, FighterController owner, float radius, float duration)
        {
            var go = new GameObject("Hazard_FireEmber");
            go.transform.position = new Vector3(pos.x, 0.08f, pos.z);

            var mat = VisualFactory.CreateTransparentMaterial(new Color(1f, 0.36f, 0.08f, 0.55f));
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "FirePool", Vector3.zero, new Vector3(radius * 2f, 0.06f, radius * 2f), mat);

            var zone = go.AddComponent<HazardZone>();
            zone.Init(HazardType.FireEmber, owner, radius, duration, 1f);
            return zone;
        }

        public static HazardZone SpawnWraithDecoy(Vector3 pos, FighterController owner, float duration)
        {
            var go = new GameObject("Hazard_WraithDecoy");
            go.transform.position = new Vector3(pos.x, 0f, pos.z);

            var mat = VisualFactory.CreateTransparentMaterial(new Color(0.55f, 0.32f, 0.95f, 0.52f));
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Capsule, go.transform, "WraithBody", new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.85f, 0.8f), mat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, go.transform, "WraithHood", new Vector3(0f, 1.55f, 0f), Vector3.one * 0.52f, mat);

            var zone = go.AddComponent<HazardZone>();
            zone.Init(HazardType.WraithDecoy, owner, 1.1f, duration, 1f);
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
            _elapsed += Time.deltaTime;
            if (_elapsed >= _duration)
            {
                Destroy(gameObject);
                return;
            }

            if (_type == HazardType.WraithDecoy)
            {
                transform.position += Vector3.up * (Mathf.Sin(_elapsed * 6f) * 0.25f * Time.deltaTime);
                return;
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
                        f.ReceiveLethalHit(_owner, diff.normalized, "Cinder Trail");
                    }
                }
            }
        }

        private void OnDestroy()
        {
            _activeZones.Remove(this);
        }
    }
}
