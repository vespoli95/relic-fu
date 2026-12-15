using UnityEngine;

namespace RelicFu.Arena
{
    public enum SurroundStyle
    {
        Meadow = 0,
        SeaCliffs = 1,
        AstralVoid = 2,
        OvergrownForest = 3
    }

    public enum FloorStyle
    {
        CheckerSunburst = 0,
        SlateCobbleHarbor = 1,
        IndigoAstrolabe = 2,
        MossyRuinCircle = 3
    }

    public enum WallStyle
    {
        CrenellatedCastle = 0,
        FortressBastion = 1,
        AstralColonnade = 2,
        CrumbledRuin = 3
    }

    public enum PillarStyle
    {
        SunstoneColumn = 0,
        SeaBastionPier = 1,
        CrystalObelisk = 2,
        MossyMonolith = 3
    }

    public enum BannerStyle
    {
        Heraldic = 0,
        NauticalPennant = 1,
        ArcaneTapestry = 2,
        HangingVines = 3
    }

    public enum ElevatedStructureStyle
    {
        RoyalPavilion = 0,
        HarborWatchhouse = 1,
        AstralObservatory = 2,
        RuinedChapel = 3
    }

    public enum StairSide
    {
        PosX = 0,
        NegX = 1,
        PosZ = 2,
        NegZ = 3
    }

    public enum RampAxis
    {
        PosX = 0,
        NegX = 1,
        PosZ = 2,
        NegZ = 3
    }

    public struct ElevatedStructureSpec
    {
        public string Name;
        public ElevatedStructureStyle Style;
        public float Nx;
        public float Nz;
        public float Width;
        public float Depth;
        public float TopY;
        public StairSide StairsSide;
        public float StairsWidth;
        public float StairsLength;
        public int StepCount;
    }

    public struct ArenaAtmosphereSpec
    {
        public Color SkyColor;
        public bool HasFog;
        public Color FogColor;
        public float FogDensity;
        public Color SunColor;
        public float SunIntensity;
        public Color AmbientColor;
    }

    public struct ArenaPaletteSpec
    {
        public Color Grout;
        public Color TileA;
        public Color TileB;
        public Color Wall;
        public Color Terrace;
        public Color Trim;
        public Color AccentPrimary;
        public Color AccentSecondary;
        public Color AccentTertiary;
        public Color Cornice;
        public Color FlameOuter;
        public Color FlameCore;
        public Color MoteA;
        public Color MoteB;
    }

    public struct MoatPlacement
    {
        public float Nx;
        public float Nz;
        public float Width;
        public float DepthFrac;
        public string Name;
        public MoatStyle Style;
    }

    public struct PortalPlacement
    {
        public float Ax;
        public float Az;
        public float Bx;
        public float Bz;
        public Color Color;
        public string Name;
    }

    public struct LaunchPadPlacement
    {
        public float Nx;
        public float Nz;
        public LaunchPadStyle Style;
    }

    public struct GeyserPlacement
    {
        public float Nx;
        public float Nz;
        public GeyserStyle Style;
    }

    public struct BarrelPlacement
    {
        public float Nx;
        public float Nz;
        public BarrelStyle Style;
    }

    public struct FoliagePlacement
    {
        public float Nx;
        public float Nz;
        public Color PetalColor;
        public FoliageStyle Style;
    }

    public class ArenaThemeBlueprint
    {
        public int Id;
        public string Name;
        public string Subtitle;
        public ArenaAtmosphereSpec Atmosphere;
        public ArenaPaletteSpec Palette;
        public SurroundStyle SurroundStyle;
        public FloorStyle FloorStyle;
        public WallStyle WallStyle;
        public PillarStyle PillarStyle;
        public BannerStyle BannerStyle;
        public int PillarDelta;
        public Vector2[] PillarLayout;
        public Vector2[] CrateLayout;
        public ElevatedStructureSpec[] ElevatedStructures;
        public CrateStyle CrateStyle;
        public int MoteCount;
        public float MoteScale;

        public bool HasCenterWell;
        public FountainStyle CenterWellStyle;
        public MoatPlacement[] Moats;
        public PortalPlacement[] Portals;
        public LaunchPadPlacement[] LaunchPads;
        public GeyserPlacement[] Geysers;
        public BarrelPlacement[] Barrels;
        public FoliagePlacement[] Foliage;
    }

    public static class ArenaThemeBlueprints
    {
        private static readonly ArenaThemeBlueprint[] _blueprints =
        {
            BuildSunstoneCourtyard(),
            BuildSunkenMoatKeep(),
            BuildArcanePortalSanctum(),
            BuildBrambleRuin()
        };

        public static ArenaThemeBlueprint Get(int themeIndex)
        {
            for (int i = 0; i < _blueprints.Length; i++)
            {
                if (_blueprints[i].Id == themeIndex) return _blueprints[i];
            }
            return _blueprints[0];
        }

