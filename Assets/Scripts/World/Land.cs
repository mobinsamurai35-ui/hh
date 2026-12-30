using System;
using UnityEngine;

/// <summary>
/// The shape of the whole country, as pure arithmetic: heights, rivers, roads, towns and what grows where.
/// Everything else (terrain, trees, map, travel) reads this, so they cannot disagree. Vesper stays at the origin.
/// The country is 6144 metres on a side. North is +Z. The sea is in the south, the mountains in the north and west.
/// </summary>
public static class Land
{
    public const int Size = 6144;
    public const float MinX = -3072f, MinZ = -4372f;
    public const float Sea = -12f;
    public const float LakeLevel = 3f;

    public readonly struct Town
    {
        public readonly string Id, Name;
        public readonly Vector2 Center;
        public readonly float Radius, Level;

        public Town(string id, string name, float x, float z, float radius, float level)
        {
            Id = id;
            Name = name;
            Center = new Vector2(x, z);
            Radius = radius;
            Level = level;
        }
    }

    /// <summary>Four places that cannot be mistaken for each other.</summary>
    public static readonly Town[] Towns =
    {
        new Town("vesper", "Vesper", 0f, -160f, 640f, 0f),              // Glass and iron, the King over it.
        new Town("tallow", "Tallow", -420f, -2690f, 430f, -3f),         // Brick apartment houses on the river.
        new Town("merrow", "Merrow", 2060f, -1330f, 420f, 34f),         // Villas and gardens above the lake.
        new Town("pelleh", "Pelleh", -2180f, -560f, 210f, 150f)         // Mud and timber, stepped up a mountain.
    };

    // Way points: x, z, level of the water.
    public static readonly Vector3[] River =
    {
        new Vector3(1330f, 1180f, 230f), new Vector3(1220f, 860f, 128f), new Vector3(1120f, 560f, 84f), new Vector3(1150f, 250f, 38f),
        new Vector3(1060f, -80f, 24f), new Vector3(1120f, -420f, 15f), new Vector3(1240f, -760f, 7f), new Vector3(1360f, -980f, LakeLevel),
        new Vector3(1330f, -1500f, LakeLevel), new Vector3(1060f, -1830f, 1.5f), new Vector3(640f, -2060f, -1.5f), new Vector3(220f, -2330f, -4f),
        new Vector3(-150f, -2600f, -7f), new Vector3(-480f, -2730f, -8f), new Vector3(-800f, -2960f, -9.5f), new Vector3(-980f, -3380f, -11f),
        new Vector3(-1080f, -3800f, Sea), new Vector3(-1100f, -4250f, Sea)
    };

    public static readonly Vector2[][] Roads =
    {
        Line(0, -364, 0, -900, 90, -1250, -40, -1620, 60, -1990, -120, -2260, -300, -2460),                             // Vesper to Tallow.
        Line(364, 0, 640, -40, 900, -210, 1130, -250, 1420, -420, 1760, -640, 1960, -900, 2010, -1130),                 // Vesper to Merrow, over the gorge.
        Line(2080, -1560, 1960, -1860, 1560, -2130, 1040, -2390, 480, -2560, -60, -2760),                               // Merrow to Tallow.
        Line(-364, -217, -660, -300, -1010, -240, -1330, -420, -1640, -390, -1860, -560, -2020, -660),                  // Vesper to Pelleh, through the forest.
        Line(-620, -2880, -640, -3240, -420, -3560, -470, -3900),                                                       // Tallow to the lighthouse.
        Line(1560, -2130, 1900, -2560, 2150, -3040, 2520, -3360)                                                        // Into the red hills.
    };

