using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every small sign in the interface, cut from the same bronze: one shape, a lit upper edge, a dark lower one. The shapes are
/// written as distances, so they stay sharp at any size and nothing is loaded from disk. Coordinates run from -1 to 1, up is up.
/// </summary>
public static class UIIcons
{
    private delegate float Shape(float x, float y);

    private static readonly Dictionary<string, Sprite> Made = new Dictionary<string, Sprite>();

    private static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>
    {
        // Skills
        { "vitality", (x, y) => Cut(Drop(x, y + 0.08f, 0.60f), Seg(x, y, -0.62f, -0.06f, -0.20f, -0.06f, 0.05f), Seg(x, y, -0.20f, -0.06f, -0.06f, 0.20f, 0.05f), Seg(x, y, -0.06f, 0.20f, 0.10f, -0.36f, 0.05f), Seg(x, y, 0.10f, -0.36f, 0.22f, -0.06f, 0.05f), Seg(x, y, 0.22f, -0.06f, 0.62f, -0.06f, 0.05f)) },
        { "charge", (x, y) => Any(Flame(x, y + 0.06f, 0.66f), Cut(Poly(x, y, -0.52f, -0.66f, 0.52f, -0.66f, 0.40f, -0.84f, -0.40f, -0.84f))) },
        { "power", (x, y) => Any(Turn(x, y, -40f, (u, v) => Box(u, v - 0.40f, 0.52f, 0.24f, 0.05f)), Turn(x, y, -40f, (u, v) => Box(u, v + 0.30f, 0.085f, 0.62f, 0.03f)), Turn(x, y, -40f, (u, v) => Box(u, v + 0.88f, 0.15f, 0.07f, 0.03f))) },
        { "agility", (x, y) => Feather(x, y) },
        { "awakened", (x, y) => Any(Cut(Eye(x, y, 0.88f, 0.46f), Circle(x, y, 0.30f)), Circle(x, y, 0.17f), Seg(x, y, 0f, 0.62f, 0f, 0.86f, 0.045f), Seg(x, y, 0.42f, 0.52f, 0.55f, 0.72f, 0.045f), Seg(x, y, -0.42f, 0.52f, -0.55f, 0.72f, 0.045f)) },

        // Ways of fighting
        { "signhand", (x, y) => Any(Arc(x, y, 0f, 0f, 0.70f, 40f, 320f, 0.085f), Seg(x, y, -0.30f, 0.34f, 0.34f, 0.34f, 0.07f), Seg(x, y, 0.02f, 0.52f, 0.02f, -0.44f, 0.07f), Seg(x, y, 0.02f, -0.02f, 0.36f, -0.30f, 0.06f), Seg(x, y, 0.02f, -0.02f, -0.32f, -0.30f, 0.06f)) },
        { "brawler", (x, y) => Cut(Any(Box(x + 0.02f, y - 0.10f, 0.52f, 0.36f, 0.14f), Box(x - 0.02f, y + 0.54f, 0.30f, 0.30f, 0.05f), Box(x + 0.44f, y + 0.12f, 0.20f, 0.16f, 0.12f)), Seg(x, y, -0.24f, 0.44f, -0.24f, 0.10f, 0.035f), Seg(x, y, 0.02f, 0.44f, 0.02f, 0.10f, 0.035f), Seg(x, y, 0.27f, 0.44f, 0.27f, 0.10f, 0.035f), Seg(x, y, -0.30f, -0.34f, 0.36f, -0.34f, 0.035f)) },
        { "edge", (x, y) => Turn(x, y, -45f, (u, v) => Any(Cut(Poly(u, v, -0.10f, -0.44f, 0.10f, -0.44f, 0.10f, 0.74f, -0.10f, 0.98f), Seg(u, v, 0.03f, -0.34f, 0.03f, 0.62f, 0.018f)), Box(u, v + 0.46f, 0.26f, 0.05f, 0.03f), Box(u, v + 0.72f, 0.065f, 0.24f, 0.03f))) },
        { "swift", (x, y) => Any(Cut(Circle(x - 0.10f, y, 0.72f), Circle(x + 0.20f, y + 0.10f, 0.74f)), Seg(x, y, -0.90f, 0.22f, -0.28f, 0.22f, 0.045f), Seg(x, y, -0.76f, -0.04f, -0.22f, -0.04f, 0.045f), Seg(x, y, -0.84f, -0.30f, -0.12f, -0.30f, 0.045f)) },
        { "colossus", (x, y) => Any(Box(x, y - 0.68f, 0.66f, 0.13f, 0.02f), Box(x, y + 0.72f, 0.66f, 0.12f, 0.02f), Cut(Poly(x, y, -0.36f, 0.56f, 0.36f, 0.56f, 0.46f, -0.62f, -0.46f, -0.62f), Seg(x, y, -0.15f, 0.44f, -0.19f, -0.50f, 0.035f), Seg(x, y, 0.15f, 0.44f, 0.19f, -0.50f, 0.035f))) },
        { "choir", (x, y) => Any(Lamp(x, y + 0.14f, 0.72f), Arc(x, y - 0.22f, 0f, 0f, 0.84f, 200f, 250f, 0.05f), Arc(x, y - 0.22f, 0f, 0f, 0.84f, 290f, 340f, 0.05f)) },

        // A switch: the case, and the flame that stands in it
        { "lampcase", (x, y) => Any(Cut(Poly(x, y, -0.50f, 0.38f, 0.50f, 0.38f, 0.62f, -0.66f, -0.62f, -0.66f), Poly(x, y, -0.36f, 0.25f, 0.36f, 0.25f, 0.46f, -0.53f, -0.46f, -0.53f)), Poly(x, y, -0.60f, 0.42f, 0f, 0.76f, 0.60f, 0.42f), Seg(x, y, -0.72f, -0.80f, 0.72f, -0.80f, 0.07f), Ring(x, y - 0.86f, 0.13f, 0.045f)) },
        { "lampflame", (x, y) => Drop(x - 0.05f * Mathf.Sin(y * 5f), y + 0.28f, 0.215f) },

        // Marks on the small map: himself, and what is looking for him
        { "mark_self", (x, y) => Cut(Poly(x, y, 0f, 0.94f, 0.50f, -0.70f, 0f, -0.36f, -0.50f, -0.70f), Seg(x, y, 0f, 0.42f, 0f, -0.12f, 0.055f)) },
        { "mark_foe", (x, y) => Any(Turn(x + 0.40f, y, -24f, (u, v) => Eye(u, v, 0.40f, 0.20f)), Turn(x - 0.40f, y, 24f, (u, v) => Eye(u, v, 0.40f, 0.20f))) },

        // Pages
        { "body", (x, y) => Any(Circle(x, y - 0.58f, 0.23f), Cut(Poly(x, y, -0.46f, 0.26f, 0.46f, 0.26f, 0.26f, -0.30f, 0.30f, -0.90f, 0.05f, -0.90f, 0f, -0.36f, -0.05f, -0.90f, -0.30f, -0.90f, -0.26f, -0.30f), Poly(x, y, 0f, 0.14f, 0.13f, -0.02f, 0f, -0.18f, -0.13f, -0.02f)), Seg(x, y, -0.48f, 0.18f, -0.60f, -0.34f, 0.075f), Seg(x, y, 0.48f, 0.18f, 0.60f, -0.34f, 0.075f)) },
        { "skills", (x, y) => Any(Rhomb(x, y - 0.56f, 0.30f), Rhomb(x + 0.54f, y + 0.38f, 0.26f), Rhomb(x - 0.54f, y + 0.38f, 0.26f), Seg(x, y, 0f, 0.34f, 0f, -0.06f, 0.045f), Seg(x, y, 0f, -0.06f, -0.42f, -0.22f, 0.045f), Seg(x, y, 0f, -0.06f, 0.42f, -0.22f, 0.045f)) },
        { "bonds", (x, y) => Any(Cut(Ring(x + 0.30f, y - 0.12f, 0.44f, 0.095f), Seg(x, y, 0.06f, -0.24f, 0.16f, -0.02f, 0.15f)), Cut(Ring(x - 0.30f, y + 0.12f, 0.44f, 0.095f), Seg(x, y, -0.06f, 0.24f, -0.16f, 0.02f, 0.15f))) },
        { "map", (x, y) => Any(Cut(Poly(x, y, -0.84f, 0.46f, -0.30f, 0.64f, 0.26f, 0.46f, 0.84f, 0.64f, 0.84f, -0.50f, 0.26f, -0.68f, -0.30f, -0.50f, -0.84f, -0.68f), Seg(x, y, -0.30f, 0.58f, -0.30f, -0.46f, 0.03f), Seg(x, y, 0.26f, 0.42f, 0.26f, -0.62f, 0.03f), Rhomb(x - 0.54f, y - 0.06f, 0.17f), Seg(x, y, -0.62f, -0.30f, -0.42f, -0.10f, 0.03f), Seg(x, y, -0.14f, 0.04f, 0.10f, -0.06f, 0.03f))) },
        { "beings", (x, y) => Cut(Poly(x, y, -0.56f, 0.44f, -0.30f, 0.84f, 0f, 0.60f, 0.30f, 0.84f, 0.56f, 0.44f, 0.46f, -0.34f, 0f, -0.88f, -0.46f, -0.34f), Turn(x + 0.24f, y - 0.10f, -16f, (u, v) => Eye(u, v, 0.20f, 0.085f)), Turn(x - 0.24f, y - 0.10f, 16f, (u, v) => Eye(u, v, 0.20f, 0.085f)), Seg(x, y, 0f, -0.20f, 0f, -0.52f, 0.025f)) },
        { "settings", (x, y) => Any(Seg(x, y, -0.76f, 0.48f, 0.76f, 0.48f, 0.05f), Seg(x, y, -0.76f, 0f, 0.76f, 0f, 0.05f), Seg(x, y, -0.76f, -0.48f, 0.76f, -0.48f, 0.05f), Rhomb(x + 0.34f, y - 0.48f, 0.24f), Rhomb(x - 0.36f, y, 0.24f), Rhomb(x + 0.06f, y + 0.48f, 0.24f)) },

        // What he carries
        { "mass", (x, y) => Any(Cut(Circle(x, y, 0.46f), Circle(x + 0.14f, y - 0.16f, 0.14f)), Turn(x, y, 24f, (u, v) => Cut(Mathf.Abs(Oval(u, v, 0.86f, 0.30f)) - 0.045f, Box(u, v - 0.30f, 0.46f, 0.30f, 0f)))) },
        { "hope", (x, y) => Any(Flame(x, y - 0.10f, 0.50f), Seg(x, y, -0.42f, -0.72f, 0.42f, -0.72f, 0.055f), Seg(x, y, -0.62f, 0.02f, -0.82f, 0.12f, 0.045f), Seg(x, y, 0.62f, 0.02f, 0.82f, 0.12f, 0.045f)) },
        { "cash", (x, y) => Any(Ring(x, y, 0.70f, 0.09f), Cut(Circle(x, y, 0.52f), Rhomb(x, y, 0.27f))) },
        { "seal", (x, y) => Cut(Wavy(x, y, 0.70f, 0.055f, 11f), Mathf.Abs(Circle(x, y, 0.50f)) - 0.03f, Rhomb(x, y, 0.26f)) },

        // Places in the body for a graft
        { "eyes", (x, y) => Cut(Eye(x, y, 0.90f, 0.50f), Cut(Circle(x, y, 0.33f), Poly(x, y, 0f, 0.27f, 0.09f, 0f, 0f, -0.27f, -0.09f, 0f))) },
        { "hands", (x, y) => Any(Box(x, y + 0.34f, 0.36f, 0.34f, 0.10f), Seg(x, y, -0.28f, -0.10f, -0.33f, 0.46f, 0.085f), Seg(x, y, -0.09f, -0.04f, -0.10f, 0.70f, 0.085f), Seg(x, y, 0.10f, -0.04f, 0.13f, 0.66f, 0.085f), Seg(x, y, 0.28f, -0.10f, 0.35f, 0.44f, 0.08f), Seg(x, y, 0.32f, -0.42f, 0.62f, -0.06f, 0.09f)) },
        { "nerves", (x, y) => Any(Circle(x, y, 0.17f), Seg(x, y, 0f, 0f, 0f, 0.44f, 0.05f), Seg(x, y, 0f, 0.44f, 0.26f, 0.78f, 0.045f), Seg(x, y, 0f, 0.44f, -0.22f, 0.82f, 0.045f), Seg(x, y, 0f, 0f, 0.42f, -0.20f, 0.05f), Seg(x, y, 0.42f, -0.20f, 0.80f, -0.08f, 0.045f), Seg(x, y, 0.42f, -0.20f, 0.60f, -0.60f, 0.045f), Seg(x, y, 0f, 0f, -0.42f, -0.20f, 0.05f), Seg(x, y, -0.42f, -0.20f, -0.80f, -0.04f, 0.045f), Seg(x, y, -0.42f, -0.20f, -0.52f, -0.66f, 0.045f)) },
        { "spine", (x, y) => Vertebrae(x, y) },
        { "heart", (x, y) => Cut(Heart(x, y), Seg(x, y, 0.04f, 0.34f, -0.10f, 0.04f, 0.035f), Seg(x, y, -0.10f, 0.04f, 0.10f, -0.08f, 0.035f), Seg(x, y, 0.10f, -0.08f, -0.02f, -0.42f, 0.035f)) },
        { "skin", (x, y) => Scales(x, y) },
        { "legs", (x, y) => Any(Poly(x, y, -0.30f, 0.84f, 0.18f, 0.84f, 0.16f, -0.20f, -0.22f, -0.20f), Poly(x, y, -0.24f, -0.28f, 0.17f, -0.28f, 0.24f, -0.46f, 0.70f, -0.62f, 0.76f, -0.82f, -0.28f, -0.82f)) },

        // Places on the map
        { "gate", (x, y) => Cut(Box(x, y, 0.70f, 0.74f, 0.02f), Any(Box(x, y + 0.40f, 0.34f, 0.44f, 0f), Circle(x, y - 0.04f, 0.34f)), Box(x, y - 0.82f, 0.14f, 0.16f, 0f), Box(x + 0.46f, y - 0.82f, 0.10f, 0.16f, 0f), Box(x - 0.46f, y - 0.82f, 0.10f, 0.16f, 0f)) },
        { "cup", (x, y) => Any(Poly(x, y, -0.54f, 0.16f, 0.40f, 0.16f, 0.26f, -0.62f, -0.40f, -0.62f), Cut(Ring(x - 0.44f, y + 0.12f, 0.22f, 0.065f), Box(x - 0.10f, y + 0.12f, 0.28f, 0.4f, 0f)), Seg(x, y, -0.62f, -0.80f, 0.50f, -0.80f, 0.05f), Wave(x + 0.26f, y - 0.52f), Wave(x - 0.10f, y - 0.52f)) },
        { "food", (x, y) => Any(Seg(x, y, -0.36f, 0.30f, -0.36f, -0.84f, 0.07f), Seg(x, y, -0.56f, 0.82f, -0.52f, 0.34f, 0.05f), Seg(x, y, -0.36f, 0.82f, -0.36f, 0.34f, 0.05f), Seg(x, y, -0.16f, 0.82f, -0.20f, 0.34f, 0.05f), Seg(x, y, -0.52f, 0.32f, -0.20f, 0.32f, 0.07f), Poly(x, y, 0.28f, 0.84f, 0.52f, 0.56f, 0.50f, 0.02f, 0.28f, -0.06f), Seg(x, y, 0.34f, 0f, 0.34f, -0.84f, 0.07f)) },
        { "observatory", (x, y) => Any(Cut(Any(Circle(x, y - 0.02f, 0.56f), Box(x, y + 0.44f, 0.66f, 0.30f, 0.02f)), Box(x, y + 0.88f, 0.9f, 0.14f, 0f), Turn(x, y, -32f, (u, v) => Box(u, v - 0.44f, 0.09f, 0.34f, 0f))), Turn(x, y, -32f, (u, v) => Box(u, v - 0.62f, 0.045f, 0.28f, 0.01f))) },
        { "arcade", (x, y) => Any(Box(x, y + 0.48f, 0.60f, 0.24f, 0.06f), Seg(x, y, -0.10f, -0.28f, 0.10f, 0.40f, 0.06f), Circle(x - 0.12f, y - 0.50f, 0.22f)) },
        { "square", (x, y) => Any(Box(x, y + 0.76f, 0.76f, 0.09f, 0.01f), Poly(x, y, -0.76f, 0.36f, 0f, 0.86f, 0.76f, 0.36f), Box(x + 0.52f, y + 0.18f, 0.09f, 0.44f, 0.01f), Box(x + 0.175f, y + 0.18f, 0.09f, 0.44f, 0.01f), Box(x - 0.175f, y + 0.18f, 0.09f, 0.44f, 0.01f), Box(x - 0.52f, y + 0.18f, 0.09f, 0.44f, 0.01f)) },
        { "tree", (x, y) => Any(Circle(x, y - 0.42f, 0.36f), Circle(x + 0.34f, y - 0.10f, 0.30f), Circle(x - 0.34f, y - 0.10f, 0.30f), Seg(x, y, 0f, 0f, 0f, -0.84f, 0.08f), Seg(x, y, 0f, -0.40f, 0.24f, -0.16f, 0.05f), Seg(x, y, -0.26f, -0.86f, 0.26f, -0.86f, 0.05f)) },
        { "house", (x, y) => Cut(Any(Poly(x, y, -0.86f, 0.06f, 0f, 0.84f, 0.86f, 0.06f), Box(x, y + 0.36f, 0.58f, 0.46f, 0.01f), Box(x - 0.46f, y - 0.56f, 0.10f, 0.24f, 0f)), Box(x + 0.02f, y + 0.54f, 0.15f, 0.30f, 0f), Seg(x, y, -0.70f, 0.02f, 0.70f, 0.02f, 0.025f)) },
        { "anchor", (x, y) => Any(Ring(x, y - 0.62f, 0.17f, 0.06f), Seg(x, y, 0f, 0.44f, 0f, -0.76f, 0.075f), Seg(x, y, -0.32f, 0.22f, 0.32f, 0.22f, 0.06f), Arc(x, y + 0.14f, 0f, 0f, 0.62f, 200f, 340f, 0.075f), Poly(x, y, -0.80f, -0.20f, -0.66f, -0.02f, -0.42f, -0.34f), Poly(x, y, 0.80f, -0.20f, 0.42f, -0.34f, 0.66f, -0.02f)) },
        { "works", (x, y) => Cut(Any(Circle(x, y, 0.54f), Teeth(x, y)), Circle(x, y, 0.24f)) },
        { "villa", (x, y) => Any(Cut(Box(x + 0.16f, y + 0.30f, 0.58f, 0.42f, 0.01f), Box(x + 0.40f, y + 0.24f, 0.11f, 0.13f, 0f), Box(x + 0.04f, y + 0.24f, 0.11f, 0.13f, 0f)), Poly(x, y, -0.84f, 0.16f, -0.60f, 0.46f, 0.32f, 0.46f, 0.54f, 0.16f), Seg(x, y, 0.66f, -0.74f, 0.66f, -0.20f, 0.05f), Poly(x, y, 0.66f, 0.84f, 0.84f, 0.10f, 0.66f, -0.28f, 0.48f, 0.10f), Seg(x, y, -0.84f, -0.78f, 0.84f, -0.78f, 0.045f)) }
    };

