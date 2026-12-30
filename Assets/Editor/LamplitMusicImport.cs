using UnityEditor;
using UnityEngine;

/// <summary>Music stays packed in memory and is unpacked while it plays; short sounds are left to Unity.</summary>
public sealed class LamplitMusicImport : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Audio/") && !assetPath.StartsWith("Assets/Resources/Voice/")) return;
        bool small = assetPath.Contains("/Sfx/");

        AudioImporter importer = (AudioImporter)assetImporter;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = small ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.75f;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = false;
    }
}
