using UnityEditor;
using UnityEngine;

namespace RelicFu.EditorTools
{
    /// <summary>Import settings for the arena props, so that new ones need none by hand.</summary>
    internal sealed class PropImport : AssetPostprocessor
    {
        private bool IsProp => assetPath.StartsWith("Assets/Resources/Props/");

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
            image.mipmapEnabled = false;
            image.filterMode = FilterMode.Point;
            image.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