        private static ArenaThemeBlueprint BuildSunstoneCourtyard()
        {
            return new ArenaThemeBlueprint
            {
                Id = 1,
                Name = "Sunstone Courtyard",
                Subtitle = "Sunlit Royal Tournament Keep",
                Atmosphere = new ArenaAtmosphereSpec
                {
                    SkyColor = new Color(0.36f, 0.64f, 0.90f, 1f),
                    HasFog = true,
                    FogColor = new Color(0.53f, 0.75f, 0.92f, 1f),
                    FogDensity = 0.0068f,
                    SunColor = new Color(1.0f, 0.95f, 0.83f),
                    SunIntensity = 1.35f,
                    AmbientColor = new Color(0.62f, 0.70f, 0.80f)
                },
                Palette = new ArenaPaletteSpec
                {
                    Grout = new Color(0.58f, 0.50f, 0.38f),
                    TileA = new Color(0.84f, 0.74f, 0.56f),
                    TileB = new Color(0.75f, 0.64f, 0.46f),
                    Wall = new Color(0.80f, 0.73f, 0.60f),
                    Terrace = new Color(0.70f, 0.62f, 0.48f),
                    Trim = new Color(0.95f, 0.76f, 0.24f),
                    AccentPrimary = new Color(0.16f, 0.38f, 0.78f),
                    AccentSecondary = new Color(0.82f, 0.20f, 0.22f),
                    AccentTertiary = new Color(0.16f, 0.58f, 0.28f),
                    Cornice = new Color(0.78f, 0.36f, 0.22f),
                    FlameOuter = new Color(1.0f, 0.55f, 0.12f),
                    FlameCore = new Color(1.0f, 0.92f, 0.35f),
                    MoteA = new Color(1.0f, 0.90f, 0.40f),
                    MoteB = new Color(1.0f, 0.68f, 0.80f)
                },
                SurroundStyle = SurroundStyle.Meadow,
                FloorStyle = FloorStyle.CheckerSunburst,
                WallStyle = WallStyle.CrenellatedCastle,
                PillarStyle = PillarStyle.SunstoneColumn,
                BannerStyle = BannerStyle.Heraldic,
                PillarDelta = 0,
                PillarLayout = new[]
                {
                    new Vector2(0f, 0.22f), new Vector2(0f, -0.22f),
                    new Vector2(-0.30f, 0.20f), new Vector2(0.30f, -0.20f),
                    new Vector2(-0.30f, -0.20f), new Vector2(0.30f, 0.20f),
                    new Vector2(-0.13f, 0.30f), new Vector2(0.13f, -0.30f),
                    new Vector2(-0.13f, -0.30f), new Vector2(0.13f, 0.30f)
                },
                CrateLayout = new[]
                {
                    new Vector2(-0.10f, 0.10f), new Vector2(0.10f, -0.10f),
                    new Vector2(-0.10f, -0.10f), new Vector2(0.10f, 0.10f),
                    new Vector2(-0.36f, 0.12f), new Vector2(0.36f, -0.12f),
                    new Vector2(-0.36f, -0.12f), new Vector2(0.36f, 0.12f),
                    new Vector2(-0.24f, 0.34f), new Vector2(0.24f, -0.34f),
                    new Vector2(-0.24f, -0.34f), new Vector2(0.24f, 0.34f)
                },
                ElevatedStructures = new[]
                {
                    new ElevatedStructureSpec
                    {
                        Name = "WestPavilion",
                        Style = ElevatedStructureStyle.RoyalPavilion,
                        Nx = -0.27f, Nz = 0f, Width = 3.4f, Depth = 3.6f, TopY = 1.30f,
                        StairsSide = StairSide.PosX, StairsWidth = 2.0f, StairsLength = 2.0f, StepCount = 6
                    },
                    new ElevatedStructureSpec
                    {
                        Name = "EastPavilion",
                        Style = ElevatedStructureStyle.RoyalPavilion,
                        Nx = 0.27f, Nz = 0f, Width = 3.4f, Depth = 3.6f, TopY = 1.30f,
                        StairsSide = StairSide.NegX, StairsWidth = 2.0f, StairsLength = 2.0f, StepCount = 6
                    }
                },
                CrateStyle = CrateStyle.Default,
                MoteCount = 22,
                MoteScale = 0.11f,
                HasCenterWell = true,
                CenterWellStyle = FountainStyle.Default,
                LaunchPads = new[]
                {
                    new LaunchPadPlacement { Nx = -0.17f, Nz = -0.34f, Style = LaunchPadStyle.Default },
                    new LaunchPadPlacement { Nx = 0.17f, Nz = -0.34f, Style = LaunchPadStyle.Default },
                    new LaunchPadPlacement { Nx = -0.17f, Nz = 0.34f, Style = LaunchPadStyle.Default },
                    new LaunchPadPlacement { Nx = 0.17f, Nz = 0.34f, Style = LaunchPadStyle.Default }
                },
                Barrels = new[]
                {
                    new BarrelPlacement { Nx = -0.18f, Nz = -0.16f, Style = BarrelStyle.Default },
                    new BarrelPlacement { Nx = 0.18f, Nz = -0.16f, Style = BarrelStyle.Default },
                    new BarrelPlacement { Nx = -0.18f, Nz = 0.16f, Style = BarrelStyle.Default },
                    new BarrelPlacement { Nx = 0.18f, Nz = 0.16f, Style = BarrelStyle.Default }
                },
                Foliage = new[]
                {
                    new FoliagePlacement { Nx = -0.44f, Nz = -0.41f, PetalColor = new Color(0.95f, 0.24f, 0.32f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = 0.44f, Nz = -0.41f, PetalColor = new Color(1.0f, 0.78f, 0.16f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = -0.44f, Nz = 0.41f, PetalColor = new Color(0.72f, 0.42f, 0.96f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = 0.44f, Nz = 0.41f, PetalColor = new Color(0.32f, 0.76f, 1.0f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = -0.31f, Nz = -0.44f, PetalColor = new Color(1.0f, 0.65f, 0.18f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = 0.31f, Nz = -0.44f, PetalColor = new Color(0.96f, 0.32f, 0.56f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = -0.31f, Nz = 0.44f, PetalColor = new Color(0.96f, 0.32f, 0.56f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = 0.31f, Nz = 0.44f, PetalColor = new Color(1.0f, 0.78f, 0.16f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = -0.45f, Nz = -0.14f, PetalColor = new Color(0.95f, 0.24f, 0.32f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = -0.45f, Nz = 0.14f, PetalColor = new Color(0.72f, 0.42f, 0.96f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = 0.45f, Nz = -0.14f, PetalColor = new Color(0.32f, 0.76f, 1.0f), Style = FoliageStyle.Default },
                    new FoliagePlacement { Nx = 0.45f, Nz = 0.14f, PetalColor = new Color(1.0f, 0.78f, 0.16f), Style = FoliageStyle.Default }
                }
            };
        }

        private static ArenaThemeBlueprint BuildSunkenMoatKeep()
        {
            var reedStyle = new FoliageStyle
            {
                LeafDarkColor = new Color(0.14f, 0.40f, 0.32f),
                LeafBrightColor = new Color(0.22f, 0.56f, 0.42f),
                ShapeStyle = FoliageShapeStyle.SeaReeds
            };
            var kegStyle = new BarrelStyle
            {
                BodyColor = new Color(0.68f, 0.15f, 0.13f),
                HoopColor = new Color(0.92f, 0.72f, 0.24f),
                SparkColor = new Color(1.0f, 0.64f, 0.22f),
                WarningColor = new Color(1.0f, 0.44f, 0.14f, 0.45f),
                SourceLabel = "Naval Powder Keg",
                ShapeStyle = BarrelShapeStyle.Barrel
            };

            return new ArenaThemeBlueprint
            {
                Id = 2,
                Name = "Sunken Moat Keep",
                Subtitle = "Tidal Sea-Fortress & Geyser Canals",
                Atmosphere = new ArenaAtmosphereSpec
                {
                    SkyColor = new Color(0.38f, 0.58f, 0.74f, 1f),
                    HasFog = true,
                    FogColor = new Color(0.48f, 0.68f, 0.80f, 1f),
                    FogDensity = 0.0075f,
                    SunColor = new Color(1.0f, 0.91f, 0.80f),
                    SunIntensity = 1.25f,
                    AmbientColor = new Color(0.48f, 0.59f, 0.67f)
                },
                Palette = new ArenaPaletteSpec
                {
                    Grout = new Color(0.24f, 0.30f, 0.36f),
                    TileA = new Color(0.38f, 0.46f, 0.54f),
                    TileB = new Color(0.30f, 0.38f, 0.46f),
                    Wall = new Color(0.36f, 0.42f, 0.48f),
                    Terrace = new Color(0.28f, 0.34f, 0.40f),
                    Trim = new Color(0.84f, 0.58f, 0.26f),
                    AccentPrimary = new Color(0.12f, 0.62f, 0.76f),
                    AccentSecondary = new Color(0.86f, 0.42f, 0.18f),
                    AccentTertiary = new Color(0.22f, 0.68f, 0.56f),
                    Cornice = new Color(0.46f, 0.32f, 0.20f),
                    FlameOuter = new Color(1.0f, 0.48f, 0.12f),
                    FlameCore = new Color(1.0f, 0.88f, 0.42f),
                    MoteA = new Color(0.75f, 0.94f, 1.0f),
                    MoteB = new Color(0.45f, 0.85f, 0.96f)
                },
                SurroundStyle = SurroundStyle.SeaCliffs,
                FloorStyle = FloorStyle.SlateCobbleHarbor,
                WallStyle = WallStyle.FortressBastion,
                PillarStyle = PillarStyle.SeaBastionPier,
                BannerStyle = BannerStyle.NauticalPennant,
                PillarDelta = -2,
                PillarLayout = new[]
                {
                    new Vector2(-0.12f, -0.26f), new Vector2(0.12f, 0.26f),
                    new Vector2(-0.32f, -0.16f), new Vector2(0.32f, 0.16f),
                    new Vector2(-0.08f, 0.14f), new Vector2(0.08f, -0.14f),
                    new Vector2(-0.26f, 0.36f), new Vector2(0.26f, -0.36f)
                },
                CrateLayout = new[]
                {
                    new Vector2(-0.09f, -0.09f), new Vector2(0.09f, 0.09f),
                    new Vector2(-0.28f, 0.25f), new Vector2(0.28f, -0.25f),
                    new Vector2(-0.25f, -0.35f), new Vector2(0.25f, 0.35f),
                    new Vector2(-0.41f, -0.14f), new Vector2(0.41f, 0.14f),
                    new Vector2(-0.08f, 0.36f), new Vector2(0.08f, -0.36f)
                },
                ElevatedStructures = new[]
                {
                    new ElevatedStructureSpec
                    {
                        Name = "WestWatchhouse",
                        Style = ElevatedStructureStyle.HarborWatchhouse,
                        Nx = -0.34f, Nz = 0.05f, Width = 3.2f, Depth = 3.2f, TopY = 1.25f,
                        StairsSide = StairSide.NegZ, StairsWidth = 1.8f, StairsLength = 1.9f, StepCount = 5
                    },
                    new ElevatedStructureSpec
                    {
                        Name = "EastWatchhouse",
                        Style = ElevatedStructureStyle.HarborWatchhouse,
                        Nx = 0.34f, Nz = -0.05f, Width = 3.2f, Depth = 3.2f, TopY = 1.25f,
                        StairsSide = StairSide.PosZ, StairsWidth = 1.8f, StairsLength = 1.9f, StepCount = 5
                    }
                },
                CrateStyle = new CrateStyle
                {
                    WoodColor = new Color(0.52f, 0.31f, 0.15f),
                    BandColor = new Color(0.24f, 0.34f, 0.36f),
                    BurstColor = new Color(0.56f, 0.35f, 0.18f)
                },
                MoteCount = 22,
                MoteScale = 0.12f,
                Moats = new[]
                {
                    new MoatPlacement { Nx = -0.17f, Nz = 0.24f, Width = 2.35f, DepthFrac = 0.32f, Name = "Moat_NW", Style = MoatStyle.Default },
                    new MoatPlacement { Nx = 0.17f, Nz = -0.24f, Width = 2.35f, DepthFrac = 0.32f, Name = "Moat_SE", Style = MoatStyle.Default }
                },
                Geysers = new[]
                {
                    new GeyserPlacement { Nx = 0f, Nz = 0f, Style = new GeyserStyle { RimColor = new Color(0.72f, 0.52f, 0.24f), GrateColor = new Color(0.24f, 0.28f, 0.34f), WaterColor = new Color(0.20f, 0.82f, 0.96f), BurstColor = new Color(0.55f, 0.92f, 1.0f), CycleDuration = 6.0f, PhaseOffset = 1.5f, KnockbackForce = 15.5f, Radius = 2.65f } },
                    new GeyserPlacement { Nx = -0.22f, Nz = -0.24f, Style = new GeyserStyle { RimColor = new Color(0.72f, 0.52f, 0.24f), GrateColor = new Color(0.24f, 0.28f, 0.34f), WaterColor = new Color(0.20f, 0.82f, 0.96f), BurstColor = new Color(0.55f, 0.92f, 1.0f), CycleDuration = 6.8f, PhaseOffset = 3.8f, KnockbackForce = 15.5f, Radius = 2.65f } },
                    new GeyserPlacement { Nx = 0.22f, Nz = 0.24f, Style = new GeyserStyle { RimColor = new Color(0.72f, 0.52f, 0.24f), GrateColor = new Color(0.24f, 0.28f, 0.34f), WaterColor = new Color(0.20f, 0.82f, 0.96f), BurstColor = new Color(0.55f, 0.92f, 1.0f), CycleDuration = 6.8f, PhaseOffset = 0.4f, KnockbackForce = 15.5f, Radius = 2.65f } }
                },
                Barrels = new[]
                {
                    new BarrelPlacement { Nx = -0.22f, Nz = 0f, Style = kegStyle },
                    new BarrelPlacement { Nx = 0.22f, Nz = 0f, Style = kegStyle }
                },
                Foliage = new[]
                {
                    new FoliagePlacement { Nx = -0.44f, Nz = -0.41f, PetalColor = new Color(0.76f, 0.52f, 0.24f), Style = reedStyle },
                    new FoliagePlacement { Nx = 0.44f, Nz = -0.41f, PetalColor = new Color(0.76f, 0.52f, 0.24f), Style = reedStyle },
                    new FoliagePlacement { Nx = -0.44f, Nz = 0.41f, PetalColor = new Color(0.76f, 0.52f, 0.24f), Style = reedStyle },
                    new FoliagePlacement { Nx = 0.44f, Nz = 0.41f, PetalColor = new Color(0.76f, 0.52f, 0.24f), Style = reedStyle },
                    new FoliagePlacement { Nx = -0.45f, Nz = -0.14f, PetalColor = new Color(0.45f, 0.88f, 0.94f), Style = reedStyle },
                    new FoliagePlacement { Nx = -0.45f, Nz = 0.14f, PetalColor = new Color(0.45f, 0.88f, 0.94f), Style = reedStyle },
                    new FoliagePlacement { Nx = 0.45f, Nz = -0.14f, PetalColor = new Color(0.45f, 0.88f, 0.94f), Style = reedStyle },
                    new FoliagePlacement { Nx = 0.45f, Nz = 0.14f, PetalColor = new Color(0.45f, 0.88f, 0.94f), Style = reedStyle }
                }
            };
        }

        private static ArenaThemeBlueprint BuildArcanePortalSanctum()
        {
            var fernStyle = new FoliageStyle
            {
                LeafDarkColor = new Color(0.18f, 0.16f, 0.34f),
                LeafBrightColor = new Color(0.46f, 0.34f, 0.78f),
                ShapeStyle = FoliageShapeStyle.CrystalFern
            };
            var padCyan = new LaunchPadStyle
            {
                RimColor = new Color(0.95f, 0.78f, 0.30f),
                BaseColor = new Color(0.26f, 0.20f, 0.48f),
                RuneColor = new Color(0.32f, 0.94f, 1.0f),
                RuneEmissive = new Color(0.36f, 1.10f, 1.35f),
                CalloutText = "WARP BOOST!",
                LaunchSpeed = 16.5f,
                ProjectileBoost = 1.45f,
                ShapeStyle = LaunchPadShapeStyle.ArcaneGlyph
            };
            var padViolet = new LaunchPadStyle
            {
                RimColor = new Color(0.95f, 0.78f, 0.30f),
                BaseColor = new Color(0.26f, 0.20f, 0.48f),
                RuneColor = new Color(0.86f, 0.40f, 1.0f),
                RuneEmissive = new Color(1.00f, 0.42f, 1.35f),
                CalloutText = "WARP BOOST!",
                LaunchSpeed = 16.5f,
                ProjectileBoost = 1.45f,
                ShapeStyle = LaunchPadShapeStyle.ArcaneGlyph
            };

            return new ArenaThemeBlueprint
            {
                Id = 3,
                Name = "Arcane Portal Sanctum",
                Subtitle = "Floating Astral Observatory & Warp Gates",
                Atmosphere = new ArenaAtmosphereSpec
                {
                    SkyColor = new Color(0.14f, 0.10f, 0.28f, 1f),
                    HasFog = true,
                    FogColor = new Color(0.20f, 0.14f, 0.38f, 1f),
                    FogDensity = 0.0082f,
                    SunColor = new Color(0.90f, 0.85f, 1.0f),
                    SunIntensity = 1.20f,
                    AmbientColor = new Color(0.48f, 0.44f, 0.66f)
                },
                Palette = new ArenaPaletteSpec
                {
                    Grout = new Color(0.14f, 0.12f, 0.24f),
                    TileA = new Color(0.24f, 0.20f, 0.38f),
                    TileB = new Color(0.32f, 0.28f, 0.48f),
                    Wall = new Color(0.28f, 0.24f, 0.44f),
                    Terrace = new Color(0.20f, 0.17f, 0.34f),
                    Trim = new Color(0.95f, 0.78f, 0.30f),
                    AccentPrimary = new Color(0.26f, 0.88f, 1.0f),
                    AccentSecondary = new Color(0.84f, 0.36f, 1.0f),
                    AccentTertiary = new Color(0.96f, 0.74f, 0.28f),
                    Cornice = new Color(0.62f, 0.34f, 0.86f),
                    FlameOuter = new Color(0.66f, 0.36f, 1.0f),
                    FlameCore = new Color(0.42f, 0.96f, 1.0f),
                    MoteA = new Color(0.42f, 0.94f, 1.0f),
                    MoteB = new Color(0.88f, 0.44f, 1.0f)
                },
                SurroundStyle = SurroundStyle.AstralVoid,
                FloorStyle = FloorStyle.IndigoAstrolabe,
                WallStyle = WallStyle.AstralColonnade,
                PillarStyle = PillarStyle.CrystalObelisk,
                BannerStyle = BannerStyle.ArcaneTapestry,
                PillarDelta = 0,
                PillarLayout = new[]
                {
                    new Vector2(-0.16f, -0.14f), new Vector2(0.16f, 0.14f),
                    new Vector2(-0.16f, 0.14f), new Vector2(0.16f, -0.14f),
                    new Vector2(-0.31f, 0.16f), new Vector2(0.31f, -0.16f),
                    new Vector2(-0.11f, 0.34f), new Vector2(0.11f, -0.34f),
                    new Vector2(-0.11f, -0.34f), new Vector2(0.11f, 0.34f)
                },
                CrateLayout = new[]
                {
                    new Vector2(-0.10f, 0.08f), new Vector2(0.10f, -0.08f),
                    new Vector2(-0.10f, -0.08f), new Vector2(0.10f, 0.08f),
                    new Vector2(-0.38f, 0.14f), new Vector2(0.38f, -0.14f),
                    new Vector2(-0.38f, -0.14f), new Vector2(0.38f, 0.14f),
                    new Vector2(-0.23f, 0.17f), new Vector2(0.23f, -0.17f)
                },
                ElevatedStructures = new[]
                {
                    new ElevatedStructureSpec
                    {
                        Name = "NWAstralDais",
                        Style = ElevatedStructureStyle.AstralObservatory,
                        Nx = -0.26f, Nz = -0.19f, Width = 3.2f, Depth = 2.8f, TopY = 1.35f,
                        StairsSide = StairSide.PosZ, StairsWidth = 1.8f, StairsLength = 1.9f, StepCount = 6
                    },
                    new ElevatedStructureSpec
                    {
                        Name = "SEAstralDais",
                        Style = ElevatedStructureStyle.AstralObservatory,
                        Nx = 0.26f, Nz = 0.19f, Width = 3.2f, Depth = 2.8f, TopY = 1.35f,
                        StairsSide = StairSide.NegZ, StairsWidth = 1.8f, StairsLength = 1.9f, StepCount = 6
                    }
                },
                CrateStyle = new CrateStyle
                {
                    WoodColor = new Color(0.54f, 0.30f, 0.15f),
                    BandColor = new Color(0.76f, 0.58f, 0.22f),
                    BurstColor = new Color(0.60f, 0.36f, 0.18f)
                },
                MoteCount = 26,
                MoteScale = 0.10f,
                HasCenterWell = true,
                CenterWellStyle = new FountainStyle
                {
                    RimColor = new Color(0.95f, 0.78f, 0.30f),
                    StoneColor = new Color(0.28f, 0.24f, 0.44f),
                    WaterColor = new Color(0.24f, 0.68f, 0.98f),
                    WaterEmissive = new Color(0.22f, 0.50f, 0.96f),
                    CrystalColor = new Color(0.82f, 0.44f, 1.0f),
                    CrystalEmissive = new Color(1.00f, 0.46f, 1.35f),
                    CooldownColor = new Color(0.28f, 0.34f, 0.56f),
                    ChargeColor = new Color(0.78f, 0.42f, 1.0f, 0.55f),
                    CalloutText = "ASTRAL WARD!",
                    WardColor = new Color(0.72f, 0.56f, 1.0f)
                },
                Portals = new[]
                {
                    new PortalPlacement { Ax = -0.34f, Az = 0f, Bx = 0.34f, Bz = 0f, Color = new Color(0.25f, 0.88f, 1f), Name = "CyanPortals" },
                    new PortalPlacement { Ax = 0f, Az = -0.20f, Bx = 0f, Bz = 0.20f, Color = new Color(0.88f, 0.38f, 1f), Name = "VioletPortals" }
                },
                LaunchPads = new[]
                {
                    new LaunchPadPlacement { Nx = -0.23f, Nz = -0.35f, Style = padCyan },
                    new LaunchPadPlacement { Nx = 0.23f, Nz = -0.35f, Style = padViolet },
                    new LaunchPadPlacement { Nx = -0.23f, Nz = 0.35f, Style = padViolet },
                    new LaunchPadPlacement { Nx = 0.23f, Nz = 0.35f, Style = padCyan }
                },
                Foliage = new[]
                {
                    new FoliagePlacement { Nx = -0.44f, Nz = -0.41f, PetalColor = new Color(0.32f, 0.92f, 1.0f), Style = fernStyle },
                    new FoliagePlacement { Nx = 0.44f, Nz = -0.41f, PetalColor = new Color(0.88f, 0.42f, 1.0f), Style = fernStyle },
                    new FoliagePlacement { Nx = -0.44f, Nz = 0.41f, PetalColor = new Color(0.88f, 0.42f, 1.0f), Style = fernStyle },
                    new FoliagePlacement { Nx = 0.44f, Nz = 0.41f, PetalColor = new Color(0.32f, 0.92f, 1.0f), Style = fernStyle },
                    new FoliagePlacement { Nx = -0.45f, Nz = -0.15f, PetalColor = new Color(0.32f, 0.92f, 1.0f), Style = fernStyle },
                    new FoliagePlacement { Nx = -0.45f, Nz = 0.15f, PetalColor = new Color(0.88f, 0.42f, 1.0f), Style = fernStyle },
                    new FoliagePlacement { Nx = 0.45f, Nz = -0.15f, PetalColor = new Color(0.88f, 0.42f, 1.0f), Style = fernStyle },
                    new FoliagePlacement { Nx = 0.45f, Nz = 0.15f, PetalColor = new Color(0.32f, 0.92f, 1.0f), Style = fernStyle }
                }
            };
        }

        private static ArenaThemeBlueprint BuildBrambleRuin()
        {
            var greenBramble = new FoliageStyle
            {
                LeafDarkColor = new Color(0.18f, 0.44f, 0.18f),
                LeafBrightColor = new Color(0.32f, 0.58f, 0.22f),
                ShapeStyle = FoliageShapeStyle.AutumnBramble
            };
            var russetBramble = new FoliageStyle
            {
                LeafDarkColor = new Color(0.24f, 0.42f, 0.16f),
                LeafBrightColor = new Color(0.46f, 0.54f, 0.20f),
                ShapeStyle = FoliageShapeStyle.AutumnBramble
            };
            var shroomPink = new LaunchPadStyle
            {
                RimColor = new Color(0.24f, 0.52f, 0.26f),
                BaseColor = new Color(0.84f, 0.76f, 0.62f),
                RuneColor = new Color(0.92f, 0.36f, 0.58f),
                RuneEmissive = new Color(0.95f, 0.32f, 0.62f),
                CalloutText = "SPORE BOUNCE!",
                LaunchSpeed = 17.0f,
                ProjectileBoost = 1.40f,
                ShapeStyle = LaunchPadShapeStyle.SporeCap
            };
            var shroomTeal = new LaunchPadStyle
            {
                RimColor = new Color(0.24f, 0.52f, 0.26f),
                BaseColor = new Color(0.84f, 0.76f, 0.62f),
                RuneColor = new Color(0.32f, 0.92f, 0.68f),
                RuneEmissive = new Color(0.28f, 1.05f, 0.68f),
                CalloutText = "SPORE BOUNCE!",
                LaunchSpeed = 17.0f,
                ProjectileBoost = 1.40f,
                ShapeStyle = LaunchPadShapeStyle.SporeCap
            };
            var podStyle = new BarrelStyle
            {
                BodyColor = new Color(0.46f, 0.64f, 0.20f),
                HoopColor = new Color(0.24f, 0.42f, 0.16f),
                SparkColor = new Color(1.0f, 0.74f, 0.18f),
                WarningColor = new Color(0.92f, 0.62f, 0.14f, 0.45f),
                SourceLabel = "Thorn Pod",
                ShapeStyle = BarrelShapeStyle.SporePod
            };

            return new ArenaThemeBlueprint
            {
                Id = 4,
                Name = "Bramble Ruin",
                Subtitle = "Overgrown Autumn Druid Glade",
                Atmosphere = new ArenaAtmosphereSpec
                {
                    SkyColor = new Color(0.36f, 0.52f, 0.38f, 1f),
                    HasFog = true,
                    FogColor = new Color(0.44f, 0.58f, 0.42f, 1f),
                    FogDensity = 0.0072f,
                    SunColor = new Color(1.0f, 0.89f, 0.67f),
                    SunIntensity = 1.30f,
                    AmbientColor = new Color(0.55f, 0.62f, 0.48f)
                },
                Palette = new ArenaPaletteSpec
                {
                    Grout = new Color(0.24f, 0.32f, 0.20f),
                    TileA = new Color(0.48f, 0.52f, 0.38f),
                    TileB = new Color(0.36f, 0.44f, 0.28f),
                    Wall = new Color(0.46f, 0.48f, 0.38f),
                    Terrace = new Color(0.32f, 0.40f, 0.26f),
                    Trim = new Color(0.88f, 0.62f, 0.22f),
                    AccentPrimary = new Color(0.22f, 0.72f, 0.32f),
                    AccentSecondary = new Color(0.92f, 0.44f, 0.16f),
                    AccentTertiary = new Color(0.76f, 0.34f, 0.86f),
                    Cornice = new Color(0.20f, 0.56f, 0.24f),
                    FlameOuter = new Color(0.96f, 0.62f, 0.16f),
                    FlameCore = new Color(0.72f, 1.0f, 0.42f),
                    MoteA = new Color(0.86f, 1.0f, 0.38f),
                    MoteB = new Color(0.96f, 0.58f, 0.24f)
                },
                SurroundStyle = SurroundStyle.OvergrownForest,
                FloorStyle = FloorStyle.MossyRuinCircle,
                WallStyle = WallStyle.CrumbledRuin,
                PillarStyle = PillarStyle.MossyMonolith,
                BannerStyle = BannerStyle.HangingVines,
                PillarDelta = 2,
                PillarLayout = new[]
                {
                    new Vector2(-0.05f, 0.21f), new Vector2(0.05f, -0.21f),
                    new Vector2(-0.32f, 0.15f), new Vector2(0.32f, -0.15f),
                    new Vector2(-0.28f, -0.17f), new Vector2(0.28f, 0.17f),
                    new Vector2(-0.14f, 0.34f), new Vector2(0.14f, -0.34f),
                    new Vector2(-0.14f, -0.34f), new Vector2(0.14f, 0.34f)
                },
                CrateLayout = new[]
                {
                    new Vector2(-0.11f, 0.08f), new Vector2(0.11f, -0.08f),
                    new Vector2(-0.37f, 0.12f), new Vector2(0.37f, -0.12f),
                    new Vector2(-0.24f, -0.36f), new Vector2(0.24f, 0.36f),
                    new Vector2(-0.08f, 0.36f), new Vector2(0.08f, -0.36f),
                    new Vector2(-0.37f, -0.12f), new Vector2(0.37f, 0.12f)
                },
                ElevatedStructures = new[]
                {
                    new ElevatedStructureSpec
                    {
                        Name = "WestChapel",
                        Style = ElevatedStructureStyle.RuinedChapel,
                        Nx = -0.27f, Nz = -0.02f, Width = 3.4f, Depth = 3.2f, TopY = 1.30f,
                        StairsSide = StairSide.PosX, StairsWidth = 2.0f, StairsLength = 2.0f, StepCount = 6
                    },
                    new ElevatedStructureSpec
                    {
                        Name = "EastChapel",
                        Style = ElevatedStructureStyle.RuinedChapel,
                        Nx = 0.27f, Nz = 0.02f, Width = 3.4f, Depth = 3.2f, TopY = 1.30f,
                        StairsSide = StairSide.NegX, StairsWidth = 2.0f, StairsLength = 2.0f, StepCount = 6
                    }
                },
                CrateStyle = new CrateStyle
                {
                    WoodColor = new Color(0.56f, 0.35f, 0.16f),
                    BandColor = new Color(0.24f, 0.36f, 0.22f),
                    BurstColor = new Color(0.60f, 0.38f, 0.18f)
                },
                MoteCount = 28,
                MoteScale = 0.11f,
                HasCenterWell = true,
                CenterWellStyle = new FountainStyle
                {
                    RimColor = new Color(0.48f, 0.52f, 0.40f),
                    StoneColor = new Color(0.32f, 0.46f, 0.28f),
                    WaterColor = new Color(0.18f, 0.84f, 0.58f),
                    WaterEmissive = new Color(0.12f, 0.58f, 0.38f),
                    CrystalColor = new Color(0.46f, 0.98f, 0.52f),
                    CrystalEmissive = new Color(0.42f, 1.20f, 0.48f),
                    CooldownColor = new Color(0.24f, 0.44f, 0.32f),
                    ChargeColor = new Color(0.42f, 0.96f, 0.48f, 0.55f),
                    CalloutText = "SYLVAN WARD!",
                    WardColor = new Color(0.46f, 0.98f, 0.54f)
                },
                LaunchPads = new[]
                {
                    new LaunchPadPlacement { Nx = -0.22f, Nz = -0.28f, Style = shroomPink },
                    new LaunchPadPlacement { Nx = 0.22f, Nz = -0.28f, Style = shroomTeal },
                    new LaunchPadPlacement { Nx = -0.22f, Nz = 0.28f, Style = shroomTeal },
                    new LaunchPadPlacement { Nx = 0.22f, Nz = 0.28f, Style = shroomPink }
                },
                Barrels = new[]
                {
                    new BarrelPlacement { Nx = -0.14f, Nz = -0.14f, Style = podStyle },
                    new BarrelPlacement { Nx = 0.14f, Nz = -0.14f, Style = podStyle },
                    new BarrelPlacement { Nx = -0.14f, Nz = 0.14f, Style = podStyle },
                    new BarrelPlacement { Nx = 0.14f, Nz = 0.14f, Style = podStyle }
                },
                Foliage = new[]
                {
                    new FoliagePlacement { Nx = -0.44f, Nz = -0.41f, PetalColor = new Color(0.95f, 0.48f, 0.18f), Style = greenBramble },
                    new FoliagePlacement { Nx = 0.44f, Nz = -0.41f, PetalColor = new Color(0.98f, 0.76f, 0.20f), Style = greenBramble },
                    new FoliagePlacement { Nx = -0.44f, Nz = 0.41f, PetalColor = new Color(0.76f, 0.38f, 0.94f), Style = greenBramble },
                    new FoliagePlacement { Nx = 0.44f, Nz = 0.41f, PetalColor = new Color(0.95f, 0.48f, 0.18f), Style = greenBramble },
                    new FoliagePlacement { Nx = -0.32f, Nz = -0.44f, PetalColor = new Color(0.98f, 0.76f, 0.20f), Style = russetBramble },
                    new FoliagePlacement { Nx = 0.32f, Nz = -0.44f, PetalColor = new Color(0.92f, 0.32f, 0.28f), Style = russetBramble },
                    new FoliagePlacement { Nx = -0.32f, Nz = 0.44f, PetalColor = new Color(0.92f, 0.32f, 0.28f), Style = russetBramble },
                    new FoliagePlacement { Nx = 0.32f, Nz = 0.44f, PetalColor = new Color(0.98f, 0.76f, 0.20f), Style = russetBramble },
                    new FoliagePlacement { Nx = -0.45f, Nz = -0.14f, PetalColor = new Color(0.76f, 0.38f, 0.94f), Style = greenBramble },
                    new FoliagePlacement { Nx = -0.45f, Nz = 0.14f, PetalColor = new Color(0.95f, 0.48f, 0.18f), Style = greenBramble },
                    new FoliagePlacement { Nx = 0.45f, Nz = -0.14f, PetalColor = new Color(0.98f, 0.76f, 0.20f), Style = greenBramble },
                    new FoliagePlacement { Nx = 0.45f, Nz = 0.14f, PetalColor = new Color(0.76f, 0.38f, 0.94f), Style = greenBramble },
                    new FoliagePlacement { Nx = -0.12f, Nz = -0.44f, PetalColor = new Color(0.36f, 0.92f, 0.64f), Style = greenBramble },
                    new FoliagePlacement { Nx = 0.12f, Nz = 0.44f, PetalColor = new Color(0.36f, 0.92f, 0.64f), Style = greenBramble }
                }
            };
        }
    }
}
