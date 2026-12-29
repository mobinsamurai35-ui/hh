using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Every texture in the interface, painted in code with noise and baked lighting.</summary>
public static class UIArt
{
    private static Material additive;
    private static Sprite panel, frame, disc, glow, leaf, shard, comet, bolt, metalRing, arcRing;
    private static Sprite[] flames;
    private static Texture2D plasma, wave;

    /// <summary>Null (normal blending) if UIAdditive.shader is missing from Resources.</summary>
    public static Material Additive
    {
        get
        {
            if (additive != null) return additive;

            Shader shader = Resources.Load<Shader>("UIAdditive");
            if (shader != null) additive = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return additive;
        }
    }

    /// <summary>An image that adds light instead of covering what is behind it.</summary>
    public static Image Light(Transform parent, Sprite sprite, Color color)
    {
        Image image = UITheme.Box(parent, sprite, color);
        image.material = Additive;
        return image;
    }

    // ---------------------------------------------------------------- Surfaces

    public static Sprite Panel => panel != null ? panel : (panel = Slice(Paint(64, 64, (u, v) =>
    {
        float d = Rounded(u * 64f, v * 64f);
        float shade = 0.7f + 0.3f * v + (Fbm(u, v, 16) - 0.5f) * 0.3f;
        shade *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(-d / 9f));
        return Grey(shade, 0.5f - d);
    }), 18f));

    /// <summary>A thin forged-metal edge: dark lip, lit ridge, inner shadow.</summary>
    public static Sprite Frame => frame != null ? frame : (frame = Slice(Paint(64, 64, (u, v) =>
    {
        float d = Rounded(u * 64f, v * 64f);
        float shine = 0.42f + 0.58f * Mathf.Pow(v, 2f) + 0.35f * Mathf.Pow(1f - v, 6f) +
                      (Fbm(u, v, 24) - 0.5f) * 0.35f;
        if (d > -0.8f) return Grey(0.16f, 0.5f - d);
        if (d > -2.2f) return Grey(shine, 1f);
        return Grey(0.04f, Mathf.Clamp01((d + 5f) / 2.8f) * 0.75f);
    }), 18f));

    public static Sprite Disc => disc != null ? disc : (disc = Slice(Paint(128, 128,
        (u, v) => Grey(1f, (0.5f - Radius(u, v)) * 128f)), 0f));

    public static Sprite Glow => glow != null ? glow : (glow = Slice(Paint(64, 64, (u, v) =>
    {
        float falloff = Mathf.Clamp01(1f - Radius(u, v) * 2f);
        return Grey(1f, falloff * falloff);
    }), 0f));

    /// <summary>Thin brushed ring with two hard highlights, like worked steel.</summary>
    public static Sprite MetalRing => metalRing != null ? metalRing : (metalRing = Slice(Paint(256, 256, (u, v) =>
    {
        float r = Radius(u, v);
        float a = Mathf.Atan2(v - 0.5f, u - 0.5f);
        float shine = 0.2f + 0.75f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a - 2.2f)), 6f) +
                      0.2f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2f)), 24f) +
                      (Noise(a * 30f / Mathf.PI, r * 90f, 60, 128) - 0.5f) * 0.28f;
        float edge = Mathf.Min(0.497f - r, r - 0.462f) * 256f;
        return Grey(shine * Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(edge / 2.5f)), edge + 0.5f);
    }), 0f));

    // ---------------------------------------------------------------- Energy and particles

    public static Sprite ArcRing => arcRing != null ? arcRing : (arcRing = Slice(Paint(256, 256, (u, v) =>
    {
        float r = Radius(u, v);
        float turn = Mathf.Atan2(v - 0.5f, u - 0.5f) / (Mathf.PI * 2f) + 0.5f;
        float band = Mathf.Clamp01(1f - Mathf.Abs(r - 0.455f) / 0.045f);
        float n = Noise(turn * 14f, r * 22f, 14, 64) * 0.65f + Noise(turn * 42f, r * 60f, 42, 128) * 0.35f;
        return Grey(1f, band * band * (0.15f + 1.9f * n * n));
    }), 0f));

    public static Texture2D Plasma => plasma != null ? plasma : (plasma = Paint(128, 64, (u, v) =>
    {
        float n = Mathf.Clamp01((Fbm(u, v, 5) - 0.38f) * 2.6f);
        return Grey(1f, n * n);
    }, TextureWrapMode.Repeat));

    public static Texture2D Wave => wave != null ? wave : (wave = Paint(64, 16, (u, v) =>
    {
        float surface = 8f + Mathf.Sin(u * Mathf.PI * 2f) * 4f;
        float y = v * 16f;
        return Grey(y > surface - 2f ? 1f : 0.75f, y > 15f ? 0f : surface - y + 0.5f);
    }, TextureWrapMode.Repeat));

    public static Sprite Flame(int variant)
    {
        if (flames == null || flames[0] == null)
        {
            flames = new Sprite[3];
            for (int i = 0; i < flames.Length; i++)
            {
                float seed = i * 7.3f;
                flames[i] = Slice(Paint(48, 80, (u, v) =>
                {
                    float centre = 0.5f + (Noise(v * 4f + seed, seed, 64, 64) - 0.5f) * 0.5f * v;
                    float half = Mathf.Max(0.001f,
                        0.46f * Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.55f)) * (1f - v * 0.35f));
                    float body = Mathf.Clamp01(1f - Mathf.Abs(u - centre) / half);
                    float lick = 0.45f + 1.1f * Noise(u * 6f + seed, v * 7f, 64, 64);
                    return Grey(1f, Mathf.Pow(body, 1.1f) * lick * 1.6f * (1f - v * v * v));
                }), 0f);
            }
        }

        return flames[variant % flames.Length];
    }

    public static Sprite Leaf => leaf != null ? leaf : (leaf = Slice(Paint(32, 48, (u, v) =>
    {
        float half = 0.44f * Mathf.Sin(Mathf.PI * v);
        float off = Mathf.Abs(u - 0.5f);
        return Grey(off < 0.04f ? 0.45f : 0.75f + 0.25f * v, (half - off) * 24f);
    }), 0f));

    public static Sprite Shard => shard != null ? shard : (shard = Slice(Paint(32, 64, (u, v) =>
    {
        float reach = v > 0.35f ? 0.65f : 0.35f;
        float d = Mathf.Abs(u - 0.5f) / 0.45f + Mathf.Abs(v - 0.35f) / reach;
        float facet = u < 0.5f ? 1f : 0.5f;
        return Grey(Mathf.Abs(u - 0.5f) < 0.04f ? 1f : facet, (1f - d) * 10f);
    }), 0f));

    public static Sprite Comet => comet != null ? comet : (comet = Slice(Paint(128, 16, (u, v) =>
    {
        float width = 0.5f * (0.15f + 0.85f * u);
        float body = Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f) / width);
        return Grey(1f, Mathf.Pow(body, 1.5f) * u * u * Mathf.Clamp01((1f - u) * 20f));
    }), 0f));

    public static Sprite Bolt => bolt != null ? bolt : (bolt = Slice(Paint(128, 32, (u, v) =>
    {
        float step = u * 9f;
        int index = Mathf.Min(8, (int)step);
        float y = Mathf.Lerp(Kink(index), Kink(index + 1), step - index);
        float d = Mathf.Abs(v * 32f - y);
        float fade = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 8f);
        return Grey(1f, (Mathf.Clamp01(1.6f - d * 0.8f) + 0.35f * Mathf.Clamp01(1f - d / 6f)) * fade);
    }), 0f));

    private static float Kink(int index)
    {
        return index <= 0 || index >= 9 ? 16f : 6f + Hash(index, 17) * 20f;
    }

    // ---------------------------------------------------------------- Maths

    private static float Radius(float u, float v) => Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));

    /// <summary>Signed distance to a 64 px box with 14 px rounded corners. Negative is inside.</summary>
    private static float Rounded(float x, float y)
    {
        const float radius = 14f;
        float dx = Mathf.Abs(x - 32f) - (32f - radius);
        float dy = Mathf.Abs(y - 32f) - (32f - radius);
        float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
        return outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    /// <summary>Value noise that repeats every periodX by periodY cells, so textures tile.</summary>
    private static float Noise(float x, float y, int periodX, int periodY)
    {
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float tx = x - x0;
        float ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);

        int ax = (x0 % periodX + periodX) % periodX;
        int ay = (y0 % periodY + periodY) % periodY;
        int bx = (ax + 1) % periodX;
        int by = (ay + 1) % periodY;
        return Mathf.Lerp(Mathf.Lerp(Hash(ax, ay), Hash(bx, ay), tx),
            Mathf.Lerp(Hash(ax, by), Hash(bx, by), tx), ty);
    }

    private static float Fbm(float u, float v, int cells)
    {
        return Noise(u * cells, v * cells, cells, cells) * 0.57f +
               Noise(u * cells * 2, v * cells * 2, cells * 2, cells * 2) * 0.29f +
               Noise(u * cells * 4, v * cells * 4, cells * 4, cells * 4) * 0.14f;
    }

    private static Color Grey(float shade, float alpha)
    {
        shade = Mathf.Clamp01(shade);
        return new Color(shade, shade, shade, Mathf.Clamp01(alpha));
    }

    private static Texture2D Paint(int width, int height, Func<float, float, Color> pixel,
        TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            wrapMode = wrap,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = pixel((x + 0.5f) / width, (y + 0.5f) / height);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private static Sprite Slice(Texture2D texture, float border)
    {
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
