using UnityEditor;
using UnityEngine;

namespace BeaverTown.EditorTools
{
    /// <summary>Import settings of the smooth cartoon pictures (only that folder).</summary>
    public class SmoothArtPostprocessor : AssetPostprocessor
    {
        const string Folder = "Assets/_Game/Resources/Art/Smooth/";

        public override uint GetVersion() => 3;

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
            importer.alphaIsTransparency = importer.DoesSourceTextureHaveAlpha();
            // The game reads the pixels (feet lines, the river, the boxes of the figures); these are only cut into cells.
            importer.isReadable = !assetPath.EndsWith("/dust.png") && !assetPath.EndsWith("/leaves.png")
                                  && !assetPath.EndsWith("/smoke.png");
        }
    }
}
