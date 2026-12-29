using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the whole city and the gameplay rig on Play: the dense 140 x 140 m core here,
/// and the other 96 blocks through CityDistricts.
/// </summary>
public sealed class CityBuilder : MonoBehaviour
{
    private enum TimePreset { Sunset, Night }

    [SerializeField] private TimePreset preset = TimePreset.Sunset;
    [SerializeField] private int seed = 1010;
    [Tooltip("Turn off to build only the core street, for quick tests.")]
    [SerializeField] private bool buildWholeCity = true;

    [Header("Optional art (procedural stand-ins when empty)")]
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

    private readonly Dictionary<(Material, int), List<CombineInstance>> batches =
        new Dictionary<(Material, int), List<CombineInstance>>();
    private readonly List<Object> generated = new List<Object>();
    private readonly List<ReflectionProbe> probes = new List<ReflectionProbe>();

    private Transform world;
    private Mesh cube;
    private Mesh cylinder;
    private Mesh capsule;
    private Material asphalt, puddle, concrete, curb, paintWhite, paintYellow, mullion, roofMetal;
    private Material lobbyGlow, windowWarm, windowCool, lampGlow, crateWood, containerRed, neonPink, neonTeal;
    private Material[] glass;
    private int playerLayer;
    private int enemyLayer;