    public static bool Has(string id) => id != null && Shapes.ContainsKey(id);

    public static IEnumerable<string> All => Shapes.Keys;

    /// <summary>Tint it with a colour; the relief is already in it.</summary>
    public static Sprite Get(string id)
    {
        if (id == null || !Shapes.ContainsKey(id)) return null;
        if (Made.TryGetValue(id, out Sprite sprite) && sprite != null) return sprite;

        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixels32(Paint(id, size));
        texture.Apply(true);
        sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return Made[id] = sprite;
    }

    public static Color32[] Paint(string id, int size)
    {
        Shape shape = Shapes[id];
        float texel = 2.16f / size;
        Color32[] pixels = new Color32[size * size];
        for (int j = 0; j < size; j++)
        {
            for (int i = 0; i < size; i++)
            {
                float x = (i + 0.5f) * texel - 1.08f, y = (j + 0.5f) * texel - 1.08f;
                float d = shape(x, y);
                float body = Mathf.Clamp01(0.5f - d / texel);
                float edge = Mathf.Clamp01(1f + d / 0.075f);                                   // 1 at the rim, 0 inside.
                float lean = (shape(x, y + 0.02f) - shape(x, y - 0.02f)) / 0.04f;             // Which way the rim faces.
                float light = 0.74f + 0.10f * y + edge * lean * 0.34f + (Grain(i, j) - 0.5f) * 0.05f;
                byte shade = (byte)(Mathf.Clamp01(light) * 255f);
                pixels[j * size + i] = new Color32(shade, shade, shade, (byte)(body * 255f));
            }
        }

        return pixels;
    }

