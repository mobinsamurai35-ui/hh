using UnityEngine;
using UnityEngine.UI;

/// <summary>Fire, frost, lightning, comets and leaves around a rectangular or round frame.</summary>
public sealed class UIAura : MonoBehaviour
{
    private struct Spark
    {
        public Image Image;
        public AuraKind Kind;
        public Color Colour;
        public Vector2 Origin;
        public Vector2 Velocity;
        public Vector2 Size;
        public float Age;
        public float Life;
        public float Seed;
        public float Angle;
    }

    private Spark[] pool = new Spark[0];
    private FxStyle style;
    private bool round;
    private float margin;

    /// <summary>Draws behind the target, using the same position and size.</summary>
    public static UIAura Behind(RectTransform target, int count, bool circular = false, float margin = 1f)
    {
        RectTransform rect = UITheme.Group(target.parent, "Aura");
        rect.anchorMin = target.anchorMin;
        rect.anchorMax = target.anchorMax;
        rect.pivot = target.pivot;
        rect.anchoredPosition = target.anchoredPosition;
        rect.sizeDelta = target.sizeDelta;
        rect.SetSiblingIndex(target.GetSiblingIndex());
        return Attach(rect, count, circular, margin);
    }

    /// <summary>Draws inside the target, so it runs along the frame itself.</summary>
    public static UIAura Over(Transform target, int count, float margin = 0f)
    {
        return Attach(UITheme.Group(target, "Aura"), count, false, margin);
    }

    private static UIAura Attach(RectTransform rect, int count, bool circular, float margin)
    {
        UIAura aura = rect.gameObject.AddComponent<UIAura>();
        aura.round = circular;
        aura.margin = margin;
        aura.pool = new Spark[count];
        for (int i = 0; i < count; i++)
        {
            Image image = UIArt.Light(rect, UIArt.Glow, Color.clear);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            aura.pool[i].Image = image;
        }

        return aura;
    }

    public void Paint(FxStyle next)
    {
        style = next;
        for (int i = 0; i < pool.Length; i++)
        {
            bool second = next.Second != AuraKind.None && i % 2 == 1;
            pool[i].Kind = second ? next.Second : next.Aura;
            pool[i].Colour = second ? next.Accent : next.Bright;
            Spawn(ref pool[i], i);
            pool[i].Age = Random.value * pool[i].Life;
        }
    }

