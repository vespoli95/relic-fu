using System.Collections.Generic;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Arena
{
    /// <summary>
    /// Generates 4 distinct mystical medieval arenas (or cycles through them every round):
    /// 1. Sunstone Courtyard (sunlit royal tournament courtyard with interactive fountain, wind pads, alchemist barrels, and reactive foliage)
    /// 2. Sunken Moat Keep  3. Arcane Portal Sanctum  4. Bramble Ruin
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

        private readonly List<BannerSwayItem> _wavingBanners = new List<BannerSwayItem>();
        private readonly List<BrazierFlameItem> _brazierFlames = new List<BrazierFlameItem>();
        private readonly List<SunMoteItem> _driftingMotes = new List<SunMoteItem>();
        private static Mesh _coneMesh;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            float t = Time.time;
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
        }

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

            var cfg = ConfigManager.Current.arena;
            float w = cfg.arenaWidth;
            float d = cfg.arenaDepth;

            int theme = cfg.arenaPreset == 0
                ? ((Mathf.Max(1, roundNumber) - 1) % 4) + 1
                : Mathf.Clamp(cfg.arenaPreset, 1, 4);

            CurrentArenaThemeIndex = theme;
            CurrentArenaName = GetThemeName(theme);
            ApplyThemeAtmosphere(theme);

            if (theme == 1)
            {
                BuildSunstoneCourtyardTheme(w, d, cfg.pillarCount, cfg.destructibleCrateCount);
            }
            else
            {
                BuildClassicTheme(theme, w, d, cfg.pillarCount, cfg.destructibleCrateCount);
            }

            // Sudden Death Ring
            var sdRing = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, _arenaRoot.transform, "SuddenDeathRing",
                new Vector3(0f, 0.04f, 0f), new Vector3(w * 2f, 0.03f, w * 2f),
                VisualFactory.CreateTransparentMaterial(new Color(0.95f, 0.18f, 0.22f, 0.24f)));
            _suddenDeathRing = sdRing.transform;
            _suddenDeathRing.gameObject.SetActive(false);

            // 6 Symmetric Spawn Points
            float sx = w * 0.36f;
            float sz = d * 0.33f;
            _spawnPoints.Add(new Vector3(-sx, 0f, -sz));
            _spawnPoints.Add(new Vector3(sx, 0f, sz));
            _spawnPoints.Add(new Vector3(-sx, 0f, sz));
            _spawnPoints.Add(new Vector3(sx, 0f, -sz));
            _spawnPoints.Add(new Vector3(0f, 0f, -sz * 0.95f));
            _spawnPoints.Add(new Vector3(0f, 0f, sz * 0.95f));
        }

        private static void ApplyThemeAtmosphere(int theme)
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

            if (theme == 1)
            {
                if (cam != null) cam.backgroundColor = new Color(0.36f, 0.64f, 0.90f, 1f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.53f, 0.75f, 0.92f, 1f);
                RenderSettings.fogDensity = 0.0068f;
                RenderSettings.ambientLight = new Color(0.62f, 0.70f, 0.80f);
                if (dirLight != null)
                {
                    dirLight.color = new Color(1.0f, 0.95f, 0.83f);
                    dirLight.intensity = 1.35f;
                }
            }
            else
            {
                if (cam != null) cam.backgroundColor = new Color(0.08f, 0.09f, 0.13f, 1f);
                RenderSettings.fog = false;
                RenderSettings.ambientLight = new Color(0.28f, 0.30f, 0.38f);
                if (dirLight != null)
                {
                    dirLight.color = new Color(1.0f, 0.94f, 0.84f);
                    dirLight.intensity = 1.15f;
                }
            }
        }

        // =========================================================================
        // MAP 1: SUNSTONE COURTYARD — SUNLIT COLORFUL MEDIEVAL TOURNAMENT ARENA
        // =========================================================================
        private void BuildSunstoneCourtyardTheme(float w, float d, int pillarCount, int crateCount)
        {
            var groutMat = VisualFactory.CreateLitMaterial(new Color(0.58f, 0.50f, 0.38f), 0.06f, 0.22f);
            var tileWarmMat = VisualFactory.CreateLitMaterial(new Color(0.84f, 0.74f, 0.56f), 0.08f, 0.32f);
            var tileIvoryMat = VisualFactory.CreateLitMaterial(new Color(0.75f, 0.64f, 0.46f), 0.08f, 0.30f);
            var wallStoneMat = VisualFactory.CreateLitMaterial(new Color(0.80f, 0.73f, 0.60f), 0.10f, 0.30f);
            var terraceMat = VisualFactory.CreateLitMaterial(new Color(0.70f, 0.62f, 0.48f), 0.10f, 0.28f);
            var goldMat = VisualFactory.CreateLitMaterial(new Color(0.95f, 0.76f, 0.24f), 0.65f, 0.78f);
            var cobaltMat = VisualFactory.CreateLitMaterial(new Color(0.16f, 0.38f, 0.78f), 0.20f, 0.65f);
            var crimsonMat = VisualFactory.CreateLitMaterial(new Color(0.82f, 0.20f, 0.22f), 0.18f, 0.55f);
            var emeraldMat = VisualFactory.CreateLitMaterial(new Color(0.16f, 0.58f, 0.28f), 0.12f, 0.45f);
            var terracottaMat = VisualFactory.CreateLitMaterial(new Color(0.78f, 0.36f, 0.22f), 0.12f, 0.35f);

            // 1. Lush Emerald Meadow Apron & Stepped Castle Terrace outside walls
            var meadowMat = VisualFactory.CreateLitMaterial(new Color(0.24f, 0.58f, 0.25f), 0.04f, 0.20f);
            var meadowLightMat = VisualFactory.CreateLitMaterial(new Color(0.32f, 0.68f, 0.30f), 0.04f, 0.24f);
            VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, _arenaRoot.transform, "CastleMeadow",
                new Vector3(0f, -0.85f, 0f), new Vector3(w + 46f, 0.8f, d + 46f), meadowMat);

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
                VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Cube, _arenaRoot.transform, $"MeadowPatch_{i}",
                    new Vector3(gp.x, -0.44f, gp.y), new Vector3(gp.z, 0.03f, gp.w), meadowLightMat);
            }

            VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, _arenaRoot.transform, "CastleTerraceStep",
                new Vector3(0f, -0.40f, 0f), new Vector3(w + 6.4f, 0.42f, d + 6.4f), terraceMat);

            // 2. Outer Trees & Flower Beds
            BuildOuterGardenAndTrees(w, d, crimsonMat, cobaltMat, goldMat, terracottaMat);

            // 3. Sunlit Golden-Limestone Courtyard Floor & Checkerboard Flagstones
            var floor = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, _arenaRoot.transform, "CourtyardFloor",
                new Vector3(0f, -0.5f, 0f), new Vector3(w + 1f, 1f, d + 1f), groutMat, keepCollider: true);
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
                    var mat = (ix + iz) % 2 == 0 ? tileWarmMat : tileIvoryMat;
                    VisualFactory.CreatePrimitiveVisual(
                        PrimitiveType.Cube, _arenaRoot.transform, "StoneTile",
                        new Vector3(px, 0.005f, pz), new Vector3(tileW * 0.94f, 0.02f, tileZ * 0.94f), mat);
                }
            }

            // 4. Royal Cobalt-Blue & Gold Mosaic Runner Border
            float insetX = w * 0.5f - 1.15f;
            float insetZ = d * 0.5f - 1.15f;
            float stripThick = 0.28f;
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_0", new Vector3(0f, 0.017f, insetZ), new Vector3(w - 2.0f, 0.015f, stripThick), cobaltMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_1", new Vector3(0f, 0.017f, -insetZ), new Vector3(w - 2.0f, 0.015f, stripThick), cobaltMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_2", new Vector3(insetX, 0.017f, 0f), new Vector3(stripThick, 0.015f, d - 2.0f), cobaltMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_3", new Vector3(-insetX, 0.017f, 0f), new Vector3(stripThick, 0.015f, d - 2.0f), cobaltMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_4", new Vector3(0f, 0.019f, insetZ - 0.34f), new Vector3(w - 2.6f, 0.015f, 0.14f), goldMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_5", new Vector3(0f, 0.019f, -insetZ + 0.34f), new Vector3(w - 2.6f, 0.015f, 0.14f), goldMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_6", new Vector3(insetX - 0.34f, 0.019f, 0f), new Vector3(0.14f, 0.015f, d - 2.6f), goldMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "MosaicRunner_7", new Vector3(-insetX + 0.34f, 0.019f, 0f), new Vector3(0.14f, 0.015f, d - 2.6f), goldMat);

            // 5. Central Sunburst Compass Mosaic
            for (int r = 0; r < 8; r++)
            {
                float angleDeg = r * 45f;
                float rad = angleDeg * Mathf.Deg2Rad;
                const float rayDist = 3.05f;
                var ray = VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Cube, _arenaRoot.transform, $"SunRay_{r}",
                    new Vector3(Mathf.Sin(rad) * rayDist, 0.016f, Mathf.Cos(rad) * rayDist),
                    new Vector3(r % 2 == 0 ? 0.34f : 0.22f, 0.015f, r % 2 == 0 ? 2.1f : 1.5f),
                    r % 2 == 0 ? goldMat : crimsonMat);
                ray.transform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
            }

            // 6. Crenellated Battlements & Waving Heraldic Banners
            BuildSunstoneBattlements(w, d, wallStoneMat, terracottaMat, goldMat, crimsonMat, cobaltMat, emeraldMat);

            // 7. 4 Corner Watchtowers & Animated Braziers
            BuildCornerWatchtowers(w, d, wallStoneMat, goldMat, crimsonMat, cobaltMat);

            // 8. North Gatehouse Arch
            BuildNorthGatehouse(d, wallStoneMat, terracottaMat, goldMat, crimsonMat, cobaltMat);

            // 9. Ornate Sculpted Pillars
            BuildSunstonePillars(w, d, pillarCount, wallStoneMat, cobaltMat, goldMat, emeraldMat);

            // 10. Interactive Environmental Mechanics (Map 1)
            SunstoneFountain.Create(_arenaRoot.transform, Vector3.zero);

            Vector2[] padSpots =
            {
                new Vector2(-w * 0.17f, -d * 0.34f),
                new Vector2(w * 0.17f, -d * 0.34f),
                new Vector2(-w * 0.17f, d * 0.34f),
                new Vector2(w * 0.17f, d * 0.34f)
            };
            for (int i = 0; i < padSpots.Length; i++)
            {
                SunstoneLaunchPad.Create(_arenaRoot.transform, new Vector3(padSpots[i].x, 0f, padSpots[i].y), $"WindPad_{i}");
            }

            Vector2[] barrelSpots =
            {
                new Vector2(-w * 0.18f, -d * 0.16f),
                new Vector2(w * 0.18f, -d * 0.16f),
                new Vector2(-w * 0.18f, d * 0.16f),
                new Vector2(w * 0.18f, d * 0.16f)
            };
            for (int i = 0; i < barrelSpots.Length; i++)
            {
                AlchemistBarrel.Create(_arenaRoot.transform, new Vector3(barrelSpots[i].x, 0f, barrelSpots[i].y), $"AlchemistBarrel_{i}");
            }

            (Vector2 pos, Color col)[] foliageSpecs =
            {
                (new Vector2(-w * 0.44f, -d * 0.41f), new Color(0.95f, 0.24f, 0.32f)),
                (new Vector2(w * 0.44f, -d * 0.41f), new Color(1.00f, 0.78f, 0.16f)),
                (new Vector2(-w * 0.44f, d * 0.41f), new Color(0.72f, 0.42f, 0.96f)),
                (new Vector2(w * 0.44f, d * 0.41f), new Color(0.32f, 0.76f, 1.00f)),
                (new Vector2(-w * 0.31f, -d * 0.44f), new Color(1.00f, 0.65f, 0.18f)),
                (new Vector2(w * 0.31f, -d * 0.44f), new Color(0.96f, 0.32f, 0.56f)),
                (new Vector2(-w * 0.31f, d * 0.44f), new Color(0.96f, 0.32f, 0.56f)),
                (new Vector2(w * 0.31f, d * 0.44f), new Color(1.00f, 0.78f, 0.16f)),
                (new Vector2(-w * 0.45f, -d * 0.14f), new Color(0.95f, 0.24f, 0.32f)),
                (new Vector2(-w * 0.45f, d * 0.14f), new Color(0.72f, 0.42f, 0.96f)),
                (new Vector2(w * 0.45f, -d * 0.14f), new Color(0.32f, 0.76f, 1.00f)),
                (new Vector2(w * 0.45f, d * 0.14f), new Color(1.00f, 0.78f, 0.16f))
            };
            for (int i = 0; i < foliageSpecs.Length; i++)
            {
                InteractiveFoliage.Create(
                    _arenaRoot.transform,
                    new Vector3(foliageSpecs[i].pos.x, 0f, foliageSpecs[i].pos.y),
                    foliageSpecs[i].col,
                    $"CourtyardFoliage_{i}");
            }

            // 11. Destructible Crates
            BuildDestructibleCrates(w, d, crateCount, 1);

            // 12. 22 Drifting Golden Sun-Motes / Blossom Petals
            var moteSunMat = VisualFactory.CreateLitMaterial(new Color(1.0f, 0.90f, 0.40f), 0.1f, 0.8f, new Color(1.4f, 1.15f, 0.4f));
            var motePetalMat = VisualFactory.CreateLitMaterial(new Color(1.0f, 0.68f, 0.80f), 0.05f, 0.6f, new Color(0.9f, 0.5f, 0.65f));
            for (int i = 0; i < 22; i++)
            {
                float rx = ((i * 73) % 100) / 100f - 0.5f;
                float rz = ((i * 41 + 17) % 100) / 100f - 0.5f;
                Vector3 basePos = new Vector3(rx * (w * 0.88f), 1.1f + (i % 5) * 0.45f, rz * (d * 0.88f));
                var mote = VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Sphere, _arenaRoot.transform, $"SunMote_{i}",
                    basePos, new Vector3(0.11f, 0.08f, 0.11f), i % 3 == 0 ? motePetalMat : moteSunMat);
                _driftingMotes.Add(new SunMoteItem
                {
                    Mesh = mote.transform,
                    BasePos = basePos,
                    Phase = i * 0.75f,
                    Speed = 0.75f + (i % 4) * 0.22f
                });
            }
        }

        private void BuildOuterGardenAndTrees(float w, float d, Material crimsonMat, Material cobaltMat, Material goldMat, Material terracottaMat)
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
                var treeGo = new GameObject($"OuterTree_{i}");
                treeGo.transform.SetParent(_arenaRoot.transform, false);
                treeGo.transform.position = new Vector3(treePositions[i].x, -0.45f, treePositions[i].y);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, treeGo.transform, "Trunk", new Vector3(0f, 1.1f, 0f), new Vector3(0.48f, 1.1f, 0.48f), trunkMat);

                if (i % 2 == 0)
                {
                    CreateConePrimitive(treeGo.transform, "CypressLower", new Vector3(0f, 2.7f, 0f), new Vector3(2.1f, 3.2f, 2.1f), cypressMat);
                    CreateConePrimitive(treeGo.transform, "CypressTop", new Vector3(0f, 4.1f, 0f), new Vector3(1.45f, 2.4f, 1.45f), canopyEmeraldMat);
                }
                else
                {
                    var crownMat = i % 6 == 1 ? canopyPinkMat : (i % 6 == 3 ? canopyGoldMat : canopyEmeraldMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, treeGo.transform, "CrownMain", new Vector3(0f, 2.7f, 0f), new Vector3(2.5f, 2.1f, 2.5f), crownMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, treeGo.transform, "CrownSubA", new Vector3(0.75f, 2.45f, 0.55f), new Vector3(1.65f, 1.45f, 1.65f), crownMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, treeGo.transform, "CrownSubB", new Vector3(-0.7f, 2.5f, -0.45f), new Vector3(1.6f, 1.4f, 1.6f), crownMat);
                }
            }

            Material[] flowerMats = { crimsonMat, goldMat, cobaltMat, terracottaMat };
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

        private void BuildSunstoneBattlements(
            float w, float d,
            Material wallMat, Material terracottaMat, Material goldMat,
            Material crimsonMat, Material cobaltMat, Material emeraldMat)
        {
            const float wallH = 1.9f;
            const float wallThick = 1.15f;

            CreateWall("Wall_North", new Vector3(0f, wallH * 0.5f, d * 0.5f + wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), wallMat);
            CreateWall("Wall_South", new Vector3(0f, wallH * 0.5f, -d * 0.5f - wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), wallMat);
            CreateWall("Wall_East", new Vector3(w * 0.5f + wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), wallMat);
            CreateWall("Wall_West", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), wallMat);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_0", new Vector3(0f, wallH + 0.08f, d * 0.5f + wallThick * 0.5f), new Vector3(w + wallThick * 2f + 0.2f, 0.18f, wallThick + 0.22f), terracottaMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_1", new Vector3(0f, wallH + 0.08f, -d * 0.5f - wallThick * 0.5f), new Vector3(w + wallThick * 2f + 0.2f, 0.18f, wallThick + 0.22f), terracottaMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_2", new Vector3(w * 0.5f + wallThick * 0.5f, wallH + 0.08f, 0f), new Vector3(wallThick + 0.22f, 0.18f, d + 0.2f), terracottaMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, "WallCornice_3", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH + 0.08f, 0f), new Vector3(wallThick + 0.22f, 0.18f, d + 0.2f), terracottaMat);

            const float merlonSpacing = 2.6f;
            int countX = Mathf.FloorToInt((w - 2f) / merlonSpacing);
            for (int i = 0; i <= countX; i++)
            {
                float mx = -w * 0.5f + 1.4f + i * ((w - 2.8f) / Mathf.Max(1, countX));
                if (Mathf.Abs(mx) > 2.6f)
                {
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"MerlonN_{i}", new Vector3(mx, wallH + 0.42f, d * 0.5f + wallThick * 0.5f), new Vector3(1.05f, 0.54f, 0.72f), wallMat);
                }
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"MerlonS_{i}", new Vector3(mx, wallH + 0.42f, -d * 0.5f - wallThick * 0.5f), new Vector3(1.05f, 0.54f, 0.72f), wallMat);
            }

            int countZ = Mathf.FloorToInt((d - 2f) / merlonSpacing);
            for (int i = 0; i <= countZ; i++)
            {
                float mz = -d * 0.5f + 1.4f + i * ((d - 2.8f) / Mathf.Max(1, countZ));
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"MerlonE_{i}", new Vector3(w * 0.5f + wallThick * 0.5f, wallH + 0.42f, mz), new Vector3(0.72f, 0.54f, 1.05f), wallMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, $"MerlonW_{i}", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH + 0.42f, mz), new Vector3(0.72f, 0.54f, 1.05f), wallMat);
            }

            Material[] bannerMats = { crimsonMat, cobaltMat, emeraldMat, goldMat };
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
                var holder = new GameObject($"HeraldicBanner_{i}");
                holder.transform.SetParent(_arenaRoot.transform, false);
                holder.transform.position = new Vector3(spec.bx, 1.68f, spec.bz);
                holder.transform.localRotation = Quaternion.Euler(0f, spec.yaw, 0f);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, holder.transform, "BannerBar", Vector3.zero, new Vector3(0.95f, 0.08f, 0.08f), goldMat);

                var pivot = new GameObject("BannerPivot");
                pivot.transform.SetParent(holder.transform, false);
                pivot.transform.localPosition = new Vector3(0f, 0f, 0.06f);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pivot.transform, "BannerCloth", new Vector3(0f, -0.58f, 0f), new Vector3(0.72f, 1.08f, 0.04f), bannerMats[spec.matIdx]);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pivot.transform, "BannerStripe", new Vector3(0f, -0.58f, 0.015f), new Vector3(0.18f, 0.88f, 0.03f), goldMat);

                _wavingBanners.Add(new BannerSwayItem { Pivot = pivot.transform, Phase = i * 0.85f });
            }
        }

        private void BuildCornerWatchtowers(float w, float d, Material wallMat, Material goldMat, Material crimsonMat, Material cobaltMat)
        {
            var slitMat = VisualFactory.CreateLitMaterial(new Color(0.14f, 0.14f, 0.18f), 0.1f, 0.2f);
            var flameOuterMat = VisualFactory.CreateLitMaterial(new Color(1f, 0.55f, 0.12f), 0.1f, 0.8f, new Color(1f, 0.48f, 0.1f) * 2.0f);
            var flameCoreMat = VisualFactory.CreateLitMaterial(new Color(1f, 0.92f, 0.35f), 0.1f, 0.9f, new Color(1f, 0.85f, 0.3f) * 2.2f);

            (float tx, float tz, bool isCrimson)[] towerOffsets =
            {
                (-w * 0.5f - 0.85f, -d * 0.5f - 0.85f, true),
                (w * 0.5f + 0.85f, -d * 0.5f - 0.85f, false),
                (-w * 0.5f - 0.85f, d * 0.5f + 0.85f, false),
                (w * 0.5f + 0.85f, d * 0.5f + 0.85f, true)
            };

            for (int i = 0; i < towerOffsets.Length; i++)
            {
                var tSpec = towerOffsets[i];
                var tower = new GameObject($"CornerWatchtower_{i}");
                tower.transform.SetParent(_arenaRoot.transform, false);
                tower.transform.position = new Vector3(tSpec.tx, 0f, tSpec.tz);

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tower.transform, "TowerBody", new Vector3(0f, 2.2f, 0f), new Vector3(2.7f, 2.2f, 2.7f), wallMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, tower.transform, "TowerCollar", new Vector3(0f, 4.35f, 0f), new Vector3(2.95f, 0.22f, 2.95f), goldMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, tower.transform, "ArrowSlit", new Vector3(0f, 2.8f, 0f), new Vector3(0.35f, 0.9f, 2.78f), slitMat);
                CreateConePrimitive(tower.transform, "PavilionRoof", new Vector3(0f, 5.85f, 0f), new Vector3(3.35f, 2.7f, 3.35f), tSpec.isCrimson ? crimsonMat : cobaltMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, tower.transform, "RoofFinial", new Vector3(0f, 7.35f, 0f), Vector3.one * 0.42f, goldMat);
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
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, $"BrazierBase_{i}", new Vector3(p.x, 1.3f, p.y), new Vector3(1.1f, 1.3f, 1.1f), goldMat);
                var flame = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, _arenaRoot.transform, $"BrazierFlame_{i}", new Vector3(p.x, 2.75f, p.y), new Vector3(0.72f, 0.85f, 0.72f), flameOuterMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, flame.transform, "FlameInnerCore", new Vector3(0f, 0.1f, 0f), new Vector3(0.58f, 0.70f, 0.58f), flameCoreMat);
                _brazierFlames.Add(new BrazierFlameItem { Mesh = flame.transform, BaseY = 2.75f, Phase = i * 1.4f });
            }
        }

        private void BuildNorthGatehouse(float d, Material wallMat, Material terracottaMat, Material goldMat, Material crimsonMat, Material cobaltMat)
        {
            var gate = new GameObject("NorthGatehouse");
            gate.transform.SetParent(_arenaRoot.transform, false);
            gate.transform.position = new Vector3(0f, 0f, d * 0.5f + 1.35f);

            var archVoidMat = VisualFactory.CreateLitMaterial(new Color(0.16f, 0.14f, 0.16f), 0.1f, 0.2f);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GatePillarL", new Vector3(-2.1f, 2.3f, 0f), new Vector3(1.35f, 4.6f, 1.6f), wallMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GatePillarR", new Vector3(2.1f, 2.3f, 0f), new Vector3(1.35f, 4.6f, 1.6f), wallMat);
            CreateConePrimitive(gate.transform, "GateCapL", new Vector3(-2.1f, 5.3f, 0f), new Vector3(1.8f, 1.5f, 1.8f), cobaltMat);
            CreateConePrimitive(gate.transform, "GateCapR", new Vector3(2.1f, 5.3f, 0f), new Vector3(1.8f, 1.5f, 1.8f), cobaltMat);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GateLintel", new Vector3(0f, 3.8f, 0f), new Vector3(4.2f, 1.25f, 1.45f), wallMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GateTrim", new Vector3(0f, 4.5f, 0f), new Vector3(4.4f, 0.22f, 1.6f), terracottaMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "GateRecess", new Vector3(0f, 1.6f, -0.15f), new Vector3(2.85f, 3.2f, 0.7f), archVoidMat);

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "RoyalCrestOuter", new Vector3(0f, 3.85f, -0.78f), new Vector3(1.05f, 1.15f, 0.15f), goldMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, gate.transform, "RoyalCrestInner", new Vector3(0f, 3.85f, -0.84f), new Vector3(0.78f, 0.88f, 0.14f), crimsonMat);
        }

        private void BuildSunstonePillars(float w, float d, int count, Material wallMat, Material cobaltMat, Material goldMat, Material emeraldMat)
        {
            if (count <= 0) return;

            Vector3[] candidates =
            {
                new Vector3(-w * 0.22f, 0f, 0f),
                new Vector3(w * 0.22f, 0f, 0f),
                new Vector3(0f, 0f, d * 0.22f),
                new Vector3(0f, 0f, -d * 0.22f),
                new Vector3(-w * 0.30f, 0f, d * 0.20f),
                new Vector3(w * 0.30f, 0f, -d * 0.20f),
                new Vector3(-w * 0.30f, 0f, -d * 0.20f),
                new Vector3(w * 0.30f, 0f, d * 0.20f),
                new Vector3(-w * 0.13f, 0f, d * 0.30f),
                new Vector3(w * 0.13f, 0f, -d * 0.30f),
                new Vector3(-w * 0.13f, 0f, -d * 0.30f),
                new Vector3(w * 0.13f, 0f, d * 0.30f)
            };

            int toPlace = Mathf.Min(count, candidates.Length);
            for (int i = 0; i < toPlace; i++)
            {
                Vector3 pos = candidates[i];
                var pillar = VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Cube, _arenaRoot.transform, $"RunePillar_{i}",
                    new Vector3(pos.x, 1.15f, pos.z), new Vector3(1.55f, 2.3f, 1.55f), wallMat, keepCollider: true);
                pillar.layer = 0;

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarPlinth", new Vector3(0f, -0.45f, 0f), new Vector3(1.14f, 0.12f, 1.14f), goldMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarCap", new Vector3(0f, 0.50f, 0f), new Vector3(1.14f, 0.13f, 1.14f), goldMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarCobaltBand", new Vector3(0f, 0.20f, 0f), new Vector3(1.06f, 0.14f, 1.06f), cobaltMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, pillar.transform, "PillarIvy", new Vector3(0.44f, -0.22f, 0.44f), new Vector3(0.36f, 0.24f, 0.36f), emeraldMat);
            }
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
            Vector3 apex = new Vector3(0f, 0.5f, 0f);
            Vector3 baseCenter = new Vector3(0f, -0.5f, 0f);
            verts[0] = apex;
            verts[1] = baseCenter;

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
                // Side triangle
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = 2 + next;
                tris[i * 3 + 2] = 2 + i;
                // Bottom cap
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

        // =========================================================================
        // CLASSIC THEMES 2-4 (UNCHANGED)
        // =========================================================================
        private void BuildClassicTheme(int theme, float w, float d, int pillarCount, int crateCount)
        {
            Color floorDarkCol, floorLightCol, wallCol, runeCol;
            switch (theme)
            {
                case 2: // Sunken Moat Keep
                    floorDarkCol = new Color(0.18f, 0.22f, 0.26f);
                    floorLightCol = new Color(0.25f, 0.30f, 0.35f);
                    wallCol = new Color(0.30f, 0.34f, 0.38f);
                    runeCol = new Color(0.22f, 0.80f, 0.95f);
                    break;
                case 3: // Arcane Portal Sanctum
                    floorDarkCol = new Color(0.16f, 0.14f, 0.24f);
                    floorLightCol = new Color(0.23f, 0.20f, 0.33f);
                    wallCol = new Color(0.28f, 0.24f, 0.38f);
                    runeCol = new Color(0.75f, 0.38f, 1.0f);
                    break;
                default: // 4: Bramble Ruin
                    floorDarkCol = new Color(0.16f, 0.23f, 0.18f);
                    floorLightCol = new Color(0.22f, 0.31f, 0.23f);
                    wallCol = new Color(0.30f, 0.33f, 0.28f);
                    runeCol = new Color(0.38f, 0.95f, 0.42f);
                    break;
            }

            var stoneDark = VisualFactory.CreateLitMaterial(floorDarkCol, 0.1f, 0.25f);
            var stoneLight = VisualFactory.CreateLitMaterial(floorLightCol, 0.1f, 0.3f);
            var wallMat = VisualFactory.CreateLitMaterial(wallCol, 0.15f, 0.3f);
            var trimMat = VisualFactory.CreateLitMaterial(new Color(0.56f, 0.46f, 0.28f), 0.5f, 0.6f);
            var runeMat = VisualFactory.CreateLitMaterial(runeCol, 0.2f, 0.8f, runeCol * 1.05f);
            var flameMat = VisualFactory.CreateLitMaterial(new Color(1f, 0.55f, 0.12f), 0.1f, 0.8f, new Color(1f, 0.48f, 0.1f) * 2.0f);

            var floor = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, _arenaRoot.transform, "CourtyardFloor",
                new Vector3(0f, -0.5f, 0f), new Vector3(w + 1f, 1f, d + 1f), stoneDark, keepCollider: true);
            floor.layer = 1;

            int tilesX = Mathf.Max(4, Mathf.RoundToInt(w / 2.2f));
            int tilesZ = Mathf.Max(4, Mathf.RoundToInt(d / 2.2f));
            float tileW = w / tilesX;
            float tileZ = d / tilesZ;
            for (int ix = 0; ix < tilesX; ix++)
            {
                for (int iz = 0; iz < tilesZ; iz++)
                {
                    if ((ix + iz) % 2 != 0) continue;
                    float px = -w * 0.5f + (ix + 0.5f) * tileW;
                    float pz = -d * 0.5f + (iz + 0.5f) * tileZ;
                    VisualFactory.CreatePrimitiveVisual(
                        PrimitiveType.Cube, _arenaRoot.transform, "StoneTile",
                        new Vector3(px, 0.005f, pz), new Vector3(tileW * 0.94f, 0.02f, tileZ * 0.94f), stoneLight);
                }
            }

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "CenterRuneOuter", new Vector3(0f, 0.015f, 0f), new Vector3(4.2f, 0.02f, 4.2f), runeMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "CenterRuneInner", new Vector3(0f, 0.022f, 0f), new Vector3(3.6f, 0.02f, 3.6f), stoneDark);

            float wallH = 1.85f;
            float wallThick = 1.1f;
            CreateWall("Wall_North", new Vector3(0f, wallH * 0.5f, d * 0.5f + wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), wallMat);
            CreateWall("Wall_South", new Vector3(0f, wallH * 0.5f, -d * 0.5f - wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), wallMat);
            CreateWall("Wall_East", new Vector3(w * 0.5f + wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), wallMat);
            CreateWall("Wall_West", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), wallMat);

            Vector3[] corners =
            {
                new Vector3(-w * 0.5f, 0f, -d * 0.5f),
                new Vector3(w * 0.5f, 0f, -d * 0.5f),
                new Vector3(-w * 0.5f, 0f, d * 0.5f),
                new Vector3(w * 0.5f, 0f, d * 0.5f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                var p = corners[i];
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, $"BrazierBase_{i}", new Vector3(p.x, 1.3f, p.z), new Vector3(1.1f, 1.3f, 1.1f), trimMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, _arenaRoot.transform, $"BrazierFlame_{i}", new Vector3(p.x, 2.75f, p.z), Vector3.one * 0.72f, flameMat);
            }

            int effectivePillars = theme == 4 ? Mathf.Min(12, pillarCount + 2) : (theme == 2 ? Mathf.Max(2, pillarCount - 2) : pillarCount);
            BuildPillars(w, d, effectivePillars, wallMat, runeMat, trimMat);

            if (theme == 2)
            {
                MoatWaterHazard.Create(_arenaRoot.transform, new Vector3(-w * 0.16f, 0f, d * 0.27f), 2.3f, d * 0.34f, "Moat_NW");
                MoatWaterHazard.Create(_arenaRoot.transform, new Vector3(w * 0.16f, 0f, -d * 0.27f), 2.3f, d * 0.34f, "Moat_SE");
            }
            else if (theme == 3)
            {
                RunicPortal.CreatePair(_arenaRoot.transform, new Vector3(-w * 0.34f, 0f, 0f), new Vector3(w * 0.34f, 0f, 0f), new Color(0.25f, 0.82f, 1f), "CyanPortals");
                RunicPortal.CreatePair(_arenaRoot.transform, new Vector3(0f, 0f, -d * 0.34f), new Vector3(0f, 0f, d * 0.34f), new Color(0.85f, 0.35f, 1f), "VioletPortals");
            }

            BuildDestructibleCrates(w, d, crateCount, theme);
        }

        public static string GetThemeName(int themeIndex)
        {
            switch (themeIndex)
            {
                case 2: return "Sunken Moat Keep";
                case 3: return "Arcane Portal Sanctum";
                case 4: return "Bramble Ruin";
                default: return "Sunstone Courtyard";
            }
        }

        private void CreateWall(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var wall = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _arenaRoot.transform, name, pos, scale, mat, keepCollider: true);
            wall.layer = 0;
        }

        private void BuildPillars(float w, float d, int count, Material wallMat, Material runeMat, Material trimMat)
        {
            if (count <= 0) return;

            Vector3[] candidates =
            {
                new Vector3(-w * 0.22f, 0f, 0f),
                new Vector3(w * 0.22f, 0f, 0f),
                new Vector3(0f, 0f, d * 0.22f),
                new Vector3(0f, 0f, -d * 0.22f),
                new Vector3(-w * 0.30f, 0f, d * 0.20f),
                new Vector3(w * 0.30f, 0f, -d * 0.20f),
                new Vector3(-w * 0.30f, 0f, -d * 0.20f),
                new Vector3(w * 0.30f, 0f, d * 0.20f),
                new Vector3(-w * 0.13f, 0f, d * 0.30f),
                new Vector3(w * 0.13f, 0f, -d * 0.30f),
                new Vector3(-w * 0.13f, 0f, -d * 0.30f),
                new Vector3(w * 0.13f, 0f, d * 0.30f)
            };

            int toPlace = Mathf.Min(count, candidates.Length);
            for (int i = 0; i < toPlace; i++)
            {
                Vector3 pos = candidates[i];
                var pillar = VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Cube, _arenaRoot.transform, $"RunePillar_{i}",
                    new Vector3(pos.x, 1.15f, pos.z), new Vector3(1.55f, 2.3f, 1.55f), wallMat, keepCollider: true);
                pillar.layer = 0;

                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarCap", new Vector3(0f, 0.52f, 0f), new Vector3(1.12f, 0.12f, 1.12f), trimMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, pillar.transform, "PillarRuneBand", new Vector3(0f, 0.18f, 0f), new Vector3(1.04f, 0.10f, 1.04f), runeMat);
            }
        }

        private void BuildDestructibleCrates(float w, float d, int count, int theme)
        {
            if (count <= 0) return;

            Vector3[] crateSpots =
            {
                new Vector3(-w * 0.10f, 0f, d * 0.10f),
                new Vector3(w * 0.10f, 0f, -d * 0.10f),
                new Vector3(-w * 0.10f, 0f, -d * 0.10f),
                new Vector3(w * 0.10f, 0f, d * 0.10f),
                new Vector3(-w * 0.36f, 0f, d * 0.12f),
                new Vector3(w * 0.36f, 0f, -d * 0.12f),
                new Vector3(-w * 0.36f, 0f, -d * 0.12f),
                new Vector3(w * 0.36f, 0f, d * 0.12f),
                new Vector3(-w * 0.24f, 0f, d * 0.34f),
                new Vector3(w * 0.24f, 0f, -d * 0.34f),
                new Vector3(-w * 0.24f, 0f, -d * 0.34f),
                new Vector3(w * 0.24f, 0f, d * 0.34f)
            };

            int toPlace = Mathf.Min(count, crateSpots.Length);
            for (int i = 0; i < toPlace; i++)
            {
                Vector3 pos = crateSpots[i];
                if (theme == 3 && (Mathf.Abs(pos.x) < 2f || Mathf.Abs(pos.z) < 2f)) continue;
                DestructibleCrate.Create(_arenaRoot.transform, pos, $"Crate_{i}");
            }
        }

        public Vector3 GetSpawnPoint(int slotIndex)
        {
            if (_spawnPoints.Count == 0) return Vector3.zero;
            return _spawnPoints[slotIndex % _spawnPoints.Count];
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
                    return candidate;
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
                Vector3 pushDir = (pos - overlaps[0].transform.position);
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.forward;
                pos = overlaps[0].transform.position + pushDir.normalized * 1.65f;
                pos.x = Mathf.Clamp(pos.x, -halfW, halfW);
                pos.z = Mathf.Clamp(pos.z, -halfD, halfD);
                pos.y = 0f;
            }
            return pos;
        }
    }
}
