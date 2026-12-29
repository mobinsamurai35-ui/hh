using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-shot editor pipeline that turns the CC0 source library (AmbientCG, PolyHaven) into
/// runtime-ready URP Lit materials, model prefabs and a Resources catalog, then rebuilds the slice scene.
/// Run from the menu "Ben10/Art Pipeline + Rebuild Scene" or batchmode -executeMethod Ben10ArtPipeline.BuildAll.
/// </summary>
public static class Ben10ArtPipeline
{
    private const string Third = "Assets/Art/ThirdParty";
    private const string AmbientRoot = Third + "/AmbientCG";
    private const string PolyRoot = Third + "/PolyHaven";
    private const string PolyTexRoot = PolyRoot + "/Textures";
    private const string PolyModelRoot = PolyRoot + "/Models";
    private const string PolyHdriRoot = PolyRoot + "/HDRI";
    private const string PackedDir = "Assets/Art/Generated/PackedTex";
    private const string GenRoot = "Assets/Art/Generated";
    private const string WorldMatDir = GenRoot + "/Materials/World";
    private const string ModelMatDir = GenRoot + "/Materials/Models";
    private const string PrefabDir = GenRoot + "/Prefabs";
    private const string CatalogDir = "Assets/Resources/Generated";
    private const string CatalogPath = CatalogDir + "/CityArtCatalog.asset";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string DecimatedJacaranda = GenRoot + "/Models/jacaranda_tree_decimated.fbx";

    private static readonly List<string> Report = new List<string>();
    private static readonly Dictionary<string, string> PackedBase = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> PackedMg = new Dictionary<string, string>();
    private static readonly Dictionary<string, Material> ModelMats = new Dictionary<string, Material>();

    private sealed class MatSpec
    {
        public string name;
        public Texture2D baseMap, normalMap, occlusionMap, metallicGlossMap, emissionMap;
        public Color baseColor = Color.white;
        public float metallic, smoothness = 0.4f, bumpScale = 1f, occlusionStrength = 0.85f;
        public float tiling = 1f, cutoff = 0.42f, alpha = 1f, emissionIntensity = 1f;
        public bool cutout, doubleSided, transparent, emission;
        public Color emissionColor = Color.white;
    }

    [MenuItem("Ben10/Art Pipeline + Rebuild Scene")]
    public static void BuildAll()
    {
        try
        {
            Run();
        }
        catch (Exception e)
        {
            Debug.LogError("[PIPE] FAILED: " + e);
            Report.Add("FAILED: " + e);
            Flush("ben10_pipeline_report.txt");
            throw;
        }
    }

    private static void Log(string line)
    {
        Report.Add(line);
        Debug.Log("[PIPE] " + line);
    }

