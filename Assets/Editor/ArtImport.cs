using UnityEditor;
using UnityEngine;

namespace Lullbreakers.EditorTools
{
    /// <summary>Réglages d'import de Resources/Art : sprites sans mipmaps, compressés en ASTC sur Android.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        private const string Root = "Assets/Resources/Art/";
        private const int MaxSize = 1024;
        private const int Quality = 50;

        private static bool Transparent(string path) => path.Contains("/champions/") || path.Contains("/ui/") || path.Contains("/icons/doors/") || path.Contains("/poses/");

        public override uint GetVersion() => 5;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            if (assetPath.Contains("/tex/"))
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteGenerateFallbackPhysicsShape = false;
                importer.SetTextureSettings(settings);
                importer.wrapMode = TextureWrapMode.Repeat;
            }
            importer.alphaIsTransparency = Transparent(assetPath);
            importer.maxTextureSize = MaxSize;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.compressionQuality = Quality;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = MaxSize,
                format = Transparent(assetPath) ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_8x8,
                compressionQuality = Quality,
            });
        }
    }
}
