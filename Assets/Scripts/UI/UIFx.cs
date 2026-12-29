using UnityEngine;
using UnityEngine.UI;

/// <summary>Two-colour gradient across any graphic.</summary>
public sealed class UIGradient : BaseMeshEffect
{
    private Color from = Color.white;
    private Color to = Color.white;
    private bool vertical;

    public void Set(Color start, Color end, bool upwards = false)
    {
        from = start;
        to = end;
        vertical = upwards;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper helper)
    {
        if (!IsActive()) return;

        Rect rect = ((RectTransform)transform).rect;
        UIVertex vertex = default;
        for (int i = 0; i < helper.currentVertCount; i++)
        {
            helper.PopulateUIVertex(ref vertex, i);
            float t = vertical
                ? Mathf.InverseLerp(rect.yMin, rect.yMax, vertex.position.y)
                : Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);
            vertex.color *= Color.Lerp(from, to, t);
            helper.SetUIVertex(vertex, i);
        }
    }
}

/// <summary>A small pooled particle field inside its own RectTransform.</summary>
public sealed class UIParticles : MonoBehaviour
{
    private struct Particle
    {
        public Image Image;
        public Vector2 Position;
        public Vector2 Velocity;
        public Vector2 Size;
        public float Age;
        public float Life;
    }

    private Particle[] pool = new Particle[0];
    private FxStyle style;

    public void Build(int count)
    {
        pool = new Particle[count];
        for (int i = 0; i < count; i++)
        {
            Image image = UIArt.Light(transform, UIArt.Glow, Color.clear);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            pool[i].Image = image;
        }
    }

    public void Paint(FxStyle next)
    {
        style = next;
        for (int i = 0; i < pool.Length; i++)
        {
            Spawn(ref pool[i]);
            pool[i].Age = UnityEngine.Random.value * pool[i].Life;   // Start mid-flight.
        }
    }

    private void Update()
    {
        float delta = Time.unscaledDeltaTime;
        for (int i = 0; i < pool.Length; i++)
        {
            Particle particle = pool[i];
            particle.Age += delta;
            if (particle.Age >= particle.Life) Spawn(ref particle);

            particle.Position += particle.Velocity * delta;
            Draw(particle);
            pool[i] = particle;
        }
    }

    private void Spawn(ref Particle particle)
    {
        Rect area = ((RectTransform)transform).rect;
        float width = Mathf.Max(1f, area.width);
        float height = Mathf.Max(1f, area.height);
        float unit = Mathf.Clamp(height * 0.22f, 3f, 10f);
        Vector2 anywhere = new Vector2(UnityEngine.Random.value * width, UnityEngine.Random.value * height);

        particle.Age = 0f;
        particle.Life = UnityEngine.Random.Range(0.7f, 1.4f) / style.Speed;
        particle.Position = anywhere;
        particle.Velocity = Vector2.zero;
        particle.Size = Vector2.one * unit * UnityEngine.Random.Range(0.7f, 1.6f);
        particle.Image.sprite = UIArt.Glow;
        particle.Image.rectTransform.localRotation = Quaternion.identity;

        switch (style.Motion)
        {
            case FxMotion.Drift:
                particle.Velocity = new Vector2(width * 0.12f, 0f) * style.Speed;
                break;
            case FxMotion.Rise:
                particle.Position.y = 0f;
                particle.Velocity = new Vector2(UnityEngine.Random.Range(-8f, 8f), height * 0.9f * style.Speed);
                break;
            case FxMotion.Fall:
                particle.Position.y = height;
                particle.Velocity = new Vector2(UnityEngine.Random.Range(-10f, 10f), -height * 0.9f * style.Speed);
                break;
            case FxMotion.Streak:
                particle.Position.x = UnityEngine.Random.value * width * 0.6f;
                particle.Velocity = new Vector2(width * 0.8f * style.Speed, 0f);
                particle.Size = new Vector2(unit * 7f, Mathf.Max(2f, unit * 0.45f));
                break;
            case FxMotion.Twinkle:
                particle.Size *= 1.3f;
                break;
            case FxMotion.Jitter:
                particle.Life = UnityEngine.Random.Range(0.08f, 0.2f) / style.Speed;
                particle.Size = new Vector2(unit * 3.5f, 2f);
                particle.Image.sprite = null;
                particle.Image.rectTransform.localRotation =
                    Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-60f, 60f));
                break;
            case FxMotion.Ripple:
                particle.Size = Vector2.one * Mathf.Max(height, 16f) * 1.5f;
                particle.Image.sprite = UITheme.Ring;
                break;
            case FxMotion.Slash:
                particle.Size = new Vector2(height * 1.4f, 2.5f);
                particle.Image.sprite = null;
                particle.Image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 55f);
                break;
        }
    }

    private void Draw(Particle particle)
    {
        float t = particle.Age / particle.Life;
        float fade = Mathf.Sin(t * Mathf.PI);
        float scale = style.Motion == FxMotion.Ripple ? t
            : style.Motion == FxMotion.Twinkle ? fade : 1f;

        RectTransform rect = particle.Image.rectTransform;
        rect.anchoredPosition = particle.Position;
        rect.sizeDelta = particle.Size * scale;

        Color color = Color.Lerp(style.Bright, Color.white, 0.45f);
        color.a = style.Motion == FxMotion.None ? 0f
            : style.Motion == FxMotion.Ripple ? (1f - t) * 0.6f : fade * 0.85f;
        particle.Image.color = color;
    }
}

