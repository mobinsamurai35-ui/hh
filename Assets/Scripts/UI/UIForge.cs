using UnityEngine;
using UnityEngine.UI;

/// <summary>What a piece of the interface is made of. The numbers are read by LampForge.hlsl.</summary>
public enum ForgeElement { Flame, Silk, Coral, Paper, Slag, Ice, Pull, Night, Lamp }

/// <summary>
/// One forged piece of interface: the vitals, a boss bar or the frame of a window. Metal, wells, light, emblem and
/// whatever the current being makes grow out of the metal are drawn by a single shader from a single shape, so nothing
/// is laid on top of anything else. Changing being burns the new one outwards from the emblem.
/// </summary>
public sealed class UIForge : MonoBehaviour
{
    private const float ChangeSeconds = 1.6f;
    private const float Overhang = 110f;       // Room for flames and icicles around a bar or window.

    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int BoxId = Shader.PropertyToID("_Box");
    private static readonly int SizeId = Shader.PropertyToID("_Size");
    private static readonly int FillId = Shader.PropertyToID("_Fill");
    private static readonly int TrailId = Shader.PropertyToID("_Trail");
    private static readonly int BeingId = Shader.PropertyToID("_Being");
    private static readonly int ClockId = Shader.PropertyToID("_Clock");
    private static readonly int[] Before =
        { Shader.PropertyToID("_DeepA"), Shader.PropertyToID("_BrightA"), Shader.PropertyToID("_AccentA") };
    private static readonly int[] After =
        { Shader.PropertyToID("_DeepB"), Shader.PropertyToID("_BrightB"), Shader.PropertyToID("_AccentB") };

    private Material material;
    private FxStyle style;
    private ForgeElement from = ForgeElement.Lamp;
    private ForgeElement to = ForgeElement.Lamp;
    private float change = 1f;
    private float power = 1f, wantedPower = 1f;
    private float hit;
    private float holdUntil;
    private Vector3 target = Vector3.one;      // Energy, health, stamina.
    private Vector3 shown = Vector3.one;
    private Vector3 trail = Vector3.one;
    private bool painted;
    private float shownAt = -1f;

    public RectTransform Root => (RectTransform)transform;

    /// <summary>The medallion with energy, health and stamina. The position is the middle of the medallion.</summary>
    public static UIForge Vitals(Transform parent, Vector2 anchor, Vector2 middle)
    {
        Vector4 box = new Vector4(-190f, -165f, 560f, 195f);
        UIForge forge = Create(parent, "Vitals Forge", 0f, Vector2.zero, box);
        RectTransform rect = forge.Root;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(-box.x / (box.z - box.x), -box.y / (box.w - box.y));
        rect.sizeDelta = new Vector2(box.z - box.x, box.w - box.y);
        rect.anchoredPosition = middle;
        return forge;
    }

    public static UIForge Boss(Transform parent, Vector2 anchor, Vector2 middle, float width)
    {
        Vector2 half = new Vector2(width * 0.5f + Overhang, Overhang);
        UIForge forge = Create(parent, "Boss Forge", 1f, new Vector2(width, 0f), new Vector4(-half.x, -half.y, half.x, half.y));
        RectTransform rect = forge.Root;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = Vector2.one * 0.5f;
        rect.sizeDelta = half * 2f;
        rect.anchoredPosition = middle;
        return forge;
    }

    /// <summary>A frame around a panel of the given size. Only its corners and crest let the being through.</summary>
    public static UIForge Window(Transform parent, Vector2 size)
    {
        Vector2 half = size * 0.5f + Vector2.one * Overhang;
        UIForge forge = Create(parent, "Window Forge", 2f, size, new Vector4(-half.x, -half.y, half.x, half.y));
        RectTransform rect = forge.Root;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.sizeDelta = half * 2f;
        rect.anchoredPosition = Vector2.zero;
        return forge;
    }

    private static UIForge Create(Transform parent, string pieceName, float shape, Vector2 size, Vector4 box)
    {
        RawImage image = new GameObject(pieceName, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        UIForge forge = image.gameObject.AddComponent<UIForge>();
        Shader shader = Resources.Load<Shader>("UIForge");
        if (shader == null)
        {
            Debug.LogError("Assets/Resources/UIForge.shader is missing.");
            image.enabled = false;
            return forge;
        }

        forge.material = new Material(shader) { name = pieceName, hideFlags = HideFlags.HideAndDontSave };
        forge.material.SetFloat(ShapeId, shape);
        forge.material.SetVector(SizeId, size);
        forge.material.SetVector(BoxId, box);
        image.material = forge.material;
        return forge;
    }

    private void OnEnable() => shownAt = Time.unscaledTime;

    private void OnDestroy() => Destroy(material);

    /// <summary>Takes on the look of a being. An awakened one grows further out of the metal.</summary>
    public void Paint(FxStyle next, bool awakened = false)
    {
        if (material == null) return;

        wantedPower = awakened ? 1.45f : 1f;
        if (painted && next.Element == to && next.Bright == style.Bright) return;

        Colour(Before, painted ? style : next);
        Colour(After, next);
        from = painted ? to : next.Element;
        to = next.Element;
        change = painted && isActiveAndEnabled && Time.unscaledTime - shownAt > 0.2f ? 0f : 1f;   // It burns over in front of you, not while a window opens.
        style = next;
        painted = true;
    }

    private void Colour(int[] slots, FxStyle look)
    {
        material.SetColor(slots[0], look.Deep);
        material.SetColor(slots[1], look.Bright);
        material.SetColor(slots[2], look.Accent);
    }

    public void SetEnergy(float value) => target.x = Mathf.Clamp01(value);

    public void SetStamina(float value) => target.z = Mathf.Clamp01(value);

    public void SetHealth(float value)
    {
        value = Mathf.Clamp01(value);
        if (value < target.y - 0.004f)
        {
            holdUntil = Time.time + 0.45f;
            hit = 1f;
        }

        target.y = value;
    }

    /// <summary>Jumps to a value, for a new boss.</summary>
    public void Snap(float health)
    {
        target.y = shown.y = trail.y = Mathf.Clamp01(health);
        hit = 0f;
    }

    private void Update()
    {
        if (material == null) return;

        float delta = Time.unscaledDeltaTime;
        change = Mathf.MoveTowards(change, 1f, delta / ChangeSeconds);
        power = Mathf.MoveTowards(power, wantedPower, delta * 0.8f);
        hit = Mathf.MoveTowards(hit, 0f, delta * 3.5f);
        for (int i = 0; i < 3; i++)
        {
            shown[i] = Mathf.MoveTowards(shown[i], target[i], delta * (i == 0 ? 1.2f : 2.5f));
            trail[i] = shown[i] >= trail[i] || i != 1 ? shown[i]
                : Time.time >= holdUntil ? Mathf.MoveTowards(trail[i], shown[i], delta * 0.6f) : trail[i];
        }

        material.SetVector(FillId, new Vector4(shown.x, shown.y, shown.z, hit));
        material.SetVector(TrailId, trail);
        material.SetVector(BeingId, new Vector4((float)from, (float)to, Mathf.SmoothStep(0f, 1f, change), power));
        material.SetFloat(ClockId, Mathf.Repeat(Time.unscaledTime, 3600f));   // Small numbers keep the noise fine.
    }
}
