using HollowCrown.View;
using UnityEditor;
using UnityEngine;

namespace HollowCrown.Editor
{
    /// <summary>
    /// How the files that art/sound makes come into the project: effects ready in memory, so that a blow is heard as it
    /// lands; the music's layers packed, since they are long and play all the time.
    /// </summary>
    public sealed class SoundImport : AssetPostprocessor
    {
        private const string Folder = HudSetup.Folder + "/" + SoundView.Folder + "/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            bool music = assetPath.EndsWith(".ogg", System.StringComparison.Ordinal);
            importer.forceToMono = false;
            importer.loadInBackground = false;
            importer.ambisonic = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = music ? 0.6f : 0.8f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }

        public override uint GetVersion() => 1;
    }
}