/// <summary>
/// Layered bar: bevelled frame, dark well, damage trail, gradient fill with flowing light,
/// gloss, segment ticks, glowing tip and particles. Flashes when the value drops.
/// </summary>
public sealed class UILiquidBar : MonoBehaviour
{
    private RectTransform root;
    private RectTransform clip;
    private RectTransform trail;
    private UIGradient fillGradient;
    private RawImage flow;
    private RawImage counterFlow;
    private Image edgeFrame;
    private Image leftGem;
    private Image rightGem;
    private Image hitFlash;
    private Image tip;
    private UIParticles particles;
    private float innerWidth;
    private float target = 1f;
    private float shown = 1f;
    private float trailed = 1f;
    private float holdUntil;
    private float flash;
    private float flowSpeed = 0.5f;
    private Color bright = Color.white;

    public RectTransform Root => root;

    public static UILiquidBar Create(Transform parent, string name, float width, float height, int segments,
        int particleCount)
    {
        Image back = UITheme.Box(parent, UIArt.Panel, new Color(0.032f, 0.024f, 0.025f, 0.98f));
        back.name = name;
        back.rectTransform.sizeDelta = new Vector2(width, height);

        UILiquidBar bar = back.gameObject.AddComponent<UILiquidBar>();
        bar.Assemble(back, width, segments, particleCount);
        return bar;
    }

    private void Assemble(Image back, float width, int segments, int particleCount)
    {
        root = back.rectTransform;
        innerWidth = width - 4f;

        RectTransform well = UITheme.Group(root, "Well");
        UITheme.Stretch(well, 2f);

        Image ghost = UITheme.Box(well, null, new Color(1f, 0.82f, 0.5f, 0.8f));
        UITheme.Stretch(ghost);
        trail = ghost.rectTransform;

        clip = UITheme.Group(well, "Fill");
        clip.gameObject.AddComponent<RectMask2D>();

        Image fill = UITheme.Box(clip, null, Color.white);
        FullWidth(fill.rectTransform);
        fillGradient = fill.gameObject.AddComponent<UIGradient>();

        flow = Stream("Flow");
        counterFlow = Stream("Counter Flow");

        Image shade = UITheme.Box(clip, null, Color.white);
        UITheme.Stretch(shade);
        shade.gameObject.AddComponent<UIGradient>().Set(new Color(0f, 0f, 0f, 0.65f), Color.clear, true);

        Image gloss = UITheme.Box(clip, null, Color.white);
        UITheme.Stretch(gloss);
        gloss.rectTransform.anchorMin = new Vector2(0f, 0.58f);
        gloss.gameObject.AddComponent<UIGradient>().Set(new Color(1f, 1f, 1f, 0.03f),
            new Color(1f, 1f, 1f, 0.3f), true);

        RectTransform field = UITheme.Group(clip, "Particles");
        particles = field.gameObject.AddComponent<UIParticles>();
        particles.Build(particleCount);

        for (int i = 1; i < segments; i++)
        {
            Image cut = UITheme.Box(well, null, new Color(0f, 0f, 0f, 0.55f));
            cut.rectTransform.anchorMin = new Vector2(i / (float)segments, 0f);
            cut.rectTransform.anchorMax = new Vector2(i / (float)segments, 1f);
            cut.rectTransform.sizeDelta = new Vector2(1.5f, 0f);
        }

        edgeFrame = UITheme.Box(root, UIArt.Frame, UITheme.Metal);
        UITheme.Stretch(edgeFrame, -1f);

        tip = UIArt.Light(well, UIArt.Glow, Color.white);
        tip.rectTransform.sizeDelta = new Vector2(root.sizeDelta.y * 1.1f, root.sizeDelta.y * 2.2f);

        leftGem = Gem(0f, root.sizeDelta.y);
        rightGem = Gem(1f, root.sizeDelta.y);

        hitFlash = UIArt.Light(root, UIArt.Panel, Color.clear);
        UITheme.Stretch(hitFlash);
    }

