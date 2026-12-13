using System.Collections.Generic;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Arena
{
    /// <summary>
    /// Generates 4 distinct mystical medieval arenas (or cycles through them every round):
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

        private void Awake()
        {
            Instance = this;
        }

        public void BuildArena(int roundNumber = 1)
        {
            if (_arenaRoot != null) Destroy(_arenaRoot);
            RelicShrine.ClearAll();

            _arenaRoot = new GameObject("MysticalArena");
            _arenaRoot.transform.SetParent(transform, false);
            _spawnPoints.Clear();

            var cfg = ConfigManager.Current.arena;
            float w = cfg.arenaWidth;
            float d = cfg.arenaDepth;

            int theme = cfg.arenaPreset == 0
                ? ((Mathf.Max(1, roundNumber) - 1) % 4) + 1
                : Mathf.Clamp(cfg.arenaPreset, 1, 4);

            CurrentArenaThemeIndex = theme;
            CurrentArenaName = GetThemeName(theme);

            // Theme-specific color palettes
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
                case 4: // Bramble Ruin
                    floorDarkCol = new Color(0.16f, 0.23f, 0.18f);
                    floorLightCol = new Color(0.22f, 0.31f, 0.23f);
                    wallCol = new Color(0.30f, 0.33f, 0.28f);
                    runeCol = new Color(0.38f, 0.95f, 0.42f);
                    break;
                default: // 1: Sunstone Courtyard
                    floorDarkCol = new Color(0.22f, 0.21f, 0.24f);
                    floorLightCol = new Color(0.30f, 0.28f, 0.32f);
                    wallCol = new Color(0.35f, 0.33f, 0.36f);
                    runeCol = new Color(1.0f, 0.78f, 0.25f);
                    break;
            }

            var stoneDark = VisualFactory.CreateLitMaterial(floorDarkCol, 0.1f, 0.25f);
            var stoneLight = VisualFactory.CreateLitMaterial(floorLightCol, 0.1f, 0.3f);
            var wallMat = VisualFactory.CreateLitMaterial(wallCol, 0.15f, 0.3f);
            var trimMat = VisualFactory.CreateLitMaterial(new Color(0.56f, 0.46f, 0.28f), 0.5f, 0.6f);
            var runeMat = VisualFactory.CreateLitMaterial(runeCol, 0.2f, 0.8f, runeCol * 1.05f);
            var flameMat = VisualFactory.CreateLitMaterial(new Color(1f, 0.55f, 0.12f), 0.1f, 0.8f, new Color(1f, 0.48f, 0.1f) * 2.0f);

            // Floor Collider (layer 1 so boomerang raycasts ignore floor)
            var floor = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, _arenaRoot.transform, "CourtyardFloor",
                new Vector3(0f, -0.5f, 0f), new Vector3(w + 1f, 1f, d + 1f), stoneDark, keepCollider: true);
            floor.layer = 1;

            // Checkerboard stone flagstones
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

            // Center Arcane Rune Circle
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "CenterRuneOuter", new Vector3(0f, 0.015f, 0f), new Vector3(4.2f, 0.02f, 4.2f), runeMat);
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _arenaRoot.transform, "CenterRuneInner", new Vector3(0f, 0.022f, 0f), new Vector3(3.6f, 0.02f, 3.6f), stoneDark);

            // Castle Perimeter Walls (layer 0 -> boomerangs bounce off them!)
            float wallH = 1.85f;
            float wallThick = 1.1f;
            CreateWall("Wall_North", new Vector3(0f, wallH * 0.5f, d * 0.5f + wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), wallMat);
            CreateWall("Wall_South", new Vector3(0f, wallH * 0.5f, -d * 0.5f - wallThick * 0.5f), new Vector3(w + wallThick * 2f, wallH, wallThick), wallMat);
            CreateWall("Wall_East", new Vector3(w * 0.5f + wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), wallMat);
            CreateWall("Wall_West", new Vector3(-w * 0.5f - wallThick * 0.5f, wallH * 0.5f, 0f), new Vector3(wallThick, wallH, d), wallMat);

            // Corner Medieval Braziers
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

            // Build Theme Features (Moats / Portals / Extra Pillars)
            int effectivePillars = theme == 4 ? Mathf.Min(12, cfg.pillarCount + 2) : (theme == 2 ? Mathf.Max(2, cfg.pillarCount - 2) : cfg.pillarCount);
            BuildPillars(w, d, effectivePillars, wallMat, runeMat, trimMat);

            if (theme == 2) // Sunken Moat Keep: dashable water trenches with central stone bridge
            {
                MoatWaterHazard.Create(_arenaRoot.transform, new Vector3(-w * 0.16f, 0f, d * 0.27f), 2.3f, d * 0.34f, "Moat_NW");
                MoatWaterHazard.Create(_arenaRoot.transform, new Vector3(w * 0.16f, 0f, -d * 0.27f), 2.3f, d * 0.34f, "Moat_SE");
            }
            else if (theme == 3) // Arcane Portal Sanctum: 2 diagonal portal pairs for boomerangs & players!
            {
                RunicPortal.CreatePair(_arenaRoot.transform, new Vector3(-w * 0.34f, 0f, 0f), new Vector3(w * 0.34f, 0f, 0f), new Color(0.25f, 0.82f, 1f), "CyanPortals");
                RunicPortal.CreatePair(_arenaRoot.transform, new Vector3(0f, 0f, -d * 0.34f), new Vector3(0f, 0f, d * 0.34f), new Color(0.85f, 0.35f, 1f), "VioletPortals");
            }

            // Destructible Crates
            BuildDestructibleCrates(w, d, cfg.destructibleCrateCount, theme);

            // Sudden Death Ring
            var sdRing = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, _arenaRoot.transform, "SuddenDeathRing",
                new Vector3(0f, 0.04f, 0f), new Vector3(w * 2f, 0.03f, w * 2f),
                VisualFactory.CreateTransparentMaterial(new Color(0.95f, 0.18f, 0.22f, 0.24f)));
            _suddenDeathRing = sdRing.transform;
            _suddenDeathRing.gameObject.SetActive(false);

            // 6 Symmetric Spawn Points (supports 2 to 6 players!)
            float sx = w * 0.36f;
            float sz = d * 0.33f;
            _spawnPoints.Add(new Vector3(-sx, 0f, -sz));
            _spawnPoints.Add(new Vector3(sx, 0f, sz));
            _spawnPoints.Add(new Vector3(-sx, 0f, sz));
            _spawnPoints.Add(new Vector3(sx, 0f, -sz));
            _spawnPoints.Add(new Vector3(0f, 0f, -sz * 0.95f));
            _spawnPoints.Add(new Vector3(0f, 0f, sz * 0.95f));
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
                // Keep clear of portals on Sanctum or moats on Keep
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
