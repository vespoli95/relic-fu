using System.Collections.Generic;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Arena
{
    /// <summary>
    /// Repeatable blueprint-driven mystical medieval arena builder across 4 distinct worlds:
    /// 1. Sunstone Courtyard  2. Sunken Moat Keep  3. Arcane Portal Sanctum  4. Bramble Ruin
    /// All dimensions, pillar counts, and crate counts come directly from game_config.json.
    /// </summary>
    public class ArenaBuilder : MonoBehaviour
    {
        public static ArenaBuilder Instance { get; private set; }

        public string CurrentArenaName { get; private set; } = "Sunstone Courtyard";
        public int CurrentArenaThemeIndex { get; private set; } = 1;

        private GameObject _arenaRoot;
        private Transform _suddenDeathRing;
        private readonly List<Vector3> _spawnPoints = new List<Vector3>();

        private readonly List<MoatWaterHazard> _moats = new List<MoatWaterHazard>();

        public bool IsInMoat(Vector3 position)
        {
            foreach (var moat in _moats)
                if (moat.Contains(position)) return true;
            return false;
        }

        private struct BannerSwayItem
        {
            public Transform Pivot;
            public float Phase;
        }

        private struct BrazierFlameItem
        {
            public Transform Mesh;
            public float BaseY;
            public float Phase;
        }

        private struct SunMoteItem
        {
            public Transform Mesh;
            public Vector3 BasePos;
            public float Phase;
            public float Speed;
        }

        private struct BobbingDecorItem
        {
            public Transform Obj;
            public float BaseY;
            public float Amp;
            public float Speed;
            public float Phase;
            public float SpinY;
        }

        private struct ThemeMaterials
        {
            public Material Grout;
            public Material TileA;
            public Material TileB;
            public Material Wall;
            public Material Terrace;
            public Material Trim;
            public Material AccentPrimary;
            public Material AccentSecondary;
            public Material AccentTertiary;
            public Material Cornice;
            public Material FlameOuter;
            public Material FlameCore;
            public Material Slit;
        }

        private struct ElevatedPlatform
        {
            public float MinX;
            public float MaxX;
            public float MinZ;
            public float MaxZ;
            public float TopY;
        }

        private struct ElevatedRamp
        {
            public float MinX;
            public float MaxX;
            public float MinZ;
            public float MaxZ;
            public float LowY;
            public float HighY;
            public RampAxis RampAxis;
        }

        private readonly List<BannerSwayItem> _wavingBanners = new List<BannerSwayItem>();
        private readonly List<BrazierFlameItem> _brazierFlames = new List<BrazierFlameItem>();
        private readonly List<SunMoteItem> _driftingMotes = new List<SunMoteItem>();
        private readonly List<BobbingDecorItem> _bobbingDecor = new List<BobbingDecorItem>();
        private readonly List<ElevatedPlatform> _elevatedPlatforms = new List<ElevatedPlatform>();
        private readonly List<ElevatedRamp> _elevatedRamps = new List<ElevatedRamp>();
        private static Mesh _coneMesh;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            float t = Time.time;
            float dt = Time.deltaTime;
            for (int i = 0; i < _wavingBanners.Count; i++)
            {
                var b = _wavingBanners[i];
                if (b.Pivot == null) continue;
                float rx = (0.08f + Mathf.Sin(t * 3.1f + b.Phase) * 0.12f) * Mathf.Rad2Deg;
                float rz = Mathf.Cos(t * 2.3f + b.Phase) * 0.06f * Mathf.Rad2Deg;
                b.Pivot.localRotation = Quaternion.Euler(rx, 0f, rz);
            }

            for (int i = 0; i < _brazierFlames.Count; i++)
            {
                var f = _brazierFlames[i];
                if (f.Mesh == null) continue;
                float flicker = 1f + Mathf.Sin(t * 11f + f.Phase) * 0.12f;
                f.Mesh.localScale = new Vector3(0.72f * flicker, 0.85f * (2f - flicker * 0.85f), 0.72f * flicker);
                Vector3 p = f.Mesh.localPosition;
                p.y = f.BaseY + Mathf.Sin(t * 8f + f.Phase) * 0.05f;
                f.Mesh.localPosition = p;
            }

            for (int i = 0; i < _driftingMotes.Count; i++)
            {
                var m = _driftingMotes[i];
                if (m.Mesh == null) continue;
                float mt = t * m.Speed + m.Phase;
                m.Mesh.localPosition = new Vector3(
                    m.BasePos.x + Mathf.Sin(mt * 0.9f) * 1.1f,
                    m.BasePos.y + Mathf.Sin(mt * 1.5f) * 0.25f,
                    m.BasePos.z + Mathf.Cos(mt * 0.8f) * 1.1f
                );
            }

            for (int i = 0; i < _bobbingDecor.Count; i++)
            {
                var item = _bobbingDecor[i];
                if (item.Obj == null) continue;
                Vector3 p = item.Obj.localPosition;
                p.y = item.BaseY + Mathf.Sin(t * item.Speed + item.Phase) * item.Amp;
                item.Obj.localPosition = p;
                if (Mathf.Abs(item.SpinY) > 0.001f)
                {
                    item.Obj.Rotate(0f, item.SpinY * Mathf.Rad2Deg * dt, 0f);
                }
            }
        }

        public static string GetThemeName(int themeIndex) => ArenaThemeBlueprints.Get(themeIndex).Name;

        public void BuildArena(int roundNumber = 1)
        {
            if (_arenaRoot != null) Destroy(_arenaRoot);
            RelicShrine.ClearAll();

            _arenaRoot = new GameObject("MysticalArena");
            _arenaRoot.transform.SetParent(transform, false);
            _spawnPoints.Clear();
            _wavingBanners.Clear();
            _brazierFlames.Clear();
            _driftingMotes.Clear();
            _bobbingDecor.Clear();
            _elevatedPlatforms.Clear();
            _elevatedRamps.Clear();

            var cfg = ConfigManager.Current.arena;
            float w = cfg.arenaWidth;
            float d = cfg.arenaDepth;

            int theme = cfg.arenaPreset == 0
                ? ((Mathf.Max(1, roundNumber) - 1) % 4) + 1
                : Mathf.Clamp(cfg.arenaPreset, 1, 4);

            var bp = ArenaThemeBlueprints.Get(theme);
            CurrentArenaThemeIndex = bp.Id;
            CurrentArenaName = bp.Name;

            ApplyBlueprintAtmosphere(bp);
            var mats = CreateThemeMaterials(bp);

            BuildSurroundings(bp, mats, w, d);
            BuildFloorAndMosaic(bp, mats, w, d);
            BuildPerimeterAndLandmarks(bp, mats, w, d);
            BuildThemedPillars(bp, mats, w, d, cfg.pillarCount);
            BuildElevatedStructures(bp, mats, w, d);
            BuildBlueprintInteractables(bp, w, d, cfg.destructibleCrateCount);
            BuildAmbientMotes(bp, w, d);

            var sdRing = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, _arenaRoot.transform, "SuddenDeathRing",
                new Vector3(0f, 0.04f, 0f), new Vector3(w * 2f, 0.03f, w * 2f),
                VisualFactory.CreateTransparentMaterial(new Color(0.95f, 0.18f, 0.22f, 0.24f)));
            _suddenDeathRing = sdRing.transform;
            _suddenDeathRing.gameObject.SetActive(false);

            float sx = w * 0.36f;
            float sz = d * 0.33f;
            _spawnPoints.Add(new Vector3(-sx, 0f, -sz));
            _spawnPoints.Add(new Vector3(sx, 0f, sz));
            _spawnPoints.Add(new Vector3(-sx, 0f, sz));
            _spawnPoints.Add(new Vector3(sx, 0f, -sz));
            _spawnPoints.Add(new Vector3(0f, 0f, -sz * 0.95f));
            _spawnPoints.Add(new Vector3(0f, 0f, sz * 0.95f));
        }

        private static ThemeMaterials CreateThemeMaterials(ArenaThemeBlueprint bp)
        {
            var p = bp.Palette;
            return new ThemeMaterials
            {
                Grout = VisualFactory.CreateLitMaterial(p.Grout, 0.06f, 0.22f),
                TileA = VisualFactory.CreateLitMaterial(p.TileA, 0.08f, 0.34f),
                TileB = VisualFactory.CreateLitMaterial(p.TileB, 0.08f, 0.30f),
                Wall = VisualFactory.CreateLitMaterial(p.Wall, 0.12f, 0.32f),
                Terrace = VisualFactory.CreateLitMaterial(p.Terrace, 0.10f, 0.28f),
                Trim = VisualFactory.CreateLitMaterial(p.Trim, 0.65f, 0.78f),
                AccentPrimary = VisualFactory.CreateLitMaterial(p.AccentPrimary, 0.22f, 0.65f),
                AccentSecondary = VisualFactory.CreateLitMaterial(p.AccentSecondary, 0.20f, 0.58f),
                AccentTertiary = VisualFactory.CreateLitMaterial(p.AccentTertiary, 0.14f, 0.48f),
                Cornice = VisualFactory.CreateLitMaterial(p.Cornice, 0.14f, 0.38f),
                FlameOuter = VisualFactory.CreateLitMaterial(p.FlameOuter, 0.1f, 0.8f, new Color(p.FlameOuter.r * 1.85f, p.FlameOuter.g * 1.65f, p.FlameOuter.b * 1.45f)),
                FlameCore = VisualFactory.CreateLitMaterial(p.FlameCore, 0.1f, 0.9f, new Color(p.FlameCore.r * 2.0f, p.FlameCore.g * 1.9f, p.FlameCore.b * 1.6f)),
                Slit = VisualFactory.CreateLitMaterial(new Color(0.12f, 0.13f, 0.18f), 0.1f, 0.2f)
            };
        }

        private static void ApplyBlueprintAtmosphere(ArenaThemeBlueprint bp)
        {
            Camera cam = Camera.main;
            Light dirLight = null;
            var lights = FindObjectsOfType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    dirLight = lights[i];
                    break;
                }
            }

            var at = bp.Atmosphere;
            if (cam != null) cam.backgroundColor = at.SkyColor;
            RenderSettings.fog = at.HasFog;
            if (at.HasFog)
            {
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = at.FogColor;
                RenderSettings.fogDensity = at.FogDensity;
            }
            RenderSettings.ambientLight = at.AmbientColor;
            if (dirLight != null)
            {
                dirLight.color = at.SunColor;
                dirLight.intensity = at.SunIntensity;
            }
        }

        private void BuildSurroundings(ArenaThemeBlueprint bp, ThemeMaterials mats, float w, float d)
        {
            if (bp.SurroundStyle == SurroundStyle.Meadow)
            {
                var meadowMat = VisualFactory.CreateLitMaterial(new Color(0.24f, 0.58f, 0.25f), 0.04f, 0.20f);
                var meadowLightMat = VisualFactory.CreateLitMaterial(new Color(0.32f, 0.68f, 0.30f), 0.04f, 0.24f);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "CastleMeadow", new Vector3(0f, -0.85f, 0f), new Vector3(w + 46f, 0.8f, d + 46f), meadowMat);

                Vector4[] grassPatches =
                {
                    new Vector4(-w * 0.62f, -d * 0.55f, 8f, 6f),
                    new Vector4(w * 0.64f, d * 0.50f, 9f, 7f),
                    new Vector4(-w * 0.55f, d * 0.62f, 7f, 5f),
                    new Vector4(w * 0.56f, -d * 0.62f, 8f, 6f),
                    new Vector4(0f, d * 0.72f, 14f, 5f),
                    new Vector4(0f, -d * 0.72f, 14f, 5f)
                };
                for (int i = 0; i < grassPatches.Length; i++)
                {
                    var gp = grassPatches[i];
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"MeadowPatch_{i}", new Vector3(gp.x, -0.44f, gp.y), new Vector3(gp.z, 0.03f, gp.w), meadowLightMat);
                }
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "CastleTerraceStep", new Vector3(0f, -0.40f, 0f), new Vector3(w + 6.4f, 0.42f, d + 6.4f), mats.Terrace);
                BuildOuterGardenAndTrees(w, d, mats);
            }
            else if (bp.SurroundStyle == SurroundStyle.SeaCliffs)
            {
                var seaDeepMat = VisualFactory.CreateLitMaterial(new Color(0.06f, 0.34f, 0.52f), 0.15f, 0.85f, new Color(0.03f, 0.16f, 0.28f));
                var waveFoamMat = VisualFactory.CreateLitMaterial(new Color(0.18f, 0.58f, 0.78f), 0.1f, 0.7f, new Color(0.08f, 0.28f, 0.42f));
                var seaRockMat = VisualFactory.CreateLitMaterial(new Color(0.24f, 0.28f, 0.32f), 0.1f, 0.28f);
                var timberMat = VisualFactory.CreateLitMaterial(new Color(0.42f, 0.28f, 0.17f), 0.05f, 0.25f);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "OuterOcean", new Vector3(0f, -0.95f, 0f), new Vector3(w + 56f, 0.7f, d + 56f), seaDeepMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "HarborSeaWallBase", new Vector3(0f, -0.45f, 0f), new Vector3(w + 6.8f, 0.55f, d + 6.8f), mats.Terrace);

                Vector4[] waveSpots =
                {
                    new Vector4(-w * 0.68f, -d * 0.28f, 7f, 1.4f),
                    new Vector4(w * 0.70f, d * 0.24f, 8f, 1.5f),
                    new Vector4(-w * 0.28f, d * 0.74f, 9f, 1.4f),
                    new Vector4(w * 0.32f, -d * 0.74f, 8f, 1.3f)
                };
                for (int i = 0; i < waveSpots.Length; i++)
                {
                    var ws = waveSpots[i];
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"WaveCrest_{i}", new Vector3(ws.x, -0.58f, ws.y), new Vector3(ws.z, 0.05f, ws.w), waveFoamMat);
                }

                Vector3[] rockStacks =
                {
                    new Vector3(-w * 0.5f - 5.2f, 2.8f, -d * 0.34f),
                    new Vector3(-w * 0.5f - 5.6f, 3.3f, d * 0.26f),
                    new Vector3(w * 0.5f + 5.2f, 3.1f, -d * 0.26f),
                    new Vector3(w * 0.5f + 5.4f, 2.6f, d * 0.34f),
                    new Vector3(-w * 0.28f, 2.9f, -d * 0.5f - 5.2f),
                    new Vector3(w * 0.30f, 3.2f, d * 0.5f + 5.2f)
                };
                for (int i = 0; i < rockStacks.Length; i++)
                {
                    var r = rockStacks[i];
                    CreateConePrimitive(_arenaRoot.transform, $"SeaStack_{i}", new Vector3(r.x, -0.6f + r.y * 0.4f, r.z), new Vector3(3.2f, r.y, 3.2f), seaRockMat);
                }

                float[] sides = { -1f, 1f };
                for (int sIdx = 0; sIdx < sides.Length; sIdx++)
                {
                    float side = sides[sIdx];
                    float px = side * (w * 0.5f + 4.4f);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"TimberPier_{sIdx}", new Vector3(px, -0.22f, 0f), new Vector3(3.6f, 0.16f, 4.2f), timberMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, $"PierPilingA_{sIdx}", new Vector3(px + side * 1.4f, -0.1f, -1.7f), new Vector3(0.34f, 0.65f, 0.34f), timberMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, $"PierPilingB_{sIdx}", new Vector3(px + side * 1.4f, -0.1f, 1.7f), new Vector3(0.34f, 0.65f, 0.34f), timberMat);
                    var buoy = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, $"HarborBuoy_{sIdx}", new Vector3(side * (w * 0.5f + 7.2f), -0.36f, side * 3.4f), new Vector3(0.75f, 0.45f, 0.75f), mats.AccentSecondary);
                    _bobbingDecor.Add(new BobbingDecorItem { Obj = buoy.transform, BaseY = -0.36f, Amp = 0.12f, Speed = 2.1f, Phase = side * 1.4f, SpinY = 0.3f });
                }
            }
            else if (bp.SurroundStyle == SurroundStyle.AstralVoid)
            {
                var voidMat = VisualFactory.CreateLitMaterial(new Color(0.05f, 0.04f, 0.12f), 0.1f, 0.2f, new Color(0.03f, 0.02f, 0.08f));
                var leyMat = VisualFactory.CreateLitMaterial(bp.Palette.AccentPrimary, 0.3f, 0.85f, new Color(0.2f, 0.78f, 1.0f));
                var shardMat = VisualFactory.CreateLitMaterial(bp.Palette.AccentSecondary, 0.35f, 0.88f, new Color(0.75f, 0.32f, 1.0f));

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "AstralAbyssFloor", new Vector3(0f, -4.6f, 0f), new Vector3(w + 80f, 0.6f, d + 80f), voidMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "SanctumPlinth", new Vector3(0f, -0.5f, 0f), new Vector3(w + 5.6f, 0.65f, d + 5.6f), mats.Terrace);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "LeylineHaloOuter", new Vector3(0f, -0.78f, 0f), new Vector3(w + 8.5f, 0.06f, d + 8.5f), leyMat);

                Vector2[] islandSpots =
                {
                    new Vector2(-w * 0.5f - 4.6f, -d * 0.32f),
                    new Vector2(-w * 0.5f - 4.8f, d * 0.32f),
                    new Vector2(w * 0.5f + 4.6f, -d * 0.32f),
                    new Vector2(w * 0.5f + 4.8f, d * 0.32f),
                    new Vector2(-w * 0.28f, -d * 0.5f - 4.4f),
                    new Vector2(w * 0.28f, -d * 0.5f - 4.4f),
                    new Vector2(-w * 0.28f, d * 0.5f + 4.4f),
                    new Vector2(w * 0.28f, d * 0.5f + 4.4f)
                };
                for (int i = 0; i < islandSpots.Length; i++)
                {
                    float by = 0.1f + (i % 3) * 0.35f;
                    var island = new GameObject($"FloatingIsland_{i}");
                    island.transform.SetParent(_arenaRoot.transform, false);
                    island.transform.position = new Vector3(islandSpots[i].x, by, islandSpots[i].y);

                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, island.transform, "IslandDeck", Vector3.zero, new Vector3(2.8f, 0.35f, 2.8f), mats.Wall);
                    var spike = CreateConePrimitive(island.transform, "IslandRootSpike", new Vector3(0f, -1.1f, 0f), new Vector3(2.4f, 1.8f, 2.4f), mats.Terrace);
                    spike.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
                    CreateConePrimitive(island.transform, "IslandCrystal", new Vector3(0f, 1.15f, 0f), new Vector3(0.95f, 1.8f, 0.95f), i % 2 == 0 ? leyMat : shardMat);

                    _bobbingDecor.Add(new BobbingDecorItem { Obj = island.transform, BaseY = by, Amp = 0.28f, Speed = 1.35f + (i % 3) * 0.25f, Phase = i * 0.95f, SpinY = 0.25f });
                }
            }
            else
            {
                var loamMat = VisualFactory.CreateLitMaterial(new Color(0.16f, 0.32f, 0.16f), 0.04f, 0.20f);
                var mossPatchMat = VisualFactory.CreateLitMaterial(new Color(0.24f, 0.48f, 0.20f), 0.04f, 0.24f);
                var oakTrunkMat = VisualFactory.CreateLitMaterial(new Color(0.32f, 0.21f, 0.13f), 0.05f, 0.25f);
                var canopyAutumnMat = VisualFactory.CreateLitMaterial(new Color(0.86f, 0.42f, 0.16f), 0.05f, 0.34f);
                var canopyGoldMat = VisualFactory.CreateLitMaterial(new Color(0.92f, 0.68f, 0.20f), 0.05f, 0.34f);
                var canopyMossMat = VisualFactory.CreateLitMaterial(new Color(0.18f, 0.50f, 0.22f), 0.05f, 0.32f);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "ForestLoam", new Vector3(0f, -0.85f, 0f), new Vector3(w + 48f, 0.8f, d + 48f), loamMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "RuinMossTerrace", new Vector3(0f, -0.40f, 0f), new Vector3(w + 6.2f, 0.42f, d + 6.2f), mats.Terrace);

                Vector2[] forestSpots =
                {
                    new Vector2(-w * 0.5f - 4.4f, -d * 0.34f),
                    new Vector2(-w * 0.5f - 4.6f, 0f),
                    new Vector2(-w * 0.5f - 4.4f, d * 0.34f),
                    new Vector2(w * 0.5f + 4.4f, -d * 0.34f),
                    new Vector2(w * 0.5f + 4.6f, 0f),
                    new Vector2(w * 0.5f + 4.4f, d * 0.34f),
                    new Vector2(-w * 0.35f, -d * 0.5f - 4.2f),
                    new Vector2(0f, -d * 0.5f - 4.6f),
                    new Vector2(w * 0.35f, -d * 0.5f - 4.2f),
                    new Vector2(-w * 0.35f, d * 0.5f + 4.2f),
                    new Vector2(0f, d * 0.5f + 4.6f),
                    new Vector2(w * 0.35f, d * 0.5f + 4.2f)
                };
                for (int i = 0; i < forestSpots.Length; i++)
                {
                    var tree = new GameObject($"AncientOak_{i}");
                    tree.transform.SetParent(_arenaRoot.transform, false);
                    tree.transform.position = new Vector3(forestSpots[i].x, -0.45f, forestSpots[i].y);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tree.transform, "OakTrunk", new Vector3(0f, 1.35f, 0f), new Vector3(0.68f, 1.35f, 0.68f), oakTrunkMat);
                    var cMat = i % 3 == 0 ? canopyAutumnMat : (i % 3 == 1 ? canopyGoldMat : canopyMossMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tree.transform, "OakCrownA", new Vector3(0f, 3.1f, 0f), new Vector3(3.1f, 2.2f, 3.1f), cMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tree.transform, "OakCrownB", new Vector3(0.85f, 2.75f, 0.6f), new Vector3(2.1f, 1.6f, 2.1f), mossPatchMat);
                }

                Vector2[] shroomSpots =
                {
                    new Vector2(-w * 0.5f - 2.6f, -d * 0.2f),
                    new Vector2(w * 0.5f + 2.6f, d * 0.2f),
                    new Vector2(-w * 0.22f, d * 0.5f + 2.5f),
                    new Vector2(w * 0.22f, -d * 0.5f - 2.5f)
                };
                for (int i = 0; i < shroomSpots.Length; i++)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, $"OuterShroomStem_{i}", new Vector3(shroomSpots[i].x, -0.05f, shroomSpots[i].y), new Vector3(0.45f, 0.55f, 0.45f), mats.TileA);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, _arenaRoot.transform, $"OuterShroomCap_{i}", new Vector3(shroomSpots[i].x, 0.52f, shroomSpots[i].y), new Vector3(1.45f, 0.55f, 1.45f), i % 2 == 0 ? mats.AccentSecondary : mats.AccentTertiary);
                }
            }
        }

        private void BuildOuterGardenAndTrees(float w, float d, ThemeMaterials mats)
        {
            var trunkMat = VisualFactory.CreateLitMaterial(new Color(0.42f, 0.27f, 0.15f), 0.05f, 0.25f);
            var cypressMat = VisualFactory.CreateLitMaterial(new Color(0.12f, 0.44f, 0.20f), 0.05f, 0.30f);
            var canopyPinkMat = VisualFactory.CreateLitMaterial(new Color(0.95f, 0.48f, 0.62f), 0.05f, 0.35f);
            var canopyGoldMat = VisualFactory.CreateLitMaterial(new Color(0.96f, 0.74f, 0.22f), 0.05f, 0.35f);
            var canopyEmeraldMat = VisualFactory.CreateLitMaterial(new Color(0.22f, 0.62f, 0.26f), 0.05f, 0.32f);

            Vector2[] treePositions =
            {
                new Vector2(-w * 0.5f - 4.2f, -d * 0.35f),
                new Vector2(-w * 0.5f - 4.4f, 0f),
                new Vector2(-w * 0.5f - 4.2f, d * 0.35f),
                new Vector2(w * 0.5f + 4.2f, -d * 0.35f),
                new Vector2(w * 0.5f + 4.4f, 0f),
                new Vector2(w * 0.5f + 4.2f, d * 0.35f),
                new Vector2(-w * 0.36f, -d * 0.5f - 4.2f),
                new Vector2(-w * 0.12f, -d * 0.5f - 4.5f),
                new Vector2(w * 0.12f, -d * 0.5f - 4.5f),
                new Vector2(w * 0.36f, -d * 0.5f - 4.2f),
                new Vector2(-w * 0.38f, d * 0.5f + 4.3f),
                new Vector2(-w * 0.18f, d * 0.5f + 4.5f),
                new Vector2(w * 0.18f, d * 0.5f + 4.5f),
                new Vector2(w * 0.38f, d * 0.5f + 4.3f),
                new Vector2(-w * 0.5f - 5.2f, -d * 0.5f - 3.6f),
                new Vector2(w * 0.5f + 5.2f, -d * 0.5f - 3.6f)
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                var treeGroup = new GameObject($"OuterTree_{i}");
                treeGroup.transform.SetParent(_arenaRoot.transform, false);
                treeGroup.transform.position = new Vector3(treePositions[i].x, -0.45f, treePositions[i].y);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, treeGroup.transform, "Trunk", new Vector3(0f, 1.1f, 0f), new Vector3(0.48f, 1.1f, 0.48f), trunkMat);

                if (i % 2 == 0)
                {
                    CreateConePrimitive(treeGroup.transform, "CypressLower", new Vector3(0f, 2.7f, 0f), new Vector3(2.1f, 3.2f, 2.1f), cypressMat);
                    CreateConePrimitive(treeGroup.transform, "CypressTop", new Vector3(0f, 4.1f, 0f), new Vector3(1.45f, 2.4f, 1.45f), canopyEmeraldMat);
                }
                else
                {
                    var crownMat = (i % 6 == 1) ? canopyPinkMat : (i % 6 == 3 ? canopyGoldMat : canopyEmeraldMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, treeGroup.transform, "CrownMain", new Vector3(0f, 2.7f, 0f), new Vector3(2.5f, 2.1f, 2.5f), crownMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, treeGroup.transform, "CrownSubA", new Vector3(0.75f, 2.45f, 0.55f), new Vector3(1.65f, 1.45f, 1.65f), crownMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, treeGroup.transform, "CrownSubB", new Vector3(-0.70f, 2.50f, -0.45f), new Vector3(1.60f, 1.40f, 1.60f), crownMat);
                }
            }

            Material[] flowerMats = { mats.AccentSecondary, mats.Trim, mats.AccentPrimary, mats.Cornice };
            Vector2[] outerBeds =
            {
                new Vector2(-w * 0.26f, -d * 0.5f - 2.3f),
                new Vector2(w * 0.26f, -d * 0.5f - 2.3f),
                new Vector2(-w * 0.28f, d * 0.5f + 2.3f),
                new Vector2(w * 0.28f, d * 0.5f + 2.3f),
                new Vector2(-w * 0.5f - 2.3f, -d * 0.18f),
                new Vector2(-w * 0.5f - 2.3f, d * 0.18f),
                new Vector2(w * 0.5f + 2.3f, -d * 0.18f),
                new Vector2(w * 0.5f + 2.3f, d * 0.18f)
            };
            for (int i = 0; i < outerBeds.Length; i++)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"OuterBedBase_{i}", new Vector3(outerBeds[i].x, -0.15f, outerBeds[i].y), new Vector3(1.9f, 0.24f, 1.9f), canopyEmeraldMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, _arenaRoot.transform, $"OuterBedBloom_{i}", new Vector3(outerBeds[i].x, 0.05f, outerBeds[i].y), new Vector3(1.2f, 0.35f, 1.2f), flowerMats[i % flowerMats.Length]);
            }
        }

        private void BuildFloorAndMosaic(ArenaThemeBlueprint bp, ThemeMaterials mats, float w, float d)
        {
            var floor = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, _arenaRoot.transform, "CourtyardFloor",
                new Vector3(0f, -0.5f, 0f), new Vector3(w + 1f, 1f, d + 1f), mats.Grout, keepCollider: true);
            floor.layer = 1;

            int tilesX = Mathf.Max(4, Mathf.RoundToInt(w / 2.2f));
            int tilesZ = Mathf.Max(4, Mathf.RoundToInt(d / 2.2f));
            float tileW = w / tilesX;
            float tileZ = d / tilesZ;

            for (int ix = 0; ix < tilesX; ix++)
            {
                for (int iz = 0; iz < tilesZ; iz++)
                {
                    float px = -w * 0.5f + (ix + 0.5f) * tileW;
                    float pz = -d * 0.5f + (iz + 0.5f) * tileZ;
                    var mat = (ix + iz) % 2 == 0 ? mats.TileA : mats.TileB;
                    float tw = tileW * 0.94f;
                    float tz = tileZ * 0.94f;
                    if (bp.FloorStyle == FloorStyle.SlateCobbleHarbor)
                    {
                        mat = (ix + iz * 2) % 3 == 0 ? mats.TileA : mats.TileB;
                        tw = tileW * 0.92f;
                        tz = tileZ * 0.91f;
                    }
                    else if (bp.FloorStyle == FloorStyle.MossyRuinCircle)
                    {
                        mat = (ix * 3 + iz * 5) % 4 == 0 ? mats.Terrace : ((ix + iz) % 2 == 0 ? mats.TileA : mats.TileB);
                    }

                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "StoneTile", new Vector3(px, 0.005f, pz), new Vector3(tw, 0.02f, tz), mat);
                }
            }

            float insetX = w * 0.5f - 1.15f;
            float insetZ = d * 0.5f - 1.15f;
            const float strip = 0.28f;
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_0", new Vector3(0f, 0.017f, insetZ), new Vector3(w - 2.0f, 0.015f, strip), mats.AccentPrimary);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_1", new Vector3(0f, 0.017f, -insetZ), new Vector3(w - 2.0f, 0.015f, strip), mats.AccentPrimary);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_2", new Vector3(insetX, 0.017f, 0f), new Vector3(strip, 0.015f, d - 2.0f), mats.AccentPrimary);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_3", new Vector3(-insetX, 0.017f, 0f), new Vector3(strip, 0.015f, d - 2.0f), mats.AccentPrimary);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_4", new Vector3(0f, 0.019f, insetZ - 0.34f), new Vector3(w - 2.6f, 0.015f, 0.14f), mats.Trim);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_5", new Vector3(0f, 0.019f, -insetZ + 0.34f), new Vector3(w - 2.6f, 0.015f, 0.14f), mats.Trim);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_6", new Vector3(insetX - 0.34f, 0.019f, 0f), new Vector3(0.14f, 0.015f, d - 2.6f), mats.Trim);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_7", new Vector3(-insetX + 0.34f, 0.019f, 0f), new Vector3(0.14f, 0.015f, d - 2.6f), mats.Trim);

            if (bp.FloorStyle == FloorStyle.CheckerSunburst)
            {
                for (int r = 0; r < 8; r++)
                {
                    float angleDeg = r * 45f;
                    float rad = angleDeg * Mathf.Deg2Rad;
                    const float rayDist = 3.05f;
                    var ray = VisualFactory.CreatePrimitiveVisual(
                        PrimitiveType.Cube, _arenaRoot.transform, $"SunRay_{r}",
                        new Vector3(Mathf.Sin(rad) * rayDist, 0.016f, Mathf.Cos(rad) * rayDist),
                        new Vector3(r % 2 == 0 ? 0.34f : 0.22f, 0.015f, r % 2 == 0 ? 2.1f : 1.5f),
                        r % 2 == 0 ? mats.Trim : mats.AccentSecondary);
                    ray.transform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
                }
            }
            else if (bp.FloorStyle == FloorStyle.SlateCobbleHarbor)
            {
                for (int r = 0; r < 4; r++)
                {
                    float angleDeg = r * 45f;
                    var spoke = VisualFactory.CreatePrimitiveVisual(
                        PrimitiveType.Cube, _arenaRoot.transform, $"CompassSpoke_{r}",
                        new Vector3(0f, 0.016f, 0f),
                        new Vector3(r % 2 == 0 ? 5.6f : 4.2f, 0.015f, 0.3f),
                        r % 2 == 0 ? mats.Trim : mats.AccentPrimary);
                    spoke.transform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
                }
            }
            else if (bp.FloorStyle == FloorStyle.IndigoAstrolabe)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "AstrolabeOuterRing", new Vector3(0f, 0.015f, 0f), new Vector3(7.4f, 0.016f, 7.4f), mats.AccentPrimary);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "AstrolabeInnerDisk", new Vector3(0f, 0.018f, 0f), new Vector3(6.8f, 0.016f, 6.8f), mats.TileA);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "LeyAxisX", new Vector3(0f, 0.019f, 0f), new Vector3(w * 0.68f, 0.014f, 0.22f), mats.AccentPrimary);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "LeyAxisZ", new Vector3(0f, 0.019f, 0f), new Vector3(0.22f, 0.014f, d * 0.44f), mats.AccentSecondary);
            }
            else
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "DruidRingOuter", new Vector3(0f, 0.015f, 0f), new Vector3(6.4f, 0.016f, 6.4f), mats.AccentPrimary);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "DruidRingInner", new Vector3(0f, 0.018f, 0f), new Vector3(5.6f, 0.016f, 5.6f), mats.TileB);
            }
        }

        private void BuildPerimeterAndLandmarks(ArenaThemeBlueprint bp, ThemeMaterials mats, float w, float d)
        {
            float wallH = bp.WallStyle == WallStyle.CrumbledRuin ? 1.5f : 1.9f;
            const float wallThick = 1.15f;

            CreateWall("Wall_North", new Vector3(0f, wallH * 0.5f, d * 0.5f + wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), mats.Wall);
            CreateWall("Wall_South", new Vector3(0f, wallH * 0.5f, -d * 0.5f - wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), mats.Wall);
            CreateWall("Wall_East", new Vector3(w * 0.5f + wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), mats.Wall);
            CreateWall("Wall_West", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), mats.Wall);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_0", new Vector3(0f, wallH + 0.08f, d * 0.5f + wallThick * 0.5f), new Vector3(w + wallThick * 2f + 0.2f, 0.18f, wallThick + 0.22f), mats.Cornice);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_1", new Vector3(0f, wallH + 0.08f, -d * 0.5f - wallThick * 0.5f), new Vector3(w + wallThick * 2f + 0.2f, 0.18f, wallThick + 0.22f), mats.Cornice);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_2", new Vector3(w * 0.5f + wallThick * 0.5f, wallH + 0.08f, 0f), new Vector3(wallThick + 0.22f, 0.18f, d + 0.2f), mats.Cornice);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_3", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH + 0.08f, 0f), new Vector3(wallThick + 0.22f, 0.18f, d + 0.2f), mats.Cornice);

            const float spacing = 2.6f;
            int countX = Mathf.FloorToInt((w - 2f) / spacing);
            int countZ = Mathf.FloorToInt((d - 2f) / spacing);

            for (int i = 0; i <= countX; i++)
            {
                float mx = -w * 0.5f + 1.4f + i * ((w - 2.8f) / Mathf.Max(1, countX));
                var crestMat = bp.WallStyle == WallStyle.AstralColonnade
                    ? (i % 2 == 0 ? mats.AccentPrimary : mats.Trim)
                    : (bp.WallStyle == WallStyle.CrumbledRuin && i % 3 == 1 ? mats.AccentPrimary : mats.Wall);
                float crestH = bp.WallStyle == WallStyle.CrumbledRuin ? 0.35f + (i % 3) * 0.38f : (bp.WallStyle == WallStyle.AstralColonnade ? 0.85f : 0.54f);
                float crestW = bp.WallStyle == WallStyle.AstralColonnade ? 0.52f : 1.05f;

                if (Mathf.Abs(mx) > 2.6f)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"CrestN_{i}", new Vector3(mx, wallH + crestH * 0.5f + 0.14f, d * 0.5f + wallThick * 0.5f), new Vector3(crestW, crestH, 0.72f), crestMat);
                }
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"CrestS_{i}", new Vector3(mx, wallH + crestH * 0.5f + 0.14f, -d * 0.5f - wallThick * 0.5f), new Vector3(crestW, crestH, 0.72f), crestMat);
            }

            for (int i = 0; i <= countZ; i++)
            {
                float mz = -d * 0.5f + 1.4f + i * ((d - 2.8f) / Mathf.Max(1, countZ));
                var crestMat = bp.WallStyle == WallStyle.AstralColonnade ? (i % 2 == 0 ? mats.AccentSecondary : mats.Trim) : mats.Wall;
                float crestH = bp.WallStyle == WallStyle.CrumbledRuin ? 0.35f + (i % 2) * 0.42f : 0.54f;
                float crestD = bp.WallStyle == WallStyle.AstralColonnade ? 0.52f : 1.05f;

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"CrestE_{i}", new Vector3(w * 0.5f + wallThick * 0.5f, wallH + crestH * 0.5f + 0.14f, mz), new Vector3(0.72f, crestH, crestD), crestMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"CrestW_{i}", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH + crestH * 0.5f + 0.14f, mz), new Vector3(0.72f, crestH, crestD), crestMat);
            }

            BuildCornerLandmarksAndBraziers(bp, mats, w, d);
            BuildNorthLandmark(bp, mats, d);
            BuildWallBannersOrVines(bp, mats, w, d);
        }

        private void BuildCornerLandmarksAndBraziers(ArenaThemeBlueprint bp, ThemeMaterials mats, float w, float d)
        {
            (float tx, float tz, bool alt)[] towerOffsets =
            {
                (-w * 0.5f - 0.85f, -d * 0.5f - 0.85f, true),
                (w * 0.5f + 0.85f, -d * 0.5f - 0.85f, false),
                (-w * 0.5f - 0.85f, d * 0.5f + 0.85f, false),
                (w * 0.5f + 0.85f, d * 0.5f + 0.85f, true)
            };

            for (int i = 0; i < towerOffsets.Length; i++)
            {
                var tSpec = towerOffsets[i];
                var tower = new GameObject($"CornerTower_{i}");
                tower.transform.SetParent(_arenaRoot.transform, false);
                tower.transform.position = new Vector3(tSpec.tx, 0f, tSpec.tz);

                if (bp.WallStyle == WallStyle.FortressBastion)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, tower.transform, "BastionBody", new Vector3(0f, 2.3f, 0f), new Vector3(2.9f, 4.6f, 2.9f), mats.Wall);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, tower.transform, "BastionCopperBand", new Vector3(0f, 4.45f, 0f), new Vector3(3.15f, 0.25f, 3.15f), mats.Trim);
                    CreateConePrimitive(tower.transform, "BastionRoof", new Vector3(0f, 5.75f, 0f), new Vector3(3.4f, 2.1f, 3.4f), tSpec.alt ? mats.AccentPrimary : mats.AccentSecondary);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tower.transform, "LighthouseBeacon", new Vector3(0f, 6.95f, 0f), Vector3.one * 0.62f, mats.FlameCore);
                }
                else if (bp.WallStyle == WallStyle.AstralColonnade)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tower.transform, "SpireBase", new Vector3(0f, 2.2f, 0f), new Vector3(2.4f, 2.2f, 2.4f), mats.Wall);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tower.transform, "SpireCollar", new Vector3(0f, 4.35f, 0f), new Vector3(2.75f, 0.22f, 2.75f), mats.Trim);
                    var orb = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tower.transform, "AstralOrb", new Vector3(0f, 5.65f, 0f), Vector3.one * 1.25f, tSpec.alt ? mats.AccentPrimary : mats.AccentSecondary);
                    var ring = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, tower.transform, "ArmillaryRing", new Vector3(0f, 5.65f, 0f), new Vector3(2.3f, 0.14f, 2.3f), mats.Trim);
                    ring.transform.localRotation = Quaternion.Euler(28f, 45f * i, 20f);
                    _bobbingDecor.Add(new BobbingDecorItem { Obj = orb.transform, BaseY = 5.65f, Amp = 0.22f, Speed = 2.0f, Phase = i * 1.1f, SpinY = 0.9f });
                }
                else if (bp.WallStyle == WallStyle.CrumbledRuin)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tower.transform, "RuinTurret", new Vector3(0f, 1.9f, 0f), new Vector3(2.6f, 1.9f, 2.6f), mats.Wall);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tower.transform, "MossCap", new Vector3(0f, 3.85f, 0f), new Vector3(3.1f, 1.45f, 3.1f), tSpec.alt ? mats.AccentPrimary : mats.AccentSecondary);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tower.transform, "LanternSpore", new Vector3(0f, 4.75f, 0f), Vector3.one * 0.55f, mats.FlameCore);
                }
                else
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tower.transform, "TowerBody", new Vector3(0f, 2.2f, 0f), new Vector3(2.7f, 2.2f, 2.7f), mats.Wall);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tower.transform, "TowerCollar", new Vector3(0f, 4.35f, 0f), new Vector3(2.95f, 0.22f, 2.95f), mats.Trim);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, tower.transform, "ArrowSlit", new Vector3(0f, 2.8f, 0f), new Vector3(0.35f, 0.9f, 2.78f), mats.Slit);
                    CreateConePrimitive(tower.transform, "PavilionRoof", new Vector3(0f, 5.85f, 0f), new Vector3(3.35f, 2.7f, 3.35f), tSpec.alt ? mats.AccentSecondary : mats.AccentPrimary);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tower.transform, "RoofFinial", new Vector3(0f, 7.35f, 0f), Vector3.one * 0.42f, mats.Trim);
                }
            }

            Vector2[] brazierSpots =
            {
                new Vector2(-w * 0.5f + 0.2f, -d * 0.5f + 0.2f),
                new Vector2(w * 0.5f - 0.2f, -d * 0.5f + 0.2f),
                new Vector2(-w * 0.5f + 0.2f, d * 0.5f - 0.2f),
                new Vector2(w * 0.5f - 0.2f, d * 0.5f - 0.2f)
            };
            for (int i = 0; i < brazierSpots.Length; i++)
            {
                var p = brazierSpots[i];
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, $"BrazierBase_{i}", new Vector3(p.x, 1.3f, p.y), new Vector3(1.1f, 1.3f, 1.1f), mats.Trim);
                var flame = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, _arenaRoot.transform, $"BrazierFlame_{i}", new Vector3(p.x, 2.75f, p.y), new Vector3(0.72f, 0.85f, 0.72f), mats.FlameOuter);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, flame.transform, "FlameInnerCore", new Vector3(0f, 0.1f, 0f), new Vector3(0.58f, 0.70f, 0.58f), mats.FlameCore);
                _brazierFlames.Add(new BrazierFlameItem { Mesh = flame.transform, BaseY = 2.75f, Phase = i * 1.4f });
            }
        }

        private void BuildNorthLandmark(ArenaThemeBlueprint bp, ThemeMaterials mats, float d)
        {
            var gate = new GameObject("NorthLandmark");
            gate.transform.SetParent(_arenaRoot.transform, false);
            gate.transform.position = new Vector3(0f, 0f, d * 0.5f + 1.35f);

            var archVoidMat = VisualFactory.CreateLitMaterial(new Color(0.14f, 0.13f, 0.16f), 0.1f, 0.2f);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GatePillarL", new Vector3(-2.1f, 2.3f, 0f), new Vector3(1.35f, 4.6f, 1.6f), mats.Wall);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GatePillarR", new Vector3(2.1f, 2.3f, 0f), new Vector3(1.35f, 4.6f, 1.6f), mats.Wall);

            if (bp.WallStyle == WallStyle.CrumbledRuin)
            {
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "DruidLintel", new Vector3(0f, 4.2f, 0f), new Vector3(5.8f, 1.15f, 1.8f), mats.Wall);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "DruidMossCap", new Vector3(0f, 4.88f, 0f), new Vector3(5.9f, 0.35f, 1.9f), mats.AccentPrimary);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, gate.transform, "DruidKeystone", new Vector3(0f, 4.15f, -0.92f), new Vector3(0.85f, 0.85f, 0.25f), mats.FlameCore);
            }
            else
            {
                CreateConePrimitive(gate.transform, "GateCapL", new Vector3(-2.1f, 5.3f, 0f), new Vector3(1.8f, 1.5f, 1.8f), mats.AccentPrimary);
                CreateConePrimitive(gate.transform, "GateCapR", new Vector3(2.1f, 5.3f, 0f), new Vector3(1.8f, 1.5f, 1.8f), bp.WallStyle == WallStyle.AstralColonnade ? mats.AccentSecondary : mats.AccentPrimary);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GateLintel", new Vector3(0f, 3.8f, 0f), new Vector3(4.2f, 1.25f, 1.45f), mats.Wall);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GateTrim", new Vector3(0f, 4.5f, 0f), new Vector3(4.4f, 0.22f, 1.6f), mats.Cornice);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GateRecess", new Vector3(0f, 1.6f, -0.15f), new Vector3(2.85f, 3.2f, 0.7f), archVoidMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "CrestOuter", new Vector3(0f, 3.85f, -0.78f), new Vector3(1.05f, 1.15f, 0.15f), mats.Trim);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "CrestInner", new Vector3(0f, 3.85f, -0.84f), new Vector3(0.78f, 0.88f, 0.14f), mats.AccentSecondary);
            }
        }

        private void BuildWallBannersOrVines(ArenaThemeBlueprint bp, ThemeMaterials mats, float w, float d)
        {
            Material[] bannerMats = { mats.AccentSecondary, mats.AccentPrimary, mats.AccentTertiary, mats.Trim };
            (float bx, float bz, float yaw, int matIdx)[] bannerSpecs =
            {
                (-w * 0.25f, d * 0.5f - 0.06f, 0f, 0),
                (w * 0.25f, d * 0.5f - 0.06f, 0f, 1),
                (-w * 0.25f, -d * 0.5f + 0.06f, 180f, 2),
                (w * 0.25f, -d * 0.5f + 0.06f, 180f, 3),
                (-w * 0.5f + 0.06f, -d * 0.22f, 90f, 0),
                (-w * 0.5f + 0.06f, d * 0.22f, 90f, 1),
                (w * 0.5f - 0.06f, -d * 0.22f, -90f, 2),
                (w * 0.5f - 0.06f, d * 0.22f, -90f, 3)
            };

            for (int i = 0; i < bannerSpecs.Length; i++)
            {
                var spec = bannerSpecs[i];
                var holder = new GameObject($"WallDraping_{i}");
                holder.transform.SetParent(_arenaRoot.transform, false);
                holder.transform.position = new Vector3(spec.bx, bp.WallStyle == WallStyle.CrumbledRuin ? 1.48f : 1.68f, spec.bz);
                holder.transform.localRotation = Quaternion.Euler(0f, spec.yaw, 0f);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, holder.transform, "BannerBar", Vector3.zero, new Vector3(0.95f, 0.08f, 0.08f), bp.BannerStyle == BannerStyle.HangingVines ? mats.Cornice : mats.Trim);

                var pivot = new GameObject("BannerPivot");
                pivot.transform.SetParent(holder.transform, false);
                pivot.transform.localPosition = new Vector3(0f, 0f, 0.06f);

                if (bp.BannerStyle == BannerStyle.HangingVines)
                {
                    float[] vOffsets = { -0.24f, 0f, 0.24f };
                    for (int v = 0; v < vOffsets.Length; v++)
                    {
                        float vx = vOffsets[v];
                        VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pivot.transform, $"VineStrand_{v}", new Vector3(vx, -0.52f, 0f), new Vector3(0.16f, 0.96f - Mathf.Abs(vx) * 0.6f, 0.08f), mats.AccentPrimary);
                    }
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, pivot.transform, "VineBlossom", new Vector3(0f, -0.78f, 0.04f), Vector3.one * 0.22f, mats.AccentSecondary);
                }
                else
                {
                    float clothW = bp.BannerStyle == BannerStyle.NauticalPennant ? 0.56f : 0.72f;
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pivot.transform, "BannerCloth", new Vector3(0f, -0.58f, 0f), new Vector3(clothW, 1.08f, 0.04f), bannerMats[spec.matIdx]);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pivot.transform, "BannerStripe", new Vector3(0f, -0.58f, 0.015f), new Vector3(0.18f, 0.88f, 0.03f), mats.Trim);
                }

                _wavingBanners.Add(new BannerSwayItem { Pivot = pivot.transform, Phase = i * 0.85f });
            }
        }

        private void BuildThemedPillars(ArenaThemeBlueprint bp, ThemeMaterials mats, float w, float d, int baseCount)
        {
            int desired = Mathf.Clamp(baseCount + bp.PillarDelta, 0, bp.PillarLayout.Length);
            if (desired <= 0) return;

            for (int i = 0; i < desired; i++)
            {
                float px = bp.PillarLayout[i].x * w;
                float pz = bp.PillarLayout[i].y * d;

                if (bp.PillarStyle == PillarStyle.SeaBastionPier)
                {
                    var pillar = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"RunePillar_{i}", new Vector3(px, 1.05f, pz), new Vector3(1.65f, 2.1f, 1.65f), mats.Wall, keepCollider: true);
                    pillar.layer = 0;
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PierCap", new Vector3(0f, 0.52f, 0f), new Vector3(1.14f, 0.14f, 1.14f), mats.Trim);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, pillar.transform, "ShipLantern", new Vector3(0f, 0.78f, 0f), Vector3.one * 0.34f, mats.FlameCore);
                }
                else if (bp.PillarStyle == PillarStyle.CrystalObelisk)
                {
                    var pillar = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"RunePillar_{i}", new Vector3(px, 1.20f, pz), new Vector3(1.45f, 2.4f, 1.45f), mats.Wall, keepCollider: true);
                    pillar.layer = 0;
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "ObeliskGoldBand", new Vector3(0f, 0.34f, 0f), new Vector3(1.12f, 0.12f, 1.12f), mats.Trim);
                    var crown = CreateConePrimitive(pillar.transform, "ObeliskCrystalCrown", new Vector3(0f, 0.85f, 0f), new Vector3(0.72f, 0.65f, 0.72f), i % 2 == 0 ? mats.AccentPrimary : mats.AccentSecondary);
                    _bobbingDecor.Add(new BobbingDecorItem { Obj = crown.transform, BaseY = 0.85f, Amp = 0.08f, Speed = 2.4f, Phase = i * 0.7f, SpinY = 0.8f });
                }
                else if (bp.PillarStyle == PillarStyle.MossyMonolith)
                {
                    var pillar = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"RunePillar_{i}", new Vector3(px, 1.18f, pz), new Vector3(1.55f, 2.36f, 1.55f), mats.Wall, keepCollider: true);
                    pillar.layer = 0;
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "MossCap", new Vector3(0f, 0.50f, 0f), new Vector3(1.14f, 0.16f, 1.14f), mats.AccentPrimary);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, pillar.transform, "PerchedShroom", new Vector3(0.42f, 0.58f, -0.32f), new Vector3(0.34f, 0.20f, 0.34f), mats.AccentSecondary);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "DruidRuneBand", new Vector3(0f, 0.10f, 0f), new Vector3(1.06f, 0.12f, 1.06f), mats.FlameCore);
                }
                else
                {
                    var pillar = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"RunePillar_{i}", new Vector3(px, 1.15f, pz), new Vector3(1.55f, 2.3f, 1.55f), mats.Wall, keepCollider: true);
                    pillar.layer = 0;
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarPlinth", new Vector3(0f, -0.45f, 0f), new Vector3(1.14f, 0.12f, 1.14f), mats.Trim);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarCap", new Vector3(0f, 0.50f, 0f), new Vector3(1.14f, 0.13f, 1.14f), mats.Trim);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarCobaltBand", new Vector3(0f, 0.20f, 0f), new Vector3(1.06f, 0.14f, 1.06f), mats.AccentPrimary);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, pillar.transform, "PillarIvy", new Vector3(0.44f, -0.22f, 0.44f), new Vector3(0.36f, 0.24f, 0.36f), mats.AccentTertiary);
                }
            }
        }

        private static void GetStairGeometry(
            float cx, float cz, ElevatedStructureSpec spec,
            out float stairCx, out float stairCz, out float stairW, out float stairD, out RampAxis rampAxis)
        {
            float hw = spec.Width * 0.5f;
            float hd = spec.Depth * 0.5f;
            switch (spec.StairsSide)
            {
                case StairSide.PosX:
                    stairCx = cx + hw + spec.StairsLength * 0.5f;
                    stairCz = cz;
                    stairW = spec.StairsLength;
                    stairD = spec.StairsWidth;
                    rampAxis = RampAxis.NegX;
                    break;
                case StairSide.NegX:
                    stairCx = cx - hw - spec.StairsLength * 0.5f;
                    stairCz = cz;
                    stairW = spec.StairsLength;
                    stairD = spec.StairsWidth;
                    rampAxis = RampAxis.PosX;
                    break;
                case StairSide.PosZ:
                    stairCx = cx;
                    stairCz = cz + hd + spec.StairsLength * 0.5f;
                    stairW = spec.StairsWidth;
                    stairD = spec.StairsLength;
                    rampAxis = RampAxis.NegZ;
                    break;
                default:
                    stairCx = cx;
                    stairCz = cz - hd - spec.StairsLength * 0.5f;
                    stairW = spec.StairsWidth;
                    stairD = spec.StairsLength;
                    rampAxis = RampAxis.PosZ;
                    break;
            }
        }

        private void BuildElevatedStructures(ArenaThemeBlueprint bp, ThemeMaterials mats, float w, float d)
        {
            if (bp.ElevatedStructures == null || bp.ElevatedStructures.Length == 0) return;

            var woodMat = VisualFactory.CreateLitMaterial(new Color(0.46f, 0.30f, 0.16f), 0.06f, 0.28f);
            var woodDarkMat = VisualFactory.CreateLitMaterial(new Color(0.30f, 0.19f, 0.10f), 0.06f, 0.22f);

            for (int idx = 0; idx < bp.ElevatedStructures.Length; idx++)
            {
                var spec = bp.ElevatedStructures[idx];
                float cx = spec.Nx * w;
                float cz = spec.Nz * d;
                float bw = spec.Width;
                float bd = spec.Depth;
                float topY = spec.TopY;

                _elevatedPlatforms.Add(new ElevatedPlatform
                {
                    MinX = cx - bw * 0.5f,
                    MaxX = cx + bw * 0.5f,
                    MinZ = cz - bd * 0.5f,
                    MaxZ = cz + bd * 0.5f,
                    TopY = topY
                });

                GetStairGeometry(cx, cz, spec, out float stairCx, out float stairCz, out float stairW, out float stairD, out RampAxis rampAxis);
                _elevatedRamps.Add(new ElevatedRamp
                {
                    MinX = stairCx - stairW * 0.5f,
                    MaxX = stairCx + stairW * 0.5f,
                    MinZ = stairCz - stairD * 0.5f,
                    MaxZ = stairCz + stairD * 0.5f,
                    LowY = 0f,
                    HighY = topY,
                    RampAxis = rampAxis
                });

                var group = new GameObject(spec.Name);
                group.transform.SetParent(_arenaRoot.transform, false);

                float wallH = Mathf.Max(0.5f, topY - 0.16f);
                bool isWood = spec.Style == ElevatedStructureStyle.HarborWatchhouse;
                Material bodyMat = isWood ? woodMat : mats.Wall;
                Material baseMat = isWood ? woodDarkMat : mats.Terrace;
                Material deckMat = isWood ? woodMat : mats.TileA;
                Material edgeMat = spec.Style == ElevatedStructureStyle.AstralObservatory
                    ? mats.AccentPrimary
                    : (spec.Style == ElevatedStructureStyle.RuinedChapel ? mats.AccentPrimary : mats.Cornice);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, "BasePlinth", new Vector3(cx, 0.14f, cz), new Vector3(bw + 0.18f, 0.28f, bd + 0.18f), baseMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, "BuildingCore", new Vector3(cx, wallH * 0.5f, cz), new Vector3(bw - 0.08f, wallH, bd - 0.08f), bodyMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, "RoofDeck", new Vector3(cx, topY - 0.09f, cz), new Vector3(bw + 0.16f, 0.18f, bd + 0.16f), deckMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, "RoofTrimBand", new Vector3(cx, topY - 0.20f, cz), new Vector3(bw + 0.20f, 0.08f, bd + 0.20f), edgeMat);

                StairSide[] allSides = { StairSide.PosX, StairSide.NegX, StairSide.PosZ, StairSide.NegZ };
                for (int si = 0; si < allSides.Length; si++)
                {
                    StairSide side = allSides[si];
                    if (side == spec.StairsSide) continue;
                    bool isXSide = side == StairSide.PosX || side == StairSide.NegX;
                    float sx = side == StairSide.PosX ? cx + bw * 0.5f - 0.02f : (side == StairSide.NegX ? cx - bw * 0.5f + 0.02f : cx);
                    float sz = side == StairSide.PosZ ? cz + bd * 0.5f - 0.02f : (side == StairSide.NegZ ? cz - bd * 0.5f + 0.02f : cz);
                    Material holeMat = spec.Style == ElevatedStructureStyle.AstralObservatory
                        ? (idx % 2 == 0 ? mats.AccentPrimary : mats.AccentSecondary)
                        : mats.Slit;
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, $"FacadeOpening_{side}",
                        new Vector3(sx, topY * 0.46f, sz),
                        isXSide ? new Vector3(0.10f, topY * 0.54f, 0.72f) : new Vector3(0.72f, topY * 0.54f, 0.10f),
                        holeMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, $"FacadeFrame_{side}",
                        new Vector3(sx, topY * 0.74f, sz),
                        isXSide ? new Vector3(0.16f, 0.10f, 0.92f) : new Vector3(0.92f, 0.10f, 0.16f),
                        mats.Trim);
                }

                float cornerOffX = bw * 0.5f - 0.16f;
                float cornerOffZ = bd * 0.5f - 0.16f;
                Vector2[] corners =
                {
                    new Vector2(-cornerOffX, -cornerOffZ),
                    new Vector2(cornerOffX, -cornerOffZ),
                    new Vector2(-cornerOffX, cornerOffZ),
                    new Vector2(cornerOffX, cornerOffZ)
                };
                for (int c = 0; c < corners.Length; c++)
                {
                    float ox = corners[c].x;
                    float oz = corners[c].y;
                    float postH = (spec.Style == ElevatedStructureStyle.RuinedChapel && c % 2 == 0) ? 0.22f : 0.34f;
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, $"RoofPost_{c}",
                        new Vector3(cx + ox, topY + postH * 0.5f, cz + oz), new Vector3(0.24f, postH, 0.24f), baseMat);
                    if (spec.Style == ElevatedStructureStyle.AstralObservatory || spec.Style == ElevatedStructureStyle.HarborWatchhouse)
                    {
                        VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, group.transform, $"RoofBeacon_{c}",
                            new Vector3(cx + ox, topY + postH + 0.12f, cz + oz), Vector3.one * 0.20f,
                            spec.Style == ElevatedStructureStyle.AstralObservatory ? mats.AccentSecondary : mats.FlameCore);
                    }
                    else
                    {
                        VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, $"RoofCap_{c}",
                            new Vector3(cx + ox, topY + postH + 0.04f, cz + oz), new Vector3(0.28f, 0.08f, 0.28f),
                            spec.Style == ElevatedStructureStyle.RuinedChapel ? mats.AccentPrimary : mats.Trim);
                    }
                }

                int steps = Mathf.Max(3, spec.StepCount);
                bool isAlongX = rampAxis == RampAxis.PosX || rampAxis == RampAxis.NegX;
                float stepSpan = (isAlongX ? stairW : stairD) / steps;
                float stepCross = isAlongX ? stairD : stairW;
                Material stepMat = isWood ? woodMat : mats.TileB;

                for (int s = 0; s < steps; s++)
                {
                    float frac = (s + 1) / (float)steps;
                    float stepTop = topY * frac;
                    float offsetAlong = -((steps - 1) * 0.5f - s) * stepSpan;
                    float signedOffset = (rampAxis == RampAxis.PosX || rampAxis == RampAxis.PosZ) ? offsetAlong : -offsetAlong;
                    float tx = isAlongX ? stairCx + signedOffset : stairCx;
                    float tz = isAlongX ? stairCz : stairCz + signedOffset;

                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, $"StairTread_{s}",
                        new Vector3(tx, stepTop * 0.5f, tz),
                        isAlongX ? new Vector3(stepSpan + 0.04f, stepTop, stepCross) : new Vector3(stepCross, stepTop, stepSpan + 0.04f),
                        s == steps - 1 ? mats.Trim : stepMat);
                }

                float railH = topY * 0.42f;
                float railLen = isAlongX ? stairW : stairD;
                float crossHalf = stepCross * 0.5f + 0.08f;
                for (int si = -1; si <= 1; si += 2)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, group.transform, si > 0 ? "StairRail_R" : "StairRail_L",
                        isAlongX
                            ? new Vector3(stairCx, railH * 0.5f, stairCz + si * crossHalf)
                            : new Vector3(stairCx + si * crossHalf, railH * 0.5f, stairCz),
                        isAlongX ? new Vector3(railLen, railH, 0.16f) : new Vector3(0.16f, railH, railLen),
                        baseMat);
                }
            }
        }

        private void BuildBlueprintInteractables(ArenaThemeBlueprint bp, float w, float d, int crateCount)
        {
            if (bp.HasCenterWell)
            {
                SunstoneFountain.Create(_arenaRoot.transform, Vector3.zero, bp.CenterWellStyle);
            }

            _moats.Clear();
            if (bp.Moats != null)
            {
                for (int i = 0; i < bp.Moats.Length; i++)
                {
                    var m = bp.Moats[i];
                    _moats.Add(MoatWaterHazard.Create(_arenaRoot.transform, new Vector3(m.Nx * w, 0f, m.Nz * d), m.Width, m.DepthFrac * d, m.Name, m.Style));
                }
            }

            if (bp.Portals != null)
            {
                for (int i = 0; i < bp.Portals.Length; i++)
                {
                    var p = bp.Portals[i];
                    RunicPortal.CreatePair(_arenaRoot.transform, new Vector3(p.Ax * w, 0f, p.Az * d), new Vector3(p.Bx * w, 0f, p.Bz * d), p.Color, p.Name);
                }
            }

            if (bp.LaunchPads != null)
            {
                for (int i = 0; i < bp.LaunchPads.Length; i++)
                {
                    var lp = bp.LaunchPads[i];
                    SunstoneLaunchPad.Create(_arenaRoot.transform, new Vector3(lp.Nx * w, 0f, lp.Nz * d), $"LaunchPad_{i}", lp.Style);
                }
            }

            if (bp.Geysers != null)
            {
                for (int i = 0; i < bp.Geysers.Length; i++)
                {
                    var gv = bp.Geysers[i];
                    GeyserVent.Create(_arenaRoot.transform, new Vector3(gv.Nx * w, 0f, gv.Nz * d), $"GeyserVent_{i}", gv.Style);
                }
            }

            if (bp.Barrels != null)
            {
                for (int i = 0; i < bp.Barrels.Length; i++)
                {
                    var b = bp.Barrels[i];
                    AlchemistBarrel.Create(_arenaRoot.transform, new Vector3(b.Nx * w, 0f, b.Nz * d), $"AlchemistBarrel_{i}", b.Style);
                }
            }

            if (bp.Foliage != null)
            {
                for (int i = 0; i < bp.Foliage.Length; i++)
                {
                    var f = bp.Foliage[i];
                    InteractiveFoliage.Create(_arenaRoot.transform, new Vector3(f.Nx * w, 0f, f.Nz * d), f.PetalColor, $"ArenaFoliage_{i}", f.Style);
                }
            }

            int toPlace = Mathf.Clamp(crateCount, 0, bp.CrateLayout.Length);
            for (int i = 0; i < toPlace; i++)
            {
                Vector3 pos = new Vector3(bp.CrateLayout[i].x * w, 0f, bp.CrateLayout[i].y * d);
                DestructibleCrate.Create(_arenaRoot.transform, pos, $"Crate_{i}", bp.CrateStyle);
            }
        }

        private void BuildAmbientMotes(ArenaThemeBlueprint bp, float w, float d)
        {
            if (bp.MoteCount <= 0) return;
            Color cA = bp.Palette.MoteA;
            Color cB = bp.Palette.MoteB;
            var matA = VisualFactory.CreateLitMaterial(cA, 0.1f, 0.8f, cA * 1.35f);
            var matB = VisualFactory.CreateLitMaterial(cB, 0.08f, 0.7f, cB * 1.25f);

            for (int i = 0; i < bp.MoteCount; i++)
            {
                float rx = ((i * 73 + bp.Id * 19) % 100) / 100f - 0.5f;
                float rz = ((i * 41 + 17 + bp.Id * 29) % 100) / 100f - 0.5f;
                float bx = rx * (w * 0.88f);
                float bz = rz * (d * 0.88f);
                float by = 1.1f + (i % 5) * 0.45f;
                float s = bp.MoteScale;
                var mote = VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Sphere, _arenaRoot.transform, $"AmbientMote_{i}",
                    new Vector3(bx, by, bz), new Vector3(s, s * 0.75f, s), i % 3 == 0 ? matB : matA);
                _driftingMotes.Add(new SunMoteItem
                {
                    Mesh = mote.transform,
                    BasePos = new Vector3(bx, by, bz),
                    Phase = i * 0.75f,
                    Speed = 0.75f + (i % 4) * 0.22f
                });
            }
        }

        private void CreateWall(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var wall = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, name, pos, scale, mat, keepCollider: true);
            wall.layer = 0;
        }

        private static GameObject CreateConePrimitive(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            if (_coneMesh == null) _coneMesh = CreateConeMesh(12);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _coneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static Mesh CreateConeMesh(int segments)
        {
            var mesh = new Mesh { name = "ProceduralCone" };
            int vertCount = segments * 2 + 2;
            Vector3[] verts = new Vector3[vertCount];
            verts[0] = new Vector3(0f, 0.5f, 0f);
            verts[1] = new Vector3(0f, -0.5f, 0f);

            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 ringPos = new Vector3(Mathf.Cos(angle) * 0.5f, -0.5f, Mathf.Sin(angle) * 0.5f);
                verts[2 + i] = ringPos;
                verts[2 + segments + i] = ringPos;
            }

            int[] tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = 2 + next;
                tris[i * 3 + 2] = 2 + i;
                int bOff = segments * 3 + i * 3;
                tris[bOff + 0] = 1;
                tris[bOff + 1] = 2 + segments + i;
                tris[bOff + 2] = 2 + segments + next;
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public Vector3 GetSpawnPoint(int slotIndex)
        {
            if (_spawnPoints.Count == 0) return Vector3.zero;
            return _spawnPoints[slotIndex % _spawnPoints.Count];
        }

        public float SampleGroundElevation(float x, float z, float currentY)
        {
            float groundY = 0f;

            for (int i = 0; i < _elevatedRamps.Count; i++)
            {
                var r = _elevatedRamps[i];
                if (x >= r.MinX - 0.15f && x <= r.MaxX + 0.15f && z >= r.MinZ - 0.15f && z <= r.MaxZ + 0.15f)
                {
                    float t;
                    if (r.RampAxis == RampAxis.PosX)
                        t = (x - r.MinX) / Mathf.Max(0.01f, r.MaxX - r.MinX);
                    else if (r.RampAxis == RampAxis.NegX)
                        t = (r.MaxX - x) / Mathf.Max(0.01f, r.MaxX - r.MinX);
                    else if (r.RampAxis == RampAxis.PosZ)
                        t = (z - r.MinZ) / Mathf.Max(0.01f, r.MaxZ - r.MinZ);
                    else
                        t = (r.MaxZ - z) / Mathf.Max(0.01f, r.MaxZ - r.MinZ);

                    t = Mathf.Clamp01(t);
                    float rampY = r.LowY + (r.HighY - r.LowY) * t;
                    if (currentY >= rampY - 0.55f)
                    {
                        groundY = Mathf.Max(groundY, rampY);
                    }
                }
            }

            for (int i = 0; i < _elevatedPlatforms.Count; i++)
            {
                var p = _elevatedPlatforms[i];
                if (x >= p.MinX - 0.12f && x <= p.MaxX + 0.12f && z >= p.MinZ - 0.12f && z <= p.MaxZ + 0.12f && currentY >= p.TopY - 0.35f)
                {
                    groundY = Mathf.Max(groundY, p.TopY);
                }
            }

            return groundY;
        }

        public Vector3 ResolveElevatedWallCollision(Vector3 pos, float radius, float footY)
        {
            float rx = pos.x;
            float rz = pos.z;
            float r2 = radius * radius;

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < _elevatedPlatforms.Count; i++)
                {
                    var p = _elevatedPlatforms[i];
                    if (footY >= p.TopY - 0.35f) continue;

                    float cx = Mathf.Clamp(rx, p.MinX, p.MaxX);
                    float cz = Mathf.Clamp(rz, p.MinZ, p.MaxZ);
                    float dx = rx - cx;
                    float dz = rz - cz;
                    float distSq = dx * dx + dz * dz;

                    if (distSq < r2)
                    {
                        if (distSq > 1e-8f)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            float push = radius - dist;
                            rx += (dx / dist) * push;
                            rz += (dz / dist) * push;
                        }
                        else
                        {
                            float left = Mathf.Abs(rx - p.MinX);
                            float right = Mathf.Abs(p.MaxX - rx);
                            float bot = Mathf.Abs(rz - p.MinZ);
                            float top = Mathf.Abs(p.MaxZ - rz);
                            float minEdge = Mathf.Min(Mathf.Min(left, right), Mathf.Min(top, bot));
                            if (minEdge == left) rx = p.MinX - radius;
                            else if (minEdge == right) rx = p.MaxX + radius;
                            else if (minEdge == bot) rz = p.MinZ - radius;
                            else rz = p.MaxZ + radius;
                        }
                    }
                }
            }

            return new Vector3(rx, pos.y, rz);
        }

        public bool SweepElevatedWalls(Vector3 from, Vector3 to, float radius, float flightY, out Vector3 hitPoint)
        {
            float bestT = float.PositiveInfinity;
            float dx = to.x - from.x;
            float dz = to.z - from.z;

            for (int i = 0; i < _elevatedPlatforms.Count; i++)
            {
                var p = _elevatedPlatforms[i];
                if (flightY > p.TopY + 0.05f) continue;

                float minX = p.MinX - radius;
                float maxX = p.MaxX + radius;
                float minZ = p.MinZ - radius;
                float maxZ = p.MaxZ + radius;

                float tmin = 0f;
                float tmax = 1f;

                if (Mathf.Abs(dx) < 1e-8f)
                {
                    if (from.x < minX || from.x > maxX) continue;
                }
                else
                {
                    float inv = 1f / dx;
                    float t1 = (minX - from.x) * inv;
                    float t2 = (maxX - from.x) * inv;
                    if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                    tmin = Mathf.Max(tmin, t1);
                    tmax = Mathf.Min(tmax, t2);
                    if (tmin > tmax) continue;
                }

                if (Mathf.Abs(dz) < 1e-8f)
                {
                    if (from.z < minZ || from.z > maxZ) continue;
                }
                else
                {
                    float inv = 1f / dz;
                    float t1 = (minZ - from.z) * inv;
                    float t2 = (maxZ - from.z) * inv;
                    if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                    tmin = Mathf.Max(tmin, t1);
                    tmax = Mathf.Min(tmax, t2);
                    if (tmin > tmax) continue;
                }

                if (tmin >= 0f && tmin <= 1f && tmin < bestT)
                {
                    bestT = tmin;
                }
            }

            if (bestT <= 1f)
            {
                hitPoint = new Vector3(from.x + dx * bestT, flightY, from.z + dz * bestT);
                return true;
            }

            hitPoint = to;
            return false;
        }

        public Vector3 GetRandomSafeInteriorPoint()
        {
            var cfg = ConfigManager.Current.arena;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 candidate = new Vector3(
                    Random.Range(-cfg.arenaWidth * 0.28f, cfg.arenaWidth * 0.28f),
                    0f,
                    Random.Range(-cfg.arenaDepth * 0.26f, cfg.arenaDepth * 0.26f));
                if (Physics.OverlapSphere(candidate + Vector3.up * 0.8f, 1.0f, 1 << 0).Length == 0)
                {
                    candidate.y = SampleGroundElevation(candidate.x, candidate.z, 10f);
                    return candidate;
                }
            }
            return Vector3.zero;
        }

        public void UpdateSuddenDeathVisual(bool active, float radius)
        {
            if (_suddenDeathRing == null) return;
            _suddenDeathRing.gameObject.SetActive(active);
            if (active)
            {
                _suddenDeathRing.localScale = new Vector3(radius * 2f, 0.03f, radius * 2f);
            }
        }

        public static Vector3 ClampToSafeArenaPoint(Vector3 pos)
        {
            var cfg = ConfigManager.Current.arena;
            float halfW = cfg.arenaWidth * 0.5f - 1.1f;
            float halfD = cfg.arenaDepth * 0.5f - 1.1f;
            pos.x = Mathf.Clamp(pos.x, -halfW, halfW);
            pos.z = Mathf.Clamp(pos.z, -halfD, halfD);
            pos.y = 0f;

            Collider[] overlaps = Physics.OverlapSphere(pos + Vector3.up * 0.8f, 0.65f, 1 << 0);
            if (overlaps != null && overlaps.Length > 0)
            {
                Vector3 pushDir = pos - overlaps[0].transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.forward;
                pos = overlaps[0].transform.position + pushDir.normalized * 1.65f;
                pos.x = Mathf.Clamp(pos.x, -halfW, halfW);
                pos.z = Mathf.Clamp(pos.z, -halfD, halfD);
            }
            pos.y = Instance != null ? Instance.SampleGroundElevation(pos.x, pos.z, 10f) : 0f;
            return pos;
        }
    }
}
