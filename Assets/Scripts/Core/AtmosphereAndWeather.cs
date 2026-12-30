using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum WeatherState { Clear, Overcast, Rain, Storm }

/// <summary>Day, sunset and night cycle with weather. [O] skips 3 hours, [G] changes weather.</summary>
[DisallowMultipleComponent]
public sealed class AtmosphereAndWeather : MonoBehaviour
{
    [Header("Time")]
    [Tooltip("Hour the game starts at. The running time lives in CityClock.")]
    [SerializeField, Range(0f, 24f)] private float hour = 17f;
    [Tooltip("Real seconds per in-game day. 0 freezes time.")]
    [SerializeField] private float dayLengthSeconds = 720f;

    [Header("Weather")]
    [SerializeField] private WeatherState weather = WeatherState.Clear;
    [SerializeField] private float probeRefreshSeconds = 60f;

    [Header("References (found automatically)")]
    [SerializeField] private Light sun;
    [Tooltip("Parent of the buildings, lamps and road.")]
    [SerializeField] private Transform cityRoot;

    private readonly List<(Material material, Color emission)> glowing = new List<(Material, Color)>();
    private readonly List<(Light light, float intensity)> lamps = new List<(Light, float)>();
    private readonly List<Renderer> puddles = new List<Renderer>();
    private readonly List<Material> roads = new List<Material>();
    private readonly List<Material> owned = new List<Material>();
    private readonly List<Material> skyPresets = new List<Material>();
    private readonly List<string> skyNames = new List<string>();
    private Material activeSky;
    private int activeSkyIndex = -1;

    private Light moon;
    private Light lightning;
    private Material sky;
    private ParticleSystem rain;
    private float wetness;
    private float clouds;
    private float nextLightning;
    private float flashUntil;
    private float nextProbeRefresh;
    private float nextApply;
    private Coroutine probeRoutine;
    private float lastHour;

    public event Action<float> HourChanged;
    public event Action<WeatherState> WeatherChanged;

    public float Hour => CityClock.Hour;
    public WeatherState Weather => weather;
    public bool IsNight => CityClock.IsNight;

    /// <summary>Wet ground, for footsteps.</summary>
    public static bool Raining { get; private set; }

    private void Awake()
    {
        CityClock.SetHour(hour);
        lastHour = CityClock.Hour;
    }

    private void OnEnable()
    {
        CityClock.DrivenExternally = true;   // Stops InteractableScanner advancing time a second time.
    }

    private void OnDisable()
    {
        CityClock.DrivenExternally = false;
    }

    private void Start()
    {
        if (sun == null) sun = RenderSettings.sun;
        if (sun == null) sun = CreateDirectional("Sun", new Color(1f, 0.95f, 0.85f));
        moon = CreateDirectional("Moon", new Color(0.5f, 0.65f, 1f));
        lightning = CreateDirectional("Lightning", new Color(0.8f, 0.85f, 1f));
        lightning.shadows = LightShadows.None;   // URP only shadows the main light; this just cost a warning.
        lightning.enabled = false;

        if (RenderSettings.skybox != null)
        {
            sky = new Material(RenderSettings.skybox);
            owned.Add(sky);
            RenderSettings.skybox = sky;
        }

        SetupSkyPresets();
        CollectCity();
        CreateRain();
        SetWeather(weather);
        nextProbeRefresh = Time.time + 3f;
    }

    private void OnDestroy()
    {
        foreach (Material material in owned) Destroy(material);
    }

