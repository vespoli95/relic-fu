using System.Collections.Generic;
using RelicFu.Combat;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Arena
{
    public enum RelicBlessingType
    {
        None = 0,
        SplitRelic = 1,
        PhantomBlade = 2,
        GiantRelic = 3,
        HasteRune = 4
    }

    /// <summary>
    /// Paired Runic Portal that teleports both Fighters and airborne Boomerangs across the arena!
    /// </summary>
    public class RunicPortal : MonoBehaviour
    {
        public RunicPortal LinkedPortal { get; set; }
        public Color PortalColor { get; private set; }

        private readonly Dictionary<Object, float> _cooldowns = new Dictionary<Object, float>();
        private Transform _spinRing;

        public static void CreatePair(Transform parent, Vector3 posA, Vector3 posB, Color color, string pairName)
        {
            var pA = CreateSingle(parent, posA, color, $"{pairName}_A");
            var pB = CreateSingle(parent, posB, color, $"{pairName}_B");
            pA.LinkedPortal = pB;
            pB.LinkedPortal = pA;
        }

        private static RunicPortal CreateSingle(Transform parent, Vector3 pos, Color color, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, 0.08f, pos.z);

            var rimMat = VisualFactory.CreateLitMaterial(color, 0.4f, 0.8f, color * 1.4f);
            var coreMat = VisualFactory.CreateTransparentMaterial(new Color(color.r, color.g, color.b, 0.45f));

            var ring = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "PortalRim", Vector3.zero, new Vector3(2.0f, 0.08f, 2.0f), rimMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "PortalCore", new Vector3(0f, 0.03f, 0f), new Vector3(1.55f, 0.09f, 1.55f), coreMat);

            var portal = go.AddComponent<RunicPortal>();
            portal.PortalColor = color;
            portal._spinRing = ring.transform;
            return portal;
        }

        private void Update()
        {
            if (_spinRing != null) _spinRing.Rotate(0f, 120f * Time.deltaTime, 0f);
            if (LinkedPortal == null || MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive) return;

            float now = Time.time;

            // Warp Fighters
            var fighters = MatchManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;

                if (_cooldowns.TryGetValue(f, out float readyAt) && now < readyAt) continue;

                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 0.95f)
                {
                    LinkedPortal._cooldowns[f] = now + 0.9f;
                    _cooldowns[f] = now + 0.9f;
                    f.TeleportTo(LinkedPortal.transform.position);
                    VisualFactory.SpawnRingPulse(transform.position, PortalColor, 0.2f, 1.6f, 0.25f);
                    VisualFactory.SpawnRingPulse(LinkedPortal.transform.position, PortalColor, 0.2f, 1.6f, 0.25f);
                    SoundFX.Play(SfxType.Portal, 0.85f);
                }
            }

            // Warp Airborne Class Projectiles (Arrows, Fireballs, Soul Bolts!)
            var projs = CombatProjectile.AllActive;
            for (int i = 0; i < projs.Count; i++)
            {
                if (projs[i] != null)
                {
                    TryWarpProjectile(projs[i], now);
                }
            }
        }

        private void TryWarpProjectile(CombatProjectile p, float now)
        {
            if (_cooldowns.TryGetValue(p, out float readyAt) && now < readyAt) return;

            Vector3 diff = p.transform.position - transform.position;
            diff.y = 0f;
            if (diff.magnitude <= 1.05f)
            {
                LinkedPortal._cooldowns[p] = now + 0.35f;
                _cooldowns[p] = now + 0.35f;
                Vector3 exitPos = LinkedPortal.transform.position;
                p.transform.position = new Vector3(exitPos.x, p.FlightHeight, exitPos.z);
                VisualFactory.SpawnBurst(exitPos + Vector3.up * 0.8f, PortalColor, 8, 6f, 0.22f, 0.16f);
                SoundFX.Play(SfxType.Portal, 0.65f, 0.14f);
            }
        }
    }

    /// <summary>
    /// Sunken Moat water pit: eliminates fighters who walk into deep water,
    /// while allowing daring Boomerang Fu-style dashes across the water!
    /// </summary>
    public class MoatWaterHazard : MonoBehaviour
    {
        private Vector2 _halfExtents;

        public static MoatWaterHazard Create(Transform parent, Vector3 center, float width, float depth, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(center.x, 0.02f, center.z);

            var waterMat = VisualFactory.CreateLitMaterial(new Color(0.08f, 0.36f, 0.56f), 0.2f, 0.85f, new Color(0.05f, 0.22f, 0.38f));
            var rimMat = VisualFactory.CreateLitMaterial(new Color(0.28f, 0.30f, 0.34f), 0.1f, 0.3f);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "MoatRim", new Vector3(0f, 0.01f, 0f), new Vector3(width + 0.35f, 0.05f, depth + 0.35f), rimMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "MoatWater", new Vector3(0f, 0.03f, 0f), new Vector3(width, 0.06f, depth), waterMat);

            var moat = go.AddComponent<MoatWaterHazard>();
            moat._halfExtents = new Vector2(width * 0.5f - 0.25f, depth * 0.5f - 0.25f);
            return moat;
        }

        private void Update()
        {
            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive) return;

            var fighters = MatchManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive || f.IsDashing || f.IsInvulnerable) continue;

                Vector3 local = f.transform.position - transform.position;
                if (Mathf.Abs(local.x) < _halfExtents.x && Mathf.Abs(local.z) < _halfExtents.y)
                {
                    VisualFactory.SpawnBurst(f.transform.position + Vector3.up * 0.3f, new Color(0.35f, 0.78f, 1f), 14, 7f, 0.4f, 0.22f);
                    f.ReceiveLethalHit(null, Vector3.up, "Sunken Moat");
                }
            }
        }
    }

    /// <summary>
    /// Destructible medieval wooden crate that provides temporary cover and shatters on boomerang/melee impact.
    /// </summary>
    public class DestructibleCrate : MonoBehaviour
    {
        public static DestructibleCrate Create(Transform parent, Vector3 pos, string name)
        {
            var woodMat = VisualFactory.CreateLitMaterial(new Color(0.48f, 0.31f, 0.16f), 0.05f, 0.2f);
            var bandMat = VisualFactory.CreateLitMaterial(new Color(0.24f, 0.25f, 0.29f), 0.7f, 0.5f);

            var crate = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, parent, name,
                new Vector3(pos.x, 0.65f, pos.z), new Vector3(1.25f, 1.3f, 1.25f), woodMat, keepCollider: true);
            crate.layer = 0;

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, crate.transform, "IronBandTop", new Vector3(0f, 0.34f, 0f), new Vector3(1.04f, 0.12f, 1.04f), bandMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, crate.transform, "IronBandBot", new Vector3(0f, -0.34f, 0f), new Vector3(1.04f, 0.12f, 1.04f), bandMat);

            return crate.AddComponent<DestructibleCrate>();
        }

        public void Shatter()
        {
            VisualFactory.SpawnBurst(transform.position, new Color(0.55f, 0.36f, 0.18f), 12, 8f, 0.35f, 0.22f);
            SoundFX.Play(SfxType.CrateBreak, 0.9f);
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Boomerang Fu-style temporary round-only Relic Shrine pickup (toggleable in game_config.json).
    /// Zero persistent progression — purely fun round modifiers!
    /// </summary>
    public class RelicShrine : MonoBehaviour
    {
        private static readonly List<RelicShrine> _active = new List<RelicShrine>();

        public RelicBlessingType Blessing { get; private set; }
        private Transform _orb;
        private Color _color;

        public static void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null) Destroy(_active[i].gameObject);
            }
            _active.Clear();
        }

        public static string GetBlessingDisplayName(RelicBlessingType type)
        {
            switch (type)
            {
                case RelicBlessingType.SplitRelic: return "MULTISHOT RUNE";
                case RelicBlessingType.PhantomBlade: return "SPECTRAL STRIKE";
                case RelicBlessingType.GiantRelic: return "TITAN FORCE";
                case RelicBlessingType.HasteRune: return "HASTE RUNE";
                default: return "";
            }
        }

        public static RelicShrine SpawnRandom(Vector3 pos)
        {
            RelicBlessingType[] pool =
            {
                RelicBlessingType.SplitRelic,
                RelicBlessingType.PhantomBlade,
                RelicBlessingType.GiantRelic,
                RelicBlessingType.HasteRune
            };
            var pick = pool[Random.Range(0, pool.Length)];
            return Spawn(pos, pick);
        }

        public static RelicShrine Spawn(Vector3 pos, RelicBlessingType blessing)
        {
            Color col = blessing switch
            {
                RelicBlessingType.SplitRelic => new Color(1.0f, 0.78f, 0.18f),
                RelicBlessingType.PhantomBlade => new Color(0.72f, 0.42f, 1.0f),
                RelicBlessingType.GiantRelic => new Color(1.0f, 0.34f, 0.24f),
                _ => new Color(0.24f, 0.96f, 0.76f)
            };

            var go = new GameObject($"RelicShrine_{blessing}");
            go.transform.position = new Vector3(pos.x, 0f, pos.z);

            var stoneMat = VisualFactory.CreateLitMaterial(new Color(0.32f, 0.34f, 0.40f), 0.2f, 0.4f);
            var orbMat = VisualFactory.CreateLitMaterial(col, 0.4f, 0.85f, col * 1.5f);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "Pedestal", new Vector3(0f, 0.25f, 0f), new Vector3(1.1f, 0.25f, 1.1f), stoneMat);
            var orb = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "RelicCrystal", new Vector3(0f, 1.05f, 0f), Vector3.one * 0.52f, orbMat);
            VisualFactory.SpawnRingPulse(pos, col, 0.2f, 2.0f, 0.4f);

            var shrine = go.AddComponent<RelicShrine>();
            shrine.Blessing = blessing;
            shrine._orb = orb.transform;
            shrine._color = col;
            _active.Add(shrine);
            return shrine;
        }

        private void Update()
        {
            if (_orb != null)
            {
                _orb.Rotate(40f * Time.deltaTime, 110f * Time.deltaTime, 25f * Time.deltaTime);
                _orb.localPosition = new Vector3(0f, 1.05f + Mathf.Sin(Time.time * 4f) * 0.16f, 0f);
            }

            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive) return;

            var fighters = MatchManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;

                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 1.25f)
                {
                    f.GrantRoundBlessing(Blessing);
                    VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.9f, _color, 14, 8f, 0.35f, 0.22f);
                    VisualFactory.SpawnRingPulse(transform.position, _color, 0.3f, 2.6f, 0.32f);
                    SoundFX.Play(SfxType.ShrinePickup, 0.9f);
                    Destroy(gameObject);
                    return;
                }
            }
        }

        private void OnDestroy()
        {
            _active.Remove(this);
        }
    }
}
