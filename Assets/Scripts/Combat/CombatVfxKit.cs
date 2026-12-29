using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sparks, dust, embers, slash arcs and ground cracks. Three shared particle systems serve every fighter,
/// so a crowded fight adds particles, never objects.
/// </summary>
public sealed class CombatVfxKit : MonoBehaviour
{
    private const int ArcSteps = 22;
    private const int ArcCount = 10;

    private sealed class Arc
    {
        public Transform Root;
        public MeshRenderer View;
        public Color Color;
        public float Age = 99f;
        public float Life;
        public float Size;
        public float Spin;
    }

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");
    private static CombatVfxKit instance;

    private readonly List<Arc> arcs = new List<Arc>();
    private readonly List<Object> owned = new List<Object>();
    private MaterialPropertyBlock block;
    private ParticleSystem sparks, dust, embers;
    private Light flash;
    private float flashPower;
    private int nextArc;

    private static CombatVfxKit Kit
    {
        get
        {
            if (instance == null) instance = new GameObject("CombatVfxKit").AddComponent<CombatVfxKit>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        Texture2D soft = SoftDot();
        Material add = Blend("Vfx Add", soft, true);
        Material smoke = Blend("Vfx Smoke", soft, false);

        sparks = Create("Sparks", add, 900, 2.4f);
        ParticleSystemRenderer streaks = sparks.GetComponent<ParticleSystemRenderer>();
        streaks.renderMode = ParticleSystemRenderMode.Stretch;
        streaks.velocityScale = 0.045f;
        streaks.lengthScale = 1.4f;
        ParticleSystem.CollisionModule bounce = sparks.collision;
        bounce.enabled = true;
        bounce.type = ParticleSystemCollisionType.World;
        bounce.quality = ParticleSystemCollisionQuality.Low;
        bounce.collidesWith = 1;
        bounce.bounce = 0.35f;
        bounce.lifetimeLoss = 0.25f;

        dust = Create("Dust", smoke, 500, -0.02f);
        ParticleSystem.SizeOverLifetimeModule grow = dust.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));
        ParticleSystem.LimitVelocityOverLifetimeModule drag = dust.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.4f;
        drag.dampen = 0.12f;

        embers = Create("Embers", add, 500, -0.18f);
        ParticleSystem.NoiseModule drift = embers.noise;
        drift.enabled = true;
        drift.strength = 0.8f;
        drift.frequency = 0.7f;

        Mesh crescent = Crescent();
        for (int i = 0; i < ArcCount; i++)
        {
            GameObject go = new GameObject("Slash", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = crescent;
            MeshRenderer view = go.GetComponent<MeshRenderer>();
            view.sharedMaterial = add;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.enabled = false;
            arcs.Add(new Arc { Root = go.transform, View = view });
        }

        flash = new GameObject("Impact Light").AddComponent<Light>();
        flash.transform.SetParent(transform, false);
        flash.type = LightType.Point;
        flash.range = 7f;
        flash.shadows = LightShadows.None;
        flash.enabled = false;
    }

    private void OnDestroy()
    {
        foreach (Object item in owned) Destroy(item);
    }

    // ---------------------------------------------------------------- Public effects

    /// <summary>A hit landing: sparks along the blow, a flash of light, and stone dust on heavy hits.</summary>
    public static void Impact(Vector3 point, Vector3 direction, bool heavy, Color color)
    {
        CombatVfxKit kit = Kit;
        Vector3 forward = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.up;
        int count = heavy ? 34 : 14;
        for (int i = 0; i < count; i++)
        {
            Vector3 spread = (forward + Random.insideUnitSphere * 0.75f + Vector3.up * 0.25f).normalized;
            kit.Emit(kit.sparks, point, spread * Random.Range(4f, heavy ? 15f : 9f),
                Color.Lerp(color, Color.white, Random.Range(0.35f, 0.85f)), Random.Range(0.03f, heavy ? 0.085f : 0.055f),
                Random.Range(0.18f, 0.55f));
        }

        // One bright core frame reads as contact even when the blade is hidden.
        kit.Emit(kit.embers, point, Vector3.zero, Color.Lerp(color, Color.white, 0.7f), heavy ? 1.7f : 0.9f, 0.09f);
        kit.flash.transform.position = point - forward * 0.3f;
        kit.flash.color = Color.Lerp(color, Color.white, 0.4f);
        kit.flashPower = heavy ? 26f : 11f;
        if (heavy) Dust(point, 0.8f, 6);
    }