    /// <summary>
    /// Wraps the four CC0 4K HDRIs (from the generated art catalog) in Skybox/Panoramic materials.
    /// Order: 0 clear day, 1 golden hour / sunset, 2 evening dusk, 3 night skyline.
    /// </summary>
    private void SetupSkyPresets()
    {
        CityArtCatalog art = Resources.Load<CityArtCatalog>("Generated/CityArtCatalog");
        Shader pano = Shader.Find("Skybox/Panoramic");
        if (art == null || pano == null)
        {
            if (pano == null) Debug.LogWarning("Skybox/Panoramic shader unavailable; using procedural sky.");
            return;
        }

        string[] order = { "potsdamer_platz_4k", "canary_wharf_4k", "modern_evening_street_4k", "shanghai_bund_4k" };
        foreach (string skyName in order)
        {
            Texture2D texture = art.Sky(skyName);
            if (texture == null) continue;

            Material preset = new Material(pano) { name = "Sky_" + skyName };
            preset.SetTexture("_MainTex", texture);
            preset.SetFloat("_Mapping", 1f);     // Latitude-longitude panorama.
            preset.SetFloat("_ImageType", 0f);  // 360 degrees.
            preset.SetFloat("_Exposure", 1f);
            preset.SetFloat("_Rotation", 0f);
            preset.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            owned.Add(preset);
            skyPresets.Add(preset);
            skyNames.Add(skyName);
        }

        if (skyPresets.Count > 0)
        {
            activeSkyIndex = -1;
            Debug.Log("AtmosphereAndWeather: HDRI sky presets loaded (" + string.Join(", ", skyNames) + ").");
        }
    }

    private void ApplySkyPreset(float hour, float elevation, float clouds)
    {
        int want;
        if (elevation > 0.42f) want = 0;             // Clear day.
        else if (elevation > -0.12f) want = 1;        // Golden hour / sunset skyline.
        else if (elevation > -0.55f) want = 2;        // Moody dusk.
        else want = 3;                                // Night city.

        want = Mathf.Clamp(want, 0, skyPresets.Count - 1);
        Material chosen = skyPresets[want];
        if (want != activeSkyIndex)
        {
            activeSkyIndex = want;
            activeSky = chosen;
            RenderSettings.skybox = chosen;
            nextProbeRefresh = Mathf.Min(nextProbeRefresh, Time.time + 0.25f);
        }

        float exposure;
        if (want == 0) exposure = Mathf.Lerp(0.85f, 1.05f, Mathf.InverseLerp(0.42f, 0.9f, elevation));
        else if (want == 1) exposure = 1f;
        else if (want == 2) exposure = 0.95f;
        else exposure = 0.9f;
        exposure *= Mathf.Lerp(1f, 0.72f, clouds);

        chosen.SetFloat("_Exposure", exposure);
        chosen.SetFloat("_Rotation", 30f + (hour - 12f) * 9f);
    }

    private static Light CreateDirectional(string lightName, Color color)
    {
        Light light = new GameObject(lightName).AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.shadows = LightShadows.Soft;
        light.intensity = 0f;
        return light;
    }

    private void CollectCity()
    {
        if (cityRoot == null)
        {
            GameObject city = GameObject.Find("City");
            if (city == null) return;

            cityRoot = city.transform;
        }

        Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        foreach (MeshRenderer item in cityRoot.GetComponentsInChildren<MeshRenderer>())
        {
            Material original = item.sharedMaterial;
            if (original == null) continue;

            bool isRoad = original.name == "Asphalt" || original.name == "City Road";
            bool isPuddle = original.name == "Puddle";
            bool isGlowing = original.IsKeywordEnabled("_EMISSION");
            if (isPuddle) puddles.Add(item);
            if (!isRoad && !isGlowing) continue;

            // Work on copies so imported material assets are never edited.
            if (!copies.TryGetValue(original, out Material copy))
            {
                copy = new Material(original);
                copies.Add(original, copy);
                owned.Add(copy);
                if (isRoad) roads.Add(copy);
                if (isGlowing) glowing.Add((copy, copy.GetColor("_EmissionColor")));
            }

            item.sharedMaterial = copy;
        }

        foreach (Light light in cityRoot.GetComponentsInChildren<Light>())
        {
            if (light.name == "PointLight") lamps.Add((light, light.intensity));
        }
    }