    private void Awake()
    {
        playerLayer = LayerMask.NameToLayer("Player");
        enemyLayer = LayerMask.NameToLayer("Enemy");
        if (playerLayer < 0 || enemyLayer < 0)
        {
            Debug.LogError("Add 'Player' and 'Enemy' layers (or use Lamplit > Build Vertical Slice Scene).", this);
            return;
        }

        Random.InitState(seed);
        world = new GameObject("City").transform;
        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");

        CreateMaterials();
        BuildStreet();
        BuildSkyline();
        BuildLamps();
        FlushBatches();
        PropLod.OptimizeChildren(world);   // Before the districts, which bring their own LODGroups.
        if (buildWholeCity)
        {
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
    }

    private IEnumerator Start()
    {
        yield return null;   // Let lights and sky initialise before capturing reflections.
        DynamicGI.UpdateEnvironment();
        foreach (ReflectionProbe probe in probes)
        {
            probe.RenderProbe();
        }
    }

    private void OnDestroy()
    {
        foreach (Object asset in generated)
        {
            Destroy(asset);
        }
    }

    // ---------------------------------------------------------------- Materials and geometry

    private Material Mat(Color color, float metallic, float smoothness, float glow = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = GraphicsSettings.currentRenderPipeline.defaultShader;
        }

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

    private void CreateMaterials()
    {
        asphalt = Mat(new Color(0.035f, 0.037f, 0.042f), 0.1f, 0.82f);
        puddle = Mat(new Color(0.02f, 0.025f, 0.032f), 0.4f, 0.98f);
        asphalt.name = "Asphalt";   // AtmosphereAndWeather finds these by name.
        puddle.name = "Puddle";
        concrete = Mat(new Color(0.27f, 0.27f, 0.29f), 0f, 0.35f);
        curb = Mat(new Color(0.45f, 0.45f, 0.46f), 0f, 0.3f);
        paintWhite = Mat(new Color(0.75f, 0.75f, 0.72f), 0f, 0.6f);
        paintYellow = Mat(new Color(0.9f, 0.65f, 0.08f), 0f, 0.6f);
        mullion = Mat(new Color(0.06f, 0.065f, 0.075f), 0.85f, 0.55f);
        roofMetal = Mat(new Color(0.3f, 0.32f, 0.34f), 0.7f, 0.4f);
        lobbyGlow = Mat(new Color(1f, 0.72f, 0.42f), 0f, 0.5f, 0.9f);
        windowWarm = Mat(new Color(1f, 0.76f, 0.45f), 0f, 0.5f, 2f);
        windowCool = Mat(new Color(0.5f, 0.8f, 1f), 0f, 0.5f, 1.6f);
        lampGlow = Mat(new Color(1f, 0.7f, 0.38f), 0f, 0.5f, 5f);
        crateWood = Mat(new Color(0.34f, 0.22f, 0.11f), 0f, 0.2f);
        containerRed = Mat(new Color(0.4f, 0.09f, 0.07f), 0.5f, 0.4f);
        neonPink = Mat(new Color(1f, 0.2f, 0.6f), 0f, 0.5f, 3.5f);
        neonTeal = Mat(new Color(0.15f, 1f, 0.85f), 0f, 0.5f, 3f);
        glass = new[]
        {
            Mat(new Color(0.08f, 0.17f, 0.28f), 0.9f, 0.93f),
            Mat(new Color(0.07f, 0.09f, 0.12f), 0.9f, 0.9f),
            Mat(new Color(0.12f, 0.24f, 0.33f), 0.9f, 0.95f)
        };
    }

    private void Batch(Mesh mesh, Vector3 center, Vector3 scale, Material material)
    {
        (Material, int) key = (material, Mathf.FloorToInt(center.z / 35f));
        if (!batches.TryGetValue(key, out List<CombineInstance> list))
        {
            list = new List<CombineInstance>();
            batches.Add(key, list);
        }

        list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(center, Quaternion.identity, scale) });
    }

    private void Box(Vector3 center, Vector3 size, Material material)
    {
        Batch(cube, center, size, material);
    }

    private void Solid(Vector3 center, Vector3 size, Material material)
    {
        Box(center, size, material);
        Blocker(center, size);
    }

    private void Blocker(Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject("Collider");
        go.transform.SetParent(world, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    private void FlushBatches()
    {
        foreach (KeyValuePair<(Material, int), List<CombineInstance>> batch in batches)
        {
            Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(batch.Value.ToArray(), true, true);
            generated.Add(mesh);

            GameObject go = new GameObject("Batch", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(world, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer view = go.GetComponent<MeshRenderer>();
            view.sharedMaterial = batch.Key.Item1;
            if (IsFlat(batch.Key.Item1)) view.shadowCastingMode = ShadowCastingMode.Off;
        }

        batches.Clear();
    }

    /// <summary>Road paint, ground slabs and glowing panels have nothing to cast a shadow on.</summary>
    private bool IsFlat(Material material)
    {
        return material == asphalt || material == puddle || material == concrete || material == curb ||
               material == paintWhite || material == paintYellow || material == lobbyGlow ||
               material == windowWarm || material == windowCool || material == lampGlow ||
               material == neonPink || material == neonTeal;
    }

    /// <summary>Stretches a prefab into a box standing on 'bottom' and gives it one collider.</summary>
    private void FitPrefab(GameObject prefab, Vector3 bottom, Vector3 size)
    {
        GameObject instance = Instantiate(prefab, bottom, Quaternion.identity, world);
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = Combined(renderers);
            Vector3 ratio = new Vector3(size.x / Mathf.Max(0.01f, bounds.size.x),
                size.y / Mathf.Max(0.01f, bounds.size.y), size.z / Mathf.Max(0.01f, bounds.size.z));
            instance.transform.localScale = Vector3.Scale(instance.transform.localScale, ratio);
            bounds = Combined(renderers);
            instance.transform.position += bottom - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        foreach (Collider existing in instance.GetComponentsInChildren<Collider>())
        {
            existing.enabled = false;
        }

        Blocker(bottom + Vector3.up * (size.y * 0.5f), size);
    }

    private static Bounds Combined(Renderer[] renderers)
    {
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer item in renderers)
        {
            bounds.Encapsulate(item.bounds);
        }

        return bounds;
    }

    // ---------------------------------------------------------------- Street

    private void BuildStreet()
    {
        Solid(new Vector3(0f, -0.55f, 0f), new Vector3(150f, 1f, 150f), concrete);
        Solid(new Vector3(0f, -0.5f, 0f), new Vector3(14f, 1f, Half * 2f), asphalt);

        foreach (float side in new[] { -1f, 1f })
        {
            Solid(new Vector3(side * 9f, -0.35f, 0f), new Vector3(4f, 1f, Half * 2f), concrete);
            Solid(new Vector3(side * 7.15f, -0.32f, 0f), new Vector3(0.3f, 1f, Half * 2f), curb);
            Box(new Vector3(side * 6.4f, 0.004f, 0f), new Vector3(0.15f, 0.01f, Half * 2f), paintWhite);

            for (float z = -67f; z < Half; z += 6f)
            {
                Box(new Vector3(side * 3.3f, 0.004f, z), new Vector3(0.15f, 0.01f, 3f), paintWhite);
            }

            Box(new Vector3(side * 0.2f, 0.004f, 0f), new Vector3(0.14f, 0.01f, Half * 2f), paintYellow);
        }

        foreach (float z in new[] { -42f, 18f })
        {
            for (float x = -6f; x <= 6f; x += 1.5f)
            {
                Box(new Vector3(x, 0.008f, z), new Vector3(0.7f, 0.012f, 3.5f), paintWhite);
            }
        }

        for (int i = 0; i < 30; i++)
        {
            Vector3 position = new Vector3(Random.Range(-5.5f, 5.5f), 0.008f, Random.Range(-66f, 66f));
            Batch(cylinder, position, new Vector3(Random.Range(0.8f, 2.8f), 0.003f, Random.Range(1f, 4f)), puddle);
        }

        Material grass = Mat(new Color(0.09f, 0.2f, 0.08f), 0f, 0.15f);
        Solid(new Vector3(ParkX, -0.35f, (ParkMinZ + ParkMaxZ) * 0.5f),
            new Vector3(ParkSetback, 1f, ParkMaxZ - ParkMinZ), grass);
    }

    private static bool BesidePark(float side, float fromZ, float toZ)
    {
        return side < 0f && toZ > ParkMinZ && fromZ < ParkMaxZ;
    }

    private void BuildSkyline()
    {
        const int perRow = 10;
        foreach (float side in new[] { -1f, 1f })
        {
            for (int row = 0; row < 3; row++)
            {
                float[] widths = new float[perRow];
                float total = 0f;
                for (int i = 0; i < perRow; i++)
                {
                    widths[i] = Random.Range(0.75f, 1.3f);
                    total += widths[i];
                }

                float z = -Half;
                for (int i = 0; i < perRow; i++)
                {
                    float width = widths[i] / total * 128.5f;
                    float depth = Random.Range(13f, 17f);
                    float inner = 11f + row * 20f;
                    if (row == 0 && BesidePark(side, z, z + width))
                    {
                        inner += ParkSetback;
                        depth = Mathf.Min(depth, 31f - inner);   // The second row starts at 31 m.
                    }

                    Vector3 center = new Vector3(side * (inner + depth * 0.5f), 0f, z + width * 0.5f);

                    if (row == 0 && side > 0f && i == 2)
                    {
                        BuildDrinksPlaza(center, width);
                    }
                    else
                    {
                        float height = row == 0 ? Random.Range(22f, 68f) : Random.Range(38f, 95f);
                        BuildTower(center, depth, width, height, -side);
                    }

                    z += width;
                    bool alley = i == 2 || i == 6;
                    if (alley && row == 0)
                    {
                        DressAlley(side, z + 2f);
                    }

                    z += alley ? 4f : 0.5f;
                }
            }
        }
    }

    private void BuildTower(Vector3 at, float depth, float width, float height, float streetDir)
    {
        if (towerPrefabs != null && towerPrefabs.Length > 0)
        {
            GameObject prefab = towerPrefabs[Random.Range(0, towerPrefabs.Length)];
            if (prefab != null)
            {
                FitPrefab(prefab, at, new Vector3(depth, height, width));
                return;
            }
        }

        const float lobby = 4.5f;
        Material skin = glass[Random.Range(0, glass.Length)];
        float upper = height - lobby;

        // Recessed lobby with corner columns under the tower body.
        Solid(at + Vector3.up * (lobby * 0.5f), new Vector3(depth - 2.4f, lobby, width - 2.4f), skin);
        Box(at + new Vector3(streetDir * (depth * 0.5f - 1.18f), 1.7f, 0f),
            new Vector3(0.05f, 2.8f, width - 4f), lobbyGlow);
        foreach (float x in new[] { -1f, 1f })
        {
            foreach (float z in new[] { -1f, 1f })
            {
                Solid(at + new Vector3(x * (depth * 0.5f - 0.3f), lobby * 0.5f, z * (width * 0.5f - 0.3f)),
                    new Vector3(0.5f, lobby, 0.5f), mullion);
            }
        }

        Solid(at + Vector3.up * (lobby + upper * 0.5f), new Vector3(depth, upper, width), skin);

        for (float y = lobby; y <= height; y += 3.6f)
        {
            Box(at + Vector3.up * y, new Vector3(depth + 0.12f, 0.18f, width + 0.12f), mullion);
        }

        Vector3 middle = at + Vector3.up * (lobby + upper * 0.5f);
        for (float z = -width * 0.5f; z <= width * 0.5f + 0.01f; z += width / 5f)
        {
            Box(middle + new Vector3(depth * 0.5f, 0f, z), new Vector3(0.18f, upper, 0.1f), mullion);
            Box(middle + new Vector3(-depth * 0.5f, 0f, z), new Vector3(0.18f, upper, 0.1f), mullion);
        }

        for (float x = -depth * 0.5f; x <= depth * 0.5f + 0.01f; x += depth / 4f)
        {
            Box(middle + new Vector3(x, 0f, width * 0.5f), new Vector3(0.1f, upper, 0.18f), mullion);
            Box(middle + new Vector3(x, 0f, -width * 0.5f), new Vector3(0.1f, upper, 0.18f), mullion);
        }

        int floors = Mathf.FloorToInt(upper / 3.6f);
        for (int i = 0; i < floors; i++)
        {
            Material light = Random.value < 0.7f ? windowWarm : windowCool;
            float y = lobby + i * 3.6f + 1.9f;
            float length = Random.Range(0.2f, 0.7f);

            if (Random.value < 0.45f)
            {
                float z = (Random.value - 0.5f) * width * (1f - length);
                Box(at + new Vector3(streetDir * (depth * 0.5f + 0.02f), y, z),
                    new Vector3(0.03f, 1.1f, width * length), light);
            }

            if (Random.value < 0.2f)
            {
                float face = Random.value < 0.5f ? -1f : 1f;
                Box(at + new Vector3(0f, y, face * (width * 0.5f + 0.02f)),
                    new Vector3(depth * length, 1.1f, 0.03f), light);
            }
        }

        for (int i = 0; i < 3; i++)
        {
            Vector3 size = new Vector3(Random.Range(1.5f, 3.5f), Random.Range(0.8f, 2.2f), Random.Range(1.5f, 3.5f));
            Box(at + new Vector3(Random.Range(-depth, depth) * 0.3f, height + size.y * 0.5f,
                Random.Range(-width, width) * 0.3f), size, roofMetal);
        }
    }

    private void DressAlley(float side, float z)
    {
        float back = BesidePark(side, z - 2f, z + 2f) ? ParkSetback : 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 bottom = new Vector3(side * (13f + back + i * 1.5f), 0f, z + (i % 2 == 0 ? 1.3f : -1.3f));
            if (cratePrefab != null)
            {
                FitPrefab(cratePrefab, bottom, Vector3.one);
            }
            else
            {
                Solid(bottom + Vector3.up * 0.5f, Vector3.one, crateWood);
            }
        }

        Vector3 spot = new Vector3(side * (23f + back), 0f, z - 1.1f);
        if (containerPrefab != null)
        {
            FitPrefab(containerPrefab, spot, new Vector3(5f, 2.4f, 1.6f));
        }
        else
        {
            Solid(spot + Vector3.up * 1.2f, new Vector3(5f, 2.4f, 1.6f), containerRed);
        }
    }

    private void BuildDrinksPlaza(Vector3 center, float width)
    {
        float x = center.x;
        float z = center.z;
        Solid(new Vector3(18f, -0.4f, z), new Vector3(14f, 1f, width), curb);
        Box(new Vector3(11.2f, 0.11f, z), new Vector3(0.15f, 0.02f, width), neonTeal);
        Solid(new Vector3(x + 4f, 2f, z), new Vector3(4f, 3.8f, width - 2f), glass[2]);
        Box(new Vector3(x + 1.2f, 3.6f, z), new Vector3(2.4f, 0.2f, width - 1.5f), neonPink);
        Solid(new Vector3(x + 1.6f, 0.65f, z), new Vector3(0.8f, 1.1f, width - 4f), mullion);
        Box(new Vector3(x + 1.95f, 4.9f, z), new Vector3(0.1f, 1.7f, width - 2f), mullion);

        foreach (float offset in new[] { -3f, 3f })
        {
            Solid(new Vector3(13.5f, 0.4f, z + offset), new Vector3(1f, 0.6f, 2.4f), crateWood);
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject sign = new GameObject("Sign", typeof(MeshRenderer), typeof(TextMesh));
        sign.transform.SetParent(world, false);
        sign.transform.SetPositionAndRotation(new Vector3(x + 1.85f, 4.9f, z), Quaternion.Euler(0f, 90f, 0f));
        TextMesh text = sign.GetComponent<TextMesh>();
        text.font = font;
        text.text = "CLOUD CUP";
        text.anchor = TextAnchor.MiddleCenter;
        text.fontSize = 100;
        text.characterSize = 0.1f;
        text.color = new Color(0.3f, 1f, 0.85f);
        sign.GetComponent<MeshRenderer>().sharedMaterial = font.material;

        PointLight(new Vector3(x, 3f, z), new Color(1f, 0.3f, 0.65f), 30f, 14f);
    }

    private void BuildLamps()
    {
        foreach (float side in new[] { -1f, 1f })
        {
            for (float z = -63f; z <= 63f; z += 18f)
            {
                Vector3 foot = new Vector3(side * 7.7f, 0.15f, z);
                if (lampPrefab != null)
                {
                    Instantiate(lampPrefab, foot, Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f), world);
                }
                else
                {
                    Solid(foot + Vector3.up * 2.75f, new Vector3(0.18f, 5.5f, 0.18f), mullion);
                    Box(foot + new Vector3(-side * 0.6f, 5.5f, 0f), new Vector3(1.4f, 0.12f, 0.12f), mullion);
                    Box(foot + new Vector3(-side * 1.2f, 5.38f, 0f), new Vector3(0.6f, 0.14f, 0.35f), lampGlow);
                }

                PointLight(foot + new Vector3(-side * 1.2f, 5.1f, 0f), new Color(1f, 0.68f, 0.38f), 28f, 15f);
            }
        }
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
        RenderSettings.ambientGroundColor = new Color(0.07f, 0.06f, 0.07f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0034f;
        RenderSettings.fogColor = night ? new Color(0.04f, 0.06f, 0.12f) : new Color(0.55f, 0.36f, 0.32f);

        Volume volume = new GameObject("PostProcess").AddComponent<Volume>();
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = 1.1f;
        bloom.intensity.value = 0.45f;
        profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
        ColorAdjustments grade = profile.Add<ColorAdjustments>();
        grade.contrast.Override(8f);
        grade.saturation.Override(6f);
        SplitToning split = profile.Add<SplitToning>();   // Indigo shadows, tungsten highlights.
        split.shadows.Override(new Color(0.42f, 0.45f, 0.62f));
        split.highlights.Override(new Color(0.6f, 0.5f, 0.42f));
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

        view.farClipPlane = 900f;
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
