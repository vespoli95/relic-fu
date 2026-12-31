using UnityEditor;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    /// <summary>Import settings for the fighters, the relics and the arena props, so that new ones need none by hand.</summary>
    internal sealed class PropImport : AssetPostprocessor
    {
        private bool IsProp => assetPath.StartsWith("Assets/Resources/Props/");
        private bool IsFighter => assetPath.StartsWith("Assets/Resources/Fighters/");

        /// <summary>Raise this after a change below, so that Unity imports the models again.</summary>
        public override uint GetVersion() => 2;

        private void OnPreprocessModel()
        {
            if (!IsProp && !IsFighter) return;
            var model = (ModelImporter)assetImporter;
            model.materialImportMode = ModelImporterMaterialImportMode.None; // The game paints them.
            model.isReadable = false;
            model.animationType = IsFighter ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            model.importAnimation = IsFighter;
            if (!assetPath.EndsWith(".fbx")) return;
            // One metre in Blender is one metre in the game.
            model.globalScale = 1;
            model.useFileScale = true;
            if (!IsFighter) return;
            // Each move keeps every frame it has in Blender. FighterMotion picks the moment to show.
            model.resampleCurves = true;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.optimizeGameObjects = false;
            model.preserveHierarchy = true;
        }

        private void OnPreprocessTexture()
        {
            if (!IsProp && !IsFighter) return;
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
