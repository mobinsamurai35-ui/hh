using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The energy gauge: a glass containment cell in a thin steel ring. Energy is both the liquid level
/// and the arc of plasma around it, coloured and animated by the current form.
/// </summary>
public sealed class UIEnergyCore : MonoBehaviour
{
    private const float Orb = 104f;

    private UIAura aura;
    private Image halo;
    private Image steel;
    private Image charge;
    private Image swirl;
    private Image innerSteel;
    private RectTransform liquid;
    private UIGradient liquidGradient;
    private RawImage wave;
    private RawImage churn;
    private RawImage counterChurn;
    private UIParticles particles;
    private Text number;
    private float target = 1f;
    private float level = 1f;
    private float spin = 24f;
    private int shownPercent = -1;
    private Color bright = Color.white;

    public static UIEnergyCore Create(Transform parent)
    {
        RectTransform body = UITheme.Group(parent, "EnergyCore");
        UIEnergyCore core = body.gameObject.AddComponent<UIEnergyCore>();
        UITheme.Pin(core, Vector2.zero, new Vector2(30f, 30f), new Vector2(140f, 140f));
        core.Assemble(body);
        core.aura = UIAura.Behind(body, 34, true, -6f);
        return core;
    }

    private void Assemble(RectTransform body)
    {
        halo = UIArt.Light(body, UIArt.Glow, Color.clear);
        UITheme.At(halo, 0f, 0f, 230f, 230f);

        Image backing = UITheme.Box(body, UIArt.Disc, new Color(0.012f, 0.016f, 0.022f, 0.97f));
        UITheme.At(backing, 0f, 0f, 136f, 136f);

        swirl = UIArt.Light(body, UIArt.ArcRing, Color.white);
        UITheme.At(swirl, 0f, 0f, 136f, 136f);

        charge = UIArt.Light(body, UIArt.ArcRing, Color.white);
        UITheme.At(charge, 0f, 0f, 136f, 136f);
        charge.type = Image.Type.Filled;
        charge.fillMethod = Image.FillMethod.Radial360;
        charge.fillOrigin = (int)Image.Origin360.Top;
        charge.fillClockwise = true;

        Image glass = UITheme.Box(body, UIArt.Disc, Color.white);
        UITheme.At(glass, 0f, 0f, Orb, Orb);
        glass.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        glass.gameObject.AddComponent<UIGradient>().Set(new Color(0.008f, 0.012f, 0.018f),
            new Color(0.05f, 0.075f, 0.095f), true);

        Image fluid = UITheme.Box(glass.transform, null, Color.white);
        liquid = UITheme.Pin(fluid, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Orb, Orb));
        liquidGradient = fluid.gameObject.AddComponent<UIGradient>();
        fluid.gameObject.AddComponent<RectMask2D>();
        churn = Layer(fluid.transform, "Churn", UIArt.Plasma, true);
        counterChurn = Layer(fluid.transform, "Counter Churn", UIArt.Plasma, true);

        wave = Layer(glass.transform, "Wave", UIArt.Wave, false);
        UITheme.At(wave, 0f, 0f, Orb, 14f);

        RectTransform field = UITheme.Group(glass.transform, "Particles");
        particles = field.gameObject.AddComponent<UIParticles>();
        particles.Build(14);

        Image depth = UITheme.Box(glass.transform, UIArt.Glow, new Color(0f, 0f, 0f, 0.65f));
        UITheme.At(depth, 16f, -34f, 160f, 120f);

        Image shine = UIArt.Light(body, UIArt.Glow, new Color(0.85f, 0.93f, 1f, 0.45f));
        UITheme.At(shine, -15f, 29f, 62f, 32f);
        shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 30f);

        innerSteel = UITheme.Box(body, UIArt.MetalRing, UITheme.Metal);
        UITheme.At(innerSteel, 0f, 0f, 111f, 111f);
        steel = UITheme.Box(body, UIArt.MetalRing, UITheme.Metal);
        UITheme.At(steel, 0f, 0f, 142f, 142f);

        number = UITheme.Shade(UITheme.Label(body, string.Empty, 30, UITheme.White));
        UITheme.At(number, 0f, 0f, 90f, 36f);
    }

    private static RawImage Layer(Transform parent, string layerName, Texture texture, bool additive)
    {
        RawImage image = new GameObject(layerName, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(parent, false);
        image.texture = texture;
        image.raycastTarget = false;
        if (additive)
        {
            image.material = UIArt.Additive;
            UITheme.Stretch(image);
        }

        return image;
    }

    public void Paint(FxStyle style, bool awakened)
    {
        bright = style.Bright;
        spin = awakened ? 110f : 24f * style.Speed;
        liquidGradient.Set(style.Deep, style.Bright, true);
        wave.color = Color.Lerp(style.Bright, style.Accent, 0.5f);
        churn.color = new Color(style.Accent.r, style.Accent.g, style.Accent.b, 0.6f);
        counterChurn.color = new Color(style.Bright.r, style.Bright.g, style.Bright.b, 0.55f);
        steel.color = Color.Lerp(UITheme.Metal, style.Bright, 0.25f);
        innerSteel.color = steel.color;
        particles.Paint(style);
        aura.Paint(style);
    }

    public void Set(float value) => target = Mathf.Clamp01(value);

    private void Update()
    {
        level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime * 1.2f);
        float surface = level * Orb;
        float now = Time.unscaledTime;

        liquid.sizeDelta = new Vector2(Orb, surface);
        wave.rectTransform.anchoredPosition = new Vector2(0f, surface - Orb * 0.5f);
        wave.uvRect = new Rect(now * 0.45f, 0f, 1.6f, 1f);
        churn.uvRect = new Rect(now * 0.11f, -now * 0.19f, 0.8f, 1.4f);
        counterChurn.uvRect = new Rect(-now * 0.17f, -now * 0.08f, 1.1f, 1.8f);

        charge.fillAmount = level;
        charge.color = bright;
        swirl.color = new Color(bright.r, bright.g, bright.b, 0.3f);
        swirl.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * spin);

        Color glow = bright;
        glow.a = 0.28f + 0.1f * Mathf.Sin(Time.unscaledTime * 2.5f);
        halo.color = glow;

        int percent = Mathf.RoundToInt(level * 100f);
        if (percent != shownPercent)
        {
            shownPercent = percent;
            number.text = percent.ToString();
        }
    }
}
