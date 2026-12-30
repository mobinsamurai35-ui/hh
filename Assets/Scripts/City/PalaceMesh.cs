using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The King's palace as one mesh, built the way old Iran built: a ziggurat of six terraces with stepped battlements,
/// one very wide stair up the middle and double stairs along the walls, a throne arch deep enough for a street,
/// halls of tall columns stacked above it, windcatchers at the corners, cypresses, and a fire at the summit.
/// While the King reigns it is the same beautiful house gone wrong: darker stone, half the lamps out, the rest burning low
/// and red, a few black thorns growing over it, and darkness seeping from the throne arch. When he falls all of that is gone.
/// Metres. The city is towards -Z. Vertex alpha is light: windows, lamps, and the stone they fall on.
/// </summary>
public sealed class PalaceMesh
{
    public const int Terraces = 6;
    private const float Rise = 32f;
    private const float Step = 56f;

    private static readonly Color Stone = new Color(0.20f, 0.185f, 0.18f, 0f);
    private static readonly Color Dark = new Color(0.075f, 0.068f, 0.07f, 0f);
    private static readonly Color Lapis = new Color(0.030f, 0.085f, 0.125f, 0f);
    private static readonly Color Gold = new Color(0.62f, 0.42f, 0.18f, 0f);
    private static readonly Color Leaf = new Color(0.035f, 0.055f, 0.042f, 0f);
    private static readonly Color Lit = new Color(0.5f, 0.35f, 0.2f, 1f);

    private bool reign;
    private bool spill;     // Red light lying on stone. Everything else he let go dark.

    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();

    public static float Front(int i) => -210f + Step * i;
    public static float Half(int i) => 252f - 33f * i;
    public static float Stair(int i) => 66f - 5.5f * i;
    public static float Top => Rise * Terraces;

    /// <summary>Where the fire burns, from the foot of the palace.</summary>
    public static Vector3 Fire => new Vector3(0f, Top + 216f, 168f);

