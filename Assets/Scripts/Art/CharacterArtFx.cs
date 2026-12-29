using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Emissive ring + light aura used for Ultimate forms and the enemy boss. Two counter-rotating HDR line rings
/// (bloom picks them up through the scene's post-process volume) and a pulsing point light sell the "charged"
/// look without needing per-character particle assets.
/// </summary>
public sealed class CharacterArtAura : MonoBehaviour
{
    private const int RingSegments = 56;

    private static Material ringMaterial;
    private static Shader ringShader;

    private LineRenderer ringA;
    private LineRenderer ringB;
    private Light glow;
    private Color tint = new Color(1f, 0.34f, 0.08f, 1f);
    private float radius = 0.6f;
    private float height = 1.2f;
    private float baseIntensity = 2.2f;
    private float spinSpeed = 85f;
    private float flash;
    private Color ringColor = Color.white;

    public static CharacterArtAura Attach(GameObject host, Color tint, float radius, float height, bool hostile = false)
    {
        GameObject go = new GameObject("AuraFx");
        go.transform.SetParent(host.transform, false);
        CharacterArtAura aura = go.AddComponent<CharacterArtAura>();
        aura.Configure(tint, radius, height, hostile);
        return aura;
    }

    public void Configure(Color newTint, float newRadius, float newHeight, bool hostile = false)
    {
        tint = new Color(Mathf.Max(0.02f, newTint.r), Mathf.Max(0.02f, newTint.g), Mathf.Max(0.02f, newTint.b), 1f);
        radius = Mathf.Max(0.2f, newRadius);
        height = Mathf.Max(0.4f, newHeight);
        baseIntensity = hostile ? 2.6f : 2.2f;
        spinSpeed = hostile ? 55f : 90f;
        float width = Mathf.Clamp(radius * 0.055f, 0.028f, 0.085f);

        ringA = EnsureRing(ringA, "AuraRingA", radius, width, 0.03f);
        ringB = EnsureRing(ringB, "AuraRingB", radius * 0.72f, width * 0.7f, 0.05f);

        if (glow == null)
        {
            GameObject lightObject = new GameObject("AuraLight");
            lightObject.transform.SetParent(transform, false);
            glow = lightObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.shadows = LightShadows.None;
        }
        glow.transform.localPosition = new Vector3(0f, height * 0.56f, 0.08f);
        glow.color = tint;
        glow.range = Mathf.Max(2.5f, height * 2.4f);
        glow.intensity = baseIntensity;

        // HDR ring colour so bloom lifts it off the scene.
        ringColor = new Color(tint.r * 3.0f, tint.g * 3.0f, tint.b * 3.0f, 1f);
        ApplyGradient(ringA, 0.95f, 0.22f);
        ApplyGradient(ringB, 0.7f, 0.15f);
    }

    /// <summary>Short over-bright burst played when the form is entered.</summary>
    public void Flash()
    {
        flash = 1f;
    }

    private LineRenderer EnsureRing(LineRenderer ring, string ringName, float ringRadius, float width, float y)
    {
        if (ring == null)
        {
            GameObject go = new GameObject(ringName);
            go.transform.SetParent(transform, false);
            ring = go.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.alignment = LineAlignment.View;
            ring.textureMode = LineTextureMode.Stretch;
            ring.numCornerVertices = 3;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.sharedMaterial = RingMaterial();
            ring.positionCount = RingSegments;
        }
        ring.transform.localPosition = new Vector3(0f, y, 0f);
        ring.widthMultiplier = width;
        for (int i = 0; i < RingSegments; i++)
        {
            float a = (Mathf.PI * 2f * i) / RingSegments;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * ringRadius, 0f, Mathf.Sin(a) * ringRadius));
        }
        return ring;
    }

    private void ApplyGradient(LineRenderer ring, float edgeAlpha, float midAlpha)
    {
        if (ring == null) return;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(ringColor, 0f),
                new GradientColorKey(ringColor, 0.5f),
                new GradientColorKey(ringColor, 1f),
            },
            new[]
            {
                new GradientAlphaKey(edgeAlpha, 0f),
                new GradientAlphaKey(midAlpha, 0.5f),
                new GradientAlphaKey(edgeAlpha, 1f),
            });
        ring.colorGradient = gradient;
    }

    private static Material RingMaterial()
    {
        if (ringMaterial != null) return ringMaterial;
        if (ringShader == null)
        {
            ringShader = Shader.Find("Sprites/Default");
            if (ringShader == null) ringShader = CharacterArtLibrary.UnlitShader;
        }
        ringMaterial = new Material(ringShader != null ? ringShader : Shader.Find("Universal Render Pipeline/Lit"));
        ringMaterial.name = "ArtAuraRing";
        return ringMaterial;
    }

    private void Update()
    {
        if (ringA == null || glow == null) return;
        float t = Time.time;
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 2.4f);
        float pulse = 0.84f + 0.16f * Mathf.Sin(t * 4.3f);
        glow.intensity = baseIntensity * pulse + flash * 7f;

        float spin = spinSpeed + flash * 240f;
        ringA.transform.localRotation = Quaternion.Euler(0f, t * spin, 0f);
        if (ringB != null) ringB.transform.localRotation = Quaternion.Euler(0f, -t * spin * 0.68f + 35f, 0f);
        float s = 1f + 0.04f * Mathf.Sin(t * 3.2f) + flash * 0.24f;
        ringA.transform.localScale = new Vector3(s, 1f, s);
        if (ringB != null) ringB.transform.localScale = new Vector3(s * 1.04f, 1f, s * 1.04f);
    }

    private void OnDestroy()
    {
        if (glow != null) Destroy(glow.gameObject);
    }
}

/// <summary>Gentle hover / sway for floating characters (Ship). Moves only the model instance, never the root.</summary>
public sealed class ArtIdleMotion : MonoBehaviour
{
    public float bobAmplitude = 0.055f;
    public float bobFrequency = 0.6f;
    public float swayDegrees = 4f;

    private Vector3 basePosition;
    private Quaternion baseRotation;
    private float phase;

    private void Awake()
    {
        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
        phase = Random.value * Mathf.PI * 2f;
    }

    private void Update()
    {
        float t = Time.time * bobFrequency * Mathf.PI * 2f + phase;
        transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(t) * bobAmplitude);
        float sway = Mathf.Sin(t * 0.5f) * swayDegrees;
        transform.localRotation = baseRotation * Quaternion.Euler(sway * 0.4f, 0f, Mathf.Sin(t) * swayDegrees * 0.6f);
    }
}