    // ---------------------------------------------------------------- Distances

    private static float Any(params float[] parts)
    {
        float d = parts[0];
        for (int i = 1; i < parts.Length; i++) d = Mathf.Min(d, parts[i]);
        return d;
    }

    /// <summary>The first shape without the others.</summary>
    private static float Cut(float from, params float[] holes)
    {
        foreach (float hole in holes) from = Mathf.Max(from, -hole);
        return from;
    }

    private static float Circle(float x, float y, float r) => Mathf.Sqrt(x * x + y * y) - r;

    private static float Ring(float x, float y, float r, float half) => Mathf.Abs(Circle(x, y, r)) - half;

    private static float Oval(float x, float y, float a, float b)
    {
        float k = Mathf.Sqrt(x * x / (a * a) + y * y / (b * b));
        float g = Mathf.Sqrt(x * x / (a * a * a * a) + y * y / (b * b * b * b));
        return g < 0.0001f ? -b : k * (k - 1f) / g;
    }

    private static float Rhomb(float x, float y, float r) => (Mathf.Abs(x) + Mathf.Abs(y) - r) * 0.7071f;

    private static float Box(float x, float y, float a, float b, float round)
    {
        float u = Mathf.Abs(x) - a + round, v = Mathf.Abs(y) - b + round;
        float out_ = Mathf.Sqrt(Mathf.Max(u, 0f) * Mathf.Max(u, 0f) + Mathf.Max(v, 0f) * Mathf.Max(v, 0f));
        return out_ + Mathf.Min(Mathf.Max(u, v), 0f) - round;
    }