    private void CreateRain()
    {
        GameObject go = new GameObject("Rain");
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // Box shape emits downward.
        rain = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = rain.main;
        main.startLifetime = 1f;
        main.startSpeed = 24f;
        main.startSize = 0.025f;
        main.maxParticles = 4000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.ShapeModule shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(34f, 34f, 1f);

        ParticleSystemRenderer view = go.GetComponent<ParticleSystemRenderer>();
        view.renderMode = ParticleSystemRenderMode.Stretch;
        view.lengthScale = 14f;
        view.sharedMaterial = CombatVfx.GetMaterial(new Color(0.22f, 0.28f, 0.4f));

        ParticleSystem.EmissionModule emission = rain.emission;
        emission.rateOverTime = 0f;
    }

    public void SetHour(float newHour)
    {
        CityClock.SetHour(newHour);
        OnClockJumped();
    }

    /// <summary>Relights at once after [O], a bench rest or any other jump in time.</summary>
    private void OnClockJumped()
    {
        lastHour = CityClock.Hour;
        nextApply = 0f;
        nextProbeRefresh = Time.time + 0.5f;
        HourChanged?.Invoke(lastHour);
    }

    public void SetWeather(WeatherState next)
    {
        weather = next;
        bool raining = weather == WeatherState.Rain || weather == WeatherState.Storm;
        Raining = raining;

        if (rain != null)
        {
            ParticleSystem.EmissionModule emission = rain.emission;
            emission.rateOverTime = weather == WeatherState.Storm ? 3000f : raining ? 1400f : 0f;
        }

        if (AudioManager.Instance != null)
        {
            if (raining) AudioManager.Instance.StartLoop("rain");
            else AudioManager.Instance.StopLoop("rain");
        }

        nextLightning = Time.time + 4f;
        nextProbeRefresh = Time.time + 8f;
        WeatherChanged?.Invoke(weather);
    }

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys != null && Time.timeScale > 0f)
        {
            if (keys.oKey.wasPressedThisFrame) SetHour(CityClock.Hour + 3f);
            if (keys.gKey.wasPressedThisFrame) SetWeather((WeatherState)(((int)weather + 1) % 4));
        }

        if (dayLengthSeconds > 0f) CityClock.Advance(24f / dayLengthSeconds * Time.deltaTime);

        // More than 0.1 h since last frame means something else moved the clock (15 degrees = 1 h).
        if (Mathf.Abs(Mathf.DeltaAngle(lastHour * 15f, CityClock.Hour * 15f)) > 1.5f) OnClockJumped();
        lastHour = CityClock.Hour;

        float wetTarget = weather == WeatherState.Clear ? 0f : weather == WeatherState.Overcast ? 0.15f : 1f;
        float cloudTarget = weather == WeatherState.Clear ? 0f : weather == WeatherState.Storm ? 1f : 0.65f;
        wetness = Mathf.MoveTowards(wetness, wetTarget, Time.deltaTime * 0.15f);
        clouds = Mathf.MoveTowards(clouds, cloudTarget, Time.deltaTime * 0.25f);

        TickLightning();

        Camera view = Camera.main;
        if (view != null && rain != null) rain.transform.position = view.transform.position + Vector3.up * 15f;

        if (Time.unscaledTime >= nextApply)
        {
            nextApply = Time.unscaledTime + 0.1f;
            Apply();
        }

        if (Time.time >= nextProbeRefresh)
        {
            nextProbeRefresh = Time.time + Mathf.Max(5f, probeRefreshSeconds);
            if (probeRoutine != null) StopCoroutine(probeRoutine);
            probeRoutine = StartCoroutine(RefreshProbes());
        }
    }

    private void Apply()
    {
        float hour = CityClock.Hour;
        float elevation = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);   // Positive from 06:00 to 18:00.
        float day = Mathf.Clamp01(elevation * 2.5f);
        float golden = Mathf.Clamp01(1f - Mathf.Abs(elevation - 0.12f) * 1.5f);   // Long, low gold on both ends of the day.
        float night = 1f - day;
        float dim = 1f - clouds * 0.65f;

        sun.enabled = elevation > 0f;
        sun.intensity = Mathf.Lerp(0.5f, 1.9f, day) * dim;
        sun.color = Color.Lerp(new Color(1f, 0.93f, 0.8f), new Color(1f, 0.62f, 0.27f), golden);
        sun.transform.rotation = Quaternion.Euler(Mathf.Max(4f, elevation * 65f), (hour - 12f) * 8f, 0f);

        moon.enabled = !sun.enabled;
        moon.intensity = 0.35f * dim;
        moon.transform.rotation = Quaternion.Euler(45f, 30f, 0f);

        Color skyAmbient = Color.Lerp(new Color(0.06f, 0.085f, 0.145f), new Color(0.43f, 0.48f, 0.5f), day);
        Color horizon = Color.Lerp(new Color(0.045f, 0.06f, 0.09f), new Color(0.52f, 0.49f, 0.4f), day);
        horizon = Color.Lerp(horizon, new Color(0.62f, 0.4f, 0.21f), golden * day * (1f - clouds));
        RenderSettings.ambientSkyColor = skyAmbient * (1f - clouds * 0.3f);
        RenderSettings.ambientEquatorColor = horizon;
        RenderSettings.fogColor = Color.Lerp(horizon, new Color(0.25f, 0.28f, 0.32f) * (0.3f + day), clouds);
        RenderSettings.fogDensity = Mathf.Lerp(0.0027f, 0.0085f, clouds);

        if (skyPresets.Count > 0)
        {
            ApplySkyPreset(hour, elevation, clouds);
        }
        else if (sky != null)
        {
            sky.SetFloat("_Exposure", Mathf.Lerp(0.2f, 1.15f, day) * dim);
            sky.SetColor("_SkyTint", Color.Lerp(new Color(0.5f, 0.5f, 0.55f), new Color(0.8f, 0.45f, 0.35f), golden));
            sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(1f, 1.6f, golden));
        }

        foreach ((Material material, Color emission) in glowing)
        {
            material.SetColor("_EmissionColor", emission * Mathf.Lerp(0.25f, 1.2f, night));
        }

        float lampScale = Mathf.Clamp01(night + clouds * 0.4f);
        foreach ((Light light, float intensity) in lamps)
        {
            if (light == null) continue;

            light.enabled = lampScale > 0.05f;
            light.intensity = intensity * lampScale;
        }

        foreach (Material road in roads)
        {
            road.SetFloat("_Smoothness", Mathf.Lerp(0.5f, 0.93f, wetness));
        }

        foreach (Renderer puddle in puddles)
        {
            if (puddle != null) puddle.enabled = wetness > 0.3f;
        }
    }

    private void TickLightning()
    {
        lightning.enabled = Time.time < flashUntil;
        if (weather != WeatherState.Storm || Time.time < nextLightning) return;

        nextLightning = Time.time + UnityEngine.Random.Range(5f, 13f);
        flashUntil = Time.time + 0.12f;
        lightning.intensity = UnityEngine.Random.Range(1.5f, 2.8f);
        lightning.transform.rotation = Quaternion.Euler(50f, UnityEngine.Random.Range(0f, 360f), 0f);

        Vector2 ring = UnityEngine.Random.insideUnitCircle.normalized * 150f;
        Vector3 from = new Vector3(ring.x, 140f, ring.y);
        for (int i = 0; i < 6; i++)
        {
            Vector3 to = from + new Vector3(UnityEngine.Random.Range(-9f, 9f), -18f, UnityEngine.Random.Range(-9f, 9f));
            CombatVfx.Beam(from, to, new Color(0.75f, 0.8f, 1f), 0.9f, 0.25f);
            from = to;
        }

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx("thunder");
    }

    private IEnumerator RefreshProbes()
    {
        DynamicGI.UpdateEnvironment();
        foreach (ReflectionProbe probe in SceneQuery.All<ReflectionProbe>())
        {
            yield return null;   // One probe per frame spreads the cost.
            if (probe != null && probe.isActiveAndEnabled) probe.RenderProbe();
        }
    }
}
