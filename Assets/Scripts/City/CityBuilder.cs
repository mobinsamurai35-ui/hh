using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the whole city and the gameplay rig on Play: the dense 140 x 140 m core here,
/// and the other 96 blocks through CityDistricts.
/// With the free CC0 library (AmbientCG + PolyHaven) in Assets/Art it uses real materials, props and skies,
/// looked up through Resources "Generated/CityArtCatalog". Without it, plain colours stand in.
/// </summary>
public sealed class CityBuilder : MonoBehaviour
{
    private enum TimePreset { Sunset, Night }

    [SerializeField] private TimePreset preset = TimePreset.Sunset;
    [SerializeField] private int seed = 1010;
    [Tooltip("Turn off to build only the core street, for quick tests.")]
    [SerializeField] private bool buildWholeCity = true;

    [Header("Optional overrides (auto-loaded from the CC0 catalog when empty)")]
    [SerializeField] private GameObject[] towerPrefabs;
    [SerializeField] private GameObject lampPrefab;
    [SerializeField] private GameObject cratePrefab;
    [SerializeField] private GameObject containerPrefab;

    private const float Half = 70f;

    // The park sits behind the west sidewalk, clear of both traffic lanes.
    private const float ParkX = -13.5f;
    private const float ParkStartZ = -9f;                  // The fountain; the park runs north from here.
    private const float ParkMinZ = ParkStartZ - 2.5f;
    private const float ParkMaxZ = ParkStartZ + 24f;
    private const float ParkSetback = 5f;                  // Buildings beside the park move back this far.

    // Decal atlases (AmbientCG RoadLines019A / GraffitiSet001), measured from the 2K packed textures.
    private static readonly Rect UvLineStripes = new Rect(0.675f, 0.012f, 0.31f, 0.31f);   // horizontal bars
    private static readonly Rect UvLineArrow = new Rect(0.556f, 0.688f, 0.058f, 0.283f);  // straight arrow
    private static readonly Rect UvLineHatch = new Rect(0.006f, 0.008f, 0.316f, 0.312f);  // diagonal hatch
    private static readonly Rect UvWalker = new Rect(0.02f, 0.02f, 0.96f, 0.96f);         // RoadLines035B

    private readonly Dictionary<(Material, int), List<CombineInstance>> batches =
        new Dictionary<(Material, int), List<CombineInstance>>();
    private readonly Dictionary<string, Material> fallbackMats = new Dictionary<string, Material>();
    private readonly List<UnityEngine.Object> generated = new List<UnityEngine.Object>();
    private readonly Dictionary<(int, int, int, int), Mesh> boxMeshes = new Dictionary<(int, int, int, int), Mesh>();
    private readonly Dictionary<(int, int, int, int, bool), Mesh> quadMeshes = new Dictionary<(int, int, int, int, bool), Mesh>();
    private readonly List<ReflectionProbe> probes = new List<ReflectionProbe>();
    private readonly HashSet<string> missingLogged = new HashSet<string>();

    private CityArtCatalog art;
    private Transform world;
    private Mesh cube;
    private Mesh cylinder;
    private Mesh capsule;
    private int playerLayer;
    private int enemyLayer;
    private int batchCount;
    private int placedPrefabs;

    // Art sets resolved from the catalog (fall back to plain URP Lit colours if the catalog is absent).
    private Material asphalt, puddle, sidewalk, curb, concrete, grass, mullion, roofMetal;
    private Material paintWhite, paintYellow, plazaStone, counterStone, glassStore, glassShop, trimStone, plinthStone;
    private Material glassBlue, glassGreen, glassDark;
    private Material lobbyGlow, neonTeal, neonPink, lampGlow, crateWood, containerRed;
    private Material[] facadeMats, podiumMats, lobbyMats, shopMats, glassSet, backMats;

    private void Awake()
    {
        playerLayer = LayerMask.NameToLayer("Player");
        enemyLayer = LayerMask.NameToLayer("Enemy");
        if (playerLayer < 0 || enemyLayer < 0)
        {
            Debug.LogError("Add 'Player' and 'Enemy' layers (or use Lamplit > Build Vertical Slice Scene).", this);
            return;
        }

        UnityEngine.Random.InitState(seed);
        world = new GameObject("City").transform;
        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");

        art = Resources.Load<CityArtCatalog>("Generated/CityArtCatalog");
        if (art == null)
        {
            Debug.LogWarning("[DenseSlice] CityArtCatalog missing - run Lamplit > Art Pipeline + Rebuild Scene. Using fallback colours.");
        }

        CreateMaterials();
        BuildStreet();
        BuildPark();
        BuildSkyline();
        BuildLamps();
        BuildStreetProps();
        FlushBatches();
        PropLod.OptimizeChildren(world);   // Before the districts, which bring their own LODGroups.
        if (buildWholeCity)
        {
            new GameObject("KingPalace").AddComponent<KingPalace>();
            new GameObject("DistrictAir").AddComponent<DistrictAir>();
            new CityDistricts(world, generated, seed, asphalt, puddle, paintWhite, paintYellow)
            {
                Library = CityBuildingLibrary.Load()
            }.Build();
        }
        else
        {
            BuildBounds();
        }

        BuildLighting();
        SpawnGameplay();

        foreach (string miss in missingLogged)
        {
            Debug.LogWarning("[DenseSlice] missing art: " + miss);
        }

        Debug.Log(string.Format("[DenseSlice] built: catalog={0} batches={1} prefabsPlaced={2} fallbackMats={3} missing={4}",
            art != null ? "yes" : "no", batchCount, placedPrefabs, fallbackMats.Count, missingLogged.Count));
    }

    private IEnumerator Start()
    {
        yield return null;   // Let AtmosphereAndWeather apply the HDRI sky before capturing reflections.
        DynamicGI.UpdateEnvironment();
        foreach (ReflectionProbe probe in probes)
        {
            probe.RenderProbe();
        }
    }

    private void OnDestroy()
    {
        foreach (UnityEngine.Object asset in generated)
        {
            Destroy(asset);
        }

        foreach (Mesh mesh in boxMeshes.Values) if (mesh != null) Destroy(mesh);
        foreach (Mesh mesh in quadMeshes.Values) if (mesh != null) Destroy(mesh);
    }

    // ---------------------------------------------------------------- Catalog and fallback materials

