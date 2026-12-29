using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// The icon of the .exe. Assets/Icon has a drawing for each size Windows uses, made by factory/icon/make_icon.py.
    /// </summary>
    public sealed class AppIcon : AssetPostprocessor
    {
        private const string Folder = "Assets/Icon/";

        public static int[] Sizes => PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);

        /// <summary>One image for each size, in the order Unity wants them. Null where a drawing is missing.</summary>
        public static Texture2D[] Load() =>
            Sizes.Select(size => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}{size}.png")).ToArray();

        public static void Apply()
        {
            var icons = Load();
            for (int i = 0; i < icons.Length; i++)
                if (icons[i] == null) Debug.LogError($"[RelicRumble] No icon for {Sizes[i]} pixels in {Folder}");
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Any);
        }

        /// <summary>Raise this after a change below, so that Unity imports the icons again.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var image = (TextureImporter)assetImporter;
            image.textureType = TextureImporterType.Default;
            image.textureShape = TextureImporterShape.Texture2D;
            image.npotScale = TextureImporterNPOTScale.None; // 48 would become 64.
            image.alphaIsTransparency = true;
            image.mipmapEnabled = false;
            image.filterMode = FilterMode.Point;
            image.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