    private void Update()
    {
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i].Age += Time.unscaledDeltaTime;
            if (pool[i].Age >= pool[i].Life) Spawn(ref pool[i], i);
            Draw(ref pool[i]);
        }
    }

    /// <summary>A point on the outline, u from 0 to 1, with its outward direction.</summary>
    private Vector2 Edge(float u, out Vector2 normal)
    {
        Rect area = ((RectTransform)transform).rect;
        u = Mathf.Repeat(u, 1f);
        if (round)
        {
            float angle = u * Mathf.PI * 2f;
            normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            return normal * (area.width * 0.5f + margin);
        }

        float w = area.width * 0.5f + margin;
        float h = area.height * 0.5f + margin;
        float d = u * 4f * (w + h);
        if (d < 2f * w) { normal = Vector2.up; return new Vector2(d - w, h); }
        d -= 2f * w;
        if (d < 2f * h) { normal = Vector2.right; return new Vector2(w, h - d); }
        d -= 2f * h;
        if (d < 2f * w) { normal = Vector2.down; return new Vector2(w - d, -h); }
        normal = Vector2.left;
        return new Vector2(-w, d - 2f * w - h);
    }

    /// <summary>Fire favours the upper side, where it can be seen rising.</summary>
    private float FlameSpot()
    {
        Rect area = ((RectTransform)transform).rect;
        if (Random.value > 0.75f) return Random.value;

        // The first stretch of the outline is the top edge; on a circle it is the upper half.
        float top = round ? 0.5f : area.width / Mathf.Max(1f, 2f * (area.width + area.height));
        return Random.value * top;
    }

    private float Scale()
    {
        float height = ((RectTransform)transform).rect.height;
        return round ? 1.5f : Mathf.Clamp(height / 22f, 0.7f, 1.4f);
    }

    private void Spawn(ref Spark spark, int index)
    {
        float scale = Scale();
        float u = spark.Kind == AuraKind.Flame ? FlameSpot() : Random.value;
        Vector2 point = Edge(u, out Vector2 normal);
        if (spark.Kind == AuraKind.Flame && round) point += normal * 5f;
        Image image = spark.Image;

        spark.Age = 0f;
        spark.Seed = u;
        spark.Origin = point;
        spark.Velocity = Vector2.zero;
        spark.Angle = 0f;
        image.enabled = spark.Kind != AuraKind.None;
        image.type = Image.Type.Simple;

        switch (spark.Kind)
        {
            case AuraKind.Flame:
                image.sprite = UIArt.Flame(index);
                spark.Life = Random.Range(0.35f, 0.75f) / Mathf.Sqrt(style.Speed);
                spark.Size = new Vector2(Random.Range(16f, 28f), Random.Range(32f, 54f)) * scale *
                             (normal.y < -0.5f ? 0.55f : 1f);
                spark.Velocity = new Vector2(normal.x * 10f, Random.Range(20f, 38f)) * scale;
                break;
            case AuraKind.Comets:
                image.sprite = UIArt.Comet;
                spark.Life = Random.Range(2f, 4f);
                spark.Seed = index / (float)pool.Length;
                spark.Size = new Vector2(Random.Range(50f, 100f), Random.Range(7f, 12f)) * scale;
                break;
            case AuraKind.Frost:
                image.sprite = UIArt.Shard;
                spark.Life = Random.Range(1.2f, 2.6f);
                spark.Size = new Vector2(Random.Range(5f, 10f), Random.Range(12f, 24f)) * scale;
                spark.Angle = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg - 90f + Random.Range(-25f, 25f);
                break;
            case AuraKind.Bolts:
                image.sprite = UIArt.Bolt;
                spark.Life = Random.Range(0.07f, 0.18f) / style.Speed;
                spark.Size = new Vector2(Random.Range(34f, 70f), Random.Range(12f, 20f)) * scale;
                spark.Angle = Mathf.Atan2(normal.x, -normal.y) * Mathf.Rad2Deg + Random.Range(-18f, 18f);
                break;
            case AuraKind.Leaves:
                image.sprite = UIArt.Leaf;
                spark.Life = Random.Range(1f, 2.2f);
                spark.Size = new Vector2(8f, 14f) * scale * Random.Range(0.8f, 1.3f);
                spark.Velocity = normal * 14f + Vector2.up * 8f;
                spark.Angle = Random.Range(0f, 360f);
                break;
            case AuraKind.Waves:
                image.sprite = round ? UITheme.Ring : UIArt.Frame;
                image.type = round ? Image.Type.Simple : Image.Type.Sliced;
                spark.Life = 1.4f / style.Speed;
                spark.Origin = Vector2.zero;
                spark.Size = ((RectTransform)transform).rect.size;
                break;
            case AuraKind.Motes:
                image.sprite = UIArt.Glow;
                spark.Life = Random.Range(0.6f, 1.6f);
                spark.Size = Vector2.one * Random.Range(4f, 10f) * scale;
                spark.Velocity = normal * 12f + Vector2.up * Random.Range(8f, 22f);
                break;
        }
    }

    private void Draw(ref Spark spark)
    {
        if (spark.Kind == AuraKind.None) return;

        float t = spark.Age / spark.Life;
        float fade = Mathf.Sin(t * Mathf.PI);
        RectTransform rect = spark.Image.rectTransform;
        Vector2 position = spark.Origin + spark.Velocity * spark.Age;
        Vector2 size = spark.Size;
        float angle = spark.Angle;
        Color colour = spark.Colour;
        colour.a = fade * 0.9f;

        switch (spark.Kind)
        {
            case AuraKind.Flame:
                position.x += Mathf.Sin((spark.Age + spark.Seed * 9f) * 11f) * 2.5f;
                size *= 1f - t * 0.45f;
                Color hot = Color.Lerp(spark.Colour, new Color(1f, 0.97f, 0.75f), 0.75f);
                Color cool = Color.Lerp(style.Deep, spark.Colour, 0.3f);
                colour = t < 0.4f
                    ? Color.Lerp(hot, spark.Colour, t / 0.4f)
                    : Color.Lerp(spark.Colour, cool, (t - 0.4f) / 0.6f);
                colour.a = Mathf.Min(1f, t * 8f) * (1f - t * t);
                break;
            case AuraKind.Comets:
                Rect area = ((RectTransform)transform).rect;
                float length = round ? Mathf.PI * area.width : 2f * (area.width + area.height);
                float u = spark.Seed + Time.unscaledTime * 190f * style.Speed / Mathf.Max(1f, length);
                Vector2 head = Edge(u, out _);
                Vector2 heading = (Edge(u + 0.003f, out _) - head).normalized;
                position = head - heading * (size.x * 0.4f);
                angle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg;
                colour.a = 0.9f;
                break;
            case AuraKind.Frost:
                size.y *= Mathf.Clamp01(t * 3f);
                break;
            case AuraKind.Leaves:
                angle += spark.Age * 90f;
                break;
            case AuraKind.Waves:
                size += Vector2.one * (t * 28f);
                colour.a = (1f - t) * 0.55f;
                break;
        }

        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        spark.Image.color = colour;
    }
}
