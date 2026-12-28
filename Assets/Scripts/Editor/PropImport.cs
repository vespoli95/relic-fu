using UnityEditor;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    /// <summary>Import settings for the arena props, so that new ones need none by hand.</summary>
    internal sealed class PropImport : AssetPostprocessor
    {
        private bool IsProp => assetPath.StartsWith("Assets/Resources/Props/");

        /// <summary>Raise this after a change below, so that Unity imports the props again.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessModel()
        {
            if (!IsProp) return;
            var model = (ModelImporter)assetImporter;
            model.materialImportMode = ModelImporterMaterialImportMode.None; // ArenaProps paints them.
            model.animationType = ModelImporterAnimationType.None;
            model.importAnimation = false;
            model.isReadable = false;
        }

        private void OnPreprocessTexture()
        {
            if (!IsProp) return;
            var image = (TextureImporter)assetImporter;
            // A .meta file with only a guid counts as a very old one, and Unity then makes a cubemap.
            image.textureType = TextureImporterType.Default;
            image.textureShape = TextureImporterShape.Texture2D;
            image.mipmapEnabled = false;
            image.filterMode = FilterMode.Point;
            image.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