    private RawImage Stream(string streamName)
    {
        RawImage stream = new GameObject(streamName, typeof(RectTransform), typeof(RawImage))
            .GetComponent<RawImage>();
        stream.transform.SetParent(clip, false);
        stream.texture = UIArt.Plasma;
        stream.material = UIArt.Additive;
        stream.raycastTarget = false;
        FullWidth(stream.rectTransform);
        return stream;
    }

    /// <summary>A small cut stone capping each end of the frame.</summary>
    private Image Gem(float side, float height)
    {
        Image gem = UITheme.Box(root, UIArt.Shard, Color.white);
        gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = new Vector2(side, 0.5f);
        gem.rectTransform.sizeDelta = new Vector2(height * 0.45f, height * 1.35f);
        return gem;
    }

    private void FullWidth(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(innerWidth, 0f);
        rect.anchoredPosition = Vector2.zero;
    }

    public void Paint(FxStyle style)
    {
        bright = style.Bright;
        flowSpeed = 0.22f * style.Speed;
        fillGradient.Set(style.Deep, style.Bright);
        flow.color = new Color(style.Accent.r, style.Accent.g, style.Accent.b, 0.55f);
        counterFlow.color = new Color(style.Bright.r, style.Bright.g, style.Bright.b, 0.45f);
        edgeFrame.color = Color.Lerp(UITheme.Metal, style.Bright, 0.3f);
        leftGem.color = style.Bright;
        rightGem.color = style.Bright;
        particles.Paint(style);
    }

    public void Set(float value)
    {
        value = Mathf.Clamp01(value);
        if (value < target - 0.004f)
        {
            holdUntil = Time.time + 0.45f;
            flash = 1f;
        }

        target = value;
    }

    /// <summary>Jumps to a value with no animation, for a new target or boss.</summary>
    public void Snap(float value)
    {
        target = Mathf.Clamp01(value);
        shown = target;
        trailed = target;
        flash = 0f;
        Apply();
    }

    private void Update()
    {
        shown = Mathf.MoveTowards(shown, target, Time.deltaTime * 2.5f);
        trailed = shown >= trailed ? shown
            : Time.time >= holdUntil ? Mathf.MoveTowards(trailed, shown, Time.deltaTime * 0.6f) : trailed;
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3.5f);
        Apply();
    }

    private void Apply()
    {
        clip.anchorMax = new Vector2(shown, 1f);
        trail.anchorMax = new Vector2(trailed, 1f);
        float repeat = innerWidth / 160f;
        float now = Time.unscaledTime;
        flow.uvRect = new Rect(-now * flowSpeed, now * 0.07f, repeat, 0.7f);
        counterFlow.uvRect = new Rect(-now * flowSpeed * 2.3f, 0.4f, repeat * 0.6f, 0.5f);
        hitFlash.color = new Color(1f, 0.92f, 0.9f, flash * 0.55f);

        tip.rectTransform.anchorMin = tip.rectTransform.anchorMax = new Vector2(shown, 0.5f);
        Color glow = Color.Lerp(bright, Color.white, 0.5f);
        glow.a = shown > 0.01f && shown < 0.995f ? 0.75f + 0.25f * Mathf.Sin(Time.time * 6f) : 0f;
        tip.color = glow;
    }
}
