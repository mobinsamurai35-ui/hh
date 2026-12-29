using UnityEditor;
using UnityEngine;

/// <summary>
/// Import rules for Assets/Resources/Characters (the art-overhaul cast).
/// FBX files are mesh-only (no animation, no embedded materials — the runtime CharacterArtLibrary builds URP/Lit
/// materials from manifest.json). Textures are split by suffix: *_normal.png becomes a linear normal map,
/// *_emission.png a color emission mask, *_albedo.* an sRGB albedo, all capped at 1K to keep the cast light.
/// </summary>
public sealed class CharacterModelImportProcessor : AssetPostprocessor
{
    private const string Root = "Assets/Resources/Characters/";

    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root)) return;
        ModelImporter importer = assetImporter as ModelImporter;
        if (importer == null) return;

        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importBlendShapes = false;
        importer.importNormals = ModelImporterNormals.Import;
        importer.isReadable = false;
        importer.weldVertices = true;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.optimizeMeshPolygons = true;
        importer.optimizeMeshVertices = true;
    }

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root)) return;
        TextureImporter importer = assetImporter as TextureImporter;
        if (importer == null) return;

        string lower = assetPath.ToLowerInvariant();
        if (lower.EndsWith("_normal.png"))
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.sRGBTexture = false;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
        }
        else if (lower.EndsWith("_emission.png"))
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.anisoLevel = 2;
            importer.mipmapEnabled = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.wrapMode = TextureWrapMode.Clamp;
        }
        else if (lower.EndsWith("_albedo.jpg") || lower.EndsWith("_albedo.png"))
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