    private Material Mat(Color color, float metallic, float smoothness, float glow = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.defaultShader : null;
        }
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material material = new Material(shader);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (glow > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * glow);
        }

        generated.Add(material);
        return material;
    }

    /// <summary>Catalog material by name; a cached plain URP Lit stand-in if the catalog entry is missing.</summary>
    private Material M(string name)
    {
        if (art != null)
        {
            Material catalogMat = art.Mat(name);
            if (catalogMat != null) return catalogMat;
        }

        if (missingLogged.Add("mat:" + name))
        {
            Debug.LogWarning("[DenseSlice] catalog material missing: " + name);
        }

        if (!fallbackMats.TryGetValue(name, out Material fallback))
        {
            Color tint = name.Contains("Glass") ? new Color(0.1f, 0.2f, 0.3f)
                : name.Contains("Emit") ? new Color(1f, 0.75f, 0.45f)
                : name.Contains("Asphalt") ? new Color(0.1f, 0.1f, 0.11f)
                : new Color(0.42f, 0.42f, 0.44f);
            fallback = Mat(tint, name.Contains("Glass") ? 0.8f : 0.1f, name.Contains("Glass") ? 0.9f : 0.35f, name.Contains("Emit") ? 2f : 0f);
            fallback.name = name;
            fallbackMats[name] = fallback;
        }

        return fallback;
    }

    /// <summary>Null (no fallback quad) when a decal material was not generated.</summary>
    private Material DecalMat(string name)
    {
        Material mat = art != null ? art.Mat(name) : null;
        if (mat == null)
        {
            if (missingLogged.Add("mat:" + name)) Debug.LogWarning("[DenseSlice] catalog material missing: " + name);
        }
        return mat;
    }

    private Material First(string[] names)
    {
        if (art != null)
        {
            foreach (string name in names)
            {
                Material mat = art.Mat(name);
                if (mat != null) return mat;
            }
        }
        return M(names[0]);
    }

    /// <summary>Duplicate of a catalog material with a tint multiplier (kept out of the asset).</summary>
    private Material Tinted(string name, Color tint, float smoothness = -1f, float metallic = -1f)
    {
        Material source = M(name);
        Material copy = new Material(source) { name = source.name + "_Tint" };
        copy.SetColor("_BaseColor", source.GetColor("_BaseColor") * tint);
        if (smoothness >= 0f) copy.SetFloat("_Smoothness", smoothness);
        if (metallic >= 0f) copy.SetFloat("_Metallic", metallic);
        generated.Add(copy);
        return copy;
    }

    private void CreateMaterials()
    {
        asphalt = M("Asphalt");
        puddle = M("Puddle");
        sidewalk = First(new[] { "PH_concrete_pavement", "AC_PavingStones081", "SolidConcrete" });
        curb = M("SolidCurb");
        concrete = M("SolidConcrete");
        // The photo is autumn brown. This street is the one that never died, so its grass is green.
        CitySurfaces surfaces = new CitySurfaces();
        grass = surfaces.Has(CitySurfaces.Ground)
            ? Tinted(CitySurfaces.Ground, surfaces.Tone(CitySurfaces.Ground, new Color(0.17f, 0.29f, 0.13f)))
            : Mat(new Color(0.1f, 0.2f, 0.11f), 0f, 0.1f);
        mullion = M("SolidMullion");
        roofMetal = M("SolidRoofMetal");
        paintWhite = M("SolidPaintWhite");
        paintYellow = Mat(new Color(0.88f, 0.63f, 0.07f), 0f, 0.55f);   // lane edge paint that has no atlas cell
        plazaStone = First(new[] { "PH_concrete_pavers_02", "PH_grey_cartago_02", "PH_concrete_pavement" });
        counterStone = First(new[] { "AC_Terrazzo013", "AC_Marble012" });
        trimStone = First(new[] { "PH_grey_cartago_02", "PH_concrete_pavement" });
        plinthStone = First(new[] { "PH_concrete_wall_008", "PH_grey_cartago_02" });
        glassStore = First(new[] { "GlassDark", "AC_Facade006", "GlassBlue" });
        glassShop = First(new[] { "GlassGreen", "GlassBlue", "GlassDark" });
        glassBlue = M("GlassBlue");
        glassGreen = M("GlassGreen");
        glassDark = M("GlassDark");
        glassSet = new[] { glassBlue, glassGreen, glassDark };
        lobbyGlow = M("EmitWarm");
        neonTeal = M("EmitTeal");
        neonPink = M("EmitPink");
        lampGlow = M("EmitLamp");
        crateWood = M("SolidCrate");
        containerRed = M("SolidContainer");

        facadeMats = new[]
        {
            M("AC_Facade006"), M("AC_Facade024A"), M("GlassBlue"), M("GlassDark"), M("GlassGreen"),
            First(new[] { "PH_concrete_tile_facade" }), First(new[] { "PH_rectangular_facade_tiles_02" }),
            First(new[] { "AC_Bricks066", "PH_brick_wall_02" }), First(new[] { "PH_concrete_wall_008" })
        };
        podiumMats = new[]
        {
            M("AC_PaintedPlaster017"), M("PH_concrete_wall_008"), M("AC_Marble016"), M("AC_Tiles107"),
            M("AC_Tiles074"), M("AC_Bricks066"), M("PH_brick_wall_02"), M("PH_grey_cartago_02"), M("PH_concrete_pavement")
        };
        lobbyMats = new[]
        {
            M("AC_Marble016"), M("AC_Marble012"), M("AC_Tiles107"), M("PH_long_white_tiles"), M("AC_WoodFloor051"),
            M("PH_dark_paneled_wood"), M("PH_herringbone_parquet"), M("AC_PaintedPlaster017")
        };
        shopMats = new[]
        {
            M("PH_dark_paneled_wood"), M("AC_WoodFloor051"), M("AC_Tiles074"), M("PH_herringbone_parquet"),
            M("AC_Marble012"), M("PH_long_white_tiles"), M("AC_Terrazzo013")
        };
        backMats = new[] { facadeMats[0], facadeMats[1], facadeMats[5], facadeMats[6], facadeMats[7], facadeMats[8] };
    }

    // ---------------------------------------------------------------- Procedural meshes and batching

    private const float UvSentinel = -1f;

    private static float UvMul(Material material)
    {
        if (material == null) return 0.5f;
        switch (material.name)
        {
            case "AC_Facade006":
            case "GlassBlue":
            case "GlassGreen":
            case "GlassDark":
            case "AC_Facade024A":
                return 0.55f;
            case "PH_concrete_tile_facade":
            case "PH_rectangular_facade_tiles_02":
            case "PH_brick_wall_02":
            case "PH_concrete_wall_008":
                return 0.45f;
            case "Asphalt":
                return 0.55f;
            case "PH_concrete_pavement":
            case "PH_concrete_pavers_02":
            case "AC_PavingStones081":
            case "PH_clean_asphalt":
            case "PH_asphalt_02":
            case "AC_Asphalt031":
                return 0.5f;
            case "PH_leafy_grass":
            case "PH_aerial_grass_rock":
                return 0.6f;
            case "PH_grey_cartago_02":
            case "AC_Marble012":
            case "AC_Marble016":
            case "AC_Terrazzo013":
            case "PH_dark_paneled_wood":
            case "PH_herringbone_parquet":
            case "PH_long_white_tiles":
                return 0.45f;
            default:
                return 0.5f;
        }
    }

    /// <summary>Axis-aligned box mesh whose UVs are the world size in metres (times uvMul), so 2K textures tile evenly on any box size.</summary>
    private Mesh GetBoxMesh(Vector3 size, float uvMul)
    {
        (int, int, int, int) key = (
            Mathf.Max(1, Mathf.RoundToInt(size.x * 50f)),
            Mathf.Max(1, Mathf.RoundToInt(size.y * 50f)),
            Mathf.Max(1, Mathf.RoundToInt(size.z * 50f)),
            Mathf.RoundToInt(uvMul * 100f));
        if (boxMeshes.TryGetValue(key, out Mesh cached)) return cached;

        float sx = key.Item1 / 50f, sy = key.Item2 / 50f, sz = key.Item3 / 50f;
        float mul = key.Item4 / 100f;
        float hx = sx * 0.5f, hy = sy * 0.5f, hz = sz * 0.5f;

        Mesh mesh = new Mesh { name = "BoxMesh" };
        List<Vector3> verts = new List<Vector3>(24);
        List<Vector3> normals = new List<Vector3>(24);
        List<Vector2> uvs = new List<Vector2>(24);
        List<int> tris = new List<int>(36);

        void Face(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 n, Vector3 uDir, Vector3 vDir)
        {
            int i = verts.Count;
            verts.Add(bl); verts.Add(br); verts.Add(tr); verts.Add(tl);
            normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(new Vector2(Vector3.Dot(bl, uDir), Vector3.Dot(bl, vDir)) * mul);
            uvs.Add(new Vector2(Vector3.Dot(br, uDir), Vector3.Dot(br, vDir)) * mul);
            uvs.Add(new Vector2(Vector3.Dot(tr, uDir), Vector3.Dot(tr, vDir)) * mul);
            uvs.Add(new Vector2(Vector3.Dot(tl, uDir), Vector3.Dot(tl, vDir)) * mul);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        Vector3 ux = Vector3.right, uy = Vector3.up, uz = Vector3.forward;
        Face(new Vector3(hx, -hy, hz), new Vector3(hx, -hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, hy, hz), ux, -uz, uy);
        Face(new Vector3(-hx, -hy, -hz), new Vector3(-hx, -hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy, -hz), -ux, uz, uy);
        Face(new Vector3(-hx, hy, hz), new Vector3(hx, hy, hz), new Vector3(hx, hy, -hz), new Vector3(-hx, hy, -hz), uy, ux, -uz);
        Face(new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz), new Vector3(-hx, -hy, hz), -uy, ux, uz);
        Face(new Vector3(-hx, -hy, hz), new Vector3(hx, -hy, hz), new Vector3(hx, hy, hz), new Vector3(-hx, hy, hz), uz, ux, uy);
        Face(new Vector3(hx, -hy, -hz), new Vector3(-hx, -hy, -hz), new Vector3(-hx, hy, -hz), new Vector3(hx, hy, -hz), -uz, -ux, uy);

        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        boxMeshes[key] = mesh;
        generated.Add(mesh);
        return mesh;
    }

    /// <summary>Unit quad for decals: horizontal = XZ facing +Y (u→+X, v→+Z); vertical = XY facing +Z (u→+X, v→+Y).</summary>
    private Mesh GetQuadMesh(Rect uv, bool vertical)
    {
        (int, int, int, int, bool) key = (
            Mathf.RoundToInt(uv.xMin * 1000f), Mathf.RoundToInt(uv.yMin * 1000f),
            Mathf.RoundToInt(uv.xMax * 1000f), Mathf.RoundToInt(uv.yMax * 1000f), vertical);
        if (quadMeshes.TryGetValue(key, out Mesh cached)) return cached;

        Mesh mesh = new Mesh { name = "DecalQuad" };
        if (!vertical)
        {
            mesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
        }
        else
        {
            mesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) });
            mesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        }
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateBounds();
        quadMeshes[key] = mesh;
        generated.Add(mesh);
        return mesh;
    }

    private void BatchMesh(Mesh mesh, Vector3 center, Quaternion rotation, Vector3 scale, Material material)
    {
        (Material, int) key = (material, Mathf.FloorToInt(center.z / 35f));
        if (!batches.TryGetValue(key, out List<CombineInstance> list))
        {
            list = new List<CombineInstance>();
            batches.Add(key, list);
        }

        list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(center, rotation, scale) });
    }

    private void Box(Vector3 center, Vector3 size, Material material, float uvMul = UvSentinel)
    {
        if (uvMul <= 0f) uvMul = UvMul(material);
        BatchMesh(GetBoxMesh(size, uvMul), center, Quaternion.identity, Vector3.one, material);
    }

    private void Solid(Vector3 center, Vector3 size, Material material, float uvMul = UvSentinel)
    {
        Box(center, size, material, uvMul);
        Blocker(center, size);
    }

    private void Blocker(Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject("Collider");
        go.transform.SetParent(world, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    private void PillarBlocker(Vector3 floorPoint, float radius, float height)
    {
        GameObject go = new GameObject("PillarCollider");
        go.transform.SetParent(world, false);
        go.transform.position = floorPoint + Vector3.up * (height * 0.5f);
        CapsuleCollider collider = go.AddComponent<CapsuleCollider>();
        collider.radius = radius;
        collider.height = height;
        collider.direction = 1;
    }

    private void FlatDecal(string matName, Vector3 center, float width, float length, Rect uv, float yaw = 0f)
    {
        Material material = DecalMat(matName);
        if (material == null) return;
        BatchMesh(GetQuadMesh(uv, false), center, Quaternion.Euler(0f, yaw, 0f), new Vector3(width, 1f, length), material);
    }

    /// <summary>Vertical decal facing +Z at yaw 0 (east buildings face −X with yaw −90, west +X with yaw +90).</summary>
    private void WallDecal(string matName, Vector3 center, float width, float height, float yaw, Rect uv)
    {
        Material material = DecalMat(matName);
        if (material == null) return;
        BatchMesh(GetQuadMesh(uv, true), center, Quaternion.Euler(0f, yaw, 0f), new Vector3(width, height, 1f), material);
    }

    private void FlushBatches()
    {
        batchCount = 0;
        foreach (KeyValuePair<(Material, int), List<CombineInstance>> batch in batches)
        {
            // CombineMeshes keeps the sub-mesh per instance only with mergeSubMeshes=false; all instances share one mesh+material so merge is fine.
            Mesh mesh = new Mesh { name = "Batch_" + batch.Key.Item1.name + "_" + batch.Key.Item2, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(batch.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            generated.Add(mesh);

            GameObject go = new GameObject("Batch_" + batch.Key.Item1.name + "_" + batch.Key.Item2, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(world, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer view = go.GetComponent<MeshRenderer>();
            view.sharedMaterial = batch.Key.Item1;
            if (IsFlat(batch.Key.Item1)) view.shadowCastingMode = ShadowCastingMode.Off;
            if (batch.Key.Item1.name.StartsWith("Decal_")) view.shadowCastingMode = ShadowCastingMode.Off;
            batchCount++;
        }

        batches.Clear();
    }

    /// <summary>Road paint, ground slabs and glowing panels have nothing to cast a shadow on.</summary>
    private bool IsFlat(Material material)
    {
        return material == asphalt || material == puddle || material == concrete || material == curb ||
               material == paintWhite || material == paintYellow || material == lobbyGlow ||
               material == lampGlow || material == sidewalk || material == plazaStone || material == grass ||
               material == neonPink || material == neonTeal;
    }

    // ---------------------------------------------------------------- Catalog prefab helpers

    private bool TryPrefab(string id, out GameObject prefab)
    {
        prefab = null;
        if (id == "street_lamp_01" && lampPrefab != null) { prefab = lampPrefab; return true; }
        if (id == "container_override" && containerPrefab != null) { prefab = containerPrefab; return true; }
        if (id == "crate_override" && cratePrefab != null) { prefab = cratePrefab; return true; }
        prefab = art != null ? art.Prefab(id) : null;
        if (prefab == null)
        {
            if (missingLogged.Add("prefab:" + id)) Debug.LogWarning("[DenseSlice] catalog prefab missing: " + id);
            return false;
        }
        return true;
    }

    private static Bounds CombinedBounds(GameObject root, out bool any)
    {
        Bounds bounds = new Bounds();
        any = false;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            if (!any)
            {
                bounds = renderer.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }
        return bounds;
    }

    private void AddPropBlocker(Bounds bounds, float inset = 0.9f)
    {
        GameObject go = new GameObject("PropBlocker");
        go.transform.SetParent(world, false);
        go.transform.position = bounds.center;
        go.AddComponent<BoxCollider>().size = new Vector3(bounds.size.x * inset, Mathf.Max(0.25f, bounds.size.y * inset), bounds.size.z * inset);
    }

    /// <summary>Instantiates a catalog prefab so its combined bounds stand on floorPoint (bottom-centre aligned).</summary>
    private GameObject P(string id, Vector3 floorPoint, float yaw = 0f, float scale = 1f, bool collide = false)
    {
        if (!TryPrefab(id, out GameObject prefab)) return null;
        placedPrefabs++;
        GameObject go = Instantiate(prefab, world);
        go.name = id;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        go.transform.position = floorPoint;

        Bounds bounds = CombinedBounds(go, out bool any);
        if (any)
        {
            Vector3 shift = new Vector3(floorPoint.x - bounds.center.x, floorPoint.y - bounds.min.y, floorPoint.z - bounds.center.z);
            go.transform.position += shift;
            bounds.center += shift;
            if (collide) AddPropBlocker(bounds);
        }
        return go;
    }

    /// <summary>Same as P() but reports the world bounds after placement (used for sign placement and colliders).</summary>
    private GameObject PAt(string id, Vector3 floorPoint, float yaw, float scale, out Bounds bounds, bool collide = false)
    {
        bounds = new Bounds(floorPoint, Vector3.zero);
        if (!TryPrefab(id, out GameObject prefab)) return null;
        placedPrefabs++;
        GameObject go = Instantiate(prefab, world);
        go.name = id;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        go.transform.position = floorPoint;
        bounds = CombinedBounds(go, out bool any);
        if (any)
        {
            Vector3 shift = new Vector3(floorPoint.x - bounds.center.x, floorPoint.y - bounds.min.y, floorPoint.z - bounds.center.z);
            go.transform.position += shift;
            bounds.center += shift;
            if (collide) AddPropBlocker(bounds);
        }
        return go;
    }

    /// <summary>
    /// Fits a facade kit prefab into a world-space building slot (sizeWorld = depth X, height Y, frontage Z).
    /// The holder is rotated yaw so the kit's local X (frontage) runs along the street and its local Z (depth) runs into the block.
    /// Returns with worldBounds = the slot volume; false when the prefab is missing.
    /// </summary>
    private bool FloorHero(string id, Vector3 slotBottomCenter, Vector3 sizeWorld, float yaw, out Bounds worldBounds)
    {
        worldBounds = new Bounds(slotBottomCenter + Vector3.up * sizeWorld.y * 0.5f, sizeWorld);
        if (!TryPrefab(id, out GameObject prefab)) return false;

        placedPrefabs++;
        GameObject holder = new GameObject(id);
        holder.transform.SetParent(world, false);
        holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        GameObject instance = Instantiate(prefab, holder.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        Bounds local = new Bounds();
        bool any = false;
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer is ParticleSystemRenderer) continue;
            Bounds wb = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 lp = holder.transform.InverseTransformPoint(corner);
                if (!any) { local = new Bounds(lp, Vector3.zero); any = true; }
                else local.Encapsulate(lp);
            }
        }

        if (!any)
        {
            Destroy(holder);
            return false;
        }

        // Holder local X → frontage (world Z), local Y → up, local Z → depth (world X).
        Vector3 scale = new Vector3(
            sizeWorld.z / Mathf.Max(0.01f, local.size.x),
            sizeWorld.y / Mathf.Max(0.01f, local.size.y),
            sizeWorld.x / Mathf.Max(0.01f, local.size.z));
        Vector3 localBottomCenter = new Vector3(local.center.x * scale.x, local.min.y * scale.y, local.center.z * scale.z);
        holder.transform.localScale = scale;
        holder.transform.position = slotBottomCenter - holder.transform.rotation * localBottomCenter;
        Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[DenseSlice] hero {0}: prefab local size=({1:F1},{2:F1},{3:F1}) scale=({4:F2},{5:F2},{6:F2}) yaw={7}", id, local.size.x, local.size.y, local.size.z, scale.x, scale.y, scale.z, yaw));
        return true;
    }

    // ---------------------------------------------------------------- Prefab helpers

    private Material Pick(Material[] set, ref int last)
    {
        if (set == null || set.Length == 0) return concrete;
        int idx = UnityEngine.Random.Range(0, set.Length);
        if (set.Length > 1 && idx == last) idx = (idx + 1 + UnityEngine.Random.Range(0, set.Length - 1)) % set.Length;
        last = idx;
        return set[idx];
    }

    /// <summary>Instantiates a catalog prefab at its authored pivot (trees, posts) with an optional bounds collider.</summary>
    private GameObject PRaw(string id, Vector3 rootPosition, float yaw, float scale, bool collide = false)
    {
        if (!TryPrefab(id, out GameObject prefab)) return null;
        placedPrefabs++;
        GameObject go = Instantiate(prefab, world);
        go.name = id;
        go.transform.position = rootPosition;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        if (collide)
        {
            Bounds bounds = CombinedBounds(go, out bool any);
            if (any) AddPropBlocker(bounds);
        }
        return go;
    }

    /// <summary>Batched built-in cylinder (axis Y, height/radius in metres).</summary>
    private void Cyl(Vector3 center, float radius, float height, Material material, float yaw = 0f)
    {
        BatchMesh(cylinder, center, Quaternion.Euler(0f, yaw, 0f), new Vector3(radius * 2f, height * 0.5f, radius * 2f), material);
    }

    private void PointLight(Vector3 position, Color color, float intensity, float range)
    {
        GameObject go = new GameObject("PointLight");
        go.transform.SetParent(world, false);
        go.transform.position = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = preset == TimePreset.Night ? intensity * 1.3f : intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    private static readonly Rect UvFull = new Rect(0f, 0f, 1f, 1f);

    private static Rect GraffitiCell(int index)
    {
        int cell = ((index % 16) + 16) % 16;
        int cx = cell % 4, cy = cell / 4;
        return new Rect(cx * 0.25f + 0.012f, cy * 0.25f + 0.012f, 0.226f, 0.226f);
    }

    /// <summary>Override path: stretches a user prefab into a slot and disables its colliders.</summary>
    private void FitPrefab(GameObject prefab, Vector3 bottom, Vector3 size)
    {
        GameObject instance = Instantiate(prefab, bottom, Quaternion.identity, world);
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = CombinedBounds(instance, out bool any);
            if (any)
            {
                Vector3 ratio = new Vector3(size.x / Mathf.Max(0.01f, bounds.size.x),
                    size.y / Mathf.Max(0.01f, bounds.size.y), size.z / Mathf.Max(0.01f, bounds.size.z));
                instance.transform.localScale = Vector3.Scale(instance.transform.localScale, ratio);
                bounds = CombinedBounds(instance, out any);
                instance.transform.position += bottom - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
        }
        foreach (Collider existing in instance.GetComponentsInChildren<Collider>()) existing.enabled = false;
        Blocker(bottom + Vector3.up * (size.y * 0.5f), size);
    }

    /// <summary>
    /// Places a kit strip (multi-storey facade columns) flush on the street face of a slot.
    /// The kit's local Z=0 wall plane aligns with the facade plane; features at -Z protrude toward the street.
    /// </summary>
    private bool PlaceFacadeHero(string id, float side, float inner, float zCenter, float width, float height, float depth)
    {
        if (!TryPrefab(id, out GameObject prefab)) return false;
        placedPrefabs++;
        GameObject go = Instantiate(prefab, world);
        go.name = id + "_hero";
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        Physics.SyncTransforms();
        Bounds b = CombinedBounds(go, out bool any);
        if (!any || b.size.x < 0.5f)
        {
            Destroy(go);
            return false;
        }

        // Local -Z (facade front) must face the street: east buildings (street at -X) yaw +90, west buildings yaw -90.
        float yaw = side > 0f ? 90f : -90f;
        float sX = (width * 0.985f) / b.size.x;
        float sY = (height * 0.9f) / b.size.y;
        float sZ = Mathf.Min(1f, 1.3f / Mathf.Max(0.1f, b.size.z));
        // Back plane of the strip sits on the body face (inner + 0.45) so nothing protrudes behind it.
        float px = side * (inner + 0.45f - b.max.z * sZ);
        float pz = zCenter + side * b.center.x * sX;
        float py = -b.min.y * sY + 0.02f;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = new Vector3(sX, sY, sZ);
        go.transform.position = new Vector3(px, py, pz);
        Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[DenseSlice] hero {0}: kit=({1:F1},{2:F1},{3:F1}) scale=({4:F2},{5:F2},{6:F2}) pos=({7:F1},{8:F1},{9:F1})",
            id, b.size.x, b.size.y, b.size.z, sX, sY, sZ, px, py, pz));
        return true;
    }

    /// <summary>Hero tower: kit strip on the street face + body behind it, side bands and rooftop plant.</summary>
    private bool BuildHeroTower(string id, float side, float inner, float zCenter, float width, float height, float depth, string bodyMatName)
    {
        if (!PlaceFacadeHero(id, side, inner, zCenter, width, height, depth)) return false;
        float bodyDepth = depth - 0.45f;
        Vector3 bodyCenter = new Vector3(side * (inner + 0.45f + bodyDepth * 0.5f), 0f, zCenter);
        Material bodyMat = M(bodyMatName);
        Box(bodyCenter + Vector3.up * (height * 0.5f), new Vector3(bodyDepth, height, width), bodyMat);

        for (float y = 4.5f; y <= height - 1f; y += 3.6f)
        {
            Box(bodyCenter + new Vector3(0f, y, width * 0.5f + 0.02f), new Vector3(bodyDepth + 0.12f, 0.2f, 0.16f), mullion);
            Box(bodyCenter + new Vector3(0f, y, -width * 0.5f - 0.02f), new Vector3(bodyDepth + 0.12f, 0.2f, 0.16f), mullion);
        }
        for (int k = 1; k <= 4; k++)
        {
            float x = bodyCenter.x - bodyDepth * 0.5f + bodyDepth * k / 5f;
            Box(new Vector3(x, height * 0.5f, zCenter + width * 0.5f + 0.05f), new Vector3(0.16f, Mathf.Max(1f, height - 4.5f), 0.2f), mullion);
            Box(new Vector3(x, height * 0.5f, zCenter - width * 0.5f - 0.05f), new Vector3(0.16f, Mathf.Max(1f, height - 4.5f), 0.2f), mullion);
        }

        PointLight(new Vector3(side * (inner - 0.9f), 3.8f, zCenter), new Color(1f, 0.72f, 0.45f), 26f, 14f);
        DressTowerRoof(bodyCenter, bodyDepth, width, height, -side, true);
        return true;
    }

    // ---------------------------------------------------------------- Street and park

    private void BuildStreet()
    {
        Solid(new Vector3(0f, -0.55f, 0f), new Vector3(150f, 1f, 150f), concrete);
        Solid(new Vector3(0f, -0.5f, 0f), new Vector3(14f, 1f, Half * 2f), asphalt);

        foreach (float side in new[] { -1f, 1f })
        {
            Solid(new Vector3(side * 9f, -0.35f, 0f), new Vector3(4f, 1f, Half * 2f), sidewalk, 0.42f);
            Solid(new Vector3(side * 7.15f, -0.32f, 0f), new Vector3(0.3f, 1f, Half * 2f), curb);

            // Continuous white edge line, dashed lane divider and double yellow centre line.
            Box(new Vector3(side * 6.35f, 0.006f, 0f), new Vector3(0.15f, 0.012f, 138f), paintWhite, 1f);
            for (float z = -66f; z <= 66f; z += 9f)
            {
                Box(new Vector3(side * 3.3f, 0.006f, z), new Vector3(0.15f, 0.012f, 3f), paintWhite, 1f);
            }
            Box(new Vector3(side * 0.15f, 0.006f, 0f), new Vector3(0.12f, 0.012f, 138f), paintYellow, 1f);

            // Zebra crossings at z = -42 and z = 18.
            foreach (float z in new[] { -42f, 18f })
            {
                for (float x = -6f; x <= 6.01f; x += 1.5f)
                {
                    Box(new Vector3(x, 0.008f, z), new Vector3(0.7f, 0.012f, 2.8f), paintWhite, 1f);
                }
            }
        }

        // Road-marking atlas (yellow): transverse waiting bars beside the crossings, lane arrows, hatched islands.
        foreach (float z in new[] { -42f, 18f })
        {
            foreach (float side in new[] { -1f, 1f })
            {
                FlatDecal("Decal_RoadLines019A", new Vector3(side * 5.3f, 0.013f, z + 4.6f), 1.5f, 3.1f, UvLineStripes, 0f);
            }
        }
        foreach (float x in new[] { -5.1f, -1.85f, 1.85f, 5.1f })
        {
            FlatDecal("Decal_RoadLines019A", new Vector3(x, 0.013f, x < 0f ? -27f : 30f), 0.8f, 3.8f, UvLineArrow, 0f);
        }
        FlatDecal("Decal_RoadLines019A", new Vector3(-5.5f, 0.013f, -10f), 1.25f, 5.0f, UvLineHatch, 0f);
        FlatDecal("Decal_RoadLines019A", new Vector3(5.4f, 0.013f, 8f), 1.25f, 5.0f, UvLineHatch, 0f);

        // Crossing walker icons from RoadLines035B at both kerb ends of each crossing.
        foreach (float z in new[] { -42f, 18f })
        {
            foreach (float side in new[] { -1f, 1f })
            {
                FlatDecal("Decal_RoadLines035B", new Vector3(side * 6.1f, 0.014f, z), 1.15f, 1.6f, UvWalker, 0f);
            }
        }

        // Manhole covers (cutout decal with normal map).
        float[,] manholes =
        {
            { 1.6f, -52f }, { -2.1f, -37f }, { 3.6f, -24f }, { -4.2f, -12f }, { 1.2f, 6f },
            { -1.7f, 21f }, { 4.4f, 35f }, { -3.4f, 49f }, { 0.4f, -30f }, { -0.8f, 40f }
        };
        for (int i = 0; i < manholes.GetLength(0); i++)
        {
            FlatDecal("Decal_ManholeCover001", new Vector3(manholes[i, 0], 0.014f, manholes[i, 1]), 0.95f, 0.95f, UvFull, i * 37f);
        }

        // Rain puddles (Puddle material glints under the lamps; AtmosphereAndWeather picks it up by name).
        for (int i = 0; i < 32; i++)
        {
            Vector3 p = new Vector3(UnityEngine.Random.Range(-5.6f, 5.6f), 0.006f, UnityEngine.Random.Range(-66f, 66f));
            float rx = UnityEngine.Random.Range(0.5f, 1.5f);
            float rz = UnityEngine.Random.Range(0.8f, 2.4f);
            BatchMesh(cylinder, p, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 180f), 0f), new Vector3(rx * 2f, 0.004f, rz * 2f), puddle);
        }
    }

    private static bool BesidePark(float side, float fromZ, float toZ)
    {
        return side < 0f && toZ > ParkMinZ && fromZ < ParkMaxZ;
    }

    private void BuildPark()
    {
        float midZ = (ParkMinZ + ParkMaxZ) * 0.5f;
        float lenZ = ParkMaxZ - ParkMinZ;
        // Raised lawn (solid so the player walks at sidewalk height) with stone kerb edging.
        Solid(new Vector3(ParkX, -0.35f, midZ), new Vector3(ParkSetback, 1f, lenZ), grass, 0.55f);
        Box(new Vector3(-11.06f, 0.17f, midZ), new Vector3(0.18f, 0.1f, lenZ), curb);
        Box(new Vector3(ParkX, 0.17f, ParkMinZ + 0.09f), new Vector3(ParkSetback, 0.1f, 0.18f), curb);
        Box(new Vector3(ParkX, 0.17f, ParkMaxZ - 0.09f), new Vector3(ParkSetback, 0.1f, 0.18f), curb);

        // Paver paths: from the sidewalk to the fountain and across the lawn.
        Box(new Vector3(-13.4f, 0.155f, 2.6f), new Vector3(4.6f, 0.04f, 2.2f), plazaStone, 0.45f);
        Box(new Vector3(-13.5f, 0.155f, 9.4f), new Vector3(2.0f, 0.04f, 11.0f), plazaStone, 0.45f);

        // Fountain (batched cylinders) with a capsule blocker.
        Vector3 fountain = new Vector3(ParkX, 0.15f, ParkStartZ);
        Cyl(fountain + Vector3.up * 0.22f, 1.75f, 0.46f, trimStone, 0.4f);
        Cyl(fountain + Vector3.up * 0.47f, 1.5f, 0.07f, puddle, 0.3f);
        Cyl(fountain + Vector3.up * 0.78f, 0.27f, 1.1f, counterStone, 0.7f);
        Cyl(fountain + Vector3.up * 1.35f, 0.66f, 0.16f, trimStone, 0.2f);
        Cyl(fountain + Vector3.up * 1.44f, 0.5f, 0.04f, puddle, 0.6f);
        PillarBlocker(fountain, 1.8f, 1.35f);

        // One hero jacaranda (decimated CC0 tree, 463,659 tris). The park strip is only 5 m wide, so the tree is scaled
        // to ~0.30 (7.3 m canopy, 5.8 m tall) to stay inside it; yaw 40 turns the slightly off-centre crown toward the street.
        GameObject jac = PRaw("jacaranda_tree", new Vector3(-13.75f, 0.15f, 4.2f), 40f, 0.30f);
        if (jac != null) PillarBlocker(new Vector3(-13.75f, 0.15f, 4.2f), 0.5f, 4.2f);
        P("quiver_tree_02", new Vector3(-15.1f, 0.15f, 8.6f), 25f, 1.55f, true);
        P("quiver_tree_02", new Vector3(-12.2f, 0.15f, 11.4f), 140f, 1.4f, true);
        P("potted_plant_04", new Vector3(-15.5f, 0.15f, 13.8f), 10f, 1.9f);
        P("potted_plant_04", new Vector3(-11.9f, 0.15f, 7.2f), 90f, 1.85f);

        // Park furniture from the catalog.
        P("outdoor_table_chair_set_01", new Vector3(-12.9f, 0.15f, 5.4f), 90f, 1.35f, true);
        P("metal_trash_can", new Vector3(-11.9f, 0.15f, -6.2f), 0f, 0.78f, true);
        P("potted_plant_04", new Vector3(-11.55f, 0.15f, 2.0f), 0f, 2.4f);
        P("potted_plant_04", new Vector3(-15.35f, 0.15f, -8.4f), 60f, 2.2f);
        PointLight(fountain + Vector3.up * 2.4f, new Color(1f, 0.78f, 0.55f), 14f, 9f);
    }

    // ---------------------------------------------------------------- Skyline

    private void BuildSkyline()
    {
        const int perRow = 10;
        int lastSkin = -1, lastPodium = -1, lastLobby = -1, lastShop = -1;
        foreach (float side in new[] { -1f, 1f })
        {
            for (int row = 0; row < 3; row++)
            {
                float[] widths = new float[perRow];
                float total = 0f;
                for (int i = 0; i < perRow; i++)
                {
                    widths[i] = UnityEngine.Random.Range(0.75f, 1.3f);
                    total += widths[i];
                }

                float z = -Half;
                for (int i = 0; i < perRow; i++)
                {
                    float width = widths[i] / total * 128.5f;
                    float depth = UnityEngine.Random.Range(13f, 17f);
                    float inner = 11f + row * 20f;
                    bool besidePark = BesidePark(side, z, z + width);
                    if (row == 0 && besidePark)
                    {
                        inner += ParkSetback;
                        depth = Mathf.Min(depth, 31f - inner);   // Row 1 starts at 31 m.
                    }

                    Vector3 center = new Vector3(side * (inner + depth * 0.5f), 0f, z + width * 0.5f);
                    float zCenter = z + width * 0.5f;

                    bool customBlocker = false;
                    if (row == 0 && side > 0f && i == 2)
                    {
                        BuildDrinksPlaza(center, width, depth, inner);
                        customBlocker = true;
                    }
                    else if (row == 0 && side > 0f && i == 1)
                    {
                        float height = UnityEngine.Random.Range(32f, 36f);
                        if (!BuildHeroTower("modular_urban_apartments_facade", side, inner, zCenter, width, height, depth, "PH_concrete_wall_008"))
                        {
                            BuildTower(center, depth, width, height, -side, ref lastSkin, ref lastPodium, ref lastLobby, ref lastShop);
                        }
                    }
                    else if (row == 0 && side < 0f && i == 1)
                    {
                        float height = UnityEngine.Random.Range(27f, 30f);
                        if (!BuildHeroTower("modular_factory_facade", side, inner, zCenter, width, height, depth, "AC_Bricks066"))
                        {
                            BuildTower(center, depth, width, height, -side, ref lastSkin, ref lastPodium, ref lastLobby, ref lastShop);
                        }
                    }
                    else if (row == 0)
                    {
                        float height = UnityEngine.Random.Range(22f, 68f);
                        BuildTower(center, depth, width, height, -side, ref lastSkin, ref lastPodium, ref lastLobby, ref lastShop);
                    }
                    else
                    {
                        float height = UnityEngine.Random.Range(38f, 95f);
                        BuildBackTower(center, depth, width, height, -side, row, ref lastSkin);
                    }

                    if (!customBlocker)
                    {
                        Blocker(center + Vector3.up * 60f, new Vector3(depth, 120f, width));
                    }

                    z += width;
                    bool alley = i == 2 || i == 6;
                    if (alley && row == 0)
                    {
                        bool gapBesidePark = BesidePark(side, z, z + 4f);
                        DressAlley(side, z, gapBesidePark, i);
                    }
                    z += alley ? 4f : 0.5f;
                }
            }
        }
    }

    /// <summary>Street-row tower: recessed glass lobby, textured shaft, mullions/fins, sparse lit windows, roof plant.</summary>
    private void BuildTower(Vector3 at, float depth, float width, float height, float streetDir,
        ref int lastSkin, ref int lastPodium, ref int lastLobby, ref int lastShop)
    {
        if (towerPrefabs != null && towerPrefabs.Length > 0)
        {
            GameObject prefab = towerPrefabs[UnityEngine.Random.Range(0, towerPrefabs.Length)];
            if (prefab != null)
            {
                FitPrefab(prefab, at, new Vector3(depth, height, width));
                return;
            }
        }

        const float lobby = 4.5f;
        Material skin = Pick(facadeMats, ref lastSkin);
        Material podium = Pick(podiumMats, ref lastPodium);
        Material lobbyMat = Pick(lobbyMats, ref lastLobby);
        Material shopGlass = Pick(glassSet, ref lastShop);
        float upper = Mathf.Max(6f, height - lobby);
        float faceX = at.x + streetDir * (depth * 0.5f);

        // Recessed lobby wall + glass storefront + dark frame + corner piers.
        Box(at + new Vector3(streetDir * 0.2f, lobby * 0.5f, 0f), new Vector3(depth - 2.0f, lobby, width - 2.4f), lobbyMat);
        float recessX = at.x + streetDir * (depth * 0.5f - 0.74f);
        Box(new Vector3(recessX, 2.15f, at.z), new Vector3(0.08f, 3.5f, width - 3.2f), shopGlass);
        Box(new Vector3(recessX + streetDir * 0.04f, 4.02f, at.z), new Vector3(0.2f, 0.24f, width - 2.8f), mullion);
        Box(new Vector3(recessX + streetDir * 0.04f, 0.22f, at.z), new Vector3(0.18f, 0.44f, width - 3.0f), mullion);
        for (float dz = -(width * 0.5f - 1.6f); dz <= width * 0.5f - 1.59f; dz += 2.4f)
        {
            Box(new Vector3(recessX + streetDir * 0.05f, 2.15f, at.z + dz), new Vector3(0.14f, 3.6f, 0.12f), mullion);
        }
        Box(at + new Vector3(streetDir * (depth * 0.5f - 0.32f), lobby - 0.14f, 0f), new Vector3(0.55f, 0.09f, width - 2.6f), lobbyGlow);
        foreach (float cs in new[] { -1f, 1f })
        {
            Box(at + new Vector3(streetDir * (depth * 0.5f - 0.38f), lobby * 0.5f, cs * (width * 0.5f - 0.4f)), new Vector3(0.72f, lobby, 0.72f), podium);
        }

        // Shaft.
        Box(at + Vector3.up * (lobby + upper * 0.5f), new Vector3(depth, upper, width), skin);

        // Floor bands wrap the street, north and south elevations.
        for (float y = lobby + 3.6f; y <= height - 1.5f; y += 3.6f)
        {
            Box(new Vector3(faceX + streetDir * 0.02f, y, at.z), new Vector3(0.16f, 0.22f, width + 0.16f), mullion);
            Box(new Vector3(at.x, y, at.z + width * 0.5f + 0.02f), new Vector3(depth + 0.16f, 0.22f, 0.16f), mullion);
            Box(new Vector3(at.x, y, at.z - width * 0.5f - 0.02f), new Vector3(depth + 0.16f, 0.22f, 0.16f), mullion);
        }

        // Vertical fins on the street face and both flanks.
        int fins = Mathf.Max(3, Mathf.RoundToInt(width / 3.0f));
        for (int f = 0; f <= fins; f++)
        {
            float z = at.z - width * 0.5f + width * f / fins;
            Box(new Vector3(faceX + streetDir * 0.1f, lobby + upper * 0.5f, z), new Vector3(0.24f, upper, 0.16f), mullion);
        }
        for (int s = 1; s < 4; s++)
        {
            float x = at.x - depth * 0.5f + depth * s / 4f;
            Box(new Vector3(x, lobby + upper * 0.5f, at.z + width * 0.5f + 0.08f), new Vector3(0.16f, upper, 0.24f), mullion);
            Box(new Vector3(x, lobby + upper * 0.5f, at.z - width * 0.5f - 0.08f), new Vector3(0.16f, upper, 0.24f), mullion);
        }

        // Sparse lit window cards (warm/cool) on the street face and occasionally the flanks.
        int floors = Mathf.Max(1, Mathf.FloorToInt(upper / 3.6f));
        for (int f = 0; f < floors; f++)
        {
            float y = lobby + f * 3.6f + 1.95f;
            if (UnityEngine.Random.value < 0.34f)
            {
                Material lightMat = UnityEngine.Random.value < 0.65f ? lobbyGlow : M("EmitCool");
                float w = UnityEngine.Random.Range(1.6f, Mathf.Max(2.0f, width * 0.42f));
                float z = at.z + UnityEngine.Random.Range(-0.32f, 0.32f) * width;
                Box(new Vector3(faceX + streetDir * 0.035f, y, z), new Vector3(0.05f, 1.2f, w), lightMat);
            }
            if (UnityEngine.Random.value < 0.16f)
            {
                Material lightMat = UnityEngine.Random.value < 0.6f ? lobbyGlow : M("EmitCool");
                float d = UnityEngine.Random.Range(1.8f, Mathf.Max(2.2f, depth * 0.32f));
                float face = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                Box(new Vector3(at.x + UnityEngine.Random.Range(-0.25f, 0.25f) * depth, y, at.z + face * (width * 0.5f + 0.035f)), new Vector3(d, 1.2f, 0.05f), lightMat);
            }
        }

        // Rain-streak / grime decals on some street elevations.
        if (UnityEngine.Random.value < 0.45f)
        {
            float dz = UnityEngine.Random.Range(-0.3f, 0.3f) * width;
            float yTop = UnityEngine.Random.Range(lobby + 4.5f, Mathf.Min(height - 2f, lobby + 16f));
            WallDecal("Decal_Leaking001", new Vector3(faceX + streetDir * 0.055f, yTop, at.z + dz), 2.2f, 5.5f, streetDir * 90f, UvFull);
        }

        DressTowerRoof(at, depth, width, height, streetDir, true);
    }

    private void DressTowerRoof(Vector3 at, float depth, float width, float height, float streetDir, bool detailed)
    {
        Box(at + Vector3.up * (height + 0.2f), new Vector3(depth + 0.3f, 0.4f, width + 0.3f), roofMetal);
        Box(at + new Vector3(streetDir * (depth * 0.5f - 0.16f), height + 0.65f, 0f), new Vector3(0.32f, 0.9f, width), trimStone);
        Box(at + new Vector3(0f, height + 0.65f, width * 0.5f - 0.16f), new Vector3(depth, 0.9f, 0.32f), trimStone);
        Box(at + new Vector3(0f, height + 0.65f, -width * 0.5f + 0.16f), new Vector3(depth, 0.9f, 0.32f), trimStone);
        if (!detailed) return;

        Box(at + new Vector3(-streetDir * depth * 0.14f, height + 0.44f, 0f), new Vector3(depth * 0.58f, 0.08f, width * 0.78f), M("AC_RoofingTiles013A"));
        int units = UnityEngine.Random.Range(2, 4);
        for (int u = 0; u < units; u++)
        {
            float sx = UnityEngine.Random.Range(1.6f, 3.8f);
            float sy = UnityEngine.Random.Range(0.9f, 2.6f);
            float sz = UnityEngine.Random.Range(1.6f, 3.8f);
            Vector3 p = at + new Vector3(UnityEngine.Random.Range(-0.26f, 0.26f) * depth, height + 0.4f + sy * 0.5f, UnityEngine.Random.Range(-0.28f, 0.28f) * width);
            Box(p, new Vector3(sx, sy, sz), u == 0 ? M("AC_MetalPlates006") : roofMetal);
        }
        if (UnityEngine.Random.value < 0.55f)
        {
            float mastH = UnityEngine.Random.Range(4f, 8f);
            Vector3 mp = at + new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f) * depth, height + 0.4f + mastH * 0.5f, UnityEngine.Random.Range(-0.25f, 0.25f) * width);
            Box(mp, new Vector3(0.16f, mastH, 0.16f), mullion);
            Box(mp + Vector3.up * (mastH * 0.5f - 0.1f), new Vector3(0.5f, 0.08f, 0.08f), mullion);
        }
    }

    /// <summary>Rows 1-2: light boxy towers (one textured box + few bands, crown, sparse lit strips) for the dense skyline.</summary>
    private void BuildBackTower(Vector3 at, float depth, float width, float height, float streetDir, int row, ref int lastSkin)
    {
        int idx = UnityEngine.Random.Range(0, backMats.Length);
        if (idx == lastSkin) idx = (idx + 1) % backMats.Length;
        lastSkin = idx;
        Material skin = backMats[idx];

        Box(at + Vector3.up * (height * 0.5f), new Vector3(depth, height, width), skin);
        float faceX = at.x + streetDir * (depth * 0.5f + 0.03f);
        float step = row == 1 ? 7.2f : 10.8f;
        for (float y = 7.2f; y < height - 2f; y += step)
        {
            Box(new Vector3(faceX, y, at.z), new Vector3(0.16f, 0.3f, width + 0.1f), trimStone);
        }
        Box(at + Vector3.up * (height + 0.32f), new Vector3(depth * 0.84f, 0.64f, width * 0.88f), roofMetal);
        float crownH = UnityEngine.Random.Range(0.8f, 2.6f);
        Box(at + new Vector3(-streetDir * depth * 0.06f, height + 0.64f + crownH * 0.5f, 0f), new Vector3(depth * 0.36f, crownH, width * 0.36f), roofMetal);

        int cards = row == 1 ? 4 : 2;
        for (int c = 0; c < cards; c++)
        {
            float y = UnityEngine.Random.Range(9f, Mathf.Max(10f, height - 4f));
            float z = at.z + UnityEngine.Random.Range(-0.36f, 0.36f) * width;
            float w = UnityEngine.Random.Range(1.8f, 4.4f);
            Box(new Vector3(faceX + streetDir * 0.02f, y, z), new Vector3(0.05f, 1.25f, w), UnityEngine.Random.value < 0.62f ? lobbyGlow : M("EmitCool"));
        }
    }

    // ---------------------------------------------------------------- Cloud Cup plaza

    private void BuildDrinksPlaza(Vector3 center, float width, float depth, float inner)
    {
        float z = center.z;
        const float faceX = 11f;                 // East sidewalk edge.
        const float storeX = 15.8f;              // Glass storefront plane.
        const float backX = 24.2f;

        // Paved terrace from the sidewalk to the storefront.
        Solid(new Vector3((faceX + storeX) * 0.5f + 0.2f, -0.35f, z), new Vector3(storeX - faceX + 0.4f, 1f, width + 0.1f), plazaStone, 0.45f);
        Box(new Vector3(12.15f, 0.165f, z), new Vector3(0.16f, 0.03f, width - 1.6f), neonTeal);
        Box(new Vector3(13.9f, 0.158f, z), new Vector3(1.1f, 0.02f, width - 1.2f), counterStone, 0.6f);

        // Flagship storefront (ground-floor glass + mullions + canopy) and glazed upper floor.
        Material frame = mullion;
        float innerW = width - 2.0f;
        Box(new Vector3(storeX + 0.05f, 2.25f, z), new Vector3(0.12f, 4.1f, innerW), glassGreen);
        Box(new Vector3(storeX - 0.02f, 0.4f, z), new Vector3(0.2f, 0.8f, innerW + 0.2f), frame);
        Box(new Vector3(storeX - 0.02f, 4.32f, z), new Vector3(0.3f, 0.3f, innerW + 0.3f), frame);
        for (float dz = -innerW * 0.5f; dz <= innerW * 0.5f + 0.01f; dz += 2.2f)
        {
            Box(new Vector3(storeX - 0.05f, 2.25f, z + dz), new Vector3(0.16f, 4.1f, 0.14f), frame);
        }

        // Warm interior backdrop just behind the glass line (reads as counter/back wall at dusk).
        Box(new Vector3(storeX + 0.9f, 2.0f, z), new Vector3(0.1f, 2.7f, innerW - 0.8f), M("AC_PaintedPlaster017"));
        Box(new Vector3(storeX + 0.45f, 1.15f, z), new Vector3(0.5f, 0.12f, innerW - 2.2f), M("AC_Terrazzo013"));

        Vector3 upperCenter = new Vector3((storeX + backX) * 0.5f + 0.1f, 9.1f, z);
        Box(upperCenter, new Vector3(backX - storeX - 0.2f, 9.3f, width - 1.4f), glassBlue);
        for (float y = 4.55f; y <= 13.8f; y += 3.1f)
        {
            Box(new Vector3(storeX - 0.06f, y, z), new Vector3(0.2f, 0.24f, width - 1.1f), frame);
        }
        for (float dz = -(width * 0.5f - 1.6f); dz <= width * 0.5f - 1.59f; dz += 2.6f)
        {
            Box(new Vector3(storeX - 0.08f, 9.1f, z + dz), new Vector3(0.22f, 9.3f, 0.16f), frame);
        }

        // Canopy over the terrace with teal and pink light coves, plus a neon crown band.
        Box(new Vector3(storeX - 0.55f, 4.5f, z), new Vector3(1.5f, 0.24f, width - 0.9f), counterStone, 0.5f);
        Box(new Vector3(storeX - 1.25f, 4.36f, z), new Vector3(0.1f, 0.1f, width - 1.5f), neonPink);
        Box(new Vector3(storeX - 1.28f, 3.55f, z + width * 0.5f - 1.15f), new Vector3(0.14f, 2.0f, 0.14f), neonTeal);
        Box(new Vector3(storeX - 1.28f, 3.55f, z - width * 0.5f + 1.15f), new Vector3(0.14f, 2.0f, 0.14f), neonTeal);
        Box(new Vector3((storeX + backX) * 0.5f, 13.95f, z), new Vector3(backX - storeX + 0.2f, 0.35f, width - 1.2f), roofMetal);
        Box(new Vector3(storeX - 0.16f, 13.62f, z), new Vector3(0.12f, 0.16f, width - 1.6f), neonPink);

        // Illuminated blade sign "CLOUD CUP" above the canopy (faces the street, -X).
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject sign = new GameObject("Sign", typeof(MeshRenderer), typeof(TextMesh));
        sign.transform.SetParent(world, false);
        sign.transform.SetPositionAndRotation(new Vector3(storeX - 1.15f, 5.35f, z), Quaternion.Euler(0f, -90f, 0f));
        TextMesh text = sign.GetComponent<TextMesh>();
        text.font = font;
        text.text = "CLOUD CUP";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontStyle = FontStyle.Bold;
        text.fontSize = 96;
        text.characterSize = 0.11f;
        text.color = new Color(1f, 0.88f, 0.96f);
        MeshRenderer signRenderer = sign.GetComponent<MeshRenderer>();
        signRenderer.sharedMaterial = font.material;
        // Dark sign board + pink neon strip so the white letters read at distance.
        Box(new Vector3(storeX - 0.95f, 5.35f, z), new Vector3(0.1f, 1.35f, width * 0.64f), frame);
        Box(new Vector3(storeX - 1.01f, 6.08f, z), new Vector3(0.1f, 0.1f, width * 0.64f), neonPink);
        Box(new Vector3(storeX - 1.01f, 4.62f, z), new Vector3(0.1f, 0.1f, width * 0.64f), neonTeal);

        // Terrace furniture and planting from the catalog.
        P("TeaCart_01", new Vector3(13.15f, 0.15f, z + width * 0.27f), 90f, 1.0f, true);
        P("outdoor_table_chair_set_01", new Vector3(13.55f, 0.15f, z - width * 0.30f), 90f, 1.35f, true);
        P("outdoor_table_chair_set_01", new Vector3(13.55f, 0.15f, z - width * 0.08f), 90f, 1.35f, true);
        P("potted_plant_02", new Vector3(15.0f, 0.15f, z + width * 0.5f - 1.15f), 0f, 1.25f, true);
        P("potted_plant_02", new Vector3(15.0f, 0.15f, z - width * 0.5f + 1.15f), 120f, 1.25f, true);
        P("metal_trash_can", new Vector3(12.3f, 0.15f, z + width * 0.42f), 0f, 0.78f, true);
        P("WetFloorSign_01", new Vector3(14.55f, 0.15f, z + width * 0.12f), 25f, 1.0f);
        P("bar_chair_round_01", new Vector3(14.7f, 0.15f, z - width * 0.42f), 0f, 1.0f);
        P("bar_chair_round_01", new Vector3(15.1f, 0.15f, z - width * 0.42f), 180f, 1.0f);

        // Magenta wash from the Cloud Cup frontage.
        PointLight(new Vector3(13.4f, 3.8f, z), new Color(1f, 0.3f, 0.65f), 30f, 14f);
        PointLight(new Vector3(14.1f, 6.4f, z), new Color(0.55f, 0.35f, 1f), 18f, 12f);
        // Block the storefront volume.
        Blocker(new Vector3((storeX + backX) * 0.5f, 7f, z), new Vector3(backX - storeX + 0.2f, 14f, width + 0.1f));
    }

    // ---------------------------------------------------------------- Alleys

    private void DressAlley(float side, float gapStartZ, bool besidePark, int afterIndex)
    {
        float zc = gapStartZ + 2f;
        float back = besidePark ? ParkSetback : 0f;
        float wallA = gapStartZ + 0.03f;        // Wall of the tower before the gap (faces +Z).
        float wallB = gapStartZ + 3.97f;        // Wall of the tower after the gap (faces -Z).

        // Alley and back-lane paving (PH asphalt set).
        Box(new Vector3(side * (20.6f + back * 0.4f), 0.02f, zc), new Vector3(19.2f, 0.07f, 3.94f), M("PH_asphalt_02"), 0.45f);

        // Graffiti pieces and grime streaks on both alley walls.
        WallDecal("Decal_GraffitiSet001", new Vector3(side * (14.6f + back), 1.35f, wallA), 2.3f, 1.95f, 0f, GraffitiCell(afterIndex * 2));
        WallDecal("Decal_GraffitiSet001", new Vector3(side * (18.3f + back), 1.25f, wallB), 2.1f, 1.75f, 180f, GraffitiCell(afterIndex * 2 + 5));
        WallDecal("Decal_GraffitiSet001", new Vector3(side * (21.6f + back), 1.45f, wallA), 2.5f, 2.05f, 0f, GraffitiCell(afterIndex * 2 + 9));
        WallDecal("Decal_Leaking001", new Vector3(side * (17.2f + back), 3.4f, wallA), 2.1f, 5.2f, 0f, UvFull);
        WallDecal("Decal_Leaking001", new Vector3(side * (23.4f + back), 3.1f, wallB), 1.8f, 4.6f, 180f, UvFull);

        // Roller shutter door / window and wall-mounted AC units.
        P("rollershutter_door", new Vector3(side * (15.6f + back), 0.05f, wallA + 0.17f), 0f, 1.0f, false);
        P("rollershutter_door", new Vector3(side * (20.4f + back), 0.05f, wallB - 0.17f), 180f, 1.0f, false);
        P("exterior_aircon_unit", new Vector3(side * (23.2f + back), 3.7f, wallA + 0.2f), 0f, 1.0f, false);
        P("exterior_aircon_unit", new Vector3(side * (13.2f + back), 3.4f, wallB - 0.2f), 180f, 1.0f, false);

        // Back of the alley: iron gate against the row-1 wall.
        P("large_iron_gate", new Vector3(side * 30.15f, 0.05f, zc), 90f, 1.0f, true);

        if (afterIndex == 2)
        {
            // South alleys: a parked covered car plus bins and a caution sign.
            P("covered_car", new Vector3(side * (19.6f + back), 0.055f, zc), 90f, 1.0f, true);
            P("metal_trash_can", new Vector3(side * (13.0f + back), 0.055f, zc - 1.45f), 0f, 0.78f, true);
            P("WetFloorSign_01", new Vector3(side * (13.8f + back), 0.055f, zc + 1.35f), 35f, 1.0f);
        }
        else
        {
            // North alleys: road barrier, utility cabinet and bins.
            P("concrete_road_barrier_02", new Vector3(side * (17.6f + back), 0.055f, zc), 90f, 1.0f, true);
            P("utility_box_02", new Vector3(side * (22.6f + back), 0.055f, zc + 1.25f), 0f, 1f, true);
            P("metal_trash_can", new Vector3(side * (13.2f + back), 0.055f, zc - 1.45f), 0f, 0.78f, true);
        }
    }

    // ---------------------------------------------------------------- Lamps and props

    private void BuildLamps()
    {
        foreach (float side in new[] { -1f, 1f })
        {
            for (float z = -63f; z <= 63f; z += 18f)
            {
                Vector3 foot = new Vector3(side * 8.3f, 0.15f, z);
                if (lampPrefab != null)
                {
                    placedPrefabs++;
                    Instantiate(lampPrefab, foot, Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f), world);
                }
                else
                {
                    P("street_lamp_01", foot, 0f, 1f);
                }

                PointLight(foot + Vector3.up * 3.8f, new Color(1f, 0.68f, 0.38f), 28f, 15f);

                GameObject col = new GameObject("LampCollider");
                col.transform.SetParent(world, false);
                col.transform.position = foot + Vector3.up * 1.1f;
                CapsuleCollider cc = col.AddComponent<CapsuleCollider>();
                cc.radius = 0.24f;
                cc.height = 2.2f;
                cc.direction = 1;
            }
        }
    }

    private void BuildStreetProps()
    {
        // Sidewalk bins, utility cabinets, hydrants, payphone, street seating and signs.
        P("metal_trash_can", new Vector3(9.35f, 0.15f, -38.5f), 0f, 0.78f, true);
        P("metal_trash_can", new Vector3(-9.35f, 0.15f, -12.6f), 0f, 0.78f, true);
        P("metal_trash_can", new Vector3(9.35f, 0.15f, 44.5f), 0f, 0.78f, true);
        P("utility_box_01", new Vector3(10.35f, 0.15f, -48.6f), -90f, 1f, true);
        P("utility_box_02", new Vector3(-10.3f, 0.15f, 22.5f), 90f, 1f, true);
        P("utility_box_01", new Vector3(10.35f, 0.15f, 12.6f), -90f, 1f, true);
        P("fire_hydrant", new Vector3(7.9f, 0.15f, -34.2f), 90f, 0.92f, true);
        P("fire_hydrant", new Vector3(-7.9f, 0.15f, 25.8f), -90f, 0.92f, true);
        P("korean_public_payphone_01", new Vector3(10.45f, 0.15f, -44.4f), -90f, 1f, true);
        P("modular_street_seating", new Vector3(10.38f, 0.15f, 33.5f), 90f, 1f, true);
        P("WetFloorSign_01", new Vector3(9.55f, 0.15f, -2.3f), 20f, 1f);
        P("potted_plant_04", new Vector3(-10.6f, 0.15f, -36.5f), 0f, 2.4f);
        P("potted_plant_04", new Vector3(10.6f, 0.15f, 54.5f), 80f, 2.4f);
        P("metal_stool_01", new Vector3(-9.6f, 0.15f, 2.6f), 0f, 1f, true);
        P("metal_stool_01", new Vector3(9.7f, 0.15f, -33.6f), 0f, 1f, true);
    }

    private void BuildBounds()
    {
        foreach (float side in new[] { -1f, 1f })
        {
            Blocker(new Vector3(side * (Half + 0.5f), 5f, 0f), new Vector3(1f, 10f, Half * 2f));
            Blocker(new Vector3(0f, 5f, side * (Half + 0.5f)), new Vector3(Half * 2f, 10f, 1f));
        }
    }

    // ---------------------------------------------------------------- Lighting

    private void BuildLighting()
    {
        bool night = preset == TimePreset.Night;

        foreach (Light existing in SceneQuery.All<Light>())
        {
            if (existing.type == LightType.Directional)
            {
                existing.enabled = false;
            }
        }

        Light sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.color = night ? new Color(0.45f, 0.58f, 1f) : new Color(1f, 0.6f, 0.32f);
        sun.intensity = night ? 0.3f : 1.7f;
        sun.transform.rotation = Quaternion.Euler(28f, -12f, 0f);
        RenderSettings.sun = sun;

        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            Material sky = new Material(skyShader);
            sky.SetColor("_SkyTint", night ? new Color(0.1f, 0.15f, 0.3f) : new Color(0.75f, 0.45f, 0.35f));
            sky.SetFloat("_AtmosphereThickness", night ? 0.4f : 1.5f);
            sky.SetFloat("_Exposure", night ? 0.3f : 1.1f);
            generated.Add(sky);
            RenderSettings.skybox = sky;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = night ? new Color(0.1f, 0.14f, 0.28f) : new Color(0.45f, 0.4f, 0.58f);
        RenderSettings.ambientEquatorColor = night ? new Color(0.08f, 0.09f, 0.14f) : new Color(0.5f, 0.32f, 0.27f);
        RenderSettings.ambientGroundColor = new Color(0.105f, 0.09f, 0.085f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0034f;
        RenderSettings.fogColor = night ? new Color(0.04f, 0.06f, 0.12f) : new Color(0.55f, 0.36f, 0.32f);

        Volume volume = new GameObject("PostProcess").AddComponent<Volume>();
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = 0.95f;
        bloom.intensity.value = 0.8f;
        bloom.scatter.value = 0.78f;   // Wide and soft, so light hangs in the air.
        bloom.tint.value = new Color(1f, 0.9f, 0.76f);
        profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
        ColorAdjustments grade = profile.Add<ColorAdjustments>();
        grade.contrast.Override(14f);
        grade.saturation.Override(-7f);   // A tired world. What glows is meant to stand out against it.
        SplitToning split = profile.Add<SplitToning>();   // Cold green-blue shadows, old gold highlights.
        split.shadows.Override(new Color(0.4f, 0.48f, 0.55f));
        split.highlights.Override(new Color(0.64f, 0.53f, 0.36f));
        split.balance.Override(-12f);
        Vignette edge = profile.Add<Vignette>();
        edge.intensity.Override(0.27f);
        edge.smoothness.Override(0.55f);
        edge.color.Override(new Color(0.02f, 0.015f, 0.02f));
        FilmGrain grain = profile.Add<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.14f);
#if UNITY_7000_0_OR_NEWER
        ShadowsVolumeOverride shadows = profile.Add<ShadowsVolumeOverride>();
        shadows.maxShadowDistance.Override(95f);
        shadows.cascadeCount.Override(4);
        // Wet roads and glass only. Needs the renderer feature from Lamplit > Set Up URP For The City.
        ScreenSpaceReflectionVolumeSettings mirror = profile.Add<ScreenSpaceReflectionVolumeSettings>();
        mirror.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
        mirror.minimumSmoothness.Override(0.6f);
        mirror.smoothnessFadeStart.Override(0.72f);
#endif
        volume.sharedProfile = profile;
        generated.Add(profile);

        QualitySettings.realtimeReflectionProbes = true;
        foreach (float z in new[] { -46f, 0f, 46f })
        {
            ReflectionProbe probe = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0f, 5f, z);
            probe.size = new Vector3(44f, 80f, 50f);
            probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.resolution = 256;
            probes.Add(probe);
        }
    }

    // ---------------------------------------------------------------- Gameplay

    private void SpawnGameplay()
    {
        Material body = Mat(new Color(0.12f, 0.6f, 0.25f), 0.1f, 0.5f);
        ActionPlayerController player = SpawnPlayer(body, out GuestManager forms);

        Camera view = Camera.main;
        if (view == null)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            view = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
        }

        view.farClipPlane = 1300f;
        view.fieldOfView = 65f;
        view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        if (view.GetComponent<TargetLockCamera>() == null)
        {
            view.gameObject.AddComponent<TargetLockCamera>();
        }

        LampHUD hud = new GameObject("HUD").AddComponent<LampHUD>();
        new GameObject("DialMenu").AddComponent<GuestWheelUI>();
        new GameObject("Systems", typeof(MassProgression), typeof(BodySystem), typeof(SummonSystem), typeof(WeightHunt), typeof(LevelSystem), typeof(RelationshipSystem), typeof(QuestAndStoryManager),
            typeof(FoodStallsAndBuffs), typeof(SaveManager), typeof(AudioManager), typeof(AtmosphereAndWeather),
            typeof(FullMenusUI), typeof(WorldUI), typeof(GameDirector));
        new GameObject("Navigator").AddComponent<CityNavigatorUI>();
        SpawnWorldSystems(player);
        if (buildWholeCity)
        {
            new GameObject("DistrictPatrols").AddComponent<DistrictPatrols>();
            new GameObject("Wildlife").AddComponent<Wildlife>();
        }

        Color human = new Color(0.12f, 0.6f, 0.25f);
        forms.FormChanged += form => body.SetColor("_BaseColor", form.id == "human" ? human : form.color);

        Material grunt = Mat(new Color(0.55f, 0.08f, 0.08f), 0.2f, 0.45f);
        Material boss = Mat(new Color(0.35f, 0.08f, 0.5f), 0.5f, 0.65f);
        SpawnEnemy("Enemy Grunt A", new Vector3(-5.2f, 0.1f, -30f), 1f, grunt, false, player, hud);
        SpawnEnemy("Enemy Grunt B", new Vector3(5.2f, 0.1f, -6f), 1f, grunt, false, player, hud);
        SpawnEnemy("Court Scout", new Vector3(5f, 0.1f, 34f), 1.5f, boss, false, player, hud);
    }

    private void SpawnWorldSystems(ActionPlayerController player)
    {
        // Position first: Rival records its home in Awake.
        GameObject breach = new GameObject("EmberRift");
        breach.transform.position = CityMap.BreachYard;
        breach.AddComponent<RivalEncounterAI>();

        TryAttach(player.gameObject, "InteractableScanner");
        TryAttach(new GameObject("TrafficSystem"), "TrafficSystem");
        TryAttach(new GameObject("CitizenAndNPCSpawner"), "CitizenAndNPCSpawner");
        GameObject park = new GameObject("ParkActivities");
        park.transform.position = new Vector3(ParkX, 0.15f, ParkStartZ);   // Sidewalk height.
        TryAttach(park, "ParkActivities");

        // The controller builds its own body and collider. Its pivot is at road level.
        ArcadeVehicleController.Spawn(VehicleKind.MeridianGT, new Vector3(-5.6f, 0f, -50f), Quaternion.identity);
        ArcadeVehicleController.Spawn(VehicleKind.TramTug, new Vector3(5.6f, 0f, -50f), Quaternion.identity);
    }

    private void TryAttach(GameObject host, string typeName)
    {
        System.Type type = GameDirector.FindGameType(typeName);
        if (type == null)
        {
            Debug.LogWarning(typeName + " not found; skipped.", this);
            return;
        }

        if (host.GetComponent(type) == null) host.AddComponent(type);
    }

    private ActionPlayerController SpawnPlayer(Material body, out GuestManager forms)
    {
        GameObject go = new GameObject("Player");
        go.SetActive(false);   // Configure before Awake runs.
        go.tag = "Player";
        go.layer = playerLayer;
        go.transform.position = new Vector3(0f, 0.1f, -54f);

        CharacterController controller = go.AddComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.4f;
        controller.center = Vector3.up;
        controller.stepOffset = 0.35f;

        Transform visual = new GameObject("VisualRoot").transform;
        visual.SetParent(go.transform, false);
        AddMesh(visual, capsule, Vector3.up, new Vector3(0.8f, 1f, 0.8f), body);
        AddMesh(visual, cube, new Vector3(0f, 1.55f, 0.38f), new Vector3(0.45f, 0.14f, 0.15f), neonTeal);

        ActionPlayerController player = go.AddComponent<ActionPlayerController>();
        SetField(player, "visualRoot", visual);
        SetField(player, "enemyMask", (LayerMask)(1 << enemyLayer));
        SetField(player, "obstacleMask", (LayerMask)1);   // Default layer only.
        forms = go.AddComponent<GuestManager>();
        go.AddComponent<GuestAbilityController>();

        go.SetActive(true);
        return player;
    }

    private void SpawnEnemy(string enemyName, Vector3 position, float size, Material material, bool isBoss,
        ActionPlayerController player, LampHUD hud)
    {
        GameObject go = new GameObject(enemyName);
        go.SetActive(false);
        go.layer = enemyLayer;
        go.transform.position = position;
        try
        {
            go.tag = "Enemy";
        }
        catch (UnityException)
        {
            Debug.LogWarning("Add an 'Enemy' tag in Project Settings > Tags and Layers.", this);
        }

        AddMesh(go.transform, capsule, Vector3.up * size, Vector3.one * size, material);
        TestEnemySouls enemy = go.AddComponent<TestEnemySouls>();

        CharacterController mover = go.GetComponent<CharacterController>();
        if (mover != null)
        {
            mover.height = 2f * size;
            mover.radius = 0.5f * size;
            mover.center = Vector3.up * size;
        }
        else if (go.GetComponent<Collider>() == null)
        {
            CapsuleCollider collider = go.AddComponent<CapsuleCollider>();
            collider.height = 2f * size;
            collider.radius = 0.5f * size;
            collider.center = Vector3.up * size;
        }

        // Fills whichever player/HUD references the enemy script declares.
        foreach (FieldInfo field in typeof(TestEnemySouls).GetFields(
                     BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (field.FieldType == typeof(ActionPlayerController))
            {
                field.SetValue(enemy, player);
            }
            else if (field.FieldType == typeof(LampHUD))
            {
                field.SetValue(enemy, hud);
            }
        }

        if (!SetField(enemy, "showBossBar", isBoss) && isBoss)
        {
            Debug.LogWarning("TestEnemySouls has no bool field 'showBossBar'; boss bar not enabled.", this);
        }

        if (isBoss && !SetField(enemy, "bossName", enemyName))
        {
            SetField(enemy, "displayName", enemyName);
        }

        go.SetActive(true);
    }

    private static void AddMesh(Transform parent, Mesh mesh, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = new GameObject("Visual", typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static bool SetField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null || !field.FieldType.IsInstanceOfType(value))
        {
            return false;
        }

        field.SetValue(target, value);
        return true;
    }
}
