using System.Collections.Generic;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.UI;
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
        private Transform _innerGlyph;
        private Transform _floatingOrb;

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
            var stoneMat = VisualFactory.CreateLitMaterial(new Color(0.24f, 0.20f, 0.36f), 0.2f, 0.45f);
            var goldMat = VisualFactory.CreateLitMaterial(new Color(0.95f, 0.78f, 0.28f), 0.65f, 0.78f);
            var coreMat = VisualFactory.CreateTransparentMaterial(new Color(color.r, color.g, color.b, 0.45f));

            var ring = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "PortalRim", Vector3.zero, new Vector3(2.15f, 0.08f, 2.15f), rimMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "PortalCore", new Vector3(0f, 0.03f, 0f), new Vector3(1.65f, 0.09f, 1.65f), coreMat);
            var innerGlyph = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "PortalInnerGlyph", new Vector3(0f, 0.045f, 0f), new Vector3(1.05f, 0.03f, 1.05f), rimMat);

            float[] sides = { -1f, 1f };
            for (int i = 0; i < sides.Length; i++)
            {
                float s = sides[i];
                string tag = s > 0 ? "R" : "L";
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, $"ArchPylon_{tag}", new Vector3(s * 1.08f, 0.36f, 0f), new Vector3(0.24f, 0.72f, 0.24f), stoneMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, $"ArchCap_{tag}", new Vector3(s * 1.08f, 0.76f, 0f), new Vector3(0.30f, 0.10f, 0.30f), goldMat);
            }

            var orb = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, go.transform, "PortalBeaconOrb", new Vector3(0f, 0.68f, 0f), Vector3.one * 0.24f, rimMat);

            var portal = go.AddComponent<RunicPortal>();
            portal.PortalColor = color;
            portal._spinRing = ring.transform;
            portal._innerGlyph = innerGlyph.transform;
            portal._floatingOrb = orb.transform;
            return portal;
        }

        private void Update()
        {
            if (_spinRing != null) _spinRing.Rotate(0f, 120f * Time.deltaTime, 0f);
            if (_innerGlyph != null) _innerGlyph.Rotate(0f, -95f * Time.deltaTime, 0f);
            if (_floatingOrb != null) _floatingOrb.localPosition = new Vector3(0f, 0.66f + Mathf.Sin(Time.time * 3.8f + transform.position.x) * 0.12f, 0f);
            if (LinkedPortal == null || MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive) return;

            float now = Time.time;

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

    public struct MoatStyle
    {
        public Color WaterColor;
        public Color WaterEmissive;
        public Color RimColor;
        public Color FoamColor;

        public static MoatStyle Default => new MoatStyle
        {
            WaterColor = new Color(0.08f, 0.44f, 0.66f),
            WaterEmissive = new Color(0.06f, 0.26f, 0.44f),
            RimColor = new Color(0.32f, 0.36f, 0.42f),
            FoamColor = new Color(0.68f, 0.92f, 1.0f)
        };
    }

    /// <summary>
    /// Sunken Moat water pit: eliminates fighters who walk into deep water,
    /// while allowing daring dashes across the water!
    /// </summary>
    public class MoatWaterHazard : MonoBehaviour
    {
        private Vector2 _halfExtents;
        private Transform _waterMesh;
        private Material _waterMat;
        private Color _baseEmissive;
        private readonly List<Transform> _foamStrips = new List<Transform>();

        public static MoatWaterHazard Create(Transform parent, Vector3 center, float width, float depth, string name, MoatStyle? style = null)
        {
            var s = style ?? MoatStyle.Default;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(center.x, 0.02f, center.z);

            var waterMat = new Material(VisualFactory.CreateLitMaterial(s.WaterColor, 0.22f, 0.90f, s.WaterEmissive));
            var rimMat = VisualFactory.CreateLitMaterial(s.RimColor, 0.14f, 0.35f);
            var brassMat = VisualFactory.CreateLitMaterial(new Color(0.76f, 0.54f, 0.24f), 0.60f, 0.70f);
            var foamMat = VisualFactory.CreateLitMaterial(s.FoamColor, 0.05f, 0.70f, new Color(0.28f, 0.52f, 0.65f));

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "MoatOuterCoping", new Vector3(0f, 0.005f, 0f), new Vector3(width + 0.55f, 0.04f, depth + 0.55f), rimMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "MoatRim", new Vector3(0f, 0.015f, 0f), new Vector3(width + 0.32f, 0.055f, depth + 0.32f), rimMat);
            var waterMesh = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "MoatWater", new Vector3(0f, 0.032f, 0f), new Vector3(width, 0.06f, depth), waterMat);

            Vector2[] bollards =
            {
                new Vector2(-width * 0.5f - 0.12f, -depth * 0.5f - 0.12f),
                new Vector2(width * 0.5f + 0.12f, -depth * 0.5f - 0.12f),
                new Vector2(-width * 0.5f - 0.12f, depth * 0.5f + 0.12f),
                new Vector2(width * 0.5f + 0.12f, depth * 0.5f + 0.12f)
            };
            for (int i = 0; i < bollards.Length; i++)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, $"MoatBollard_{i}", new Vector3(bollards[i].x, 0.16f, bollards[i].y), new Vector3(0.24f, 0.16f, 0.24f), brassMat);
            }

            var moat = go.AddComponent<MoatWaterHazard>();
            moat._halfExtents = new Vector2(width * 0.5f - 0.25f, depth * 0.5f - 0.25f);
            moat._waterMesh = waterMesh.transform;
            moat._waterMat = waterMat;
            moat._baseEmissive = s.WaterEmissive;

            for (int i = 0; i < 3; i++)
            {
                float fz = ((i - 1) / 3f) * (depth * 0.7f);
                var strip = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, $"MoatFoam_{i}", new Vector3(0f, 0.065f, fz), new Vector3(width * 0.62f, 0.015f, 0.16f), foamMat);
                moat._foamStrips.Add(strip.transform);
            }

            return moat;
        }

        private void Update()
        {
            float t = Time.time;
            if (_waterMesh != null)
            {
                Vector3 p = _waterMesh.localPosition;
                p.y = 0.032f + Mathf.Sin(t * 2.6f + transform.position.x) * 0.006f;
                _waterMesh.localPosition = p;
            }
            if (_waterMat != null && _waterMat.HasProperty("_EmissionColor"))
            {
                float pulse = 0.85f + 0.25f * Mathf.Sin(t * 3.1f + transform.position.z);
                _waterMat.SetColor("_EmissionColor", _baseEmissive * pulse);
            }
            for (int i = 0; i < _foamStrips.Count; i++)
            {
                var st = _foamStrips[i];
                if (st == null) continue;
                Vector3 p = st.localPosition;
                p.x = Mathf.Sin(t * 1.6f + i * 1.9f + transform.position.x) * (_halfExtents.x * 0.24f);
                st.localPosition = p;
            }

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

    public struct CrateStyle
    {
        public Color WoodColor;
        public Color BandColor;
        public Color BurstColor;

        public static CrateStyle Default => new CrateStyle
        {
            WoodColor = new Color(0.58f, 0.34f, 0.15f),
            BandColor = new Color(0.22f, 0.24f, 0.28f),
            BurstColor = new Color(0.62f, 0.38f, 0.18f)
        };
    }

    /// <summary>
    /// Destructible medieval brown wooden barrel that provides temporary cover and shatters on impact.
    /// </summary>
    public class DestructibleCrate : MonoBehaviour
    {
        private Color _burstColor = new Color(0.62f, 0.38f, 0.18f);
        private Color _bandColor = new Color(0.22f, 0.24f, 0.28f);

        public static DestructibleCrate Create(Transform parent, Vector3 pos, string name, CrateStyle? style = null)
        {
            var s = style ?? CrateStyle.Default;
            Color woodDark = s.WoodColor * 0.55f;
            woodDark.a = 1f;
            Color woodLight = new Color(Mathf.Min(1f, s.WoodColor.r * 1.28f), Mathf.Min(1f, s.WoodColor.g * 1.28f), Mathf.Min(1f, s.WoodColor.b * 1.28f));

            var woodMat = VisualFactory.CreateLitMaterial(s.WoodColor, 0.04f, 0.26f);
            var woodDarkMat = VisualFactory.CreateLitMaterial(woodDark, 0.04f, 0.20f);
            var woodLightMat = VisualFactory.CreateLitMaterial(woodLight, 0.04f, 0.30f);
            var bandMat = VisualFactory.CreateLitMaterial(s.BandColor, 0.75f, 0.55f);

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, 0f, pos.z);
            float yaw = ((pos.x * 37f + pos.z * 53f) % 70f) - 35f;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.layer = 0;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, 0f);
            col.size = new Vector3(1.15f, 1.25f, 1.15f);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "BarrelCore", new Vector3(0f, 0.60f, 0f), new Vector3(0.98f, 0.60f, 0.98f), woodMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "BarrelBelly", new Vector3(0f, 0.60f, 0f), new Vector3(1.12f, 0.34f, 1.12f), woodMat);

            for (int i = 0; i < 4; i++)
            {
                var groove = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, root.transform, $"StaveGroove_{i}", new Vector3(0f, 0.60f, 0f), new Vector3(1.06f, 1.14f, 0.05f), woodDarkMat);
                groove.transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f);
            }

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "IronHoopTop", new Vector3(0f, 0.96f, 0f), new Vector3(1.10f, 0.065f, 1.10f), bandMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "IronHoopBot", new Vector3(0f, 0.26f, 0f), new Vector3(1.10f, 0.065f, 1.10f), bandMat);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "BarrelTopRim", new Vector3(0f, 1.21f, 0f), new Vector3(1.00f, 0.04f, 1.00f), woodDarkMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "BarrelLid", new Vector3(0f, 1.225f, 0f), new Vector3(0.84f, 0.03f, 0.84f), woodLightMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, root.transform, "LidSeamA", new Vector3(0f, 1.255f, -0.18f), new Vector3(0.80f, 0.025f, 0.05f), woodDarkMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, root.transform, "LidSeamB", new Vector3(0f, 1.255f, 0.18f), new Vector3(0.80f, 0.025f, 0.05f), woodDarkMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "CorkBung", new Vector3(0.22f, 1.26f, 0f), new Vector3(0.14f, 0.04f, 0.14f), woodDarkMat);

            var dc = root.AddComponent<DestructibleCrate>();
            dc._burstColor = s.BurstColor;
            dc._bandColor = s.BandColor;
            return dc;
        }

        public void Shatter()
        {
            Vector3 burstCenter = transform.position + Vector3.up * 0.65f;
            VisualFactory.SpawnBurst(burstCenter, _burstColor, 16, 8.5f, 0.38f, 0.22f);
            VisualFactory.SpawnBurst(burstCenter, _bandColor, 5, 6.5f, 0.30f, 0.14f);
            SoundFX.Play(SfxType.CrateBreak, 0.9f);
            Destroy(gameObject);
        }
    }

    public struct FountainStyle
    {
        public Color RimColor;
        public Color StoneColor;
        public Color WaterColor;
        public Color WaterEmissive;
        public Color CrystalColor;
        public Color CrystalEmissive;
        public Color CooldownColor;
        public Color ChargeColor;
        public string CalloutText;
        public Color WardColor;

        public static FountainStyle Default => new FountainStyle
        {
            RimColor = new Color(0.95f, 0.76f, 0.24f),
            StoneColor = new Color(0.86f, 0.78f, 0.62f),
            WaterColor = new Color(0.14f, 0.78f, 0.92f),
            WaterEmissive = new Color(0.12f, 0.56f, 0.78f),
            CrystalColor = new Color(1.0f, 0.85f, 0.25f),
            CrystalEmissive = new Color(1.0f, 0.78f, 0.20f),
            CooldownColor = new Color(0.28f, 0.65f, 0.85f),
            ChargeColor = new Color(1.0f, 0.86f, 0.22f, 0.55f),
            CalloutText = "SOLAR WARD!",
            WardColor = new Color(1f, 0.88f, 0.25f)
        };
    }

    /// <summary>
    /// Interactive Central Sanctum Well / Fountain:
    /// Standing inside charges the fountain over 1.6s, erupting in a Pulse that grants Aegis Ward
    /// and blasts nearby rivals outward before entering a 9s recharge.
    /// </summary>
    public class SunstoneFountain : MonoBehaviour
    {
        private Transform _crystal;
        private Material _crystalMat;
        private Transform _chargeRing;
        private Material _chargeMat;
        private Transform _waterRing;
        private FountainStyle _style;
        private float _charge;
        private float _cooldown;

        public static SunstoneFountain Create(Transform parent, Vector3 center, FountainStyle? style = null)
        {
            var s = style ?? FountainStyle.Default;
            var go = new GameObject("SunstoneFountain");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(center.x, 0f, center.z);

            var goldMat = VisualFactory.CreateLitMaterial(s.RimColor, 0.65f, 0.78f);
            var stoneMat = VisualFactory.CreateLitMaterial(s.StoneColor, 0.12f, 0.40f);
            var waterMat = VisualFactory.CreateLitMaterial(s.WaterColor, 0.15f, 0.92f, s.WaterEmissive);
            var crystalMat = new Material(VisualFactory.CreateLitMaterial(s.CrystalColor, 0.35f, 0.90f, s.CrystalEmissive));
            var chargeMat = VisualFactory.CreateTransparentMaterial(s.ChargeColor);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "FountainOuterRim", new Vector3(0f, 0.02f, 0f), new Vector3(4.4f, 0.03f, 4.4f), goldMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "FountainInnerStone", new Vector3(0f, 0.026f, 0f), new Vector3(4.0f, 0.03f, 4.0f), stoneMat);
            var waterRing = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "FountainWater", new Vector3(0f, 0.034f, 0f), new Vector3(3.6f, 0.03f, 3.6f), waterMat);

            Vector2[] spouts = { new Vector2(-1.75f, 0f), new Vector2(1.75f, 0f), new Vector2(0f, -1.75f), new Vector2(0f, 1.75f) };
            for (int i = 0; i < spouts.Length; i++)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, $"Spout_{i}", new Vector3(spouts[i].x, 0.065f, spouts[i].y), new Vector3(0.42f, 0.08f, 0.42f), goldMat);
            }

            var crystal = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "SolarCrystal", new Vector3(0f, 0.52f, 0f), new Vector3(0.42f, 0.42f, 0.42f), crystalMat);
            crystal.transform.localRotation = Quaternion.Euler(35f, 45f, 35f);

            var chargeRing = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "SolarChargeRing", new Vector3(0f, 0.052f, 0f), new Vector3(0.4f, 0.025f, 0.4f), chargeMat);
            chargeRing.SetActive(false);

            var f = go.AddComponent<SunstoneFountain>();
            f._crystal = crystal.transform;
            f._crystalMat = crystalMat;
            f._chargeRing = chargeRing.transform;
            f._chargeMat = chargeMat;
            f._waterRing = waterRing.transform;
            f._style = s;
            return f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_crystal != null) _crystal.Rotate(0f, 85f * dt, 0f);
            if (_waterRing != null) _waterRing.Rotate(0f, -18f * dt, 0f);

            if (_cooldown > 0f)
            {
                _cooldown = Mathf.Max(0f, _cooldown - dt);
                if (_crystal != null) _crystal.localPosition = new Vector3(0f, 0.34f + Mathf.Sin(Time.time * 2.5f) * 0.05f, 0f);
                if (_crystalMat != null)
                {
                    _crystalMat.color = _style.CooldownColor;
                    if (_crystalMat.HasProperty("_EmissionColor"))
                        _crystalMat.SetColor("_EmissionColor", _style.CooldownColor * 0.45f);
                }
                if (_chargeRing != null) _chargeRing.gameObject.SetActive(false);
                _charge = 0f;
                return;
            }

            if (_crystal != null) _crystal.localPosition = new Vector3(0f, 0.54f + Mathf.Sin(Time.time * 3.8f) * 0.09f, 0f);
            if (_crystalMat != null)
            {
                _crystalMat.color = _style.CrystalColor;
                if (_crystalMat.HasProperty("_EmissionColor"))
                    _crystalMat.SetColor("_EmissionColor", _style.CrystalEmissive * (0.9f + Mathf.Sin(Time.time * 4.5f) * 0.25f));
            }

            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive)
            {
                if (_chargeRing != null) _chargeRing.gameObject.SetActive(false);
                return;
            }

            var fighters = MatchManager.Instance.Fighters;
            FighterController occupant = null;
            int count = 0;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 2.15f)
                {
                    occupant = f;
                    count++;
                }
            }

            if (count == 1 && occupant != null)
            {
                _charge = Mathf.Min(1f, _charge + dt / 1.6f);
                if (_chargeRing != null)
                {
                    _chargeRing.gameObject.SetActive(true);
                    float ringSize = 0.8f + _charge * 3.5f;
                    _chargeRing.localScale = new Vector3(ringSize, 0.025f, ringSize);
                }
                if (_chargeMat != null)
                {
                    _chargeMat.color = new Color(_style.ChargeColor.r, _style.ChargeColor.g, _style.ChargeColor.b, 0.35f + _charge * 0.45f);
                }
                if (_charge >= 1f)
                {
                    Erupt(occupant, fighters);
                }
            }
            else if (count > 1)
            {
                if (_chargeRing != null) _chargeRing.gameObject.SetActive(_charge > 0.02f);
            }
            else
            {
                _charge = Mathf.Max(0f, _charge - dt * 0.85f);
                if (_chargeRing != null)
                {
                    bool vis = _charge > 0.02f;
                    _chargeRing.gameObject.SetActive(vis);
                    if (vis)
                    {
                        float ringSize = 0.8f + _charge * 3.5f;
                        _chargeRing.localScale = new Vector3(ringSize, 0.025f, ringSize);
                    }
                }
            }
        }

        private void Erupt(FighterController champion, IReadOnlyList<FighterController> fighters)
        {
            _charge = 0f;
            _cooldown = 9.0f;
            if (_chargeRing != null) _chargeRing.gameObject.SetActive(false);

            champion.GrantAegisWard(2.5f);
            FloatingTextOverlay.Spawn(champion.transform.position, _style.CalloutText, _style.WardColor, 1.15f);
            VisualFactory.SpawnRingPulse(transform.position, new Color(_style.WardColor.r, _style.WardColor.g, _style.WardColor.b, 0.9f), 0.6f, 5.5f, 0.42f);
            VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.85f, _style.WardColor, 18, 10f, 0.42f, 0.22f);
            SoundFX.Play(SfxType.AbilityTemplar, 0.88f);
            CameraRig.Instance?.AddShake(0.35f, 0.10f);

            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive || f == champion) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist <= 5.5f)
                {
                    Vector3 push = dist > 0.01f ? diff / dist : Vector3.forward;
                    f.ApplyKnockback(push * 13.0f);
                    VisualFactory.SpawnBurst(f.transform.position + Vector3.up * 0.6f, _style.WardColor, 8, 6f, 0.25f, 0.16f);
                }
            }
        }
    }

    public enum LaunchPadShapeStyle
    {
        WindRune = 0,
        ArcaneGlyph = 1,
        SporeCap = 2
    }

    public struct LaunchPadStyle
    {
        public Color RimColor;
        public Color BaseColor;
        public Color RuneColor;
        public Color RuneEmissive;
        public string CalloutText;
        public float LaunchSpeed;
        public float ProjectileBoost;
        public LaunchPadShapeStyle ShapeStyle;

        public static LaunchPadStyle Default => new LaunchPadStyle
        {
            RimColor = new Color(0.92f, 0.74f, 0.25f),
            BaseColor = new Color(0.14f, 0.56f, 0.72f),
            RuneColor = new Color(0.26f, 0.96f, 0.88f),
            RuneEmissive = new Color(0.28f, 1.15f, 0.98f),
            CalloutText = "WIND BOOST!",
            LaunchSpeed = 16.5f,
            ProjectileBoost = 1.38f,
            ShapeStyle = LaunchPadShapeStyle.WindRune
        };
    }

    /// <summary>
    /// Quadrant Boost Pad / Bounce Shroom:
    /// Launches fighters along their facing direction and supercharges passing projectiles!
    /// </summary>
    public class SunstoneLaunchPad : MonoBehaviour
    {
        private Transform _spinRune;
        private Material _runeMat;
        private LaunchPadStyle _style;
        private float _cooldown;
        private float _bounceAnim;
        private readonly Dictionary<Object, float> _projCooldowns = new Dictionary<Object, float>();

        public static SunstoneLaunchPad Create(Transform parent, Vector3 pos, string name, LaunchPadStyle? style = null)
        {
            var s = style ?? LaunchPadStyle.Default;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, 0.025f, pos.z);

            var rimMat = VisualFactory.CreateLitMaterial(s.RimColor, 0.6f, 0.75f);
            var baseMat = VisualFactory.CreateLitMaterial(s.BaseColor, 0.25f, 0.75f);
            var runeMat = new Material(VisualFactory.CreateLitMaterial(s.RuneColor, 0.3f, 0.85f, s.RuneEmissive));

            GameObject spinRune;
            if (s.ShapeStyle == LaunchPadShapeStyle.SporeCap)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "MossRing", Vector3.zero, new Vector3(2.1f, 0.03f, 2.1f), rimMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "ShroomStem", new Vector3(0f, 0.08f, 0f), new Vector3(0.95f, 0.14f, 0.95f), baseMat);
                spinRune = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, go.transform, "SporeCap", new Vector3(0f, 0.16f, 0f), new Vector3(1.85f, 0.42f, 1.85f), runeMat);
            }
            else
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "PadRim", Vector3.zero, new Vector3(2.1f, 0.025f, 2.1f), rimMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "PadBase", new Vector3(0f, 0.015f, 0f), new Vector3(1.75f, 0.025f, 1.75f), baseMat);
                Vector3 crossScale = s.ShapeStyle == LaunchPadShapeStyle.ArcaneGlyph ? new Vector3(1.22f, 0.022f, 1.22f) : new Vector3(1.05f, 0.02f, 1.05f);
                spinRune = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, go.transform, "WindRuneCross", new Vector3(0f, 0.032f, 0f), crossScale, runeMat);
                if (s.ShapeStyle == LaunchPadShapeStyle.ArcaneGlyph)
                    spinRune.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            }

            var pad = go.AddComponent<SunstoneLaunchPad>();
            pad._spinRune = spinRune.transform;
            pad._runeMat = runeMat;
            pad._style = s;
            return pad;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool ready = _cooldown <= 0f;
            if (_spinRune != null)
            {
                if (_style.ShapeStyle == LaunchPadShapeStyle.SporeCap)
                {
                    if (_bounceAnim > 0f)
                    {
                        _bounceAnim = Mathf.Max(0f, _bounceAnim - dt * 3.5f);
                        float sc = 1f + Mathf.Sin(_bounceAnim * Mathf.PI) * 0.28f;
                        _spinRune.localScale = new Vector3(1.85f * sc, 0.42f * (1.25f - 0.25f * sc), 1.85f * sc);
                    }
                    else
                    {
                        float breathe = 1f + Mathf.Sin(Time.time * 3.2f + transform.position.x) * 0.04f;
                        _spinRune.localScale = new Vector3(1.85f * breathe, 0.42f, 1.85f * breathe);
                    }
                }
                else
                {
                    _spinRune.Rotate(0f, (ready ? 135f : 30f) * dt, 0f);
                }
            }

            if (_cooldown > 0f)
            {
                _cooldown = Mathf.Max(0f, _cooldown - dt);
                if (_runeMat != null)
                {
                    _runeMat.color = _style.RuneColor * 0.42f;
                    if (_runeMat.HasProperty("_EmissionColor"))
                        _runeMat.SetColor("_EmissionColor", _style.RuneEmissive * 0.20f);
                }
            }
            else if (_runeMat != null)
            {
                _runeMat.color = _style.RuneColor;
                if (_runeMat.HasProperty("_EmissionColor"))
                    _runeMat.SetColor("_EmissionColor", _style.RuneEmissive);
            }

            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive) return;

            float now = Time.time;
            var projs = CombatProjectile.AllActive;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p == null) continue;
                if (_projCooldowns.TryGetValue(p, out float readyAt) && now < readyAt) continue;

                Vector3 diff = p.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 1.35f)
                {
                    _projCooldowns[p] = now + 0.6f;
                    p.BoostSpeed(_style.ProjectileBoost);
                    VisualFactory.SpawnRingPulse(transform.position, new Color(_style.RuneColor.r, _style.RuneColor.g, _style.RuneColor.b, 0.85f), 0.25f, 1.5f, 0.24f);
                    SoundFX.Play(SfxType.ShrinePickup, 0.42f, 0.14f);
                }
            }

            if (_cooldown > 0f) return;

            var fighters = MatchManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 1.25f)
                {
                    Vector3 dir = f.FacingDirection;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    dir.Normalize();

                    f.ApplyKnockback(dir * _style.LaunchSpeed);
                    _cooldown = 2.8f;
                    _bounceAnim = 1.0f;
                    VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.5f, _style.RuneColor, 12, 8f, 0.30f, 0.18f);
                    VisualFactory.SpawnRingPulse(transform.position, new Color(_style.RuneColor.r, _style.RuneColor.g, _style.RuneColor.b, 0.9f), 0.3f, 2.0f, 0.28f);
                    FloatingTextOverlay.Spawn(f.transform.position, _style.CalloutText, _style.RuneColor, 0.85f);
                    SoundFX.Play(SfxType.Dash, 0.85f, 0.12f);
                    break;
                }
            }
        }
    }

    public enum BarrelShapeStyle
    {
        Barrel = 0,
        SporePod = 1
    }

    public struct BarrelStyle
    {
        public Color BodyColor;
        public Color HoopColor;
        public Color SparkColor;
        public Color WarningColor;
        public string SourceLabel;
        public BarrelShapeStyle ShapeStyle;

        public static BarrelStyle Default => new BarrelStyle
        {
            BodyColor = new Color(0.76f, 0.16f, 0.14f),
            HoopColor = new Color(0.92f, 0.72f, 0.22f),
            SparkColor = new Color(1.0f, 0.56f, 0.12f),
            WarningColor = new Color(1.0f, 0.42f, 0.10f, 0.45f),
            SourceLabel = "Alchemist Barrel",
            ShapeStyle = BarrelShapeStyle.Barrel
        };
    }

    /// <summary>
    /// Volatile Alchemist Barrel / Naval Powder Keg / Thorn-Pod:
    /// Ignites when struck or shot, sliding & ricocheting before exploding for 1 damage + knockback,
    /// shattering nearby crates and chain-igniting neighboring barrels!
    /// </summary>
    public class AlchemistBarrel : MonoBehaviour
    {
        private static readonly List<AlchemistBarrel> _allBarrels = new List<AlchemistBarrel>();

        private Vector3 _homePos;
        private BoxCollider _collider;
        private Transform _bodyMesh;
        private Material _bodyMat;
        private Transform _fuseSpark;
        private GameObject _warningRing;
        private Material _warningMat;
        private Vector3 _baseScale;
        private string _sourceLabel = "Alchemist Barrel";
        private readonly List<Renderer> _renderers = new List<Renderer>();

        private bool _alive = true;
        private bool _ignited;
        private float _fuseTimer;
        private float _respawnTimer;
        private Vector3 _slideVel;
        private FighterController _instigator;

        public static AlchemistBarrel Create(Transform parent, Vector3 pos, string name, BarrelStyle? style = null)
        {
            var s = style ?? BarrelStyle.Default;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            go.layer = 0;

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.68f, 0f);
            col.size = new Vector3(1.25f, 1.35f, 1.25f);

            var bodyMat = new Material(VisualFactory.CreateLitMaterial(s.BodyColor, 0.12f, 0.35f));
            var hoopMat = VisualFactory.CreateLitMaterial(s.HoopColor, 0.72f, 0.68f);
            var sealMat = VisualFactory.CreateLitMaterial(s.SparkColor, 0.2f, 0.8f, s.SparkColor * 1.35f);
            var warningMat = VisualFactory.CreateTransparentMaterial(s.WarningColor);

            GameObject body;
            GameObject spark;
            Vector3 baseScale;
            if (s.ShapeStyle == BarrelShapeStyle.SporePod)
            {
                baseScale = new Vector3(1.18f, 1.18f, 1.18f);
                body = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, go.transform, "SporePodBody", new Vector3(0f, 0.62f, 0f), baseScale, bodyMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, body.transform, "PodVineCollar", new Vector3(0f, -0.35f, 0f), new Vector3(1.04f, 0.12f, 1.04f), hoopMat);
                spark = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, body.transform, "FuseSpark", new Vector3(0f, 0.55f, 0f), Vector3.one * 0.28f, sealMat);
            }
            else
            {
                baseScale = new Vector3(1.08f, 0.68f, 1.08f);
                body = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "BarrelBody", new Vector3(0f, 0.68f, 0f), baseScale, bodyMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, body.transform, "BrassHoopTop", new Vector3(0f, 0.55f, 0f), new Vector3(1.06f, 0.12f, 1.06f), hoopMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, body.transform, "BrassHoopBot", new Vector3(0f, -0.55f, 0f), new Vector3(1.06f, 0.12f, 1.06f), hoopMat);
                spark = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, body.transform, "FuseSpark", new Vector3(0f, 1.15f, 0f), Vector3.one * 0.26f, sealMat);
            }

            var warn = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "ExplosionWarning", new Vector3(0f, 0.04f, 0f), new Vector3(6.8f, 0.02f, 6.8f), warningMat);
            warn.SetActive(false);

            var barrel = go.AddComponent<AlchemistBarrel>();
            barrel._homePos = new Vector3(pos.x, 0f, pos.z);
            barrel._collider = col;
            barrel._bodyMesh = body.transform;
            barrel._bodyMat = bodyMat;
            barrel._fuseSpark = spark.transform;
            barrel._warningRing = warn;
            barrel._warningMat = warningMat;
            barrel._baseScale = baseScale;
            barrel._sourceLabel = s.SourceLabel;
            barrel._renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
            return barrel;
        }

        private void OnEnable()
        {
            if (!_allBarrels.Contains(this)) _allBarrels.Add(this);
        }

        private void OnDisable()
        {
            _allBarrels.Remove(this);
        }

        public void Ignite(Vector3 hitDir, FighterController instigator, bool immediate = false, float customFuseSec = 0.55f)
        {
            if (!_alive) return;

            if (immediate)
            {
                _ignited = true;
                _fuseTimer = 0.01f;
                _instigator = instigator;
                if (_collider != null) _collider.enabled = false;
                return;
            }

            hitDir.y = 0f;
            if (_ignited)
            {
                if (hitDir.sqrMagnitude > 0.001f)
                    _slideVel += hitDir.normalized * 4.5f;
                return;
            }

            _ignited = true;
            _fuseTimer = customFuseSec;
            _instigator = instigator;
            if (hitDir.sqrMagnitude < 0.001f) hitDir = Vector3.forward;
            _slideVel = hitDir.normalized * 8.5f;

            if (_collider != null) _collider.enabled = false;
            if (_warningRing != null) _warningRing.SetActive(true);
            SoundFX.Play(SfxType.FireballCast, 0.52f, 0.12f);
            VisualFactory.SpawnBurst(transform.position + Vector3.up * 1.15f, new Color(1f, 0.62f, 0.14f), 6, 5f, 0.22f, 0.14f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool gameplayActive = MatchManager.Instance != null && MatchManager.Instance.IsGameplayActive;

            if (!_alive)
            {
                if (!gameplayActive) return;
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    bool blocked = false;
                    var fighters = MatchManager.Instance.Fighters;
                    for (int i = 0; i < fighters.Count; i++)
                    {
                        var f = fighters[i];
                        if (f != null && f.IsAlive && Vector3.Distance(f.transform.position, _homePos) < 1.5f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (!blocked) Respawn();
                    else _respawnTimer = 0.5f;
                }
                return;
            }

            if (!_ignited)
            {
                if (_fuseSpark != null)
                {
                    float s = 0.24f + Mathf.Sin(Time.time * 9f) * 0.04f;
                    _fuseSpark.localScale = new Vector3(s, s, s);
                }
                return;
            }

            if (!gameplayActive) return;

            _fuseTimer -= dt;

            // Slide & bounce inside arena walls/obstacles
            Vector3 nextPos = transform.position + _slideVel * dt;
            var arenaCfg = ConfigManager.Current.arena;
            float halfW = arenaCfg.arenaWidth * 0.5f - 0.62f;
            float halfD = arenaCfg.arenaDepth * 0.5f - 0.62f;

            if (nextPos.x < -halfW || nextPos.x > halfW)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -halfW, halfW);
                _slideVel.x = -_slideVel.x * 0.8f;
            }
            if (nextPos.z < -halfD || nextPos.z > halfD)
            {
                nextPos.z = Mathf.Clamp(nextPos.z, -halfD, halfD);
                _slideVel.z = -_slideVel.z * 0.8f;
            }

            Collider[] obs = Physics.OverlapSphere(nextPos + Vector3.up * 0.68f, 0.62f, 1 << 0);
            if (obs.Length > 0)
            {
                Vector3 away = nextPos - obs[0].transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f)
                {
                    away.Normalize();
                    _slideVel = Vector3.Reflect(_slideVel, away) * 0.8f;
                    nextPos = transform.position + away * 0.08f;
                }
            }

            nextPos.y = 0f;
            transform.position = nextPos;
            _slideVel *= Mathf.Max(0f, 1f - 1.8f * dt);

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 34f);
            float swell = 1.0f + (1f - Mathf.Max(0f, _fuseTimer) / 0.55f) * 0.22f;
            if (_bodyMesh != null) _bodyMesh.localScale = _baseScale * swell;
            if (_bodyMat != null && _bodyMat.HasProperty("_EmissionColor"))
            {
                _bodyMat.EnableKeyword("_EMISSION");
                _bodyMat.SetColor("_EmissionColor", new Color(1.0f, 0.36f, 0.05f) * (0.35f + pulse * 0.9f));
            }
            if (_warningMat != null)
            {
                _warningMat.color = new Color(1.0f, 0.42f, 0.10f, 0.28f + pulse * 0.34f);
            }
            if (_warningRing != null)
            {
                float ringScale = 4.6f + (1f - Mathf.Max(0f, _fuseTimer) / 0.55f) * 2.2f;
                _warningRing.transform.localScale = new Vector3(ringScale, 0.02f, ringScale);
            }

            if (_fuseTimer < 0.46f)
            {
                var fighters = MatchManager.Instance.Fighters;
                for (int i = 0; i < fighters.Count; i++)
                {
                    var f = fighters[i];
                    if (f == null || !f.IsAlive) continue;
                    Vector3 diff = f.transform.position - transform.position;
                    diff.y = 0f;
                    if (diff.magnitude <= 0.95f)
                    {
                        _fuseTimer = 0f;
                        break;
                    }
                }
            }

            if (_fuseTimer <= 0f) Detonate();
        }

        private void Detonate()
        {
            _alive = false;
            _ignited = false;
            _respawnTimer = 14.0f;
            SetVisualActive(false);
            if (_warningRing != null) _warningRing.SetActive(false);

            const float r = 3.4f;
            VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.55f, new Color(1.0f, 0.48f, 0.10f), 18, 10.5f, 0.38f, 0.24f);
            VisualFactory.SpawnRingPulse(transform.position, new Color(1.0f, 0.38f, 0.08f, 0.9f), 0.4f, r, 0.32f);
            SoundFX.Play(SfxType.FireballExplode, 0.92f);
            CameraRig.Instance?.AddShake(0.65f, 0.14f);

            Collider[] cols = Physics.OverlapSphere(transform.position + Vector3.up * 0.5f, r, 1 << 0);
            for (int i = 0; i < cols.Length; i++)
            {
                var crate = cols[i].GetComponent<DestructibleCrate>();
                if (crate != null) crate.Shatter();
            }

            for (int i = 0; i < _allBarrels.Count; i++)
            {
                var b = _allBarrels[i];
                if (b == null || b == this || !b._alive || b._ignited) continue;
                Vector3 diff = b.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 3.6f)
                {
                    Vector3 dir = diff.sqrMagnitude > 0.001f ? diff.normalized : Vector3.forward;
                    b.Ignite(dir, _instigator, immediate: false, customFuseSec: 0.18f);
                }
            }

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist <= r)
                {
                    Vector3 pushDir = dist > 0.01f ? diff / dist : Vector3.forward;
                    f.ReceiveHit(_instigator, pushDir, 1, _sourceLabel);
                }
            }
        }

        private void Respawn()
        {
            _alive = true;
            _ignited = false;
            _slideVel = Vector3.zero;
            transform.position = _homePos;
            if (_bodyMesh != null) _bodyMesh.localScale = _baseScale;
            if (_bodyMat != null && _bodyMat.HasProperty("_EmissionColor"))
                _bodyMat.SetColor("_EmissionColor", Color.black);
            if (_collider != null) _collider.enabled = true;
            if (_warningRing != null) _warningRing.SetActive(false);
            SetVisualActive(true);
            VisualFactory.SpawnRingPulse(_homePos, new Color(1.0f, 0.72f, 0.20f, 0.75f), 0.25f, 1.5f, 0.30f);
        }

        private void SetVisualActive(bool visible)
        {
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] != null && (_warningRing == null || _renderers[i].gameObject != _warningRing))
                    _renderers[i].enabled = visible;
            }
        }
    }

    public enum FoliageShapeStyle
    {
        FlowerBush = 0,
        SeaReeds = 1,
        CrystalFern = 2,
        AutumnBramble = 3
    }

    public struct FoliageStyle
    {
        public Color LeafDarkColor;
        public Color LeafBrightColor;
        public FoliageShapeStyle ShapeStyle;

        public static FoliageStyle Default => new FoliageStyle
        {
            LeafDarkColor = new Color(0.14f, 0.48f, 0.20f),
            LeafBrightColor = new Color(0.24f, 0.64f, 0.28f),
            ShapeStyle = FoliageShapeStyle.FlowerBush
        };
    }

    /// <summary>
    /// Reactive Courtyard Flower Bed / Coastal Reeds / Crystal Fern / Autumn Bramble:
    /// Springs away when fighters or projectiles brush through it and scatters colorful petals!
    /// </summary>
    public class InteractiveFoliage : MonoBehaviour
    {
        private Transform _swayGroup;
        private Color _petalColor;
        private float _tiltX;
        private float _tiltZ;
        private float _velX;
        private float _velZ;
        private float _burstCooldown;

        public static InteractiveFoliage Create(Transform parent, Vector3 pos, Color petalColor, string name, FoliageStyle? style = null)
        {
            var s = style ?? FoliageStyle.Default;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, 0f, pos.z);

            var swayObj = new GameObject("SwayGroup");
            swayObj.transform.SetParent(go.transform, false);

            var leafDark = VisualFactory.CreateLitMaterial(s.LeafDarkColor, 0.05f, 0.30f);
            var leafBright = VisualFactory.CreateLitMaterial(s.LeafBrightColor, 0.05f, 0.35f);
            Color? bloomEm = s.ShapeStyle == FoliageShapeStyle.CrystalFern ? petalColor * 0.9f : (Color?)null;
            var blossomMat = VisualFactory.CreateLitMaterial(petalColor, 0.15f, 0.55f, bloomEm);

            if (s.ShapeStyle == FoliageShapeStyle.SeaReeds)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, swayObj.transform, "ReedMound", new Vector3(0f, 0.16f, 0f), new Vector3(1.05f, 0.32f, 1.05f), leafDark);
                Vector4[] stalks =
                {
                    new Vector4(-0.22f, 0.52f, 0.12f, 0.10f),
                    new Vector4(0.18f, 0.60f, -0.14f, -0.08f),
                    new Vector4(-0.04f, 0.56f, -0.20f, 0.06f),
                    new Vector4(0.12f, 0.48f, 0.22f, -0.10f)
                };
                for (int i = 0; i < stalks.Length; i++)
                {
                    var st = stalks[i];
                    var stalk = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, swayObj.transform, $"ReedStalk_{i}", new Vector3(st.x, st.y * 0.55f, st.z), new Vector3(0.10f, st.y, 0.10f), leafBright);
                    stalk.transform.localRotation = Quaternion.Euler(st.w * 60f, i * 40f, st.w * 40f);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Capsule, swayObj.transform, $"Cattail_{i}", new Vector3(st.x, st.y + 0.06f, st.z), new Vector3(0.14f, 0.14f, 0.14f), blossomMat);
                }
            }
            else if (s.ShapeStyle == FoliageShapeStyle.CrystalFern)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, swayObj.transform, "CrystalBase", new Vector3(0f, 0.12f, 0f), new Vector3(0.95f, 0.12f, 0.95f), leafDark);
                Vector4[] shards =
                {
                    new Vector4(0f, 0.46f, 0f, 0f),
                    new Vector4(-0.26f, 0.36f, 0.16f, 20f),
                    new Vector4(0.24f, 0.38f, -0.18f, -18f),
                    new Vector4(0.12f, 0.34f, 0.24f, 24f)
                };
                for (int i = 0; i < shards.Length; i++)
                {
                    var sh = shards[i];
                    var shard = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, swayObj.transform, $"CrystalFrond_{i}", new Vector3(sh.x, sh.y, sh.z), new Vector3(0.24f, 0.36f, 0.24f), i == 0 ? blossomMat : leafBright);
                    shard.transform.localRotation = Quaternion.Euler(sh.w, i * 45f, sh.w * 0.7f);
                }
            }
            else
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, swayObj.transform, "BushBase", new Vector3(0f, 0.28f, 0f), new Vector3(1.15f, 0.56f, 1.15f), leafDark);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, swayObj.transform, "BushCrown", new Vector3(0.14f, 0.38f, -0.1f), new Vector3(0.78f, 0.46f, 0.78f), leafBright);

                Vector3[] flowers =
                {
                    new Vector3(-0.26f, 0.52f, 0.16f),
                    new Vector3(0.24f, 0.56f, -0.18f),
                    new Vector3(0.04f, 0.58f, 0.26f),
                    new Vector3(-0.12f, 0.50f, -0.24f)
                };
                Vector3 fScale = s.ShapeStyle == FoliageShapeStyle.AutumnBramble ? new Vector3(0.26f, 0.20f, 0.26f) : new Vector3(0.22f, 0.18f, 0.22f);
                for (int i = 0; i < flowers.Length; i++)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, swayObj.transform, $"Flower_{i}", flowers[i], fScale, blossomMat);
                }
            }

            var foliage = go.AddComponent<InteractiveFoliage>();
            foliage._swayGroup = swayObj.transform;
            foliage._petalColor = petalColor;
            return foliage;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_burstCooldown > 0f) _burstCooldown -= dt;

            bool pushed = false;
            float pushX = 0f;
            float pushZ = 0f;

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters != null)
            {
                for (int i = 0; i < fighters.Count; i++)
                {
                    var f = fighters[i];
                    if (f == null || !f.IsAlive) continue;
                    float dx = transform.position.x - f.transform.position.x;
                    float dz = transform.position.z - f.transform.position.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist <= 1.45f)
                    {
                        pushed = true;
                        if (dist > 0.01f)
                        {
                            pushX += (dx / dist) * 0.45f;
                            pushZ += (dz / dist) * 0.45f;
                        }
                    }
                }
            }

            var projs = CombatProjectile.AllActive;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p == null) continue;
                float dx = transform.position.x - p.transform.position.x;
                float dz = transform.position.z - p.transform.position.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist <= 1.45f)
                {
                    pushed = true;
                    if (dist > 0.01f)
                    {
                        pushX += (dx / dist) * 0.55f;
                        pushZ += (dz / dist) * 0.55f;
                    }
                }
            }

            if (pushed)
            {
                _velX += pushZ * 18f * dt;
                _velZ -= pushX * 18f * dt;
                if (_burstCooldown <= 0f)
                {
                    _burstCooldown = 0.55f;
                    VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.5f, _petalColor, 6, 4.2f, 0.42f, 0.11f);
                }
            }

            float breezeX = Mathf.Sin(Time.time * 2.2f + transform.position.x * 0.4f) * 0.04f;
            float breezeZ = Mathf.Cos(Time.time * 1.9f + transform.position.z * 0.4f) * 0.04f;

            _velX += (breezeX - _tiltX) * 48f * dt;
            _velZ += (breezeZ - _tiltZ) * 48f * dt;
            float damp = Mathf.Max(0f, 1f - 9f * dt);
            _velX *= damp;
            _velZ *= damp;
            _tiltX = Mathf.Clamp(_tiltX + _velX * dt, -0.48f, 0.48f);
            _tiltZ = Mathf.Clamp(_tiltZ + _velZ * dt, -0.48f, 0.48f);

            if (_swayGroup != null)
                _swayGroup.localRotation = Quaternion.Euler(_tiltX * Mathf.Rad2Deg, 0f, _tiltZ * Mathf.Rad2Deg);
        }
    }

    /// <summary>
    /// Temporary round-only Relic Shrine pickup (toggleable in game_config.json).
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

    public struct GeyserStyle
    {
        public Color RimColor;
        public Color GrateColor;
        public Color WaterColor;
        public Color BurstColor;
        public float CycleDuration;
        public float PhaseOffset;
        public float KnockbackForce;
        public float Radius;

        public static GeyserStyle Default => new GeyserStyle
        {
            RimColor = new Color(0.72f, 0.52f, 0.24f),
            GrateColor = new Color(0.24f, 0.28f, 0.34f),
            WaterColor = new Color(0.20f, 0.82f, 0.96f),
            BurstColor = new Color(0.55f, 0.92f, 1.0f),
            CycleDuration = 6.5f,
            PhaseOffset = 0f,
            KnockbackForce = 15.5f,
            Radius = 2.65f
        };
    }

    /// <summary>
    /// Interactive Tidal Geyser Vent (Sunken Moat Keep):
    /// Bubbles softly, rumbles with an expanding froth warning ring for 0.9s (either on cycle or when stepped on),
    /// then erupts in a tall sea-spray column that blasts nearby fighters outward!
    /// </summary>
    public class GeyserVent : MonoBehaviour
    {
        private Transform _grateMesh;
        private Transform _waterCore;
        private Material _waterMat;
        private GameObject _warningRing;
        private Material _warningMat;
        private GameObject _plumeMesh;
        private Material _plumeMat;
        private GeyserStyle _style;

        private int _state; // 0 = idle, 1 = warning, 2 = erupting
        private float _timer;
        private float _plumeTimer;

        public static GeyserVent Create(Transform parent, Vector3 pos, string name, GeyserStyle? style = null)
        {
            var s = style ?? GeyserStyle.Default;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, 0.02f, pos.z);

            var rimMat = VisualFactory.CreateLitMaterial(s.RimColor, 0.65f, 0.72f);
            var grateMat = VisualFactory.CreateLitMaterial(s.GrateColor, 0.35f, 0.45f);
            var waterMat = new Material(VisualFactory.CreateLitMaterial(s.WaterColor, 0.2f, 0.9f, s.WaterColor * 0.8f));
            var warningMat = VisualFactory.CreateTransparentMaterial(new Color(0.45f, 0.94f, 1.0f, 0.48f));
            var plumeMat = VisualFactory.CreateTransparentMaterial(new Color(0.72f, 0.96f, 1.0f, 0.68f));

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "GeyserRim", Vector3.zero, new Vector3(2.15f, 0.03f, 2.15f), rimMat);
            var grate = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "GeyserGrate", new Vector3(0f, 0.015f, 0f), new Vector3(1.72f, 0.028f, 1.72f), grateMat);
            var core = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "GeyserWaterCore", new Vector3(0f, 0.026f, 0f), new Vector3(1.22f, 0.03f, 1.22f), waterMat);
            var warn = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "GeyserWarningRing", new Vector3(0f, 0.04f, 0f), new Vector3(0.6f, 0.02f, 0.6f), warningMat);
            warn.SetActive(false);

            var plume = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, go.transform, "GeyserPlume", new Vector3(0f, 1.35f, 0f), new Vector3(1.25f, 1.35f, 1.25f), plumeMat);
            plume.SetActive(false);

            var vent = go.AddComponent<GeyserVent>();
            vent._grateMesh = grate.transform;
            vent._waterCore = core.transform;
            vent._waterMat = waterMat;
            vent._warningRing = warn;
            vent._warningMat = warningMat;
            vent._plumeMesh = plume;
            vent._plumeMat = plumeMat;
            vent._style = s;
            float ph = s.PhaseOffset % Mathf.Max(0.1f, s.CycleDuration);
            if (ph < 0f) ph += s.CycleDuration;
            vent._timer = ph;
            return vent;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool gameplayActive = MatchManager.Instance != null && MatchManager.Instance.IsGameplayActive;

            if (_state == 2)
            {
                _plumeTimer -= dt;
                float frac = Mathf.Max(0f, _plumeTimer / 0.45f);
                if (_plumeMesh != null)
                {
                    _plumeMesh.SetActive(frac > 0f);
                    float sc = 1.25f * (1f + (1f - frac) * 0.4f);
                    _plumeMesh.transform.localScale = new Vector3(sc, 1.45f * frac, sc);
                    _plumeMesh.transform.localPosition = new Vector3(0f, 1.4f * frac, 0f);
                }
                if (_plumeMat != null)
                {
                    _plumeMat.color = new Color(0.72f, 0.96f, 1.0f, 0.68f * frac);
                }
                if (_plumeTimer <= 0f)
                {
                    _state = 0;
                    _timer = 0f;
                    if (_plumeMesh != null) _plumeMesh.SetActive(false);
                }
                return;
            }

            if (!gameplayActive)
            {
                if (_warningRing != null) _warningRing.SetActive(false);
                if (_plumeMesh != null) _plumeMesh.SetActive(false);
                float shimmer = 1f + Mathf.Sin(Time.time * 3f + transform.position.x) * 0.05f;
                if (_waterCore != null) _waterCore.localScale = new Vector3(1.22f * shimmer, 0.03f, 1.22f * shimmer);
                return;
            }

            var fighters = MatchManager.Instance.Fighters;
            if (_state == 0)
            {
                _timer += dt;
                float shimmer = 1f + Mathf.Sin(Time.time * 4.5f + transform.position.x) * 0.08f;
                if (_waterCore != null) _waterCore.localScale = new Vector3(1.22f * shimmer, 0.03f, 1.22f * shimmer);

                bool steppedOn = false;
                if (_timer >= 1.8f)
                {
                    for (int i = 0; i < fighters.Count; i++)
                    {
                        var f = fighters[i];
                        if (f == null || !f.IsAlive) continue;
                        Vector3 d = f.transform.position - transform.position;
                        d.y = 0f;
                        if (d.magnitude <= 1.15f)
                        {
                            steppedOn = true;
                            break;
                        }
                    }
                }

                if (steppedOn || _timer >= _style.CycleDuration - 0.9f)
                {
                    _state = 1;
                    _timer = 0.9f;
                    if (_warningRing != null) _warningRing.SetActive(true);
                }
                return;
            }

            _timer -= dt;
            float progress = 1f - Mathf.Max(0f, _timer) / 0.9f;
            float ringScale = 0.9f + progress * (_style.Radius * 2f - 0.9f);
            if (_warningRing != null)
            {
                _warningRing.SetActive(true);
                _warningRing.transform.localScale = new Vector3(ringScale, 0.02f, ringScale);
            }
            if (_warningMat != null)
                _warningMat.color = new Color(0.45f, 0.94f, 1.0f, 0.28f + progress * 0.45f);
            if (_grateMesh != null)
                _grateMesh.localPosition = new Vector3(0f, 0.015f + Mathf.Sin(Time.time * 42f) * 0.015f, 0f);

            if (_timer <= 0f)
            {
                Erupt(fighters);
            }
        }

        private void Erupt(IReadOnlyList<FighterController> fighters)
        {
            _state = 2;
            _plumeTimer = 0.45f;
            if (_warningRing != null) _warningRing.SetActive(false);
            if (_grateMesh != null) _grateMesh.localPosition = new Vector3(0f, 0.015f, 0f);
            if (_plumeMesh != null) _plumeMesh.SetActive(true);

            VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.8f, _style.BurstColor, 18, 10.5f, 0.42f, 0.22f);
            VisualFactory.SpawnRingPulse(transform.position, new Color(_style.BurstColor.r, _style.BurstColor.g, _style.BurstColor.b, 0.9f), 0.4f, _style.Radius * 1.15f, 0.34f);
            SoundFX.Play(SfxType.Dash, 0.9f, -0.18f);
            CameraRig.Instance?.AddShake(0.32f, 0.09f);

            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist <= _style.Radius)
                {
                    Vector3 dir = dist > 0.08f ? diff / dist : f.FacingDirection;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    f.ApplyKnockback(dir.normalized * _style.KnockbackForce);
                    FloatingTextOverlay.Spawn(f.transform.position, "GEYSER BLAST!", _style.BurstColor, 0.9f);
                }
            }
        }
    }
}