    private static Vector2[] Line(params float[] v)
    {
        Vector2[] points = new Vector2[v.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector2(v[i * 2], v[i * 2 + 1]);
        return points;
    }

    // ---------------------------------------------------------------- Noise

    private static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }
    }

    public static float Noise(float x, float y)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
        float u = x - i, v = y - j;
        u = u * u * u * (u * (u * 6f - 15f) + 10f);
        v = v * v * v * (v * (v * 6f - 15f) + 10f);
        float a = Hash(i, j) + (Hash(i + 1, j) - Hash(i, j)) * u;
        float b = Hash(i, j + 1) + (Hash(i + 1, j + 1) - Hash(i, j + 1)) * u;
        return a + (b - a) * v;
    }

    private static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, size = 0.5f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Noise(x, y) * size;
            float t = x * 1.62f + y * 1.18f + 3.1f;
            y = y * 1.62f - x * 1.18f + 7.7f;
            x = t;
            size *= 0.5f;
        }

        return sum;
    }

    private static float Ridges(float x, float y, int octaves)
    {
        float sum = 0f, size = 0.5f, last = 1f;
        for (int i = 0; i < octaves; i++)
        {
            float n = 1f - Mathf.Abs(Noise(x, y) * 2f - 1f);
            n *= n;
            sum += n * size * last;
            last = Mathf.Clamp01(n * 1.6f);
            float t = x * 1.62f + y * 1.18f + 3.1f;
            y = y * 1.62f - x * 1.18f + 7.7f;
            x = t;
            size *= 0.5f;
        }

        return sum;
    }

    private static float Step(float from, float to, float v)
    {
        float t = Mathf.Clamp01((v - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    // ---------------------------------------------------------------- Ground before roads and rivers

    /// <summary>What the country would be without people: hills, ranges, coast, and the ground each town asked for.</summary>
    private static float Wild(float x, float z)
    {
        float wx = x + 130f * (Noise(x * 0.0021f, z * 0.0021f) - 0.5f), wz = z + 130f * (Noise(x * 0.0021f + 40f, z * 0.0021f) - 0.5f);
        float h = 9f + 30f * (Fbm(wx * 0.0016f + 5f, wz * 0.0016f, 5) - 0.42f);                                    // The plain rolls a little.

        // Forest hills in the west, rising to a wall.
        float west = Step(-900f, -2500f, wx) * Step(-3300f, -2300f, wz);
        h += west * (40f + 95f * Fbm(wx * 0.0024f, wz * 0.0024f, 5));
        h += Step(-2050f, -3000f, wx) * Step(-3400f, -2300f, wz) * (120f + 560f * Ridges(wx * 0.00105f + 3f, wz * 0.00105f, 7));

        // The northern range and its one great peak.
        float north = Step(900f, 1650f, wz + 0.10f * Mathf.Abs(wx));
        h += north * (90f + 820f * Ridges(wx * 0.00092f + 11f, wz * 0.00092f + 2f, 8));
        float toPeak = Mathf.Sqrt((wx - 1720f) * (wx - 1720f) + (wz - 1230f) * (wz - 1230f));
        float cone = Mathf.Clamp01(1f - toPeak / 1180f);
        h += cone * cone * (700f + 330f * Ridges(wx * 0.0019f, wz * 0.0019f, 6)) * 1.05f;
        h += Step(2350f, 3050f, wx) * Step(-900f, 200f, wz) * (60f + 420f * Ridges(wx * 0.0012f, wz * 0.0012f + 9f, 7));

        // Hills above the lake, where the villas are.
        float above = Step(1660f, 2120f, wx) * Step(-2150f, -1750f, wz) * (1f - Step(-900f, -500f, wz));
        h += above * (12f + 60f * Step(1760f, 2700f, wx) + 26f * Fbm(wx * 0.004f, wz * 0.004f, 4));

        // The red hills: terraces cut by dry gullies.
        float red = Step(1500f, 2100f, wx) * (1f - Step(-2500f, -2150f, wz)) * Step(-4150f, -3800f, wz);
        float mesa = 150f * Fbm(wx * 0.0031f + 2f, wz * 0.0031f, 6) + 60f * Ridges(wx * 0.004f, wz * 0.004f, 5) - 40f;
        float shelf = Mathf.Floor(mesa / 17f) * 17f + 17f * Step(0.35f, 0.95f, mesa / 17f - Mathf.Floor(mesa / 17f));
        h += red * Mathf.Max(-4f, Mathf.Lerp(mesa, shelf, 0.8f));

        // The southern coast, with a cliff in the middle and beaches to the sides.
        float shore = -3870f + 170f * (Fbm(wx * 0.0022f, 3f, 4) - 0.45f) * 2f + 60f * Mathf.Sin(wx * 0.0031f);
        float cliff = Step(-700f, -350f, x) * (1f - Step(500f, 900f, x));
        float inland = z - shore;
        h += cliff * 46f * Step(6f, 60f, inland) * (1f - Step(500f, 1100f, inland));
        float beach = Step(-160f, Mathf.Lerp(330f, 26f, cliff), inland);
        h = Mathf.Lerp(Sea - 26f, h, beach);

        // The lake: one deep bowl.
        float lx = (wx - 1390f) / 400f, lz = (wz + 1260f) / 560f;
        float bowl = 1f - Mathf.Sqrt(lx * lx + lz * lz);
        h = Mathf.Lerp(h, LakeLevel - 4f - 34f * Mathf.Clamp01(bowl * 1.5f), Step(-0.16f, 0.06f, bowl));

        // Vesper is flat, from the palace foot to the last of the new towers.
        float flat = Box(wx, wz, 20f, -230f, 600f, 700f, 420f);
        flat = Mathf.Max(flat, Box(x, z, 20f, -230f, 560f, 660f, 60f));
        h = Mathf.Lerp(h, 0f, flat);
        float hill = Box(x, z, -20f, 700f, 300f, 300f, 260f);
        h = Mathf.Lerp(h, -14f, hill);

        // Tallow sits on a shelf over the river. Merrow and Pelleh follow their slopes, one smoothed, one cut in steps.
        h = Mathf.Lerp(h, -3f, Round(x, z, Towns[1], 260f));
        float villas = Round(x, z, Towns[2], 300f);
        h = Mathf.Lerp(h, 17f + 62f * Step(1720f, 2560f, x) + 7f * (Noise(x * 0.006f, z * 0.006f) - 0.5f), villas);
        float steps = Round(x, z, Towns[3], 230f);
        float slope = 108f + 0.34f * (-1990f - x) + 0.10f * (z + 560f);
        float cut = Mathf.Floor(slope / 5.4f) * 5.4f + 5.4f * Step(0.80f, 1f, slope / 5.4f - Mathf.Floor(slope / 5.4f));
        return Mathf.Lerp(h, Mathf.Lerp(slope, cut, Step(0.55f, 1f, steps)), steps);
    }

    /// <summary>1 inside a box, 0 past its soft edge.</summary>
    private static float Box(float x, float z, float cx, float cz, float hx, float hz, float soft)
    {
        float dx = Mathf.Max(0f, Mathf.Abs(x - cx) - hx), dz = Mathf.Max(0f, Mathf.Abs(z - cz) - hz);
        return 1f - Step(0f, soft, Mathf.Sqrt(dx * dx + dz * dz));
    }

    private static float Round(float x, float z, Town town, float soft)
    {
        float dx = x - town.Center.x, dz = z - town.Center.y;
        return 1f - Step(town.Radius, town.Radius + soft, Mathf.Sqrt(dx * dx + dz * dz));
    }

    // ---------------------------------------------------------------- The finished ground

    /// <summary>Everything on one grid: heights, and four masks (forest, meadow, dry, paved).</summary>
    public sealed class Grid
    {
        public int Count;
        public float Cell;
        public float[] Height;
        public float[] Water;                    // Level of the water here, or -999.
        public float[] Forest, Meadow, Dry, Paved;

        public int Index(float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((x - MinX) / Cell), 0, Count - 1), j = Mathf.Clamp(Mathf.RoundToInt((z - MinZ) / Cell), 0, Count - 1);
            return j * Count + i;
        }

        public float At(float x, float z)
        {
            float u = Mathf.Clamp((x - MinX) / Cell, 0f, Count - 1.001f), v = Mathf.Clamp((z - MinZ) / Cell, 0f, Count - 1.001f);
            int i = (int)u, j = (int)v;
            float a = Mathf.Lerp(Height[j * Count + i], Height[j * Count + i + 1], u - i);
            float b = Mathf.Lerp(Height[(j + 1) * Count + i], Height[(j + 1) * Count + i + 1], u - i);
            return Mathf.Lerp(a, b, v - j);
        }
    }

    private static Grid made;

    /// <summary>Made once. count is the number of samples on a side.</summary>
    public static Grid Make(int count = 2049)
    {
        if (made != null && made.Count == count) return made;

        Grid g = new Grid
        {
            Count = count, Cell = Size / (count - 1f), Height = new float[count * count], Water = new float[count * count],
            Forest = new float[count * count], Meadow = new float[count * count], Dry = new float[count * count], Paved = new float[count * count]
        };
        System.Threading.Tasks.Parallel.For(0, count, j =>
        {
            for (int i = 0; i < count; i++)
            {
                float x = MinX + i * g.Cell, z = MinZ + j * g.Cell;
                g.Height[j * count + i] = Wild(x, z);
                g.Water[j * count + i] = -999f;
            }
        });

        CutRiver(g);
        foreach (Vector2[] road in Roads) LayRoad(g, road);
        System.Threading.Tasks.Parallel.For(0, count, j =>
        {
            for (int i = 0; i < count; i++) Clothe(g, i, j);
        });
        return made = g;
    }

    /// <summary>A smooth curve through way points, one point every couple of metres.</summary>
    public static Vector3[] Curve(Vector3[] p, float every)
    {
        var points = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i < p.Length - 1; i++)
        {
            Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
            int n = Mathf.Max(1, Mathf.CeilToInt((c - b).magnitude / every));
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                Vector3 at = (b * 2f + (c - a) * t + (a * 2f - b * 5f + c * 4f - d) * t2 + (b * 3f - a - c * 3f + d) * t3) * 0.5f;
                at.z = Mathf.Lerp(b.z, c.z, t);          // The third number is a level: it may never swing past its ends.
                points.Add(at);
            }
        }

        points.Add(p[p.Length - 1]);
        return points.ToArray();
    }

    public static void Near(Grid g, float x, float z, float reach, Action<int, float> visit) => Around(g, x, z, reach, visit);

    private static void Around(Grid g, float x, float z, float reach, Action<int, float> visit)
    {
        int i0 = Mathf.Max(0, Mathf.CeilToInt((x - reach - MinX) / g.Cell)), i1 = Mathf.Min(g.Count - 1, Mathf.FloorToInt((x + reach - MinX) / g.Cell));
        int j0 = Mathf.Max(0, Mathf.CeilToInt((z - reach - MinZ) / g.Cell)), j1 = Mathf.Min(g.Count - 1, Mathf.FloorToInt((z + reach - MinZ) / g.Cell));
        for (int j = j0; j <= j1; j++)
        {
            for (int i = i0; i <= i1; i++)
            {
                float dx = MinX + i * g.Cell - x, dz = MinZ + j * g.Cell - z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d <= reach) visit(j * g.Count + i, d);
            }
        }
    }

    public static float RiverHalf(float level) => level > 60f ? 7f : level > 10f ? 10f : level > -6f ? 15f : 21f;

    private static void CutRiver(Grid g)
    {
        Vector3[] line = Curve(River, 3f);
        const float reach = 130f;
        float[] near = new float[g.Height.Length], level = new float[g.Height.Length];
        for (int i = 0; i < near.Length; i++) near[i] = 1e9f;
        foreach (Vector3 p in line)
        {
            Around(g, p.x, p.y, reach, (k, d) =>
            {
                if (d >= near[k]) return;
                near[k] = d;
                level[k] = p.z;
            });
        }

        for (int k = 0; k < near.Length; k++)
        {
            float h = g.Height[k];
            if (near[k] < reach)
            {
                float half = RiverHalf(level[k]), d = near[k];
                float bed = level[k] - 3.2f * (1f - Mathf.Clamp01(d / half)) - 0.5f;
                float bank = level[k] + 0.7f + Mathf.Max(0f, d - half) * (h - level[k] > 45f ? 0.95f : 0.20f);     // Steep in the gorge, soft on the plain.
                if (d < half) h = Mathf.Min(h, bed);
                else if (h < level[k] - 1f && Drowned(g, k)) { }                       // The lake and the sea keep their own beds.
                else h = h > bank ? Mathf.Min(h, bank) : Mathf.Lerp(level[k] + 1.2f, h, Step(half, reach, d));
                if (d < half + 9f) g.Water[k] = level[k];
                g.Height[k] = h;
            }

            if (h < Sea + 3f && k / g.Count * g.Cell + MinZ < -3300f) g.Water[k] = Mathf.Max(g.Water[k], Sea);
            else if (h < LakeLevel + 2f && InLake(g, k)) g.Water[k] = LakeLevel;
        }
    }

    private static bool Drowned(Grid g, int k) => InLake(g, k) || k / g.Count * g.Cell + MinZ < -3600f;

    private static bool InLake(Grid g, int k)
    {
        float x = MinX + k % g.Count * g.Cell, z = MinZ + k / g.Count * g.Cell;
        float dx = (x - 1390f) / 520f, dz = (z + 1260f) / 690f;
        return dx * dx + dz * dz < 1f;
    }

    /// <summary>The height a road wants, eased along its length, and the ground beside it brought to meet it.</summary>
    private static void LayRoad(Grid g, Vector2[] road)
    {
        Vector3[] points = new Vector3[road.Length];
        for (int i = 0; i < road.Length; i++) points[i] = new Vector3(road[i].x, road[i].y, 0f);
        Vector3[] line = Curve(points, 2f);
        float[] want = new float[line.Length];
        for (int i = 0; i < line.Length; i++)
        {
            int at = g.Index(line[i].x, line[i].y);
            want[i] = Mathf.Max(g.At(line[i].x, line[i].y), g.Water[at] > -900f ? g.Water[at] + 6.5f : -999f);
        }

        for (int pass = 0; pass < 60; pass++)                       // Roads do not climb like goats.
        {
            float[] next = (float[])want.Clone();
            for (int i = 1; i < want.Length - 1; i++) next[i] = (want[i - 1] + want[i] * 2f + want[i + 1]) * 0.25f;
            want = next;
        }

        for (int i = 0; i < want.Length; i++)
        {
            float sum = 0f, weight = 0f;
            for (int k = -45; k <= 45; k += 3)
            {
                int j = Mathf.Clamp(i + k, 0, want.Length - 1);
                float w = 46f - Mathf.Abs(k);
                sum += want[j] * w;
                weight += w;
            }

            line[i].z = sum / weight;
        }

        const float reach = 42f;
        var near = new System.Collections.Generic.Dictionary<int, Vector2>();
        foreach (Vector3 p in line)
        {
            Around(g, p.x, p.y, reach, (k, d) =>
            {
                if (!near.TryGetValue(k, out Vector2 old) || d < old.x) near[k] = new Vector2(d, p.z);
            });
        }

        foreach (var pair in near)
        {
            int k = pair.Key;
            float d = pair.Value.x;
            g.Paved[k] = Mathf.Max(g.Paved[k], 1f - Step(3.6f, 6.4f, d));
            if (g.Water[k] > -900f && pair.Value.y - g.Height[k] > 4f) continue;          // A bridge crosses here.
            g.Height[k] = Mathf.Lerp(pair.Value.y, g.Height[k], Step(6f, reach, d));
        }
    }

    /// <summary>The middle line of a road with the height it runs at, for bridges, signs and travellers.</summary>
    public static Vector3[] RoadLine(Grid g, int road, float every)
    {
        Vector3[] points = new Vector3[Roads[road].Length];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector3(Roads[road][i].x, Roads[road][i].y, 0f);
        return Curve(points, every);
    }

    private static void Clothe(Grid g, int i, int j)
    {
        int n = g.Count, k = j * n + i;
        float x = MinX + i * g.Cell, z = MinZ + j * g.Cell, h = g.Height[k];
        float dx = g.Height[j * n + Mathf.Min(n - 1, i + 1)] - g.Height[j * n + Mathf.Max(0, i - 1)];
        float dz = g.Height[Mathf.Min(n - 1, j + 1) * n + i] - g.Height[Mathf.Max(0, j - 1) * n + i];
        float steep = Mathf.Sqrt(dx * dx + dz * dz) / (2f * g.Cell);
        float dry = Step(1450f, 2050f, x) * (1f - Step(-2550f, -2150f, z));
        float patches = Fbm(x * 0.0042f + 9f, z * 0.0042f, 4);
        float big = Step(-760f, -1350f, x) * Step(-3150f, -2500f, z);                                        // The great forest.
        float woods = Mathf.Max(big * Step(0.24f, 0.50f, patches), Step(0.48f, 0.66f, patches) * 0.8f);
        woods = Mathf.Max(woods, Step(700f, 1150f, z) * Step(0.36f, 0.5f, patches));                          // Conifers on the northern slopes.
        float grows = (1f - Step(0.55f, 0.95f, steep)) * (1f - Step(380f, 520f, h)) * (1f - Step(-3500f, -3800f, z)) * (1f - dry);
        if (g.Water[k] > -900f && h < g.Water[k] + 0.8f) grows = 0f;
        float town = 0f;
        foreach (Town t in Towns) town = Mathf.Max(town, Round(x, z, t, t.Id == "pelleh" ? 40f : 90f));
        town = Mathf.Max(town, Mathf.Max(Box(x, z, 20f, -230f, 620f, 700f, 60f), Box(x, z, -20f, 700f, 300f, 300f, 40f)));
        g.Forest[k] = woods * grows * (1f - town) * (1f - Step(0f, 0.3f, g.Paved[k]));
        g.Meadow[k] = Step(0.34f, 0.62f, Fbm(x * 0.0075f + 31f, z * 0.0075f + 4f, 4)) * grows * (1f - g.Forest[k] * 0.8f) * (1f - town) * (1f - g.Paved[k]);
        g.Dry[k] = dry;
    }
}