    public static void Dust(Vector3 point, float size, int count)
    {
        CombatVfxKit kit = Kit;
        for (int i = 0; i < count; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), Random.Range(0.05f, 0.45f), Mathf.Sin(angle));
            float shade = Random.Range(0.32f, 0.5f);
            kit.Emit(kit.dust, point + outward * (0.25f * size), outward * (Random.Range(1f, 3.4f) * size),
                new Color(shade, shade * 0.94f, shade * 0.88f, Random.Range(0.14f, 0.32f)),
                Random.Range(0.7f, 1.6f) * size, Random.Range(0.6f, 1.3f));
        }
    }

    public static void Embers(Vector3 point, float size, Color color, int count)
    {
        CombatVfxKit kit = Kit;
        for (int i = 0; i < count; i++)
        {
            kit.Emit(kit.embers, point + Random.insideUnitSphere * (0.6f * size),
                Random.insideUnitSphere * 1.6f + Vector3.up * Random.Range(0.4f, 2f), color,
                Random.Range(0.03f, 0.1f), Random.Range(0.7f, 1.9f));
        }
    }

    /// <summary>The path of a swing. Alternates side with each step of a combo; heavy swings come down.</summary>
    public static void Slash(Transform fighter, float size, int variant, bool heavy, Color color)
    {
        CombatVfxKit kit = Kit;
        Arc arc = kit.arcs[kit.nextArc++ % ArcCount];
        float tilt = heavy ? 78f : variant % 2 == 0 ? 16f : -20f;
        float side = variant % 2 == 0 ? 1f : -1f;
        arc.Root.SetPositionAndRotation(fighter.position + Vector3.up * (1.15f * size) + fighter.forward * (0.25f * size),
            fighter.rotation * Quaternion.Euler(0f, 0f, tilt * side));
        arc.Size = (heavy ? 2.3f : 1.7f) * size;
        arc.Life = heavy ? 0.26f : 0.17f;
        arc.Spin = -260f * side;
        arc.Color = Color.Lerp(color, Color.white, 0.35f) * (heavy ? 2.2f : 1.5f);
        arc.Age = 0f;
        arc.View.enabled = true;
    }

    /// <summary>A slam: a dust ring, thrown stones and embers.</summary>
    public static void Slam(Vector3 point, float radius, Color color)
    {
        CombatVfxKit kit = Kit;
        int count = Mathf.Clamp(Mathf.RoundToInt(radius * 7f), 16, 60);
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0.12f, Mathf.Sin(angle));
            kit.Emit(kit.dust, point + outward * 0.6f, outward * (radius * 1.5f), new Color(0.42f, 0.39f, 0.36f, 0.3f),
                Random.Range(1.2f, 2.4f), Random.Range(0.7f, 1.2f));
            kit.Emit(kit.sparks, point + outward * 0.5f, (outward + Vector3.up * Random.Range(0.6f, 1.6f)) * Random.Range(3f, 7f),
                Color.Lerp(color, Color.white, 0.3f), Random.Range(0.05f, 0.12f), Random.Range(0.4f, 0.9f));
        }

        kit.flash.transform.position = point + Vector3.up;
        kit.flash.color = color;
        kit.flashPower = 40f;
        Embers(point, radius * 0.6f, color, 24);
    }

    // ---------------------------------------------------------------- Internals

    private void Emit(ParticleSystem system, Vector3 point, Vector3 velocity, Color color, float size, float life)
    {
        system.Emit(new ParticleSystem.EmitParams
        {
            position = point,
            velocity = velocity,
            startColor = color,
            startSize = size,
            startLifetime = life,
            rotation = Random.Range(0f, 360f)
        }, 1);
    }

    private void Update()
    {
        flashPower = Mathf.MoveTowards(flashPower, 0f, Time.deltaTime * 190f);
        flash.enabled = flashPower > 0.05f;
        flash.intensity = flashPower;

        foreach (Arc arc in arcs)
        {
            if (!arc.View.enabled) continue;

            arc.Age += Time.deltaTime;
            float t = arc.Age / arc.Life;
            if (t >= 1f)
            {
                arc.View.enabled = false;
                continue;
            }

            float open = 1f - Mathf.Pow(1f - t, 3f);
            arc.Root.localScale = Vector3.one * (arc.Size * Mathf.Lerp(0.72f, 1.08f, open));
            arc.Root.Rotate(0f, arc.Spin * (1f - t) * Time.deltaTime, 0f, Space.Self);
            Color color = arc.Color * ((1f - t) * (1f - t));
            block.SetColor(BaseColor, color);
            block.SetColor(LegacyColor, color);
            arc.View.SetPropertyBlock(block);
        }
    }

    private ParticleSystem Create(string systemName, Material material, int limit, float gravity)
    {
        GameObject go = new GameObject(systemName);
        go.transform.SetParent(transform, false);
        ParticleSystem system = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = limit;
        main.gravityModifier = gravity;
        main.playOnAwake = false;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;   // Everything goes through Emit.
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystemRenderer view = go.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off;
        return system;
    }

    private Material Blend(string materialName, Texture2D texture, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material material = new Material(shader) { name = materialName, mainTexture = texture };
        material.SetTexture("_BaseMap", texture);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", additive ? 2f : 0f);
        material.SetFloat("_Cull", (float)CullMode.Off);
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

    private Texture2D SoftDot()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % size + 0.5f) / size * 2f - 1f;
            float y = (i / size + 0.5f) / size * 2f - 1f;
            float falloff = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            pixels[i] = new Color(1f, 1f, 1f, falloff * falloff * (3f - 2f * falloff));
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        owned.Add(texture);
        return texture;
    }

    /// <summary>A flat crescent, bright at the leading edge and thin at the tail.</summary>
    private Mesh Crescent()
    {
        Vector3[] vertices = new Vector3[(ArcSteps + 1) * 2];
        Vector2[] uvs = new Vector2[vertices.Length];
        Color[] colors = new Color[vertices.Length];
        int[] triangles = new int[ArcSteps * 6];
        for (int i = 0; i <= ArcSteps; i++)
        {
            float t = i / (float)ArcSteps;
            float angle = Mathf.Lerp(-75f, 75f, t) * Mathf.Deg2Rad;
            Vector3 ray = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            float width = Mathf.Sin(t * Mathf.PI) * 0.3f + 0.01f;
            vertices[i * 2] = ray * (1f - width);
            vertices[i * 2 + 1] = ray;
            uvs[i * 2] = new Vector2(0.5f, 0.05f);
            uvs[i * 2 + 1] = new Vector2(0.5f, 0.62f);   // Through the bright middle of the soft dot.
            colors[i * 2] = colors[i * 2 + 1] = new Color(1f, 1f, 1f, t);
            if (i == ArcSteps) break;

            int v = i * 2;
            int k = i * 6;
            triangles[k] = v;
            triangles[k + 1] = v + 1;
            triangles[k + 2] = v + 2;
            triangles[k + 3] = v + 1;
            triangles[k + 4] = v + 3;
            triangles[k + 5] = v + 2;
        }

        Mesh mesh = new Mesh { name = "Slash Arc", vertices = vertices, uv = uvs, colors = colors, triangles = triangles };
        mesh.RecalculateBounds();
        owned.Add(mesh);
        return mesh;
    }
}
