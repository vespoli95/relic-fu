using UnityEngine;

namespace RelicRumble.Arena
{
    public enum FallKind { None, Current, Void }

    public enum PillarStyle
    {
        SunstoneColumn = 0,
        SeaBastionPier = 1,
        CrystalObelisk = 2,
        MossyMonolith = 3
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
        public float Nx;
        public float Nz;
        public float Width;
        public float Depth;
        public float TopY;
        public StairSide StairsSide;
        public float StairsWidth;
        public float StairsLength;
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
    public struct MoatPlacement
    {
        public float Nx;
        public float Nz;
        public float Width;
        public float DepthFrac;
        public string Name;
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

    /// <summary>
    /// A part of the castle around the arena, by the name of its model. X and Z are metres from its point, along Unity's axes, so it keeps
    /// its distance from the wall in every size of arena. One of them is the gatehouse.
    /// </summary>
    [System.Serializable]
    public struct CastlePlacement
    {
        public string Model;
        public float Nx;
        public float Nz;
        public float X;
        public float Z;
        public float Turn;
    }

    /// <summary>
    /// What fills the moat around the arena, in linear colours. Deep is its colour away from the banks. An arena without one, whose
    /// Speed is 0, already stands in the sea.
    /// </summary>
    [System.Serializable]
    public struct MoatFilling
    {
        public Color Water, Deep, Glow, Foam;
        public float Speed;
    }

    [System.Serializable]
    public struct FoliagePlacement
    {
        public Color PetalColor;
    }

    [System.Serializable]
    public class ArenaThemeBlueprint
    {
        public int Id;
        public string Name;
        public string Rune, Hint;
        public bool Hazard;
        public Color RuneColor;
        public Vector2[] Polygon, Pads, SpawnLayout;
        // Optional walkable outline within the castle, outer loop first, then holes.
        // Each end is exclusive. The same triangulation drives collision and sudden death.
        public Vector2[] Deck;
        public int[] LoopEnds;
        public FallKind Fall;
        /// <summary>Where the drawbridge is, on one of the bottom walls and clear of what stands inside.</summary>
        public Vector2 Gate;
        public CastlePlacement[] Castle;
        public MoatFilling Moat;
        public int[] Triangles;
        public float[] PillarScale;
        public ArenaAtmosphereSpec Atmosphere;
        public PillarStyle PillarStyle;
        public Vector2[] PillarLayout;
        /// <summary>The pillars that stand, by their place in PillarLayout, best first. A small arena takes two. One that crosses the emblem stays out.</summary>
        public int[] KeepPillars;
        public WallPlacement[] Walls;
        /// <summary>Parts of the scenery file that this arena goes without.</summary>
        public string[] LeftOut;
        public Vector2[] CrateLayout;
        /// <summary>The middle of each spike trap. A small arena takes the first two.</summary>
        public Vector2[] Traps = System.Array.Empty<Vector2>();
        public ElevatedStructureSpec[] ElevatedStructures;
        public CrateStyle CrateStyle;

        public bool HasCenterWell;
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
