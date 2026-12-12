using UnityEditor;
using UnityEngine;

namespace BeaverTown.EditorTools
{
    /// <summary>Import settings of the smooth cartoon pictures (only that folder).</summary>
    public class SmoothArtPostprocessor : AssetPostprocessor
    {
        const string Folder = "Assets/_Game/Resources/Art/Smooth/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            importer.alphaIsTransparency = true;
            importer.isReadable = true; // the game measures the feet line and the height when it cuts the sheets
        }
    }
}
