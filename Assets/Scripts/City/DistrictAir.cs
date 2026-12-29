using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The air itself. Low mist everywhere, and in each district something of its own drifting through the light:
/// gold dust in the lit street, ash where life was taken, cinders at the foundry, sea fog at the docks,
/// pollen and leaves where life came back. Three particle systems follow the camera, so it costs the same everywhere.
/// </summary>
public sealed class DistrictAir : MonoBehaviour
{
    private readonly struct Mood
    {
        public readonly Color Mote;
        public readonly float Motes, Rise, Flakes, Mist;
        public readonly Color Flake;

        public Mood(Color mote, float motes, float rise, Color flake, float flakes, float mist)
        {
            Mote = mote;
            Motes = motes;
            Rise = rise;
            Flake = flake;
            Flakes = flakes;
            Mist = mist;
        }
    }

    private static readonly Color Ash = new Color(0.17f, 0.155f, 0.15f, 0.8f);

    private readonly List<Object> owned = new List<Object>();
    private ParticleSystem motes, flakes, mist;
    private Transform eye;
    private float nextLook;

    private static Mood For(CityDistrict district, bool alive)
    {
        switch (district)
        {
            case CityDistrict.Core: return new Mood(new Color(1f, 0.74f, 0.36f), 26f, 0.05f, Ash, 0f, 0.7f);
            case CityDistrict.Works: return new Mood(new Color(1f, 0.42f, 0.14f), 60f, 0.8f, Ash, 14f, 0.9f);
            case CityDistrict.Harbor: return new Mood(new Color(0.6f, 0.75f, 0.8f), 10f, 0.02f, Ash, alive ? 0f : 6f, 2.4f);
            case CityDistrict.Gardens:
                return alive
                    ? new Mood(new Color(1f, 0.86f, 0.42f), 60f, 0.12f, new Color(0.75f, 0.42f, 0.12f, 0.95f), 9f, 1.1f)
                    : new Mood(new Color(0.55f, 0.5f, 0.45f), 8f, 0f, new Color(0.23f, 0.17f, 0.12f, 0.95f), 20f, 1.6f);
            default:
                return alive
                    ? new Mood(new Color(1f, 0.78f, 0.42f), 34f, 0.1f, Ash, 0f, 0.7f)
                    : new Mood(new Color(0.5f, 0.52f, 0.58f), 8f, 0f, Ash, 26f, 1.3f);
        }
    }

    private void Start()
    {
        Texture2D dot = Paint(false);
        Texture2D cloud = Paint(true);
        motes = Build("Motes", Blend(dot, true), 420, new Vector3(34f, 13f, 34f), 5f, 9f, 0.02f, 0.07f, 0.5f);
        flakes = Build("Flakes", Blend(dot, false), 420, new Vector3(36f, 14f, 36f), 7f, 11f, 0.04f, 0.12f, 0.6f);
        mist = Build("Mist", Blend(cloud, false), 90, new Vector3(95f, 2.5f, 95f), 12f, 20f, 13f, 27f, 0.25f);
    }

    private void OnDestroy()
    {
        foreach (Object item in owned) Destroy(item);
    }

    private ParticleSystem Build(string systemName, Material material, int limit, Vector3 room, float shortest, float longest,
        float small, float large, float wander)
    {
        GameObject go = new GameObject(systemName);
        go.transform.SetParent(transform, false);
        ParticleSystem system = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = limit;
        main.startSpeed = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
        main.startSize = new ParticleSystem.MinMaxCurve(small, large);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = room;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.NoiseModule drift = system.noise;
        drift.enabled = true;
        drift.strength = wander;
        drift.frequency = 0.25f;
        drift.scrollSpeed = 0.2f;
        ParticleSystem.VelocityOverLifetimeModule wind = system.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        ParticleSystemRenderer view = go.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off;
        view.maxParticleSize = 4f;
        return system;
    }

    private void Update()
    {
        if (eye == null)
        {
            Camera view = Camera.main;
            if (view == null) return;

            eye = view.transform;
        }

        Vector3 at = eye.position;
        motes.transform.position = at + Vector3.up * 2f;
        flakes.transform.position = at + Vector3.up * 5f;
        mist.transform.position = new Vector3(at.x, 1.2f, at.z);
        if (Time.time < nextLook) return;

        nextLook = Time.time + 0.4f;
        CityDistrict district = CityMap.DistrictAt(at);
        Mood mood = For(district, DistrictLife.IsAlive(district));
        float elevation = Mathf.Sin((CityClock.Hour - 6f) / 12f * Mathf.PI);
        float low = Mathf.Clamp01(1f - Mathf.Abs(elevation) * 1.4f);   // Mist gathers at dawn and dusk.

        Set(motes, mood.Mote * 2.4f, mood.Motes, new Vector3(0.25f, mood.Rise, 0.1f));
        Color flake = mood.Flake * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(elevation + 0.3f));
        flake.a = mood.Flake.a;
        Set(flakes, flake, mood.Flakes, new Vector3(0.5f, -0.75f, 0.2f));
        Color air = RenderSettings.fogColor * 1.15f;
        air.a = 0.05f * mood.Mist * Mathf.Lerp(0.7f, 1.5f, low);
        Set(mist, air, 5.5f, new Vector3(0.55f, 0.02f, 0.25f));
    }

    private static void Set(ParticleSystem system, Color color, float perSecond, Vector3 drift)
    {
        ParticleSystem.MainModule main = system.main;
        main.startColor = color;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = perSecond;
        ParticleSystem.VelocityOverLifetimeModule wind = system.velocityOverLifetime;
        wind.x = drift.x;
        wind.y = drift.y;
        wind.z = drift.z;
    }

    private Material Blend(Texture2D texture, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material material = new Material(shader) { mainTexture = texture };
        material.SetTexture("_BaseMap", texture);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", additive ? 2f : 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        owned.Add(material);
        return material;
    }

    private Texture2D Paint(bool cloud)
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % size + 0.5f) / size * 2f - 1f;
            float y = (i / size + 0.5f) / size * 2f - 1f;
            float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            alpha *= alpha * (3f - 2f * alpha);
            if (cloud) alpha *= 0.35f + 0.9f * Mathf.PerlinNoise(x * 2.6f + 9f, y * 2.6f + 4f) * Mathf.PerlinNoise(x * 6f + 2f, y * 6f + 7f) * 2f;
            pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        owned.Add(texture);
        return texture;
    }
}
