using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Editor tools: bake LODs for heavy props and set the URP asset up for the city.</summary>
public static class LamplitOptimizeMenu
{
    private const string Output = "Assets/Generated/PropLODs";

    // Known heavy props. Any other small prop over PropLod.HeavyTriangles is picked up as well.
    private static readonly string[] KnownHeavy =
    {
        "street_lamp_01", "jacaranda_tree", "fire_hydrant", "metal_trash_can", "potted_plant_02", "large_iron_gate",
        "exterior_aircon_unit"
    };

    private const string LightFile = "Assets/Generated/LightMeshes.asset", LightBook = "Assets/Resources/LightMeshes.asset";
    private const int WorthIt = 1500;

    /// <summary>A copy of every dense model with Unity's own detail levels inside. The models themselves are only read.</summary>
    [MenuItem("Lamplit/Make Light Meshes")]
    private static void MakeLight()
    {
        Directory.CreateDirectory("Assets/Generated");
        AssetDatabase.Refresh();
        LightMeshes book = AssetDatabase.LoadAssetAtPath<LightMeshes>(LightBook);
        if (book == null) AssetDatabase.CreateAsset(book = ScriptableObject.CreateInstance<LightMeshes>(), LightBook);
        AssetDatabase.DeleteAsset(LightFile);
        Mesh holder = new Mesh { name = "LightMeshes" };
        AssetDatabase.CreateAsset(holder, LightFile);
        book.pairs.Clear();
        HashSet<Mesh> done = new HashSet<Mesh>();
        string note = Path.Combine(Application.dataPath, "../TestPictures/used_meshes.txt");       // Written while the game runs.
        HashSet<string> used = File.Exists(note) ? new HashSet<string>(File.ReadAllLines(note)) : null;
        long before = 0, after = 0;
        System.Text.StringBuilder said = new System.Text.StringBuilder();
        try
        {
            CityArtCatalog art = Resources.Load<CityArtCatalog>("Generated/CityArtCatalog");
            List<GameObject> models = new List<GameObject>();
            if (art != null && art.prefabs != null) models.AddRange(art.prefabs);
            for (int i = 0; i < models.Count; i++)
            {
                if (models[i] == null) continue;

                EditorUtility.DisplayProgressBar("Light meshes", models[i].name, i / (float)models.Count);
                foreach (MeshFilter part in models[i].GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh heavy = part.sharedMesh;
                    if (heavy == null || !done.Add(heavy) || heavy.lodCount > 1) continue;
                    if (used != null && !used.Contains(heavy.name) && !used.Contains(heavy.name + " light")) continue;

                    long triangles = 0;
                    for (int k = 0; k < heavy.subMeshCount; k++) triangles += heavy.GetIndexCount(k) / 3;
                    if (triangles < WorthIt) continue;

                    Mesh light = Object.Instantiate(heavy);
                    light.name = heavy.name + " light";
                    MeshLodUtility.GenerateMeshLods(light);
                    if (light.lodCount < 2)
                    {
                        Object.DestroyImmediate(light);
                        continue;
                    }

                    AssetDatabase.AddObjectToAsset(light, holder);
                    book.pairs.Add(new LightMeshes.Pair { Heavy = heavy, Light = light });
                    before += triangles;
                    long last = 0;
                    for (int k = 0; k < light.subMeshCount; k++) last += light.GetLod(k, light.lodCount - 1).indexCount / 3;
                    after += last;
                    said.Append(heavy.name).Append(' ').Append(triangles).Append(" to ").Append(last).Append(" in ").Append(light.lodCount).Append(" steps; ");
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            EditorUtility.SetDirty(book);
            AssetDatabase.SaveAssets();
        }

        Debug.Log("Light meshes: " + book.pairs.Count + ", " + before / 1000 + "k triangles near, " + after / 1000 + "k far away. " + said);
    }

    /// <summary>Writes "_LOD" prefabs to their own folder. The original prefabs stay as they are.</summary>
    [MenuItem("Lamplit/Bake Prop LODs")]
    private static void BakeProps()
    {
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        int baked = 0;
        HashSet<string> done = new HashSet<string>();

        try
        {
            string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.StartsWith(Output) || !done.Add(path)) continue;
                if (EditorUtility.DisplayCancelableProgressBar("Prop LODs", path, i / (float)guids.Length)) break;

                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (source != null && Bake(source, path)) baked++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
        }

        foreach (string name in KnownHeavy)
        {
            if (AssetDatabase.FindAssets(name + " t:GameObject", new[] { "Assets" }).Length == 0)
            {
                Debug.LogWarning("Prop LODs: no model called " + name + " in this project.");
            }
        }

        Debug.Log("Prop LODs: " + baked + " prefabs written to " + Output + ". Assign those instead of the originals.");
    }

    private static bool Bake(GameObject source, string path)
    {
        GameObject copy = Object.Instantiate(source);
        copy.name = source.name;
        string file = Output + "/" + source.name + "_" + AssetDatabase.AssetPathToGUID(path).Substring(0, 6);
        List<Mesh> meshes = new List<Mesh>();
        try
        {
            if (!PropLod.Apply(copy, mesh => Lighter(mesh, meshes))) return false;

            Mesh holder = null;
            foreach (Mesh mesh in meshes)
            {
                if (holder == null)
                {
                    AssetDatabase.CreateAsset(mesh, file + "_Meshes.asset");
                    holder = mesh;
                }
                else
                {
                    AssetDatabase.AddObjectToAsset(mesh, holder);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(copy, file + "_LOD.prefab");
            return true;
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }
    }

    private static Mesh[] Lighter(Mesh mesh, List<Mesh> meshes)
    {
        if (!mesh.isReadable) MakeReadable(mesh);
        if (!mesh.isReadable) return null;

        Mesh[] made = PropLod.Make(mesh);
        meshes.AddRange(made);
        return made;
    }

    private static void MakeReadable(Mesh mesh)
    {
        if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) is ModelImporter importer && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    /// <summary>Shadow range for street level, plus ambient occlusion, decals and reflections on every renderer.</summary>
    [MenuItem("Lamplit/Set Up URP For The City")]
    private static void SetUpUrp()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline))
        {
            Debug.LogError("The active render pipeline is not URP.");
            return;
        }

        Undo.RecordObject(pipeline, "Set Up URP");
#if !UNITY_7000_0_OR_NEWER
        pipeline.shadowDistance = 95f;   // Unity 7 reads this from the volume that the city builder makes.
        pipeline.shadowCascadeCount = 4;
#endif
        pipeline.supportsHDR = true;
        EditorUtility.SetDirty(pipeline);

        foreach (ScriptableRendererData renderer in pipeline.rendererDataList)
        {
            if (renderer == null) continue;

            Ensure<ScreenSpaceAmbientOcclusion>(renderer, "SSAO");
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
            {
                if (!(feature is ScreenSpaceAmbientOcclusion)) continue;
                SerializedObject hollows = new SerializedObject(feature);      // Darker where things meet: under eaves, coats and steps.
                SerializedProperty strength = hollows.FindProperty("m_Settings.Intensity"), radius = hollows.FindProperty("m_Settings.Radius");
                if (strength != null) strength.floatValue = 1.1f;
                if (radius != null) radius.floatValue = 0.55f;
                hollows.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(feature);
            }

            Ensure<DecalRendererFeature>(renderer, "Decals");
#if UNITY_7000_0_OR_NEWER
            Ensure<ScreenSpaceReflectionRendererFeature>(renderer, "Screen Space Reflections");
#endif
            EditorUtility.SetDirty(renderer);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("URP is set up: HDR, SSAO, decals and screen space reflections, with 95 m shadows in 4 cascades.");
    }

#if UNITY_7000_0_OR_NEWER
    /// <summary>Kept apart from the main setup: it replaces baked GI and is the most expensive feature here.</summary>
    [MenuItem("Lamplit/Add Surface Cache GI (test performance first)")]
    private static void AddSurfaceCache()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)) return;

        foreach (ScriptableRendererData renderer in pipeline.rendererDataList)
        {
            if (renderer == null) continue;

            Ensure<SurfaceCacheGIRendererFeature>(renderer, "Surface Cache GI");
            EditorUtility.SetDirty(renderer);
        }

        AssetDatabase.SaveAssets();
    }
#endif

    private static void Ensure<T>(ScriptableRendererData renderer, string name) where T : ScriptableRendererFeature
    {
        foreach (ScriptableRendererFeature existing in renderer.rendererFeatures)
        {
            if (existing is T) return;
        }

        T feature = ScriptableObject.CreateInstance<T>();
        feature.name = name;
        AssetDatabase.AddObjectToAsset(feature, renderer);
        renderer.rendererFeatures.Add(feature);
    }
}