    private static float Seg(float x, float y, float ax, float ay, float bx, float by, float r)
    {
        float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
        float t = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
        px -= dx * t;
        py -= dy * t;
        return Mathf.Sqrt(px * px + py * py) - r;
    }

    /// <summary>Any simple polygon, corners in order.</summary>
    private static float Poly(float x, float y, params float[] p)
    {
        int n = p.Length / 2;
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float ax = p[j * 2], ay = p[j * 2 + 1], bx = p[i * 2], by = p[i * 2 + 1];
            best = Mathf.Min(best, Seg(x, y, ax, ay, bx, by, 0f));
            if (ay > y != by > y && x < (bx - ax) * (y - ay) / (by - ay) + ax) inside = !inside;
        }

        return inside ? -best : best;
    }

    private static float Turn(float x, float y, float degrees, Shape shape)
    {
        float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return shape(x * c + y * s, -x * s + y * c);
    }

    /// <summary>Degrees run anticlockwise from the right.</summary>
    private static float Arc(float x, float y, float cx, float cy, float r, float from, float to, float half)
    {
        float a = Mathf.Atan2(y - cy, x - cx) * Mathf.Rad2Deg;
        if (a < 0f) a += 360f;
        if (a < from || a > to) a = Mathf.Abs(Mathf.DeltaAngle(a, from)) < Mathf.Abs(Mathf.DeltaAngle(a, to)) ? from : to;
        float px = x - cx - Mathf.Cos(a * Mathf.Deg2Rad) * r, py = y - cy - Mathf.Sin(a * Mathf.Deg2Rad) * r;
        return Mathf.Sqrt(px * px + py * py) - half;
    }

    private static float Eye(float x, float y, float a, float b)
    {
        float r = (a * a + b * b) / (2f * b);                 // Two circles that cross in the corners.
        return Mathf.Max(Circle(x, y + r - b, r), Circle(x, y - r + b, r));
    }

    private static float Drop(float x, float y, float r)
    {
        float up = Mathf.Clamp01((y + 0.1f) / (r * 1.62f));
        float half = r * 0.98f * Mathf.Sqrt(Mathf.Max(0f, 1f - up)) * (1f - 0.45f * up);
        return y < -0.1f ? Circle(x, y + 0.1f, r * 0.98f) : y > r * 1.62f - 0.1f ? Circle(x, y - r * 1.62f + 0.1f, 0f) : (Mathf.Abs(x) - half) * 0.86f;
    }

    private static float Flame(float x, float y, float r)
    {
        float sway = 0.16f * Mathf.Sin(y * 3.4f + 0.4f) * Mathf.Clamp01(y + 0.4f);
        float outer = Drop(x - sway, y + 0.10f, r);
        float inner = Drop(x + sway * 0.6f - 0.03f, (y + 0.36f) * 1.15f, r * 0.42f);
        return Cut(outer, inner);
    }

    private static float Lamp(float x, float y, float s)
    {
        x /= s;
        y /= s;
        return s * Any(Cut(Poly(x, y, -0.46f, 0.36f, 0.46f, 0.36f, 0.56f, -0.62f, -0.56f, -0.62f), Poly(x, y, -0.32f, 0.22f, 0.32f, 0.22f, 0.39f, -0.48f, -0.39f, -0.48f)), Drop(x, y + 0.20f, 0.20f), Poly(x, y, -0.56f, 0.40f, 0f, 0.80f, 0.56f, 0.40f), Seg(x, y, -0.66f, -0.72f, 0.66f, -0.72f, 0.07f), Ring(x, y - 0.94f, 0.15f, 0.05f));
    }

    private static float Heart(float x, float y)
    {
        y += 0.06f;
        float ax = Mathf.Abs(x);
        return Any(Circle(ax - 0.34f, y - 0.28f, 0.38f), Poly(ax, y, -0.02f, 0.40f, 0.34f, 0.28f, 0.655f, 0.07f, 0f, -0.76f, -0.02f, -0.74f));
    }

    private static float Feather(float x, float y)
    {
        return Turn(x, y, -38f, (u, v) =>
        {
            float t = Mathf.Clamp01((v + 0.52f) / 1.42f);
            float half = 0.32f * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.82f))));
            float vane = Mathf.Max((Mathf.Abs(u) - half) * 0.8f, Mathf.Abs(v - 0.19f) - 0.72f);
            return Any(Cut(vane, Seg(u, v, 0f, -0.52f, 0f, 0.62f, 0.024f), Seg(u, v, 0.02f, 0.02f, 0.34f, 0.24f, 0.026f), Seg(u, v, 0.02f, 0.34f, 0.32f, 0.54f, 0.022f), Seg(u, v, -0.02f, -0.18f, -0.34f, 0.06f, 0.026f), Seg(u, v, -0.02f, 0.20f, -0.33f, 0.42f, 0.022f)), Seg(u, v, 0f, -0.50f, 0f, -0.96f, 0.036f));
        });
    }

    private static float Vertebrae(float x, float y)
    {
        float d = 9f;
        for (int i = 0; i < 5; i++)
        {
            float v = 0.70f - i * 0.35f, bend = 0.10f * Mathf.Sin(i * 0.9f), w = 0.20f + i * 0.022f;
            d = Any(d, Box(x - bend, y - v, w, 0.105f, 0.05f), Seg(x, y, bend - w, v, bend - w - 0.24f, v + 0.10f, 0.045f), Seg(x, y, bend + w, v, bend + w + 0.24f, v + 0.10f, 0.045f));
        }

        return d;
    }

    private static float Scales(float x, float y)
    {
        float d = 9f;
        for (int row = 0; row < 3; row++)
        {
            int count = row == 1 ? 2 : 3 - row / 2 * 2;
            for (int i = 0; i < count; i++)
            {
                float cx = (i - (count - 1) * 0.5f) * 0.58f, cy = 0.46f - row * 0.46f;
                d = Any(d, Cut(Poly(x, y, cx - 0.25f, cy + 0.24f, cx + 0.25f, cy + 0.24f, cx + 0.25f, cy - 0.10f, cx, cy - 0.38f, cx - 0.25f, cy - 0.10f), Seg(x, y, cx, cy + 0.16f, cx, cy - 0.20f, 0.02f)));
            }
        }

        return d;
    }

    private static float Wave(float x, float y) => Mathf.Max((Mathf.Abs(x - 0.07f * Mathf.Sin(y * 9f)) - 0.045f) * 0.85f, Mathf.Abs(y) - 0.24f);

    private static float Wavy(float x, float y, float r, float depth, float times) => (Circle(x, y, r) - depth * Mathf.Cos(Mathf.Atan2(y, x) * times)) * 0.8f;

    private static float Teeth(float x, float y)
    {
        float d = 9f;
        for (int i = 0; i < 8; i++) d = Mathf.Min(d, Turn(x, y, i * 45f, (u, v) => Box(u, v - 0.62f, 0.13f, 0.16f, 0.02f)));
        return d;
    }

    private static float Grain(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xff) / 255f;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Made.Clear();
}