    public static Mesh Build(bool reign)
    {
        Fires.Clear();
        PalaceMesh palace = new PalaceMesh { reign = reign };
        palace.Mountain();
        palace.Crown();
        palace.Court();
        if (reign) palace.Darkness();

        Mesh mesh = new Mesh { name = reign ? "Palace, his" : "Palace, freed", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(palace.points);
        mesh.SetNormals(palace.normals);
        mesh.SetColors(palace.colors);
        mesh.SetTriangles(palace.triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The highest point over every spot of ground, for shadows and hollows. 'rect' is left, front and 1 / size,
    /// from the foot of the palace. Thin things that arch over the roofs are left out by passing the free palace.
    /// </summary>
    public static float[] Heights(Mesh mesh, int size, out Vector3 rect)
    {
        const float span = 560f;
        rect = new Vector3(-span * 0.5f, -285f, 1f / span);
        float[] map = new float[size * size];
        Vector3[] at = mesh.vertices;
        int[] corners = mesh.triangles;
        float cell = size / span;
        for (int t = 0; t < corners.Length; t += 3)
        {
            Vector3 a = at[corners[t]];
            Vector3 b = at[corners[t + 1]];
            Vector3 c = at[corners[t + 2]];
            float ax = (a.x - rect.x) * cell, az = (a.z - rect.y) * cell;
            float bx = (b.x - rect.x) * cell, bz = (b.z - rect.y) * cell;
            float cx = (c.x - rect.x) * cell, cz = (c.z - rect.y) * cell;
            float area = (bx - ax) * (cz - az) - (cx - ax) * (bz - az);
            if (Mathf.Abs(area) < 1e-4f) continue;      // A wall seen from above.

            int x0 = Mathf.Clamp((int)Mathf.Min(ax, Mathf.Min(bx, cx)), 0, size - 1);
            int x1 = Mathf.Clamp((int)Mathf.Max(ax, Mathf.Max(bx, cx)) + 1, 0, size - 1);
            int z0 = Mathf.Clamp((int)Mathf.Min(az, Mathf.Min(bz, cz)), 0, size - 1);
            int z1 = Mathf.Clamp((int)Mathf.Max(az, Mathf.Max(bz, cz)) + 1, 0, size - 1);
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, pz = z + 0.5f;
                    float u = ((bx - px) * (cz - pz) - (cx - px) * (bz - pz)) / area;
                    float v = ((cx - px) * (az - pz) - (ax - px) * (cz - pz)) / area;
                    float w = 1f - u - v;
                    if (u < -0.001f || v < -0.001f || w < -0.001f) continue;

                    int i = z * size + x;
                    map[i] = Mathf.Max(map[i], a.y * u + b.y * v + c.y * w);
                }
            }
        }

        return map;
    }

    // ---------------------------------------------------------------- Shapes

    private static Color Glow(Color color, float light)
    {
        color.a = light;
        return color;
    }

    /// <summary>A darker or paler version of a stone, with the same light on it.</summary>
    private static Color Tone(Color color, float by) => new Color(color.r * by, color.g * by, color.b * by, color.a);

    /// <summary>The same stone after his years in it: darker, and the gold has gone dull.</summary>
    private Color Soot(Color c)
    {
        float grey = (c.r + c.g + c.b) * 0.333f;
        float light = c.a < 0.2f && !spill ? c.a * 0.8f : c.a;
        return new Color(Mathf.Lerp(c.r, grey, 0.45f) * 0.62f, Mathf.Lerp(c.g, grey, 0.45f) * 0.56f, Mathf.Lerp(c.b, grey, 0.45f) * 0.62f, light);
    }

    private static float Chance(float seed) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f) * 437.585f, 1f);

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color) => Quad(a, b, c, d, color, color, color, color);

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd)
    {
        Vector3 normal = Vector3.Cross(c - a, d - b).normalized * -1f;   // The diagonals, so a side of no length does no harm.
        Quad(a, b, c, d, normal, normal, normal, normal, ca, cb, cc, cd);
    }

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color ca, Color cb, Color cc, Color cd)
    {
        if (reign)
        {
            ca = Soot(ca);
            cb = Soot(cb);
            cc = Soot(cc);
            cd = Soot(cd);
        }

        int v = points.Count;
        points.Add(a);
        points.Add(b);
        points.Add(c);
        points.Add(d);
        normals.Add(na);
        normals.Add(nb);
        normals.Add(nc);
        normals.Add(nd);
        colors.Add(ca);
        colors.Add(cb);
        colors.Add(cc);
        colors.Add(cd);
        triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
    }

    /// <summary>A block from its floor up. 'lean' draws the top in, as old walls do; 'wash' is lamplight on its foot.</summary>
    private void Block(Vector3 foot, float halfX, float height, float halfZ, Color color, float lean = 0f, float wash = 0f)
    {
        if (reign) wash *= 1.1f;
        Vector3 L(float x, float z) => foot + new Vector3(x * halfX, 0f, z * halfZ);
        Vector3 H(float x, float z) => foot + new Vector3(x * (halfX - lean), height, z * (halfZ - lean));
        Color low = Glow(color, color.a + wash);
        Quad(L(-1, -1), H(-1, -1), H(1, -1), L(1, -1), low, color, color, low);
        Quad(L(1, -1), H(1, -1), H(1, 1), L(1, 1), low, color, color, low);
        Quad(L(-1, 1), H(-1, 1), H(-1, -1), L(-1, -1), low, color, color, low);
        Quad(H(-1, -1), H(-1, 1), H(1, 1), H(1, -1), color);
    }

    /// <summary>Something turned: x is the radius and y the height at each point of the profile.</summary>
    private void Lathe(Vector3 foot, Vector2[] profile, int sides, Color color, float flutes = 0f)
    {
        for (int r = 0; r < profile.Length - 1; r++)
        {
            Vector2 low = profile[r];
            Vector2 high = profile[r + 1];
            Vector2 slope = new Vector2(high.y - low.y, low.x - high.x).normalized;
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                float b = (s + 1) * Mathf.PI * 2f / sides;
                Vector3 da = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 db = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                Vector3 na = (da * slope.x + Vector3.up * slope.y).normalized;
                Vector3 nb = (db * slope.x + Vector3.up * slope.y).normalized;
                Color shade = Tone(color, flutes > 0f && s % 2 == 0 ? 1f - flutes : 1f);
                Quad(foot + da * low.x + Vector3.up * low.y, foot + da * high.x + Vector3.up * high.y,
                    foot + db * high.x + Vector3.up * high.y, foot + db * low.x + Vector3.up * low.y, na, na, nb, nb, shade, shade, shade, shade);
            }
        }
    }

    /// <summary>Half the width of an arch at a height: straight to its spring, then closing. 0.5 is a round crown, more is sharper.</summary>
    private static float Span(float y, float half, float height, float spring, float crown)
        => y <= spring ? half : half * Mathf.Pow(Mathf.Clamp01(1f - (y - spring) / (height - spring)), crown);

    /// <summary>A blind arch on a wall that faces the city: a dark reveal, and light at the back of it if somebody is in.</summary>
    private void Niche(Vector3 foot, float half, float height, float light)
    {
        if (reign) light = Chance(foot.x * 0.73f + foot.y * 1.9f) > 0.42f ? light * 0.80f : 0f;   // Half the house is awake.
        const int steps = 8;
        float spring = height - half * 1.35f;
        for (int layer = 0; layer < 2; layer++)
        {
            float shrink = layer == 0 ? 1f : 0.70f;
            Vector3 at = foot + Vector3.back * (0.5f + layer * 0.4f);
            for (int i = 0; i < steps; i++)
            {
                float y0 = i == 0 ? 0f : Mathf.Lerp(spring, height, (i - 1f) / (steps - 1f));
                float y1 = Mathf.Lerp(spring, height, i / (steps - 1f));
                float w0 = Span(y0, half, height, spring, 0.62f) * shrink;
                float w1 = Span(y1, half, height, spring, 0.62f) * shrink;
                Color low = layer == 0 ? Dark : Glow(Lit, light * Mathf.Lerp(1f, 0.35f, y0 / height));
                Color high = layer == 0 ? Dark : Glow(Lit, light * Mathf.Lerp(1f, 0.35f, y1 / height));
                Quad(at + new Vector3(-w0, y0 * shrink, 0f), at + new Vector3(-w1, y1 * shrink, 0f), at + new Vector3(w1, y1 * shrink, 0f),
                    at + new Vector3(w0, y0 * shrink, 0f), low, high, high, low);
            }
        }
    }

    /// <summary>Battlements that step up and down again, along X.</summary>
    private void Battlements(float middle, float y, float z, float half, float gapHalf, float size, Color color)
    {
        int count = Mathf.RoundToInt(half * 2f / (size * 1.55f));
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(-half + size * 0.5f, half - size * 0.5f, count == 1 ? 0.5f : i / (count - 1f));
            if (Mathf.Abs(x) < gapHalf) continue;
            float dice = reign ? Chance(x * 1.31f + y + middle) : 1f;
            if (dice < 0.10f) continue;            // Fallen.
            if (dice < 0.24f)                      // Grown into a splinter.
            {
                Spike(new Vector3(middle + x, y - 0.4f, z), size * 0.42f, size * (1.6f + 6f * dice), new Vector3((dice - 0.17f) * size * 4f, 0f, 0f), Dark);
                continue;
            }

            for (int k = 0; k < 3; k++) Block(new Vector3(middle + x, y + size * 0.36f * k, z), size * (0.5f - 0.15f * k), size * 0.36f, size * 0.16f, color);
        }
    }

    /// <summary>A crooked tapering splinter.</summary>
    private void Spike(Vector3 foot, float r, float height, Vector3 lean, Color color)
    {
        const int rings = 3;
        const int sides = 5;
        Vector3 At(int ring, int side)
        {
            float t = ring / (float)rings;
            float a = side * Mathf.PI * 2f / sides;
            return foot + Vector3.up * (height * t) + lean * (t * t) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r * (1f - t) + 0.02f);
        }

        for (int k = 0; k < rings; k++)
        {
            for (int s = 0; s < sides; s++) Quad(At(k, s), At(k + 1, s), At(k + 1, s + 1), At(k, s + 1), color);
        }
    }

    /// <summary>A slender fluted column: bell base, long shaft, and a capital with two arms that take the beam.</summary>
    private void Column(Vector3 foot, float r, float height, Color color)
    {
        Lathe(foot, new[] { new Vector2(r * 1.9f, 0f), new Vector2(r * 1.75f, r * 0.9f), new Vector2(r * 1.05f, r * 2f) }, 12, color);
        Lathe(foot, new[] { new Vector2(r, r * 2f), new Vector2(r * 0.80f, height * 0.80f) }, 12, color, 0.35f);
        Lathe(foot, new[] { new Vector2(r * 0.8f, height * 0.80f), new Vector2(r * 1.25f, height * 0.83f), new Vector2(r * 0.85f, height * 0.87f), new Vector2(r * 1.2f, height * 0.91f) }, 12, color);
        Block(foot + Vector3.up * (height * 0.90f), r * 2.6f, height * 0.055f, r * 0.8f, color);
        Block(foot + Vector3.up * (height * 0.95f), r * 3.3f, height * 0.05f, r * 0.9f, color);
    }

    private void Cypress(Vector3 foot, float height)
    {
        if (reign && Chance(foot.x * 0.61f + foot.z) > 0.55f)
        {
            // What is left of it.
            Vector3 lean = new Vector3(Chance(foot.x) - 0.5f, 0f, Chance(foot.z + foot.x) - 0.5f) * (height * 0.35f);
            Spike(foot, 0.7f, height * 0.85f, lean, Dark);
            for (int k = 0; k < 3; k++)
            {
                float t = 0.35f + 0.17f * k;
                Spike(foot + Vector3.up * (height * 0.85f * t) + lean * (t * t), 0.32f, height * 0.26f, new Vector3((k % 2 == 0 ? 1f : -1f) * height * 0.22f, 0f, 0f), Dark);
            }

            return;
        }

        float r = height * 0.115f;
        Lathe(foot, new[] { new Vector2(r * 0.25f, 0f), new Vector2(r * 0.25f, height * 0.06f), new Vector2(r * 0.85f, height * 0.13f), new Vector2(r, height * 0.30f), new Vector2(r * 0.82f, height * 0.55f),
            new Vector2(r * 0.45f, height * 0.80f), new Vector2(0.04f, height) }, 9, Leaf, 0.25f);
    }

    /// <summary>Fires of the palace built last that are large enough to be seen burning: foot and half the breadth.</summary>
    public static readonly List<Vector4> Fires = new List<Vector4>();

    private void Brazier(Vector3 at, float size)
    {
        bool moves = size > 0.8f;           // The small ones keep a drawn flame.
        Vector3 foot = at + Vector3.up * (3.6f * size);
        if (reign)
        {
            // Every third one has gone cold.
            Block(at, 0.6f * size, 2.6f * size, 0.6f * size, Dark);
            Lathe(at + Vector3.up * (2.6f * size), new[] { new Vector2(0.5f * size, 0f), new Vector2(1.7f * size, 1.1f * size), new Vector2(1.5f * size, 1.3f * size) }, 8, Gold);
            if (Chance(at.y * 0.37f + at.x) <= 0.34f) return;
            if (moves) Fires.Add(new Vector4(foot.x, foot.y, foot.z, 1.75f * size));
            else Lathe(at + Vector3.up * (3.7f * size), new[] { new Vector2(1.0f * size, 0f), new Vector2(1.1f * size, 0.8f * size), new Vector2(0.5f * size, 2f * size), new Vector2(0.05f, 3.2f * size) }, 8, Glow(Lit, 1.2f));
            return;
        }

        Block(at, 0.6f * size, 2.6f * size, 0.6f * size, Dark);
        Lathe(at + Vector3.up * (2.6f * size), new[] { new Vector2(0.5f * size, 0f), new Vector2(1.7f * size, 1.1f * size), new Vector2(1.5f * size, 1.3f * size) }, 8, Glow(Gold, 0.25f));
        if (moves) Fires.Add(new Vector4(foot.x, foot.y, foot.z, 2.1f * size));
        else Lathe(at + Vector3.up * (3.7f * size), new[] { new Vector2(1.1f * size, 0f), new Vector2(1.25f * size, 1.0f * size), new Vector2(0.6f * size, 2.6f * size), new Vector2(0.05f, 4.4f * size) }, 8, Glow(Lit, 1.9f));
    }

    // ---------------------------------------------------------------- The ziggurat

    private void Mountain()
    {
        for (int i = 0; i < Terraces; i++)
        {
            float y = Rise * i;
            float depth = (260f - Front(i)) * 0.5f;
            float wide = Half(i);
            Color wall = Tone(Stone, 1f - 0.05f * i);
            Block(new Vector3(0f, y, Front(i) + depth), wide, Rise, depth, wall, 3.5f, 0.06f);

            // Glazed brick under the edge, a gold line, and battlements that step.
            Block(new Vector3(0f, y + Rise * 0.80f, Front(i) + 1.8f), wide - 0.3f, 4.2f, 2.0f, Lapis);
            Block(new Vector3(0f, y + Rise * 0.80f + 4.2f, Front(i) + 1.6f), wide - 0.1f, 0.8f, 2.2f, Glow(Gold, 0.05f));
            Battlements(0f, y + Rise, Front(i) + 4.6f, wide - 3f, Stair(i) + 4f, 6.4f, Tone(Stone, 1.25f));

            // Buttresses, and between them arches. Some of the arches are lived in.
            int bays = Mathf.RoundToInt((wide - Stair(i) - 14f) / 13f);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k <= bays; k++)
                {
                    float x = s * (Stair(i) + 9f + k * 13f);
                    Block(new Vector3(x, y, Front(i) + 1.2f), 1.9f, Rise * 0.80f, 2.4f, Tone(Stone, 1.12f), 0.4f, 0.05f);
                    if (k == bays) continue;
                    x += s * 6.5f;
                    float light = Chance(x * 3.1f + i * 7f) > 0.50f ? 0.62f : 0f;
                    Niche(new Vector3(x, y + 2f, Front(i) + 1.6f), 3.3f, Rise * 0.62f, light);
                }
            }

            Flight(i, y);
            if (i == 0 || i == 2) SideStairs(i, y);
        }
    }

    /// <summary>One flight of the great stair: as wide as a square, with fires up both sides that light the steps.</summary>
    private void Flight(int i, float y)
    {
        const int steps = 22;
        const float run = 42f;
        float half = Stair(i);
        float foot = Front(i) - run + 3.5f;
        Color riser = Tone(Stone, 0.62f);
        Color tread = Tone(Stone, 1.75f);
        float[] cuts = { -1f, -0.72f, -0.40f, 0.40f, 0.72f, 1f };
        float[] warm = reign ? new[] { 0.17f, 0.075f, 0.035f, 0.035f, 0.075f, 0.17f } : new[] { 0.26f, 0.12f, 0.055f, 0.055f, 0.12f, 0.26f };
        spill = true;
        for (int k = 0; k < steps; k++)
        {
            float y0 = y + Rise * k / steps;
            float y1 = y + Rise * (k + 1f) / steps;
            float z0 = foot + run * k / steps;
            float z1 = foot + run * (k + 1f) / steps;
            for (int c = 0; c < cuts.Length - 1; c++)
            {
                float a = cuts[c] * half;
                float b = cuts[c + 1] * half;
                if (c == 2) continue;              // The middle is made for feet.
                Color ra = Glow(riser, warm[c] * 0.45f);
                Color rb = Glow(riser, warm[c + 1] * 0.45f);
                Color ta = Glow(tread, warm[c]);
                Color tb = Glow(tread, warm[c + 1]);
                Quad(new Vector3(a, y0, z0), new Vector3(a, y1, z0), new Vector3(b, y1, z0), new Vector3(b, y0, z0), ra, ra, rb, rb);
                Quad(new Vector3(a, y1, z0), new Vector3(a, y1, z1), new Vector3(b, y1, z1), new Vector3(b, y1, z0), ta, ta, tb, tb);
            }
        }

        // Either side the steps are made for giants, or for being looked at. Between them runs a stair a man can climb.
        const int treads = 128;
        for (int k = 0; k < treads; k++)
        {
            float y0 = y + Rise * k / treads;
            float y1 = y + Rise * (k + 1f) / treads;
            float z0 = foot + run * k / treads;
            float z1 = foot + run * (k + 1f) / treads;
            float a = cuts[2] * half;
            float worn = 0.90f + 0.16f * Chance(k * 3.7f + i);
            for (int c = 0; c < 2; c++)
            {
                float l = c == 0 ? a : 0f;
                float r = c == 0 ? 0f : -a;
                float wl = c == 0 ? warm[2] : warm[2] * 0.55f;
                float wr = c == 0 ? warm[2] * 0.55f : warm[2];
                Color rl = Glow(Tone(riser, worn), wl * 0.45f), rr = Glow(Tone(riser, worn), wr * 0.45f);
                Color tl = Glow(Tone(tread, worn), wl), tr = Glow(Tone(tread, worn), wr);
                Quad(new Vector3(l, y0, z0), new Vector3(l, y1, z0), new Vector3(r, y1, z0), new Vector3(r, y0, z0), rl, rl, rr, rr);
                Quad(new Vector3(l, y1, z0), new Vector3(l, y1, z1), new Vector3(r, y1, z1), new Vector3(r, y1, z0), tl, tl, tr, tr);
            }
        }

        // Low walls between the two kinds of step, with a small fire now and then.
        foreach (int s in new[] { -1, 1 })
        {
            float x = cuts[3] * half * s;
            Vector3 low = new Vector3(x, y, foot - 0.4f), high = new Vector3(x, y + Rise, foot + run);
            Vector3 e = Vector3.right * 0.55f, up = Vector3.up * 1.35f, sink = Vector3.up * 1.2f;
            Color top = Glow(Tone(Stone, 1.5f), 0.05f), side = Glow(Tone(Stone, 0.9f), 0.03f);
            Quad(low - e + up, high - e + up, high + e + up, low + e + up, top);
            Quad(low - e - sink, low - e + up, low + e + up, low + e - sink, side);
            Quad(low + e - sink, low + e + up, high + e + up, high + e - sink, side);
            Quad(high - e - sink, high - e + up, low - e + up, low - e - sink, side);
            for (int k = 0; k <= 6; k++) Brazier(Vector3.Lerp(low + up, high + up, k / 6f), 0.34f);
        }

        spill = false;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 a = new Vector3(s * (half + 2.4f), y, foot - 2f);
            Vector3 b = new Vector3(s * (half + 2.4f), y + Rise, foot + run);
            Vector3 e = Vector3.right * 2.6f;
            Vector3 up = Vector3.up * 5.5f;
            Vector3 sink = Vector3.up * 2f;
            Quad(a - e + up, b - e + up, b + e + up, a + e + up, Glow(Tone(Stone, 1.4f), 0.10f));
            Quad(a - e - sink, a - e + up, a + e + up, a + e - sink, Stone);
            Quad(a + e - sink, a + e + up, b + e + up, b + e - sink, Glow(Tone(Stone, 0.8f), 0.04f));
            Quad(b - e - sink, b - e + up, a - e + up, a - e - sink, Glow(Tone(Stone, 0.8f), 0.04f));
            for (int k = 0; k <= 4; k++) Brazier(Vector3.Lerp(a + up, b + up, k / 4f), k == 0 ? 1.5f : 0.9f);
        }
    }

    /// <summary>Stairs that run along the wall, up from both ends of a landing to meet each other.</summary>
    private void SideStairs(int i, float y)
    {
        const int steps = 18;
        const float width = 9f;
        float inner = Stair(i) + 26f;
        float reach = 46f;
        for (int s = -1; s <= 1; s += 2)
        {
            for (int way = -1; way <= 1; way += 2)
            {
                float middle = s * (inner + reach + 8f);
                for (int k = 0; k < steps; k++)
                {
                    float t = (k + 0.5f) / steps;
                    float x = middle + way * (8f + reach * (1f - t));
                    float h = Rise * 0.78f * (k + 1f) / steps;
                    float half = reach / steps * 0.5f;
                    Block(new Vector3(x, y, Front(i) - width * 0.5f), half, h, width * 0.5f, Tone(Stone, 1.15f), 0f, 0.03f);
                    if (k % 2 == 0) for (int m = 0; m < 2; m++) Block(new Vector3(x, y + h + 1.1f * m, Front(i) - width + 0.6f), half * (1.7f - 0.8f * m), 1.1f, 0.6f, Tone(Stone, 1.5f));
                }
            }

            float mid = s * (inner + reach + 8f);
            Block(new Vector3(mid, y, Front(i) - width * 0.5f), 8f, Rise * 0.78f, width * 0.5f, Tone(Stone, 1.2f), 0f, 0.04f);
            Niche(new Vector3(mid, y + 1f, Front(i) - width), 5f, Rise * 0.60f, 0.8f);
            foreach (int e in new[] { -1, 1 }) Brazier(new Vector3(mid + e * 6.6f, y + Rise * 0.78f, Front(i) - width + 1.5f), 1f);
        }
    }

    // ---------------------------------------------------------------- What stands on it

    /// <summary>A hall with one side open: lit arches behind a row of columns, under a deep flat roof.</summary>
    private void Hall(Vector3 foot, float halfX, float halfZ, float height, int bays, float light)
    {
        const float porch = 7f;
        Block(foot, halfX - porch, height, halfZ - porch, Glow(Dark, 0.05f));
        for (int i = 0; i < bays; i++)
        {
            float x = ((i + 0.5f) / bays * 2f - 1f) * (halfX - porch);
            float burn = light * (0.6f + 0.4f * Chance(i * 1.7f + foot.y));
            Niche(foot + new Vector3(x, 0f, -halfZ + porch), (halfX - porch) / bays * 0.80f, height * 0.88f, burn);
        }

        for (int i = 0; i <= bays; i++)
        {
            Column(foot + new Vector3((i / (float)bays * 2f - 1f) * (halfX - 2f), 0f, -halfZ + 2f), 1.15f, height, Glow(Tone(Stone, 1.25f), 0.03f));
        }

        for (int s = -1; s <= 1; s += 2)
        {
            for (int k = 1; k <= 3; k++) Column(foot + new Vector3(s * (halfX - 2f), 0f, Mathf.Lerp(-halfZ + 2f, halfZ - 2f, k / 3f)), 1.15f, height, Tone(Stone, 1.25f));
        }

        Vector3 roof = foot + Vector3.up * height;
        Block(roof, halfX + 1.0f, 1.8f, halfZ + 1.0f, Glow(Dark, 0.10f));
        Block(roof + Vector3.up * 1.8f, halfX + 2.4f, 1.7f, halfZ + 2.4f, Lapis);
        Block(roof + Vector3.up * 3.5f, halfX + 3.6f, 1.0f, halfZ + 3.6f, Glow(Gold, 0.07f));
        Battlements(foot.x, roof.y + 4.5f, foot.z - halfZ - 2.4f, halfX + 3.2f, 0f, 4.2f, Tone(Stone, 1.3f));
    }

    /// <summary>The throne arch: a tall blank wall with rows of small arches, and one opening as deep as a street.</summary>
    private void ThroneArch(Vector3 foot, float wall, float height, float half, float tall, float deep)
    {
        const int steps = 20;
        float spring = tall * 0.42f;
        Color face = Glow(Tone(Stone, 1.12f), 0.012f);
        for (int i = 0; i < steps; i++)
        {
            float y0 = i == 0 ? 0f : Mathf.Lerp(spring, tall, Mathf.Sin((i - 1f) / (steps - 1f) * Mathf.PI * 0.5f));
            float y1 = Mathf.Lerp(spring, tall, Mathf.Sin(i / (steps - 1f) * Mathf.PI * 0.5f));
            float w0 = Span(y0, half, tall, spring, 0.54f);
            float w1 = Span(y1, half, tall, spring, 0.54f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = foot + new Vector3(s * w0, y0, 0f);
                Vector3 b = foot + new Vector3(s * w1, y1, 0f);
                Vector3 c = foot + new Vector3(s * wall, y1, 0f);
                Vector3 d = foot + new Vector3(s * wall, y0, 0f);
                if (s > 0) Quad(a, b, c, d, face);
                else Quad(d, c, b, a, face);

                // The vault, brighter the deeper it goes, in ribs.
                const int ribs = 6;
                for (int r = 0; r < ribs; r++)
                {
                    Vector3 z0 = Vector3.forward * (deep * r / ribs);
                    Vector3 z1 = Vector3.forward * (deep * (r + 1f) / ribs);
                    Color skin = Tone(r % 2 == 0 ? Stone : Gold, r % 2 == 0 ? 1f : 0.35f);
                    Color near = Glow(skin, 0.03f + 0.32f * r / ribs);
                    Color far = Glow(skin, 0.03f + 0.32f * (r + 1f) / ribs);
                    if (s > 0) Quad(a + z0, a + z1, b + z1, b + z0, near, far, far, near);
                    else Quad(a + z1, a + z0, b + z0, b + z1, far, near, near, far);
                }
            }

            // The wall at the very back.
            Vector3 back = foot + Vector3.forward * deep;
            Color low = Glow(Lit, Mathf.Lerp(0.85f, 0.22f, y0 / tall));
            Color high = Glow(Lit, Mathf.Lerp(0.85f, 0.22f, y1 / tall));
            Quad(back + new Vector3(-w0, y0, 0f), back + new Vector3(-w1, y1, 0f), back + new Vector3(w1, y1, 0f), back + new Vector3(w0, y0, 0f), low, high, high, low);
        }

        // The rest of the wall, its sides and its top.
        Quad(foot + new Vector3(-wall, tall, 0f), foot + new Vector3(-wall, height, 0f), foot + new Vector3(wall, height, 0f), foot + new Vector3(wall, tall, 0f), face);
        for (int s = -1; s <= 1; s += 2)
        {
            float side = (wall - half) * 0.5f;
            Block(foot + new Vector3(s * (half + side), 0f, deep * 0.5f + 0.6f), side, height, deep * 0.5f, Stone);
        }

        // The seat, on its steps.
        Vector3 seat = foot + Vector3.forward * (deep - 5f);
        for (int k = 0; k < 4; k++) Block(seat + Vector3.up * (2.4f * k), 11f - 2f * k, 2.4f, 4.5f - 0.8f * k, Dark);
        Block(seat + Vector3.up * 9.6f, 3.4f, 13f, 0.8f, Dark, 0.6f);

        // Four rows of small arches either side.
        const int rows = 4;
        float row = (height - 8f) / rows;
        int bays = Mathf.RoundToInt((wall - half - 6f) / 9f);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int r = 0; r < rows; r++)
            {
                for (int k = 0; k < bays; k++)
                {
                    float x = s * (half + 6f + (k + 0.5f) * (wall - half - 7f) / bays);
                    float light = Chance(x * 1.3f + r * 5.1f) > 0.42f ? 0.60f : 0.05f;
                    Niche(foot + new Vector3(x, 2f + r * row, 0f), 2.9f, row * 0.80f, light);
                }

                Block(foot + new Vector3(s * (half + 5f + (wall - half - 5f) * 0.5f), r * row + row, 0f), (wall - half - 5f) * 0.5f, 1.1f, 1.1f, Tone(Stone, 1.4f));
            }

            // Tall half-round piers frame the arch.
            Lathe(foot + new Vector3(s * (half + 3f), 0f, 0f), new[] { new Vector2(2.7f, 0f), new Vector2(2.1f, 3f), new Vector2(1.9f, height - 6f), new Vector2(3f, height - 1f) }, 14, Glow(Tone(Stone, 1.35f), 0.04f), 0.3f);
        }

        Block(foot + new Vector3(0f, height, deep * 0.5f), wall + 1.5f, 3.4f, deep * 0.5f + 1.5f, Lapis);
        Block(foot + new Vector3(0f, height + 3.4f, deep * 0.5f), wall + 3f, 1.2f, deep * 0.5f + 3f, Glow(Gold, 0.07f));
        Battlements(foot.x, foot.y + height + 4.6f, foot.z - 1.2f, wall + 2.5f, 0f, 5.4f, Tone(Stone, 1.3f));
    }

    private void Crown()
    {
        float y = Top;
        ThroneArch(new Vector3(0f, y, 104f), 82f, 82f, 25f, 68f, 44f);

        // Halls of columns on halls of columns, each smaller.
        float foot = y + 86f;
        float[] halves = { 68f, 51f, 35f };
        float[] heights = { 27f, 24f, 21f };
        int[] bays = { 11, 9, 7 };
        for (int i = 0; i < 3; i++)
        {
            Hall(new Vector3(0f, foot, 168f), halves[i], halves[i] * 0.72f, heights[i], bays[i], 0.80f);
            foot += heights[i] + 5.5f;
        }

        // Steps, four arches under a dome, and the fire.
        for (int k = 0; k < 4; k++) Block(new Vector3(0f, foot + 3f * k, 168f), 26f - 3.4f * k, 3f, 20f - 3f * k, Tone(Stone, 1.2f), 0f, 0.05f);
        foot += 12f;
        foreach (int sx in new[] { -1, 1 })
        {
            foreach (int sz in new[] { -1, 1 }) Block(new Vector3(sx * 8.6f, foot, 168f + sz * 7f), 2.4f, 11f, 2.4f, Glow(Tone(Stone, 1.2f), 0.10f), 0.3f);
        }

        Block(new Vector3(0f, foot + 11f, 168f), 11.6f, 3f, 10f, Glow(Gold, 0.10f), 0.6f);
        Vector3 bowl = Fire + Vector3.down * 9f;
        Lathe(new Vector3(0f, foot + 14f, 168f), new[] { new Vector2(6f, 0f), new Vector2(3f, 2.5f), new Vector2(2.6f, bowl.y - foot - 16f), new Vector2(9.5f, bowl.y - foot - 11f), new Vector2(8.6f, bowl.y - foot - 10.2f) }, 20, Glow(Gold, 0.22f), 0.2f);
        if (reign)
        {
            // His fire gives no light. It only has an edge.
            Flame(new Vector3(0f, bowl.y, 168f), 13f, 58f, 0f);
            Flame(new Vector3(0f, bowl.y + 1f, 172f), 14.2f, 46f, 0.9f);
            return;
        }

        Flame(new Vector3(0f, bowl.y + 2f, 168f), 7.4f, 32f, 1.7f);
        foreach (int s in new[] { -1, 1 }) Flame(new Vector3(s * 4.6f, bowl.y + 1.5f, 167f), 4.2f, 19f, 1.2f);
        Flame(new Vector3(0f, foot, 168f), 4.6f, 10f, 1.6f);
    }

    /// <summary>A tongue of fire that leans and twists as it rises.</summary>
    private void Flame(Vector3 foot, float r, float height, float light)
    {
        const int rings = 12;
        const int sides = 12;
        Vector3 At(int ring, int side)
        {
            float t = ring / (float)rings;
            float a = side * Mathf.PI * 2f / sides + t * 2.4f;
            float w = r * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Pow(Mathf.Min(1f, t + 0.12f), 0.62f) * Mathf.PI)), 0.9f) * (1f + 0.22f * Mathf.Sin(a * 3f + t * 9f));
            if (ring == rings) w = 0.05f;
            float bend = Mathf.Sin(t * 4.2f + foot.x) * r * 0.45f * t;
            return foot + new Vector3(Mathf.Cos(a) * w + bend, height * t, Mathf.Sin(a) * w);
        }

        for (int k = 0; k < rings; k++)
        {
            Color low = light <= 0f ? Dark : Glow(Lit, light * Mathf.Lerp(1f, 0.25f, k / (float)rings));
            Color high = light <= 0f ? Dark : Glow(Lit, light * Mathf.Lerp(1f, 0.25f, (k + 1f) / rings));
            for (int s = 0; s < sides; s++) Quad(At(k, s), At(k + 1, s), At(k + 1, s + 1), At(k, s + 1), low, high, high, low);
        }
    }

    /// <summary>A windcatcher: a tall square tower whose head is all slots, open to every wind.</summary>
    private void Windcatcher(Vector3 foot, float half, float height)
    {
        float shaft = height * 0.62f;
        Block(foot, half, shaft, half, Tone(Stone, 1.1f), half * 0.10f, 0.06f);
        Niche(foot + new Vector3(0f, 1f, -half), half * 0.52f, shaft * 0.42f, 0.7f);
        Vector3 head = foot + Vector3.up * shaft;
        float wide = half * 1.06f;
        float tall = height * 0.30f;
        Block(head, wide + 0.9f, 1.4f, wide + 0.9f, Glow(Gold, 0.07f));
        Block(head + Vector3.up * 1.4f, wide * 0.84f, tall, wide * 0.84f, Glow(Lit, reign ? 0.21f : 0.36f));
        const int blades = 6;
        for (int side = 0; side < 3; side++)
        {
            for (int i = 0; i <= blades; i++)
            {
                float at = (i / (float)blades * 2f - 1f) * wide * 0.93f;
                Vector3 c = side == 0 ? new Vector3(at, 1.4f, -wide * 0.93f) : new Vector3((side == 1 ? 1f : -1f) * wide * 0.93f, 1.4f, at);
                Block(head + c, wide * 0.075f, tall, wide * 0.075f, Tone(Stone, 1.2f));
            }
        }

        Block(head + new Vector3(0f, 1.4f + tall * 0.48f, 0f), wide, tall * 0.05f, wide, Tone(Stone, 1.2f));
        Block(head + Vector3.up * (1.4f + tall), wide + 1.2f, 2.2f, wide + 1.2f, Lapis);
        Block(head + Vector3.up * (3.6f + tall), wide + 1.9f, 0.9f, wide + 1.9f, Glow(Gold, 0.07f));
        Battlements(foot.x, head.y + 4.5f + tall, foot.z - wide - 0.8f, wide + 1.6f, 0f, half * 0.42f, Tone(Stone, 1.3f));
    }

    /// <summary>Two great pylons either side of the stair, and nothing across: the way up stays open to the sky.</summary>
    private void Pylons(int terrace, float height)
    {
        float y = Rise * (terrace + 1);
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 foot = new Vector3(s * (Stair(terrace) + 12f), y, Front(terrace) + 16f);
            Block(foot, 9f, height, 8f, Tone(Stone, 1.2f), 1.4f, 0.10f);
            Niche(foot + new Vector3(0f, 1f, -8.2f), 4.4f, height * 0.66f, 0.75f);
            Block(foot + Vector3.up * height, 9f, 3f, 8f, Lapis);
            Block(foot + Vector3.up * (height + 3f), 10.2f, 1.1f, 9.2f, Glow(Gold, 0.08f));
            Battlements(foot.x, y + height + 4.1f, foot.z - 8.2f, 9.8f, 0f, 4f, Tone(Stone, 1.35f));
            Brazier(foot + new Vector3(-s * 13f, 0f, -6f), 1.9f);
        }
    }

    private void Court()
    {
        Pylons(0, 44f);
        Pylons(2, 36f);
        Pylons(4, 28f);
        foreach (int s in new[] { -1, 1 })
        {
            Windcatcher(new Vector3(s * (Half(0) - 24f), Rise, -158f), 13f, 96f);
            Windcatcher(new Vector3(s * (Half(2) - 20f), Rise * 3f, -42f), 11.5f, 92f);
            Windcatcher(new Vector3(s * (Half(4) - 17f), Rise * 5f, 66f), 10f, 92f);
            Hall(new Vector3(s * (Half(1) - 58f), Rise * 2f, -106f), 40f, 17f, 25f, 7, 0.7f);
            Hall(new Vector3(s * (Half(3) - 40f), Rise * 4f, 6f), 30f, 15f, 22f, 5, 0.7f);

            // Cypresses in rows. They are the only thing here that grew.
            for (int i = 0; i < Terraces - 1; i++)
            {
                float from = Stair(i) + 30f;
                float to = Half(i) - 46f;
                int count = Mathf.RoundToInt((to - from) / 12f);
                for (int k = 0; k <= count; k++)
                {
                    float x = Mathf.Lerp(from, to, count == 0 ? 0f : k / (float)count);
                    Cypress(new Vector3(s * x, Rise * (i + 1), Front(i) + 12f), 17f + 6f * Chance(x + i * 3f));
                }
            }
        }
    }

    // ---------------------------------------------------------------- While he reigns

    /// <summary>A thorn as tall as a tower. It leaves the ground outwards and comes back over the palace. Ridged, with one red seam.</summary>
    private void Thorn(Vector3 foot, Vector3 outward, float bulge, float reach, float height, float r, float seed)
    {
        const int rings = 34;
        const int sides = 10;
        Vector3 Spine(float t) => foot + Vector3.up * (height * (1f - Mathf.Pow(1f - t, 1.35f))) + outward * (bulge * Mathf.Sin(t * Mathf.PI * 0.62f) - reach * t * t * t)
            + new Vector3(Mathf.Sin(t * 7f + seed) * r * 0.55f, 0f, Mathf.Cos(t * 5f + seed * 2f) * r * 0.45f) * t;
        Vector3 At(int ring, int side)
        {
            float t = ring / (float)rings;
            Vector3 along = (Spine(Mathf.Min(1f, t + 0.02f)) - Spine(Mathf.Max(0f, t - 0.02f))).normalized;
            Vector3 across = Vector3.Cross(along, new Vector3(outward.z, 0f, -outward.x)).normalized;
            Vector3 other = Vector3.Cross(along, across);
            float a = side * Mathf.PI * 2f / sides + t * 2.2f;
            float knot = 1f + 0.16f * Mathf.Sin(t * 41f + seed * 3f) * (1f - t);
            float w = r * Mathf.Pow(1f - t, 0.80f) * knot * (side % 2 == 0 ? 1.12f : 0.78f) + 0.05f;
            return Spine(t) + (across * Mathf.Cos(a) + other * Mathf.Sin(a)) * w;
        }

        for (int k = 0; k < rings; k++)
        {
            float t = k / (float)rings;
            for (int s = 0; s < sides; s++)
            {
                Quad(At(k, s), At(k, s + 1), At(k + 1, s + 1), At(k + 1, s), Dark);
                if (s % 4 != 3) continue;

                // A thin crack that comes and goes.
                Vector3 a = Vector3.Lerp(At(k, s), At(k, s + 1), 0.30f + 0.4f * Chance(k + s * 9f + seed));
                Vector3 b = Vector3.Lerp(At(k + 1, s), At(k + 1, s + 1), 0.30f + 0.4f * Chance(k + 1f + s * 9f + seed));
                Vector3 wide = (At(k, s + 1) - At(k, s)) * 0.045f;
                Vector3 proud = (a - Spine(t)).normalized * 0.35f;
                float low = 0.95f * Chance(k * 1.7f + seed + s) * (1f - t) * (1f - t);
                float high = 0.95f * Chance((k + 1f) * 1.7f + seed + s) * (1f - t) * (1f - t);
                Quad(a - wide + proud, a + wide + proud, b + wide + proud, b - wide + proud, Glow(Lit, low), Glow(Lit, low), Glow(Lit, high), Glow(Lit, high));
            }

            // Smaller thorns on it, on the outside.
            if (k > 4 && k < rings - 6 && k % 4 == 1)
            {
                Vector3 at = Spine(t);
                float w = r * Mathf.Pow(1f - t, 0.8f);
                Spike(at, w * 0.42f, w * 2.6f, outward * (w * 2.8f) + new Vector3((Chance(seed + k) - 0.5f) * w * 2f, 0f, 0f), Dark);
            }
        }
    }

    /// <summary>Darkness that runs over stone: a crooked raised vein with a red crack along it.</summary>
    private void Vein(Vector3[] path, float width, float light)
    {
        for (int i = 0; i < path.Length - 1; i++)
        {
            float t0 = i / (path.Length - 1f);
            float t1 = (i + 1f) / (path.Length - 1f);
            Vector3 way = path[i + 1] - path[i];
            Vector3 side = Vector3.Cross(Vector3.up, new Vector3(way.x, 0f, way.z)).normalized;
            if (side.sqrMagnitude < 0.5f) side = Vector3.right;
            float w0 = width * (1f - 0.75f * t0);
            float w1 = width * (1f - 0.75f * t1);
            Vector3 lift = Vector3.up * 0.7f + Vector3.back * 0.5f;
            Vector3 a = path[i];
            Vector3 b = path[i + 1];
            Quad(a - side * w0, b - side * w1, b + lift * (w1 * 0.7f), a + lift * (w0 * 0.7f), Dark);
            Quad(a + lift * (w0 * 0.7f), b + lift * (w1 * 0.7f), b + side * w1, a + side * w0, Dark);
            float c = 0.13f + 0.10f * Chance(i + a.x);
            Vector3 up = lift * 0.35f;
            float low = light * (0.35f + 0.65f * Chance(i * 2.3f + width)) * (1f - 0.6f * t0);
            Quad(a + lift * (w0 * 0.7f) + up - side * (w0 * c), b + lift * (w1 * 0.7f) + up - side * (w1 * c), b + lift * (w1 * 0.7f) + up + side * (w1 * c), a + lift * (w0 * 0.7f) + up + side * (w0 * c), Glow(Lit, low));
        }
    }

    /// <summary>The height of the great stair at a distance from its foot.</summary>
    private static float StairHeight(float z)
    {
        for (int i = Terraces - 1; i >= 0; i--)
        {
            float foot = Front(i) - 38.5f;
            if (z >= foot) return Rise * i + Rise * Mathf.Clamp01((z - foot) / 42f);
        }

        return 0f;
    }

    private void Darkness()
    {
        // A hand of thorns over the summit, and more of them lower, out of step with each other.
        float[] around = { -150f, -104f, 100f, 146f };
        for (int i = 0; i < around.Length; i++)
        {
            float a = around[i] * Mathf.Deg2Rad;
            Vector3 way = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
            float dice = Chance(i * 3.7f + 1f);
            Thorn(new Vector3(way.x * 112f, Rise * 4f, 150f + way.z * 72f), way, 40f + 16f * dice, 96f + 20f * dice, 268f + 74f * dice, 9.5f + 3f * dice, i * 1.9f);
        }

        Thorn(new Vector3(-150f, Rise * 3f, 10f), new Vector3(-1f, 0f, -0.5f).normalized, 34f, 56f, 172f, 6.5f, 5f);
        Thorn(new Vector3(206f, Rise, -96f), new Vector3(1f, 0f, -0.4f).normalized, 32f, 60f, 150f, 6.5f, 14f);

        // The arch has begun to grow teeth, only above.
        Vector3 arch = new Vector3(0f, Top, 103f);
        for (int i = 0; i < 13; i++)
        {
            float x = Mathf.Lerp(-22f, 22f, i / 12f);
            float roof = 28.6f + 39.4f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(x) / 25f, 1.85f)), 1f);
            float dice = Chance(i * 5.1f + 2f);
            Spike(arch + new Vector3(x, roof + 1.5f, 0f), 1.7f, -(4f + 8f * dice), new Vector3(0f, 0f, -1.5f), Dark);
        }

        // What runs out of it, down the whole stair.
        for (int v = 1; v < 9; v += 2)
        {
            const int knots = 64;
            float reach = 0.35f + 0.45f * Chance(v * 4.3f);
            Vector3[] path = new Vector3[knots];
            for (int k = 0; k < knots; k++)
            {
                float t = k / (knots - 1f);
                float z = Mathf.Lerp(100f, Mathf.Lerp(100f, -252f, reach), t);
                float wander = (Chance(k * 1.3f + v * 17f) - 0.5f) * 5.5f;
                float x = Mathf.Lerp((v - 4f) * 3.4f, (v - 4f) * 12.5f, t) + Mathf.Sin(t * 9f + v * 2.1f) * 6f * t + wander;
                path[k] = new Vector3(x, (z > Front(5) ? Top : StairHeight(z)) + 0.8f, z);
            }

            Vein(path, 3.4f, 0.8f);
        }

        // And over the walls of the terraces, from the stair outwards.
        for (int i = 0; i < Terraces; i++)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                for (int v = 0; v < 1; v++)
                {
                    if (Chance(i * 2.3f + s) > 0.62f) continue;
                    const int knots = 15;
                    Vector3[] path = new Vector3[knots];
                    float far = (Half(i) - Stair(i)) * (0.35f + 0.6f * Chance(i * 7f + v * 3f + s));
                    float drop = Rise * (0.25f + 0.65f * Chance(i * 3f + v * 11f + s));
                    for (int k = 0; k < knots; k++)
                    {
                        float t = k / (knots - 1f);
                        path[k] = new Vector3(s * (Stair(i) + 6f + far * t), Rise * (i + 0.95f) - drop * t + (Chance(k * 2.7f + v + i * 5f) - 0.5f) * 5f, Front(i) - 1.6f);
                    }

                    Crack(path, 1.5f, 0.6f);
                }
            }
        }
    }

    /// <summary>A crack in a wall that faces the city.</summary>
    private void Crack(Vector3[] path, float width, float light)
    {
        for (int i = 0; i < path.Length - 1; i++)
        {
            float w0 = width * (1f - i / (path.Length - 1f)) + 0.1f;
            float w1 = width * (1f - (i + 1f) / (path.Length - 1f)) + 0.1f;
            Vector3 a = path[i];
            Vector3 b = path[i + 1];
            Vector3 up = Vector3.up;
            Vector3 near = Vector3.back * 0.5f;
            if (b.x < a.x)
            {
                (a, b) = (b, a);
                (w0, w1) = (w1, w0);
            }

            Quad(a - up * w0, a + up * w0, b + up * w1, b - up * w1, Dark);
            float burn = light * (0.3f + 0.7f * Chance(i * 3.1f + a.x));
            Quad(a - up * (w0 * 0.22f) + near, a + up * (w0 * 0.22f) + near, b + up * (w1 * 0.22f) + near, b - up * (w1 * 0.22f) + near, Glow(Lit, burn));
        }
    }
}