    private static void Flush(string fileName)
    {
        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "opencode");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, fileName), Report);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PIPE] report write failed: " + e.Message);
        }
    }

    private static void Run()
    {
        Log("=== Ben10 art pipeline start " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===");
        AssetDatabase.Refresh();

        Directory.CreateDirectory(WorldMatDir);
        Directory.CreateDirectory(ModelMatDir);
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(CatalogDir);
        AssetDatabase.Refresh();

        // Clean generated materials/prefabs so every run is reproducible.
        foreach (string dir in new[] { GenRoot + "/Materials", PrefabDir })
        {
            if (AssetDatabase.IsValidFolder(dir))
            {
                AssetDatabase.DeleteAsset(dir);
            }
        }
        Directory.CreateDirectory(WorldMatDir);
        Directory.CreateDirectory(ModelMatDir);
        Directory.CreateDirectory(PrefabDir);
        AssetDatabase.Refresh();

        ScanPackedTextures();
        FixTextureImporters();
        List<Material> worldMaterials = BuildWorldMaterials();
        BuildModelPrefabs(out List<GameObject> prefabs, out List<string> prefabLog);
        CityArtCatalog catalog = BuildCatalog(worldMaterials, prefabs);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Scene rebuild using the project's normal menu path.
        EditorSceneManager.SaveOpenScenes();
        Ben10SliceMenu.BuildScene();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();

        Log("CATALOG worldMats=" + worldMaterials.Count + " prefabs=" + prefabs.Count + " skies=" + catalog.skies.Length);
        foreach (string l in prefabLog) Log(l);
        Log("=== Ben10 art pipeline done ===");
        Flush("ben10_pipeline_report.txt");
    }

    // ------------------------------------------------------------------ textures

    private static void ScanPackedTextures()
    {
        PackedBase.Clear();
        PackedMg.Clear();
        if (!Directory.Exists(PackedDir)) return;
        foreach (string file in Directory.GetFiles(PackedDir, "*.png"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            string assetPath = PackedDir + "/" + Path.GetFileName(file);
            if (name.StartsWith("Model_") && name.EndsWith("_BaseColor"))
            {
                PackedBase[name.Substring(6, name.Length - 6 - "_BaseColor".Length)] = assetPath;
            }
            else if (name.StartsWith("Model_") && name.EndsWith("_MetallicGloss"))
            {
                PackedMg[name.Substring(6, name.Length - 6 - "_MetallicGloss".Length)] = assetPath;
            }
        }
        Log("packed base=" + PackedBase.Count + " metallicGloss=" + PackedMg.Count);
    }

    private static void FixTextureImporters()
    {
        int normalCount = 0, linearCount = 0, alphaCount = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
        foreach (string file in Directory.GetFiles(AmbientRoot, "*", SearchOption.AllDirectories))
        {
            string low = file.Replace('\\', '/').ToLowerInvariant();
            if (!IsTexture(low)) continue;
            string fn = Path.GetFileNameWithoutExtension(low);
            if (fn == null) continue;
            if (fn.Contains("normalgl")) { if (SetNormal(file)) normalCount++; }
            else if (fn.Contains("roughness") || fn.Contains("metalness") || fn.Contains("ambientocclusion") || fn.Contains("opacity"))
            {
                if (SetLinear(file, false)) linearCount++;
            }
        }

        foreach (string root in new[] { PolyTexRoot, PolyModelRoot })
        {
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string low = file.Replace('\\', '/').ToLowerInvariant();
                if (!IsTexture(low)) continue;
                if (low.Contains("_nor_gl_")) { if (SetNormal(file)) normalCount++; }
                else if (low.Contains("_rough_") || low.Contains("_roughness_") || low.Contains("_metal_") ||
                         low.Contains("_metallic_") || low.Contains("_arm_") || low.Contains("_ao_") ||
                         low.Contains("_opacity_") || low.Contains("_mask_") || low.Contains("_alpha_") ||
                         low.Contains("_disp_"))
                {
                    if (SetLinear(file, false)) linearCount++;
                }
            }
        }

        foreach (string file in Directory.GetFiles(PackedDir, "*.png"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.EndsWith("_BaseColor"))
            {
                if (SetLinear(file, true)) alphaCount++;
            }
            else if (SetLinear(file, false)) linearCount++;
        }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.Refresh();
        Log("texture importers: normals=" + normalCount + " linear=" + linearCount + " alpha=" + alphaCount);
    }

    private static bool IsTexture(string lowerPath)
    {
        return lowerPath.EndsWith(".jpg") || lowerPath.EndsWith(".jpeg") || lowerPath.EndsWith(".png") || lowerPath.EndsWith(".exr");
    }

    private static bool SetNormal(string file)
    {
        string asset = ToAssetPath(file);
        TextureImporter importer = AssetImporter.GetAtPath(asset) as TextureImporter;
        if (importer == null || importer.textureType == TextureImporterType.NormalMap) return false;
        importer.textureType = TextureImporterType.NormalMap;
        importer.SaveAndReimport();
        return true;
    }

    private static bool SetLinear(string file, bool alphaTransparency)
    {
        string asset = ToAssetPath(file);
        TextureImporter importer = AssetImporter.GetAtPath(asset) as TextureImporter;
        if (importer == null) return false;
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        bool changed = false;
        bool wantSrgb = alphaTransparency;
        if (settings.sRGBTexture != wantSrgb) { settings.sRGBTexture = wantSrgb; changed = true; }
        if (alphaTransparency && !settings.alphaIsTransparency) { settings.alphaIsTransparency = true; changed = true; }
        if (alphaTransparency && importer.alphaIsTransparency == false) { importer.alphaIsTransparency = true; changed = true; }
        if (!changed) return false;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return true;
    }

    private static string ToAssetPath(string absoluteOrAsset)
    {
        string p = absoluteOrAsset.Replace('\\', '/');
        int idx = p.IndexOf("Assets/", StringComparison.Ordinal);
        return idx >= 0 ? p.Substring(idx) : p;
    }

    // ------------------------------------------------------------------ texture helpers

    private static Texture2D LoadTex(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return null;
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (tex == null) Log("WARN missing texture " + assetPath);
        return tex;
    }

    private static string FindTexture(string folderAsset, string stem)
    {
        if (!Directory.Exists(folderAsset)) return null;
        foreach (string ext in new[] { ".jpg", ".jpeg", ".png", ".exr", ".JPG", ".PNG", ".EXR" })
        {
            string p = folderAsset + "/" + stem + ext;
            if (File.Exists(p)) return p;
        }
        return null;
    }

    private static string FindFilePrefix(string folderAsset, string prefix)
    {
        if (!Directory.Exists(folderAsset)) return null;
        foreach (string f in Directory.GetFiles(folderAsset))
        {
            string name = Path.GetFileName(f);
            if (name.EndsWith(".meta")) continue;
            if (name.StartsWith(prefix + ".", StringComparison.OrdinalIgnoreCase)) return folderAsset + "/" + name;
        }
        return null;
    }

    // ------------------------------------------------------------------ materials

    private static Material BuildMaterial(MatSpec spec, string assetPath)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Log("ERROR URP Lit shader not found");
            shader = Shader.Find("Sprites/Default");
        }

        Material m = new Material(shader) { name = spec.name };
        if (spec.baseMap != null) m.SetTexture("_BaseMap", spec.baseMap);
        m.SetColor("_BaseColor", spec.baseColor);
        m.SetTexture("_BumpMap", spec.normalMap);
        if (spec.normalMap != null) { m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", spec.bumpScale); }
        if (spec.occlusionMap != null)
        {
            m.SetTexture("_OcclusionMap", spec.occlusionMap);
            m.SetFloat("_OcclusionStrength", spec.occlusionStrength);
            m.EnableKeyword("_OCCLUSIONMAP");
        }
        if (spec.metallicGlossMap != null)
        {
            m.SetTexture("_MetallicGlossMap", spec.metallicGlossMap);
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", 1f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        else
        {
            m.SetFloat("_Metallic", spec.metallic);
            m.SetFloat("_Smoothness", spec.smoothness);
        }

        m.SetFloat("_WorkflowMode", 1f);
        m.SetFloat("_SmoothnessTextureChannel", 0f);
        m.SetFloat("_Surface", spec.transparent ? 1f : 0f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_AlphaClip", spec.cutout ? 1f : 0f);
        m.SetFloat("_Cutoff", spec.cutoff);
        m.SetFloat("_Cull", spec.doubleSided ? 0f : 2f);
        m.SetFloat("_ReceiveShadows", 1f);
        m.SetVector("_BaseMap_ST", new Vector4(spec.tiling, spec.tiling, 0f, 0f));

        if (spec.cutout)
        {
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = 2450;
            if (spec.doubleSided)
            {
                m.SetFloat("_Cull", 0f);
                m.doubleSidedGI = true;
            }
        }

        if (spec.transparent)
        {
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            Color c = spec.baseColor;
            c.a = spec.alpha;
            m.SetColor("_BaseColor", c);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
        }

        if (spec.emission)
        {
            m.EnableKeyword("_EMISSION");
            if (spec.emissionMap != null) m.SetTexture("_EmissionMap", spec.emissionMap);
            m.SetColor("_EmissionColor", spec.emissionColor * spec.emissionIntensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, assetPath);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static MatSpec AcSpec(string category, string id, string folderAsset)
    {
        string stem = folderAsset + "/" + id + "_2K-JPG_";
        MatSpec s = new MatSpec { name = "AC_" + id, baseMap = LoadTex(FindFilePrefix(folderAsset, id + "_2K-JPG_Color")) };
        s.normalMap = LoadTex(FindFilePrefix(folderAsset, id + "_2K-JPG_NormalGL"));
        s.occlusionMap = LoadTex(FindFilePrefix(folderAsset, id + "_2K-JPG_AmbientOcclusion"));
        s.tiling = 0.4f;
        s.smoothness = 0.4f;

        if (category == "Facade" && id == "Facade006")
        {
            s.metallic = 0.85f; s.smoothness = 0.86f; s.tiling = 0.22f;
        }
        else if (id == "Facade024A")
        {
            s.metallic = 0.45f; s.smoothness = 0.6f; s.tiling = 0.2f;
            s.emissionMap = LoadTex(FindFilePrefix(folderAsset, id + "_2K-JPG_Emission"));
            s.emission = true; s.emissionColor = new Color(1f, 0.86f, 0.7f); s.emissionIntensity = 1.7f;
        }
        else if (id.StartsWith("Marble")) { s.tiling = 0.5f; s.smoothness = 0.82f; s.metallic = 0.05f; }
        else if (id == "Terrazzo013") { s.tiling = 0.5f; s.smoothness = 0.62f; }
        else if (id.StartsWith("Tiles")) { s.tiling = 0.6f; s.smoothness = 0.7f; }
        else if (id == "WoodFloor051") { s.tiling = 0.5f; s.smoothness = 0.5f; }
        else if (id == "PaintedPlaster017") { s.tiling = 0.4f; s.smoothness = 0.22f; }
        else if (id == "OfficeCeiling001")
        {
            s.tiling = 0.5f; s.smoothness = 0.35f;
            s.emissionMap = LoadTex(FindFilePrefix(folderAsset, id + "_2K-JPG_Emission"));
            s.emission = true; s.emissionColor = new Color(1f, 0.95f, 0.85f); s.emissionIntensity = 1.1f;
        }
        else if (id == "Asphalt031") { s.tiling = 0.35f; s.smoothness = 0.62f; }
        else if (id == "Bricks066") { s.tiling = 0.45f; s.smoothness = 0.25f; }
        else if (id.StartsWith("MetalPlates")) { s.tiling = 0.4f; s.metallic = 0.8f; s.smoothness = 0.52f; }
        else if (id == "PavingStones081") { s.tiling = 0.4f; s.smoothness = 0.4f; }
        else if (id == "RoofingTiles013A") { s.tiling = 0.35f; s.smoothness = 0.35f; }
        return s;
    }

    private static List<Material> BuildWorldMaterials()
    {
        List<Material> list = new List<Material>();
        Dictionary<string, Material> byName = new Dictionary<string, Material>();
        UnityEngine.Random.InitState(77);

        void Add(MatSpec s)
        {
            Material m = BuildMaterial(s, WorldMatDir + "/" + s.name + ".mat");
            list.Add(m);
            byName[s.name] = m;
        }

        // AmbientCG sets (16 surface sets + 5 decal sets)
        HashSet<string> acIds = new HashSet<string>();
        foreach (string catDir in Directory.GetDirectories(AmbientRoot))
        {
            string category = Path.GetFileName(catDir);
            foreach (string setDir in Directory.GetDirectories(catDir))
            {
                string id = Path.GetFileName(setDir);
                string folder = AmbientRoot + "/" + category + "/" + id;
                if (category == "Decal")
                {
                    float cut = id == "Leaking001" ? 0.16f : id == "GraffitiSet001" ? 0.28f : 0.36f;
                    MatSpec d = new MatSpec
                    {
                        name = "Decal_" + id,
                        baseMap = LoadTex(FindTexture(PackedDir, "AC_" + id + "_BaseColor")),
                        normalMap = id == "ManholeCover001" ? LoadTex(FindFilePrefix(folder, id + "_2K-JPG_NormalGL")) : null,
                        tiling = 1f, smoothness = id == "ManholeCover001" ? 0.45f : 0.32f, cutout = true, cutoff = cut,
                        doubleSided = true, metallic = 0f
                    };
                    d.baseColor = Color.white;
                    Add(d);
                }
                else
                {
                    Add(AcSpec(category, id, folder));
                    acIds.Add(id);
                }
            }
        }

        // PolyHaven texture sets
        foreach (string setDir in Directory.GetDirectories(PolyTexRoot))
        {
            string id = Path.GetFileName(setDir);
            string folder = PolyTexRoot + "/" + id;
            MatSpec s = new MatSpec
            {
                name = "PH_" + id,
                baseMap = LoadTex(FindFilePrefix(folder, id + "_diff_2k") ?? FindFilePrefix(folder, id + "_diff_1k")),
                normalMap = LoadTex(FindFilePrefix(folder, id + "_nor_gl_2k") ?? FindFilePrefix(folder, id + "_nor_gl_1k")),
                occlusionMap = LoadTex(FindFilePrefix(folder, id + "_ao_2k") ?? FindFilePrefix(folder, id + "_ao_1k")),
                tiling = 0.4f, smoothness = 0.4f
            };
            if (id.Contains("asphalt")) { s.tiling = 0.35f; s.smoothness = 0.6f; }
            else if (id.StartsWith("concrete_pavement") || id.StartsWith("concrete_pavers")) { s.tiling = 0.4f; s.smoothness = 0.35f; }
            else if (id.StartsWith("concrete_wall") || id.StartsWith("concrete_tile") || id.StartsWith("rectangular_facade") || id.StartsWith("brick_wall"))
            { s.tiling = 0.3f; s.smoothness = 0.3f; s.metallic = id.StartsWith("rectangular") ? 0.1f : 0f; }
            else if (id == "blue_metal_plate") { s.tiling = 0.4f; s.metallic = 0.7f; s.smoothness = 0.55f; }
            else if (id == "grey_cartago_02") { s.tiling = 0.4f; s.metallic = 0.4f; s.smoothness = 0.5f; }
            else if (id == "herringbone_parquet" || id == "dark_paneled_wood") { s.tiling = 0.5f; s.smoothness = 0.45f; }
            else if (id == "long_white_tiles") { s.tiling = 0.5f; s.smoothness = 0.7f; }
            else if (id.Contains("grass")) { s.tiling = 0.3f; s.smoothness = 0.15f; }
            Add(s);
        }

        // Special world materials (runtime names are lookup keys for the builder + AtmosphereAndWeather).
        Texture2D asphaltDiff = LoadTex(FindFilePrefix(PolyTexRoot + "/asphalt_02", "asphalt_02_diff_2k"));
        Texture2D asphaltNor = LoadTex(FindFilePrefix(PolyTexRoot + "/asphalt_02", "asphalt_02_nor_gl_2k"));
        Texture2D asphaltAo = LoadTex(FindFilePrefix(PolyTexRoot + "/asphalt_02", "asphalt_02_ao_2k"));
        Add(new MatSpec
        {
            name = "Asphalt", baseMap = asphaltDiff, normalMap = asphaltNor, occlusionMap = asphaltAo,
            baseColor = new Color(0.74f, 0.74f, 0.78f, 1f), metallic = 0.05f, smoothness = 0.78f, tiling = 0.32f
        });
        Add(new MatSpec
        {
            name = "Puddle", baseColor = new Color(0.025f, 0.03f, 0.042f, 1f), metallic = 0.6f, smoothness = 0.97f
        });

        string facDir = AmbientRoot + "/Facade/Facade006";
        Texture2D facDiff = LoadTex(FindFilePrefix(facDir, "Facade006_2K-JPG_Color"));
        Texture2D facNor = LoadTex(FindFilePrefix(facDir, "Facade006_2K-JPG_NormalGL"));
        Add(new MatSpec { name = "GlassBlue", baseMap = facDiff, normalMap = facNor, baseColor = new Color(0.55f, 0.73f, 1f), metallic = 0.82f, smoothness = 0.92f, tiling = 0.22f });
        Add(new MatSpec { name = "GlassGreen", baseMap = facDiff, normalMap = facNor, baseColor = new Color(0.52f, 0.88f, 0.8f), metallic = 0.82f, smoothness = 0.92f, tiling = 0.22f });
        Add(new MatSpec { name = "GlassDark", baseMap = facDiff, normalMap = facNor, baseColor = new Color(0.36f, 0.42f, 0.52f), metallic = 0.9f, smoothness = 0.93f, tiling = 0.22f });

        Add(new MatSpec { name = "EmitWarm", baseColor = new Color(0.22f, 0.16f, 0.1f), smoothness = 0.5f, emission = true, emissionColor = new Color(1f, 0.7f, 0.42f), emissionIntensity = 3.4f });
        Add(new MatSpec { name = "EmitCool", baseColor = new Color(0.1f, 0.15f, 0.2f), smoothness = 0.5f, emission = true, emissionColor = new Color(0.55f, 0.8f, 1f), emissionIntensity = 3f });
        Add(new MatSpec { name = "EmitPink", baseColor = new Color(0.2f, 0.05f, 0.12f), smoothness = 0.5f, emission = true, emissionColor = new Color(1f, 0.2f, 0.6f), emissionIntensity = 3.6f });
        Add(new MatSpec { name = "EmitTeal", baseColor = new Color(0.04f, 0.2f, 0.18f), smoothness = 0.5f, emission = true, emissionColor = new Color(0.15f, 1f, 0.85f), emissionIntensity = 3.3f });
        Add(new MatSpec { name = "EmitLamp", baseColor = new Color(0.25f, 0.2f, 0.12f), smoothness = 0.5f, emission = true, emissionColor = new Color(1f, 0.72f, 0.4f), emissionIntensity = 5f });

        Add(new MatSpec { name = "SolidMullion", baseColor = new Color(0.06f, 0.065f, 0.075f), metallic = 0.8f, smoothness = 0.55f });
        Add(new MatSpec { name = "SolidRoofMetal", baseColor = new Color(0.3f, 0.32f, 0.34f), metallic = 0.6f, smoothness = 0.4f });
        Add(new MatSpec { name = "SolidCurb", baseColor = new Color(0.42f, 0.43f, 0.45f), smoothness = 0.3f });
        Add(new MatSpec { name = "SolidConcrete", baseColor = new Color(0.27f, 0.27f, 0.29f), smoothness = 0.25f });
        Add(new MatSpec { name = "SolidPaintWhite", baseColor = new Color(0.78f, 0.78f, 0.75f), smoothness = 0.55f });
        Add(new MatSpec { name = "SolidContainer", baseColor = new Color(0.4f, 0.09f, 0.07f), metallic = 0.5f, smoothness = 0.4f });
        Add(new MatSpec { name = "SolidCrate", baseColor = new Color(0.34f, 0.22f, 0.11f), smoothness = 0.2f });

        Log("world materials built: " + list.Count);
        return list;
    }

    private static string NormKey(string s)
    {
        char[] arr = s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray();
        return new string(arr);
    }

    private static string Sanitize(string s)
    {
        char[] arr = s.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
        string r = new string(arr);
        while (r.Contains("__")) r = r.Replace("__", "_");
        return r.Trim('_');
    }

    private static string ResolvePrefix(string matName, Dictionary<string, Dictionary<string, string>> groups, string modelId)
    {
        string mn = NormKey(matName);
        string mid = NormKey(modelId);
        string best = null;
        int bestScore = -1;
        foreach (string prefix in groups.Keys)
        {
            string pn = NormKey(prefix);
            int score = -1;
            if (pn == mn) score = 1000;
            else if (pn.EndsWith(mn) || mn.EndsWith(pn)) score = 800 + Mathf.Min(50, Mathf.Abs(pn.Length - mn.Length));
            else if (pn.Contains(mn) || mn.Contains(pn)) score = 600 + Mathf.Min(50, Mathf.Abs(pn.Length - mn.Length));
            else if (pn == mid) score = 420;
            else if (pn.StartsWith(mid)) score = 300;
            if (score < 0) continue;

            string lowPrefix = prefix.ToLowerInvariant();
            if (mn.Contains("glass") && lowPrefix.EndsWith("windows") && groups[prefix].ContainsKey("alpha")) score += 120;
            if (mn.Contains("leaves") && lowPrefix.Contains("leaves")) score += 60;
            if (mn.Contains("wire") && lowPrefix.Contains("wire")) score += 60;
            if (score > bestScore) { bestScore = score; best = prefix; }
        }
        if (best == null && groups.Count == 1) best = groups.Keys.First();
        return best;
    }

    private static List<Material> BuildModelMaterials(string modelId, string fbxPath, Dictionary<string, Dictionary<string, string>> groups, List<string> mapLog)
    {
        List<Material> result = new List<Material>();
        string modelFolder = ModelMatDir + "/" + modelId;
        if (!AssetDatabase.IsValidFolder(modelFolder)) AssetDatabase.CreateFolder(ModelMatDir, modelId);

        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        List<Material> sourceMats = new List<Material>();
        foreach (UnityEngine.Object obj in all)
        {
            if (obj is Material mat && !sourceMats.Contains(mat)) sourceMats.Add(mat);
        }

        foreach (Material src in sourceMats)
        {
            string matName = src.name;
            string prefix = ResolvePrefix(matName, groups, modelId);
            string mn = matName.ToLowerInvariant();
            string key = modelId + "|" + matName;
            MatSpec s = new MatSpec { name = Sanitize(matName), tiling = 1f, smoothness = 0.42f, metallic = 0f };

            Dictionary<string, string> maps = prefix != null ? groups[prefix] : new Dictionary<string, string>();
            string diffPath = maps.TryGetValue("diff", out string dp) ? dp : null;
            string norPath = maps.TryGetValue("nor_gl", out string np) ? np : null;
            string aoPath = maps.TryGetValue("ao", out string ap) ? ap : null;
            string emisPath = maps.TryGetValue("emissive", out string ep) ? ep : (maps.TryGetValue("emission", out ep) ? ep : null);
            s.normalMap = LoadTex(norPath);
            s.occlusionMap = LoadTex(aoPath);
            s.emissionMap = LoadTex(emisPath);

            string packedBasePath = null, packedMgPath = null;
            bool hasPackedBase = prefix != null && PackedBase.TryGetValue(prefix, out packedBasePath) && diffPath != null;
            bool hasPackedMg = prefix != null && PackedMg.TryGetValue(prefix, out packedMgPath);
            bool hasMetalMap = maps.ContainsKey("metal");
            if (hasPackedMg) s.metallicGlossMap = LoadTex(packedMgPath);

            bool isWindow = mn.Contains("window");
            bool isGlass = mn.Contains("glass") && !(isWindow && hasPackedBase);
            bool isBulb = mn.Contains("bulb");
            bool foliage = mn.Contains("leaves") || mn.Contains("leaf") || mn.Contains("twig") || mn.Contains("foliage") ||
                           mn.Contains("shrub") || mn.Contains("fern") || mn.Contains("plant") || mn.Contains("fringe");
            bool wire = mn.Contains("wire");

            if (isBulb)
            {
                s.baseColor = new Color(1f, 0.9f, 0.72f, 1f);
                s.emission = true; s.emissionColor = new Color(1f, 0.72f, 0.42f); s.emissionIntensity = 3.6f;
                s.smoothness = 0.6f;
            }
            else if (isGlass)
            {
                s.baseMap = LoadTex(diffPath);
                s.baseColor = new Color(0.7f, 0.85f, 0.95f, 1f);
                s.transparent = true; s.alpha = 0.34f; s.smoothness = 0.93f; s.metallic = 0.1f;
            }
            else
            {
                s.baseMap = hasPackedBase ? LoadTex(packedBasePath) : LoadTex(diffPath);
                if (hasPackedBase)
                {
                    s.cutout = true;
                    s.cutoff = 0.4f;
                    if (foliage || wire)
                    {
                        s.doubleSided = true;
                        s.smoothness = 0.22f;
                    }
                }
                if (s.emissionMap != null)
                {
                    s.emission = true; s.emissionColor = Color.white; s.emissionIntensity = 2.2f;
                }
                if (!hasPackedMg)
                {
                    if (hasMetalMap)
                    {
                        bool metalish = mn.Contains("metal") || mn.Contains("steel") || mn.Contains("iron") || mn.Contains("chrome") ||
                                        mn.Contains("rust") || mn.Contains("pipe") || mn.Contains("lamp") || mn.Contains("pole") ||
                                        mn.Contains("frame") || mn.Contains("cart") || mn.Contains("support") || mn.Contains("post") ||
                                        mn.Contains("bracket") || mn.Contains("trim") || mn.Contains("gutter") || mn.Contains("aircon") ||
                                        mn.Contains("hydrant") || mn.Contains("payphone") || mn.Contains("camera") || mn.Contains("light");
                        s.metallic = metalish ? 0.55f : 0.08f;
                        s.smoothness = metalish ? 0.5f : 0.42f;
                    }
                    else
                    {
                        s.metallic = 0f;
                        if (foliage) s.smoothness = 0.22f;
                        else if (mn.Contains("wood") || mn.Contains("timber") || mn.Contains("trunk") || mn.Contains("bark") || mn.Contains("log")) s.smoothness = 0.3f;
                        else if (mn.Contains("brick") || mn.Contains("plaster") || mn.Contains("concrete") || mn.Contains("stone") || mn.Contains("pot")) s.smoothness = 0.25f;
                        else if (mn.Contains("plastic") || mn.Contains("chair")) s.smoothness = 0.45f;
                        else if (mn.Contains("sofa") || mn.Contains("cushion") || mn.Contains("fabric")) s.smoothness = 0.18f;
                        else if (mn.Contains("ceramic") || mn.Contains("sink") || mn.Contains("mug") || mn.Contains("marble")) s.smoothness = 0.62f;
                        else if (mn.Contains("wetfloor")) s.smoothness = 0.55f;
                        else s.smoothness = 0.4f;
                    }
                }
            }

            string assetPath = modelFolder + "/" + s.name + ".mat";
            Material built = BuildMaterial(s, assetPath);
            result.Add(built);
            ModelMats[key] = built;
            if (!maps.Any() || prefix == null) mapLog.Add("MATWARN " + modelId + "/" + matName + " has no texture set (prefix=" + (prefix ?? "null") + ")");
            else if (NormKey(prefix) != NormKey(matName)) mapLog.Add("MAT " + modelId + "/" + matName + " -> " + prefix);
        }
        return result;
    }

    private static Dictionary<string, Dictionary<string, string>> ScanModelTextures(string modelId, out string folderAsset)
    {
        folderAsset = PolyModelRoot + "/" + modelId + "/textures";
        Dictionary<string, Dictionary<string, string>> groups = new Dictionary<string, Dictionary<string, string>>();
        if (!Directory.Exists(folderAsset)) return groups;

        Regex re = new Regex(@"^(.*)_(diffuse|diff|nor_gl|roughness|rough|metallic|metal|arm|ao|opacity|disp|emissive|emission|alpha|mask)_(\d+k)$");
        foreach (string file in Directory.GetFiles(folderAsset))
        {
            string name = Path.GetFileName(file);
            if (name.EndsWith(".meta")) continue;
            string stem = Path.GetFileNameWithoutExtension(name);
            Match m = re.Match(stem);
            if (!m.Success) continue;
            string prefix = m.Groups[1].Value;
            string map = m.Groups[2].Value;
            if (map == "diffuse") map = "diff";
            if (map == "roughness") map = "rough";
            if (map == "metallic") map = "metal";
            if (map == "emission") map = "emissive";
            if (!groups.TryGetValue(prefix, out Dictionary<string, string> maps))
            {
                maps = new Dictionary<string, string>();
                groups[prefix] = maps;
            }
            maps[map] = folderAsset + "/" + name;
        }
        return groups;
    }

    // ------------------------------------------------------------------ prefabs

    private static readonly HashSet<string> KitModels = new HashSet<string>
    {
        "modular_urban_apartments_facade", "modular_factory_facade", "modular_chainlink_fence", "modular_street_seating"
    };

    // These kits are showcase grids (each X column is a multi-storey facade strip). Keep one contiguous multi-storey band
    // of columns that forms a usable hero facade: key = id, value = Unity-X band [min,max] of renderer centres.
    private static readonly Dictionary<string, (float min, float max)> KitFacadeBands = new Dictionary<string, (float, float)>
    {
        { "modular_urban_apartments_facade", (-19.2f, -7.9f) },   // 3 door/window bays, 11 m wide x 16 m tall
        { "modular_factory_facade", (-15.3f, -4.4f) },            // 3 bays with recessed doors, 11 m wide x 28 m tall
    };

    // NOTE: PolyHaven FBX roots carry the importer's axis conversion (rotation/scale). The model instance is therefore
    // parented to the holder with SetParent(holder, false) and its imported transform left untouched; forcing the
    // FBX root to identity used to lay the whole library on its back. See BuildModelPrefabs.

    private static void BuildModelPrefabs(out List<GameObject> prefabs, out List<string> log)
    {
        prefabs = new List<GameObject>();
        log = new List<string>();
        ModelMats.Clear();

        SortedSet<string> ids = new SortedSet<string>(Directory.GetDirectories(PolyModelRoot).Select(Path.GetFileName));
        foreach (string id in ids)
        {
            string fbxPath = Directory.GetFiles(PolyModelRoot + "/" + id, "*.fbx", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (id == "jacaranda_tree" && File.Exists(DecimatedJacaranda)) fbxPath = DecimatedJacaranda;
            if (fbxPath == null) continue;
            fbxPath = fbxPath.Replace('\\', '/');

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (modelAsset == null)
            {
                log.Add("PREFABWARN " + id + " could not load " + fbxPath);
                continue;
            }

            Dictionary<string, Dictionary<string, string>> groups = ScanModelTextures(id, out string texFolder); // tex folder from source model
            BuildModelMaterials(id, fbxPath, groups, log);

            GameObject holder = new GameObject(id);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            instance.name = id + "_src";
            instance.transform.SetParent(holder.transform, false);   // Keep the FBX root's imported scale/rotation.

            PruneLods(instance, id, log);
            if (KitModels.Contains(id)) PruneKit(instance, id, log);

            // Remap embedded FBX materials to generated URP materials.
            int remapped = 0, unmapped = 0;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null) { unmapped++; continue; }
                    if (ModelMats.TryGetValue(id + "|" + slots[i].name, out Material generated))
                    {
                        slots[i] = generated;
                        changed = true;
                        remapped++;
                    }
                    else
                    {
                        unmapped++;
                    }
                }
                if (changed) r.sharedMaterials = slots;
            }

            // Remove any imported cameras/lights; keep meshes only.
            foreach (Camera cam in instance.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(cam.gameObject);
            foreach (Light l in instance.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            long tris = 0;
            foreach (Renderer r in renderers)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                for (int sub = 0; sub < mesh.subMeshCount; sub++) tris += (long)(mesh.GetIndexCount(sub) / 3);
            }

            Physics.SyncTransforms();
            Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            foreach (Renderer r in renderers)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }

            string prefabPath = PrefabDir + "/" + id + ".prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(holder, prefabPath);
            UnityEngine.Object.DestroyImmediate(holder);
            if (saved == null)
            {
                log.Add("PREFABWARN " + id + " failed to save");
                continue;
            }
            prefabs.Add(saved);
            log.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "PREFAB {0} renderers={1} tris={2} mats(remap={3},unmapped={4}) bounds size=({5:F2},{6:F2},{7:F2}) center=({8:F2},{9:F2},{10:F2}) source={11}",
                id, renderers.Length, tris, remapped, unmapped,
                bounds.size.x, bounds.size.y, bounds.size.z, bounds.center.x, bounds.center.y, bounds.center.z, Path.GetFileName(fbxPath)));
        }
    }

    private static void PruneLods(GameObject instance, string id, List<string> log)
    {
        Regex lodRe = new Regex(@"_LOD(\d+)$");
        List<Renderer> renderers = instance.GetComponentsInChildren<Renderer>(true).ToList();
        Dictionary<string, List<(Renderer r, int lod)>> groups = new Dictionary<string, List<(Renderer, int)>>();
        foreach (Renderer r in renderers)
        {
            Match m = lodRe.Match(r.name);
            if (!m.Success) continue;
            int lod = int.Parse(m.Groups[1].Value);
            string baseName = r.name.Substring(0, m.Index);
            if (!groups.TryGetValue(baseName, out List<(Renderer, int)> list))
            {
                list = new List<(Renderer, int)>();
                groups[baseName] = list;
            }
            list.Add((r, lod));
        }
        int removed = 0;
        foreach (KeyValuePair<string, List<(Renderer r, int lod)>> kv in groups)
        {
            int minLod = kv.Value.Min(x => x.lod);
            foreach ((Renderer r, int lod) in kv.Value)
            {
                if (lod == minLod) continue;
                UnityEngine.Object.DestroyImmediate(r.gameObject);
                removed++;
            }
        }
        if (removed > 0) log.Add("LOD " + id + " removed " + removed + " lower-LOD renderers");
    }

    private static void PruneKit(GameObject instance, string id, List<string> log)
    {
        List<Renderer> renderers = instance.GetComponentsInChildren<Renderer>(true).ToList();
        if (renderers.Count < 4) return;

        if (KitFacadeBands.TryGetValue(id, out (float min, float max) band))
        {
            List<Renderer> keepBand = new List<Renderer>();
            foreach (Renderer r in renderers)
            {
                float cx = r.bounds.center.x;
                if (cx >= band.min && cx <= band.max) keepBand.Add(r);
            }
            if (keepBand.Count < 4) return;
            float bMin = keepBand.Min(r => r.bounds.min.x), bMax = keepBand.Max(r => r.bounds.max.x);
            HashSet<Renderer> bandKeep = new HashSet<Renderer>(keepBand);
            int bandRemoved = 0;
            foreach (Renderer r in renderers)
            {
                if (bandKeep.Contains(r)) continue;
                UnityEngine.Object.DestroyImmediate(r.gameObject);
                bandRemoved++;
            }
            log.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "KIT {0} band kept={1}/{2} removed={3} keepX=({4:F2}..{5:F2})", id, keepBand.Count, renderers.Count, bandRemoved, bMin, bMax));
            return;
        }

        List<(float min, float max, Renderer r)> spans = new List<(float, float, Renderer)>();
        foreach (Renderer r in renderers) spans.Add((r.bounds.min.x, r.bounds.max.x, r));
        spans.Sort((a, b) => a.min.CompareTo(b.min));

        List<List<(float min, float max, Renderer r)>> clusters = new List<List<(float, float, Renderer)>>();
        foreach (var sp in spans)
        {
            if (clusters.Count == 0 || sp.min > clusters[clusters.Count - 1].Max(x => x.max) + 0.05f)
            {
                clusters.Add(new List<(float, float, Renderer)> { sp });
            }
            else
            {
                clusters[clusters.Count - 1].Add(sp);
            }
        }

        // Connector pieces (bolts, brackets) sometimes float between the kit area and the assembled block.
        // The assembled block is the rightmost cluster; keep it and every cluster that overlaps its X range.
        List<(float min, float max, Renderer r)> keep = clusters[clusters.Count - 1];
        if (keep.Count < 2 || keep.Count >= spans.Count)
        {
            log.Add("KIT " + id + " not pruned (clusters=" + clusters.Count + " rightCount=" + keep.Count + " total=" + spans.Count + ")");
            return;
        }
        float keepMin = keep.Min(x => x.min), keepMax = keep.Max(x => x.max);
        HashSet<Renderer> keepSet = new HashSet<Renderer>(keep.Select(x => x.r));
        int removed = 0;
        foreach (Renderer r in renderers)
        {
            if (keepSet.Contains(r)) continue;
            UnityEngine.Object.DestroyImmediate(r.gameObject);
            removed++;
        }
        log.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "KIT {0} clusters={1} keptRight={2}/{3} removed={4} keepX=({5:F2}..{6:F2})",
            id, clusters.Count, keep.Count, spans.Count, removed, keepMin, keepMax));
    }

    // ------------------------------------------------------------------ catalog & scene

    private static CityArtCatalog BuildCatalog(List<Material> worldMaterials, List<GameObject> prefabs)
    {
        CityArtCatalog catalog = AssetDatabase.LoadAssetAtPath<CityArtCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<CityArtCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        catalog.materials = worldMaterials.ToArray();
        catalog.prefabs = prefabs.ToArray();

        List<Texture2D> skies = new List<Texture2D>();
        if (Directory.Exists(PolyHdriRoot))
        {
            foreach (string file in Directory.GetFiles(PolyHdriRoot, "*.hdr").OrderBy(x => x))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ToAssetPath(file));
                if (tex != null) skies.Add(tex);
                else Log("WARN HDRI failed to load " + file);
            }
        }
        catalog.skies = skies.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Log("catalog skies: " + string.Join(",", skies.Select(s => s.name)));
        return catalog;
    }
}
