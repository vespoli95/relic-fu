using System.Collections.Generic;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Arena
{
    public class ArenaBuilder : MonoBehaviour
    {
        public static ArenaBuilder Instance { get; private set; }

        public string CurrentArenaName { get; private set; } = "Sunstone Courtyard";
        public int CurrentArenaThemeIndex { get; private set; } = 1;
        /// <summary>Size of the arena that is standing now. Small matches get a smaller one than the config's.</summary>
        public static float Width { get; private set; } = 47f;
        public static float Depth { get; private set; } = 30f;
        public static bool IsSmall { get; private set; }

        private GameObject _arenaRoot;
        private Mesh _floor;
        private Vector3[] _boundary;
        private int[] _loopEnds;
        public FallKind Fall { get; private set; }
        public bool OverGap(Vector3 point, float margin = 0) =>
            Fall != FallKind.None && !Inside(new Vector3(point.x, 0, point.z), margin);
        internal AI.ArenaRoutes Routes { get; private set; }
        private AI.ArenaRoutes _waysIn;
        /// <summary>The middle of the drawbridge's opening, on the edge of the floor.</summary>
        public Vector3 Gate { get; private set; }
        internal static Vector3 GateOf(ArenaThemeBlueprint bp, float w, float d) => new(bp.Gate.x * w, 0, -bp.Gate.y * d);
        public string Hint => ArenaThemeBlueprints.Get(CurrentArenaThemeIndex).Hint;
        private InkRing _suddenDeathRing;
        private readonly List<Vector3> _spawnPoints = new List<Vector3>();

        private readonly List<MoatWaterHazard> _moats = new List<MoatWaterHazard>();
        /// <summary>What can hide a fighter: how far to its side they are in view, and how far behind it.</summary>
        private readonly List<(Vector3 at, float clear, float reach)> _tall = new();

        public bool IsInMoat(Vector3 position, float margin = 0)
        {
            foreach (var moat in _moats)
                if (moat.Contains(position, margin)) return true;
            return false;
        }

        private struct ElevatedPlatform
        {
            public float MinX;
            public float MaxX;
            public float MinZ;
            public float MaxZ;
            public float TopY;
            public BreakableWall Wall; // Null for a real platform.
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

        private readonly List<ElevatedPlatform> _elevatedPlatforms = new List<ElevatedPlatform>();
        private readonly List<ElevatedRamp> _elevatedRamps = new List<ElevatedRamp>();
        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (_floor != null) Destroy(_floor);
        }

        public static string GetThemeName(int themeIndex) => ArenaThemeBlueprints.Get(themeIndex).Name;

        public void BuildArena(int roundNumber = 1)
        {
            if (_arenaRoot != null)
            {
                _arenaRoot.SetActive(false);
                Destroy(_arenaRoot);
                Destroy(_floor);
            }
            RelicShrine.ClearAll();
            DestructibleCrate.Forget();
            BreakableWall.Forget();
            SpikeTrap.Forget();

            _arenaRoot = new GameObject("MysticalArena");
            _arenaRoot.transform.SetParent(transform, false);
            _spawnPoints.Clear();
            _elevatedPlatforms.Clear();
            _elevatedRamps.Clear();

            var cfg = ConfigManager.Current.arena;
            PickSize(cfg);
            float w = Width;
            float d = Depth;

            int theme = cfg.arenaPreset == 0
                ? ((Mathf.Max(1, roundNumber) - 1) % ArenaThemeBlueprints.Count) + 1
                : Mathf.Clamp(cfg.arenaPreset, 1, ArenaThemeBlueprints.Count);

            var bp = ArenaThemeBlueprints.Get(theme);
            CurrentArenaThemeIndex = bp.Id;
            CurrentArenaName = bp.Name;
            Gate = GateOf(bp, w, d);
            _waysIn = null;

            ApplyBlueprintAtmosphere(bp);
            BuildElevatedStructures(bp, w, d);
            var leftOut = LeaveOutProps(bp, w, d, cfg);
            BuildWalls(bp, w, d, leftOut);
            for (int i = 0; i < bp.Traps.Length; i++)
                if (!leftOut.Contains($"SpikeTrap_{i}"))
                    SpikeTrap.Create(_arenaRoot.transform, $"SpikeTrap_{i}", new Vector3(bp.Traps[i].x * w, 0, -bp.Traps[i].y * d));
            _arenaRoot.AddComponent<ArenaScenery>().Load(bp, w, d, leftOut);
            BuildColliders(bp, w, d, leftOut);
            // Bake before adding breakable props. Bots can strike crates to open their path.
            Physics.SyncTransforms();
            float clearance = (Combat.FighterController.BodyRadius + .04f) * cfg.fighterScale;
            var traps = _arenaRoot.GetComponentsInChildren<SpikeTrap>();
            Routes = new AI.ArenaRoutes(w, d, point => Inside(point, clearance) && !System.Array.Exists(traps, trap => trap.Covers(point, .55f)) &&
                SampleGroundElevation(point.x, point.z, 10f) < .15f &&
                !Physics.CheckSphere(point + Vector3.up * .6f, clearance, 1 << 0, QueryTriggerInteraction.Ignore));
            BuildBlueprintInteractables(bp, w, d, leftOut);

            // Marks the deadly outside, on the floor's own shape so it stays within the walls.
            _suddenDeathRing = InkRing.Create(_arenaRoot.transform, "SuddenDeathRing", InkRing.Kind.Outside, Inks.Danger, .03f, w * 2f, _floor);
            _suddenDeathRing.gameObject.SetActive(false);

            Physics.SyncTransforms();
            foreach (var spawn in bp.SpawnLayout)
                _spawnPoints.Add(SafePoint(new Vector3(spawn.x * w, 0, -spawn.y * d), .65f, true));

            // As big as the seal in the floor's picture, which stretches with the arena.
            float radius = 1.85f * Mathf.Max(Mathf.Min(1f, w / 36f, d / 22f), w / 41f);
            for (int i = 0; i < bp.Pads.Length; i++)
            {
                var p = bp.Pads[i];
                var pos = new Vector3(p.x * w, 0, -p.y * d);
                if (w != 41 || d != 26) pos = SafePoint(pos, radius, true);
                ArenaRune.Create(_arenaRoot.transform, pos, bp, radius, i);
            }
        }

        /// <summary>Seats don't change during a match, and guests get them before each round, so every PC picks the same size.</summary>
        private static void PickSize(ArenaConfig cfg)
        {
            int fighters = MatchManager.Instance != null ? MatchManager.Instance.Slots.FindAll(s => s.IsJoined).Count : 0;
            IsSmall = fighters > 0 && fighters <= cfg.smallMaxFighters;
            Width = IsSmall ? Mathf.Min(cfg.smallArenaWidth, cfg.arenaWidth) : cfg.arenaWidth;
            Depth = IsSmall ? Mathf.Min(cfg.smallArenaDepth, cfg.arenaDepth) : cfg.arenaDepth;
        }

        internal static float PillarWidth(ArenaThemeBlueprint bp, int i) => Mathf.Max(1, bp.PillarScale[i]) *
            (bp.PillarStyle == PillarStyle.SeaBastionPier ? 1.65f : bp.PillarStyle == PillarStyle.CrystalObelisk ? 1.45f : 1.55f);

        /// <summary>
        /// Names the walls, pillars, barrels, crates and spike traps that this match goes without: those over the count, and those that
        /// would cross the emblem or leave too narrow a gap beside a platform, its stairs or each other. Props keep their size,
        /// so that happens when the arena shrinks.
        /// </summary>
        private HashSet<string> LeaveOutProps(ArenaThemeBlueprint bp, float w, float d, ArenaConfig cfg)
        {
            const float gap = 1.1f, propWidth = 1.25f;
            var leftOut = new HashSet<string>();
            if (bp.LeftOut != null) leftOut.UnionWith(bp.LeftOut);
            var taken = new List<Rect>();
            foreach (var p in _elevatedPlatforms) taken.Add(Rect.MinMaxRect(p.MinX, p.MinZ, p.MaxX, p.MaxZ));
            foreach (var r in _elevatedRamps) taken.Add(Rect.MinMaxRect(r.MinX, r.MinZ, r.MaxX, r.MaxZ));

            bool Fits(Rect box) => !OnEmblem(box) && taken.TrueForAll(other => Distance(box, other) >= gap);

            void Place(string name, float nx, float nz, float size, bool wanted)
            {
                if (leftOut.Contains(name)) return;
                var box = new Rect(nx * w - size * .5f, -nz * d - size * .5f, size, size);
                if (wanted && Fits(box)) taken.Add(box);
                else leftOut.Add(name);
            }

            int walls = Mathf.Min(cfg.wallCount, IsSmall ? 2 : 4);
            for (int i = 0; i < bp.Walls.Length; i++)
            {
                // A wall's own sections touch each other.
                var parts = new List<Rect>();
                foreach (var (ground, _) in WallGround(bp.Walls[i], w, d)) parts.Add(ground);
                if (i < walls && parts.TrueForAll(Fits)) taken.AddRange(parts);
                else leftOut.Add($"BreakableWall_{i}");
            }
            for (int i = 0; i < bp.PillarLayout.Length; i++) leftOut.Add($"RunePillar_{i}");
            int pillars = Mathf.Min(cfg.pillarCount, IsSmall ? 2 : 3);
            for (int i = 0; i < pillars && i < bp.KeepPillars.Length; i++)
            {
                int pillar = bp.KeepPillars[i];
                leftOut.Remove($"RunePillar_{pillar}");
                Place($"RunePillar_{pillar}", bp.PillarLayout[pillar].x, bp.PillarLayout[pillar].y, PillarWidth(bp, pillar), true);
            }
            for (int i = 0; i < bp.Barrels.Length; i++)
                Place($"AlchemistBarrel_{i}", bp.Barrels[i].Nx, bp.Barrels[i].Nz, propWidth, true);
            for (int i = 0; i < bp.CrateLayout.Length; i++)
                Place($"Crate_{i}", bp.CrateLayout[i].x, bp.CrateLayout[i].y, propWidth, i < cfg.destructibleCrateCount);
            int traps = Mathf.Min(cfg.trapCount, IsSmall ? 2 : 3);
            for (int i = 0; i < bp.Traps.Length; i++)
                Place($"SpikeTrap_{i}", bp.Traps[i].x, bp.Traps[i].y, SpikeTrap.Size, i < traps);
            return leftOut;
        }

        /// <summary>Does this cross the emblem in the middle of the floor? Only a fountain may stand there. The emblem stretches with the arena.</summary>
        internal static bool OnEmblem(Rect box)
        {
            const float radius = 4.55f; // Just past its outer line, in the 41 by 26 m arena of the floor's picture.
            float x = Mathf.Clamp(0, box.xMin, box.xMax) / Width * 41f, z = Mathf.Clamp(0, box.yMin, box.yMax) / Depth * 26f;
            return x * x + z * z < radius * radius;
        }

        private static IEnumerable<(Rect ground, WallSection section)> WallGround(WallPlacement wall, float w, float d)
        {
            foreach (var s in wall.Sections)
            {
                float length = BreakableWall.LengthOf(s.Short);
                float x = s.AlongZ ? BreakableWall.Depth : length, z = s.AlongZ ? length : BreakableWall.Depth;
                var ground = new Rect(wall.Nx * w + s.X - x * .5f, -wall.Nz * d + s.Z - z * .5f, x, z);
                if (!OnEmblem(ground)) yield return (ground, s);
            }
        }

        // Platforms already block walking, shots, dashes and routes, and can be stood on.
        private void BuildWalls(ArenaThemeBlueprint bp, float w, float d, HashSet<string> leftOut)
        {
            for (int i = 0; i < bp.Walls.Length; i++)
            {
                if (leftOut.Contains($"BreakableWall_{i}")) continue;
                int part = 0;
                foreach (var (ground, section) in WallGround(bp.Walls[i], w, d))
                    _elevatedPlatforms.Add(new ElevatedPlatform {
                        MinX = ground.xMin, MaxX = ground.xMax, MinZ = ground.yMin, MaxZ = ground.yMax, TopY = BreakableWall.Height,
                        Wall = BreakableWall.Create(_arenaRoot.transform, $"BreakableWall_{i}_{part++}", ground, section)
                    });
            }
        }

        internal void RemoveWall(BreakableWall wall)
        {
            if (wall.IsTower) _tall.RemoveAll(t => (t.at - wall.transform.position).sqrMagnitude < .01f);
            else _elevatedPlatforms.RemoveAll(p => p.Wall == wall);
        }

        private static float Distance(Rect a, Rect b) => new Vector2(
            Mathf.Max(0, a.xMin - b.xMax, b.xMin - a.xMax), Mathf.Max(0, a.yMin - b.yMax, b.yMin - a.yMax)).magnitude;

        private static void ApplyBlueprintAtmosphere(ArenaThemeBlueprint bp)
        {
            Camera cam = Camera.main;
            Light dirLight = null;
            var lights = FindObjectsByType<Light>();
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
            Shader.SetGlobalVector("_ArenaFog", new Vector4(at.FogColor.r, at.FogColor.g, at.FogColor.b,
                at.HasFog ? at.FogDensity * .72f : 0));
            RenderSettings.fog = at.HasFog;
            if (at.HasFog)
            {
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = at.FogColor;
                RenderSettings.fogDensity = at.FogDensity;
            }
            // The web light intensities clip bright floors in the built-in gamma renderer.
            bool gamma = QualitySettings.activeColorSpace == ColorSpace.Gamma;
            RenderSettings.ambientLight = at.AmbientColor * (gamma ? .5f : 1f);
            if (dirLight != null)
            {
                dirLight.transform.rotation = Quaternion.LookRotation(new Vector3(24,-25,12));
                dirLight.shadowBias = .035f;
                dirLight.shadowNormalBias = .15f;
                dirLight.color = at.SunColor;
                dirLight.intensity = at.SunIntensity * (gamma ? .43f : 1f);
            }
        }

        private void BuildColliders(ArenaThemeBlueprint bp, float w, float d, HashSet<string> leftOut)
        {
            // Three faces down -Z, Unity faces down +Z. Reflect the gameplay plane
            // exactly like the exported meshes, including wall normals and stairs.
            var perimeter = System.Array.ConvertAll(bp.Polygon, p => new Vector3(p.x * w, 0, -p.y * d));
            Fall = bp.Fall;
            _boundary = Fall == FallKind.None ? perimeter : System.Array.ConvertAll(bp.Deck, p => new Vector3(p.x * w, 0, -p.y * d));
            _loopEnds = Fall == FallKind.None ? new[] { perimeter.Length } : bp.LoopEnds;
            var triangles = (int[])bp.Triangles.Clone();
            System.Array.Reverse(triangles);
            _floor = new Mesh { name = bp.Name, vertices = _boundary, triangles = triangles };
            var floor = new GameObject("Floor collider") { layer = 1 };
            floor.transform.SetParent(_arenaRoot.transform, false);
            floor.AddComponent<MeshCollider>().sharedMesh = _floor;
            for (int i = 0; i < perimeter.Length; i++)
            {
                var a = perimeter[i];
                var b = perimeter[(i + 1) % perimeter.Length];
                var outward = Vector3.Cross((b-a).normalized, Vector3.up);
                var wall = new GameObject("Wall_" + i).transform;
                wall.SetParent(_arenaRoot.transform, false);
                wall.position = (a+b)*.5f + outward*.52f;
                wall.rotation = Quaternion.LookRotation(-outward);
                wall.gameObject.AddComponent<BoxCollider>().size = new Vector3((b-a).magnitude,8,1.04f);
            }
            for (int i = 0; i < bp.PillarLayout.Length; i++)
            {
                if (leftOut.Contains($"RunePillar_{i}")) continue;
                var point = bp.PillarLayout[i];
                var obj = new GameObject("Pillar_" + i);
                obj.transform.SetParent(_arenaRoot.transform, false);
                obj.transform.position = new Vector3(point.x*w,0,-point.y*d);
                float width = PillarWidth(bp, i);
                var shape = obj.AddComponent<BoxCollider>();
                shape.size = new Vector3(width,2.3f * Mathf.Max(1, bp.PillarScale[i]),width);
                shape.center = Vector3.up * shape.size.y * .5f;
                BreakableWall.CreateTower(shape, _arenaRoot.transform.Find($"RunePillar_{i}"), ArenaProps.WallInk(bp.Id));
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

        private void BuildElevatedStructures(ArenaThemeBlueprint bp, float w, float d)
        {
            if (bp.ElevatedStructures == null || bp.ElevatedStructures.Length == 0) return;

            for (int idx = 0; idx < bp.ElevatedStructures.Length; idx++)
            {
                var spec = bp.ElevatedStructures[idx];
                float cx = spec.Nx * w;
                float cz = -spec.Nz * d;
                if (spec.StairsSide == StairSide.PosZ) spec.StairsSide = StairSide.NegZ;
                else if (spec.StairsSide == StairSide.NegZ) spec.StairsSide = StairSide.PosZ;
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

            }
        }

        private void BuildBlueprintInteractables(ArenaThemeBlueprint bp, float w, float d, HashSet<string> leftOut)
        {
            var root = _arenaRoot.transform;
            if (bp.HasCenterWell)
                SunstoneFountain.Bind(root.Find("SunstoneFountain"));

            _moats.Clear();
            foreach (var m in bp.Moats)
                _moats.Add(MoatWaterHazard.Bind(root.Find(m.Name), m.Width * Mathf.Min(1, w/36), m.DepthFrac * d));
            _tall.Clear();
            foreach (var p in bp.Portals)
            {
                Transform a = root.Find(p.Name + "_A"), b = root.Find(p.Name + "_B");
                RunicPortal.BindPair(a, b, p.Color);
                _tall.Add((a.position, 1.7f, 2.7f));
                _tall.Add((b.position, 1.7f, 2.7f));
            }
            for (int i = 0; i < bp.PillarLayout.Length; i++)
                if (!leftOut.Contains($"RunePillar_{i}"))
                    _tall.Add((new Vector3(bp.PillarLayout[i].x * w, 0, -bp.PillarLayout[i].y * d), PillarWidth(bp, i) * .5f + .7f, 3.5f));
            for (int i = 0; i < bp.Barrels.Length; i++)
            {
                if (leftOut.Contains($"AlchemistBarrel_{i}")) continue;
                var style = bp.Barrels[i].Style;
                AlchemistBarrel.Bind(root.Find($"AlchemistBarrel_{i}"), style.BodyColor.a > 0 ? style : BarrelStyle.Default);
            }
            for (int i = 0; i < bp.Foliage.Length; i++)
                InteractiveFoliage.Bind(root.Find($"ArenaFoliage_{i}"), bp.Foliage[i].PetalColor);

            for (int i = 0; i < bp.CrateLayout.Length; i++)
                if (!leftOut.Contains($"Crate_{i}")) DestructibleCrate.Bind(root.Find($"Crate_{i}"), bp.CrateStyle);
        }

        /// <summary>A way from the gate to a spawn that goes around everything and stays dry. Bots' routes don't mind water or crates.</summary>
        internal List<Vector3> WayIn(Vector3 from, Vector3 to)
        {
            const float aside = .6f;
            float clearance = Combat.FighterController.BodyRadius * ConfigManager.Current.arena.fighterScale + .27f;
            // Water, platforms and breakable walls have no colliders.
            bool Flat(Vector3 at) => !IsInMoat(at) && SampleGroundElevation(at.x, at.z, 10f) < .15f;
            _waysIn ??= new AI.ArenaRoutes(Width, Depth, point => Inside(point, clearance) &&
                Flat(point + new Vector3(aside, 0, aside)) && Flat(point + new Vector3(-aside, 0, aside)) &&
                Flat(point + new Vector3(aside, 0, -aside)) && Flat(point + new Vector3(-aside, 0, -aside)) && Flat(point) &&
                !Physics.CheckSphere(point + Vector3.up * .8f, clearance, 1 << 0, QueryTriggerInteraction.Ignore));
            return _waysIn.Way(from, to);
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

        public Vector3 GetRandomSafeInteriorPoint() =>
            TryGetInteriorPoint(out var point) ? point : ClampToDryPoint(Vector3.zero);

        /// <summary>Water counts as this much wider for a relic. Its altar and its aura reach that far around it.</summary>
        internal const float RelicRoom = 1.5f;

        /// <summary>A random spot with room for a relic: level ground, away from water, props and edges.</summary>
        internal bool TryGetInteriorPoint(out Vector3 candidate)
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                candidate = new Vector3(
                    Random.Range(-Width * 0.28f, Width * 0.28f),
                    0f,
                    Random.Range(-Depth * 0.26f, Depth * 0.26f));
                var at = candidate;
                if (Inside(candidate, 1f) && !IsInMoat(candidate, RelicRoom) && IsLevel(candidate, .8f) && !_elevatedPlatforms.Exists(p => p.Wall != null && p.Wall.Distance(at) < 1f) && Physics.OverlapSphere(candidate + Vector3.up * 0.8f, 1.0f, 1 << 0).Length == 0)
                {
                    candidate.y = SampleGroundElevation(candidate.x, candidate.z, 10f);
                    return true;
                }
            }
            candidate = Vector3.zero;
            return false;
        }

        // The edge of a platform or its stairs would cut through an altar.
        private bool IsLevel(Vector3 at, float around)
        {
            float y = SampleGroundElevation(at.x, at.z, 10f);
            for (int i = 0; i < 4; i++)
            {
                float x = at.x + (i < 2 ? -around : around), z = at.z + (i % 2 == 0 ? -around : around);
                if (Mathf.Abs(SampleGroundElevation(x, z, 10f) - y) > .01f) return false;
            }
            return true;
        }

        public void UpdateSuddenDeathVisual(bool active, float radius)
        {
            if (_suddenDeathRing == null) return;
            _suddenDeathRing.gameObject.SetActive(active);
            if (active)
            {
                _suddenDeathRing.SetRadius(radius);
            }
        }

        // Odd/even crossing works for the notches in the forge and viaduct.
        private bool Inside(Vector3 p, float margin)
        {
            bool inside = false;
            int first = 0;
            foreach (int end in _loopEnds)
            {
                var a = _boundary[end - 1];
                for (int i = first; i < end; i++)
                {
                    var b = _boundary[i];
                    var edge = b - a;
                    if (margin > 0)
                    {
                        var closest = a + edge * Mathf.Clamp01(Vector3.Dot(p - a, edge) / edge.sqrMagnitude);
                        if ((p - closest).sqrMagnitude < margin * margin) return false;
                    }
                    if ((a.z > p.z) != (b.z > p.z) && p.x < a.x + edge.x * (p.z - a.z) / edge.z)
                        inside = !inside;
                    a = b;
                }
                first = end;
            }
            return inside;
        }

        /// <summary>How far the floor goes on from a point toward the bottom of the screen, up to a limit.</summary>
        internal float FloorBelow(Vector3 point, float limit)
        {
            const float step = .05f;
            float far = 0f;
            while (far < limit && Inside(point + Vector3.back * (far + step), 0f)) far += step;
            return far;
        }

        /// <summary>Which way to go to come into view from a point: up from the wall at the bottom of the screen, or sideways from
        /// behind a portal or pillar. Zero if nothing is in the way.</summary>
        internal Vector2 WayIntoView(Vector3 point)
        {
            float side = 0f, up = FloorBelow(point, 2f) < 2f ? 1f : 0f;
            foreach (var (at, clear, reach) in _tall)
            {
                float x = point.x - at.x, z = point.z - at.z;
                if (z < -.3f || z > reach || Mathf.Abs(x) >= clear) continue;
                side = x < 0f ? -1f : 1f;
                if (!Inside(new Vector3(at.x + side * clear, 0f, point.z), .5f)) side = -side; // A wall is in the way there.
                break;
            }
            return new Vector2(side, up).normalized;
        }

        private Vector3 SafePoint(Vector3 pos, float radius, bool groundOnly, float fromWater = -1)
        {
            pos.y = 0;
            // Search outwards from the authored location when custom settings move cover.
            for (int i = 0; i < 1200; i++)
            {
                float angle = i * 2.399963f;
                var candidate = pos + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (.38f * Mathf.Sqrt(i));
                if (!Inside(candidate, radius)) continue;
                candidate.y = SampleGroundElevation(candidate.x, candidate.z, 10f);
                if (groundOnly && (candidate.y > .1f || IsInMoat(candidate))) continue;
                if (fromWater >= 0 && IsInMoat(candidate, fromWater)) continue;
                if (!Physics.CheckSphere(candidate + Vector3.up * .65f, radius, 1 << 0, QueryTriggerInteraction.Ignore))
                    return candidate;
            }
            return _spawnPoints.Count > 0 ? _spawnPoints[0] : Vector3.zero;
        }

        public static Vector3 ClampToSafeArenaPoint(Vector3 pos) =>
            Instance == null ? pos : Instance.SafePoint(pos, .65f, false);

        /// <summary>The same, but never in the water or so close to it that a relic would touch it.</summary>
        public static Vector3 ClampToDryPoint(Vector3 pos) =>
            Instance == null ? pos : Instance.SafePoint(pos, .65f, false, RelicRoom);
    }
}
