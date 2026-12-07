using UnityEditor;
using UnityEngine;

namespace Lullbreakers.EditorTools
{
    /// <summary>
    /// Réglages d'import des boucles sous Resources/Loops : Vorbis à qualité 0,4, gardé compressé en mémoire (les ~20 couches d'un champion
    /// décompressées pèseraient des centaines de Mo), même réglage sur Android.
    /// </summary>
    public sealed class AudioImport : AssetPostprocessor
    {
        private const string LoopsFolder = "Assets/Resources/Loops/";
        private const float VorbisQuality = 0.4f;

        public override uint GetVersion() => 1;

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(LoopsFolder)) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;
            importer.loadInBackground = true;
            var settings = new AudioImporterSampleSettings
            {
                loadType = AudioClipLoadType.CompressedInMemory,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = VorbisQuality,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
            };
            importer.defaultSampleSettings = settings;
            importer.SetOverrideSampleSettings("Android", settings);
        }
    }
}
