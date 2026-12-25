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

    [System.Serializable]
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

    [System.Serializable]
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

    [System.Serializable]
    public struct ArenaPaletteSpec
    {
        public Color TileA;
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

    [System.Serializable]
    public struct MoatPlacement
    {
        public float Nx;
        public float Nz;
        public float Width;
        public float DepthFrac;
        public string Name;
        public MoatStyle Style;
    }

    [System.Serializable]
    public struct PortalPlacement
    {
        public float Ax;
        public float Az;
        public float Bx;
        public float Bz;
        public Color Color;
        public string Name;
    }

    [System.Serializable]
    public struct BarrelPlacement
    {
        public float Nx;
        public float Nz;
        public BarrelStyle Style;
    }

    /// <summary>
    /// A breakable wall, made of sections that break one by one. It comes out of the arena's border where its point is, or stands
    /// free around its point. The first always comes out of the border. A small arena takes the first two.
    /// </summary>
    [System.Serializable]
    public struct WallPlacement
    {
        public float Nx;
        public float Nz;
        public WallSection[] Sections;
    }

    /// <summary>X and Z are metres from the wall's point to the section's middle, along Unity's axes, so a wall keeps its shape in every size of arena.</summary>
    [System.Serializable]
    public struct WallSection
    {
        public float X;
        public float Z;
        public bool AlongZ;
        public bool Short;
    }

    [System.Serializable]
    public struct FoliagePlacement
    {
        public float Nx;
        public float Nz;
        public Color PetalColor;
        public FoliageStyle Style;
    }

    [System.Serializable]
    public class ArenaThemeBlueprint
    {
        public int Id;
        public string Name;
        public string Subtitle;
        public string Rune, Hint;
        public bool Hazard;
        public Color RuneColor;
        public Vector2[] Polygon, Pads, SpawnLayout;
        public Vector2 UvScale;
        public int[] Triangles;
        public float[] PillarScale;
        public ArenaAtmosphereSpec Atmosphere;
        public ArenaPaletteSpec Palette;
        public SurroundStyle SurroundStyle;
        public WallStyle WallStyle;
        public PillarStyle PillarStyle;
        public BannerStyle BannerStyle;
        public Vector2[] PillarLayout;
        /// <summary>The pillars that stand, by their place in PillarLayout, best first. A small arena takes two. One that crosses the emblem stays out.</summary>
        public int[] KeepPillars;
        public WallPlacement[] Walls;
        /// <summary>Parts of the scenery file that this arena goes without.</summary>
        public string[] LeftOut;
        public Vector2[] CrateLayout;
        public ElevatedStructureSpec[] ElevatedStructures;
        public CrateStyle CrateStyle;
        public int MoteCount;
        public float MoteScale;

        public bool HasCenterWell;
        public FountainStyle CenterWellStyle;
        public MoatPlacement[] Moats;
        public PortalPlacement[] Portals;
        public BarrelPlacement[] Barrels;
        public FoliagePlacement[] Foliage;
    }

    public static class ArenaThemeBlueprints
    {
        [System.Serializable]
        private class Catalog { public ArenaThemeBlueprint[] layouts = null; }

        private static ArenaThemeBlueprint[] _layouts;
        private static ArenaThemeBlueprint[] Layouts => _layouts ??=
            JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("Arenas/Layouts").text).layouts;

        public static int Count => Layouts.Length;
        public static ArenaThemeBlueprint Get(int themeIndex) =>
            Layouts[themeIndex >= 1 && themeIndex <= Count ? themeIndex - 1 : 0];
    }
}
