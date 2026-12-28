using RelicRumble.Config;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>
    /// The colors of the game's theme, a digitized medieval manuscript. Effects use these flat inks, a dark outline,
    /// square tiles and a few steps a second. Class and team rings and each arena's rune color are the exceptions.
    /// </summary>
    public static class Inks
    {
        public static readonly Color Gold = Hex(0xF2C23D), Ember = Hex(0xF07A1E), Ivory = Hex(0xFFF6CE), Leaf = Hex(0x7CC242),
            Teal = Hex(0x2FB5C4), Ice = Hex(0xBFEAF2), Violet = Hex(0xA66BE0), Oak = Hex(0x8A5A2E), Iron = Hex(0x4A505E);
        public static readonly Color Outline = Hex(0x090B12);
        /// <summary>Only for the edge of something that hurts or slows, never for decoration.</summary>
        public static readonly Color Danger = Hex(0xD8321C);

        public static readonly Color[] All = { Gold, Ember, Ivory, Leaf, Teal, Ice, Violet, Oak, Iron };

        public static float TileMeters => ConfigManager.Current.visuals.effectTileMeters;
        private static Material _tiles, _outline;

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>The ink closest to any color, so older calls and online messages need no colors of their own.</summary>
        public static Color Snap(Color color)
        {
            var best = Gold;
            float nearest = float.MaxValue;
            foreach (var ink in All)
            {
                float r = ink.r - color.r, g = ink.g - color.g, b = ink.b - color.b;
                float distance = r * r + g * g + b * b;
                if (distance >= nearest) continue;
                nearest = distance;
                best = ink;
            }
            return best;
        }

        /// <summary>Holds a moment until the next step. Only drawings use it. Fighters, shots and hit areas move smoothly.</summary>
        public static float Step(float seconds)
        {
            int steps = ConfigManager.Current.visuals.effectStepsPerSecond;
            return steps > 0 ? Mathf.Floor(seconds * steps + .001f) / steps : seconds;
        }

        /// <summary>Tells the shaders the size of a tile and the number of steps.</summary>
        public static void Apply()
        {
            Shader.SetGlobalFloat("_InkTile", TileMeters);
            Shader.SetGlobalFloat("_InkSteps", ConfigManager.Current.visuals.effectStepsPerSecond);
        }

        /// <summary>Shared by every symbol and burst. Their colors are in their meshes.</summary>
        internal static Material Tiles => _tiles != null ? _tiles : _tiles = new Material(Resources.Load<Shader>("InkTiles"));

        /// <summary>The far side of a slightly larger copy, which leaves a dark line around a solid shape.</summary>
        internal static Material Hull
        {
            get
            {
                if (_outline != null) return _outline;
                _outline = CombatShapes.Ink(Outline.linear);
                _outline.SetInt("_Cull", 1);
                return _outline;
            }
        }
    }
}
