using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Appends simple solids to one mesh. UVs are in metres, or in tiles where a tile size is given,
/// so photos, windows and bricks keep the same scale on every building.
/// </summary>
public sealed class MeshSink
{
    private static readonly Vector3[] Ico = BuildIcosahedron();

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();

    public int VertexCount => vertices.Count;
    public int TriangleCount => triangles.Count / 3;

    public Mesh ToMesh(string meshName)
    {
        Mesh mesh = new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents();   // Normal maps need them.
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Corners in clockwise order as seen from the front.</summary>
    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 size, Vector2 shift)
    {
        int start = vertices.Count;
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        uvs.Add(shift);
        uvs.Add(shift + new Vector2(0f, size.y));
        uvs.Add(shift + size);
        uvs.Add(shift + new Vector2(size.x, 0f));
        for (int i = 0; i < 4; i++) normals.Add(normal);
        triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
    }

    private void Triangle(Vector3 a, Vector3 b, Vector3 c)
    {
        int start = vertices.Count;
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        for (int i = 0; i < 3; i++)
        {
            normals.Add(normal);
            uvs.Add(Flatten(vertices[start + i], normal));
        }

        triangles.AddRange(new[] { start, start + 1, start + 2 });
    }

    /// <summary>Metres across the side a face mostly looks at, for shapes with no unwrap of their own.</summary>
    private static Vector2 Flatten(Vector3 point, Vector3 normal)
    {
        float x = Mathf.Abs(normal.x);
        float y = Mathf.Abs(normal.y);
        float z = Mathf.Abs(normal.z);
        return y >= x && y >= z ? new Vector2(point.x, point.z)
            : x >= z ? new Vector2(point.z, point.y) : new Vector2(point.x, point.y);
    }

    public void Box(Vector3 center, Vector3 size, float yaw = 0f, Vector2 tile = default, Vector2 shift = default)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Vector3 h = size * 0.5f;
        Vector3 P(float x, float y, float z) => center + turn * new Vector3(x * h.x, y * h.y, z * h.z);
        Vector2 S(float across, float up) => tile.x > 0f ? new Vector2(across / tile.x, up / tile.y) : new Vector2(across, up);

        Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), S(size.x, size.y), shift);
        Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), S(size.x, size.y), shift);
        Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), S(size.z, size.y), shift);
        Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), S(size.z, size.y), shift);

        // A facade roof takes one plain texel, so windows never tile across it. Undersides are never seen.
        Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1),
            tile.x > 0f ? Vector2.zero : new Vector2(size.x, size.z), Vector2.zero);
    }

    /// <summary>A flat rectangle facing up.</summary>
    public void Plate(float minX, float minZ, float maxX, float maxZ, float y)
    {
        Quad(new Vector3(minX, y, minZ), new Vector3(minX, y, maxZ), new Vector3(maxX, y, maxZ),
            new Vector3(maxX, y, minZ), new Vector2(maxX - minX, maxZ - minZ), new Vector2(minX, minZ));
    }

    /// <summary>Upright cylinder or cone standing on 'foot'.</summary>
    public void Cylinder(Vector3 foot, float bottomRadius, float topRadius, float height, int sides = 12)
    {
        Vector3 top = foot + Vector3.up * height;
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float b = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 from = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 to = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
            if (topRadius <= 0.01f)
            {
                Triangle(foot + from * bottomRadius, top, foot + to * bottomRadius);
                continue;
            }

            float around = bottomRadius * Mathf.PI * 2f / sides;
            Quad(foot + from * bottomRadius, top + from * topRadius, top + to * topRadius, foot + to * bottomRadius,
                new Vector2(around, height), new Vector2(around * i, 0f));
            Triangle(top, top + to * topRadius, top + from * topRadius);
        }
    }

    /// <summary>A tapering stick between any two points, for bare branches.</summary>
    public void Stick(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides = 4)
    {
        Quaternion turn = Quaternion.FromToRotation(Vector3.up, to - from);
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float b = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 left = turn * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 right = turn * new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
            Quad(from + left * fromRadius, to + left * toRadius, to + right * toRadius, from + right * fromRadius,
                new Vector2(fromRadius * Mathf.PI * 2f / sides, (to - from).magnitude), Vector2.zero);
        }
    }

    /// <summary>Pitched roof. The ridge runs along local Z.</summary>
    public void Roof(Vector3 baseCenter, float width, float height, float length, float yaw = 0f, float ridge = 0f)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Vector3 P(float x, float y, float z) => baseCenter + turn * new Vector3(x, y, z);
        float w = width * 0.5f;
        float l = length * 0.5f;
        float peak = ridge * w;   // -1 to 1 leans the ridge, for sawtooth factory roofs.
        Quad(P(-w, 0f, l), P(peak, height, l), P(peak, height, -l), P(-w, 0f, -l),
            new Vector2(length, new Vector2(peak + w, height).magnitude), Vector2.zero);
        Quad(P(w, 0f, -l), P(peak, height, -l), P(peak, height, l), P(w, 0f, l),
            new Vector2(length, new Vector2(w - peak, height).magnitude), Vector2.zero);
        Triangle(P(-w, 0f, -l), P(peak, height, -l), P(w, 0f, -l));
        Triangle(P(w, 0f, l), P(peak, height, l), P(-w, 0f, l));
    }

    /// <summary>A flat rectangle facing down, for roofs that are seen from below.</summary>
    public void Ceiling(float minX, float minZ, float maxX, float maxZ, float y)
    {
        Quad(new Vector3(minX, y, minZ), new Vector3(maxX, y, minZ), new Vector3(maxX, y, maxZ),
            new Vector3(minX, y, maxZ), new Vector2(maxX - minX, maxZ - minZ), new Vector2(minX, minZ));
    }

    /// <summary>The underside of a cylinder.</summary>
    public void Disc(Vector3 center, float radius, int sides)
    {
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float b = (i + 1) * Mathf.PI * 2f / sides;
            Triangle(center, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, center + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * radius);
        }
    }

    /// <summary>The wall above a pointed doorway, open below. Local Z is the way through. Piers are the caller's.</summary>
    public void Arch(Vector3 foot, float yaw, float width, float spring, float rise, float top, float depth, int strips = 16)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        float half = width * 0.5f;
        float back = depth * 0.5f;
        Vector3 P(float x, float y, float z) => foot + turn * new Vector3(x, y, z);
        float Edge(float x)
        {
            float u = Mathf.Abs(x) / half;                    // Steep at the shoulder, nearly straight to the point.
            return spring + rise * (1f - 0.42f * u - 0.58f * u * u * u * u);
        }

        for (int i = 0; i < strips; i++)
        {
            float a = Mathf.Lerp(-half, half, i / (float)strips);
            float b = Mathf.Lerp(-half, half, (i + 1) / (float)strips);
            float ya = Edge(a);
            float yb = Edge(b);
            Vector2 size = new Vector2(b - a, top - ya);
            Quad(P(a, ya, -back), P(a, top, -back), P(b, top, -back), P(b, yb, -back), size, new Vector2(a, ya));
            Quad(P(b, yb, back), P(b, top, back), P(a, top, back), P(a, ya, back), size, new Vector2(-b, yb));
            Quad(P(a, ya, -back), P(b, yb, -back), P(b, yb, back), P(a, ya, back), new Vector2(depth, b - a), new Vector2(0f, a));
        }
    }

    /// <summary>Faceted blob for tree crowns and bushes.</summary>
    public void Blob(Vector3 center, Vector3 radius, float yaw)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        for (int i = 0; i < Ico.Length; i += 3)
        {
            Triangle(center + Vector3.Scale(turn * Ico[i], radius), center + Vector3.Scale(turn * Ico[i + 1], radius),
                center + Vector3.Scale(turn * Ico[i + 2], radius));
        }
    }

    private static Vector3[] fine;

    /// <summary>A soft clump of leaves: 320 faces with a lumpy surface, shaded smooth.</summary>
    public void Clump(Vector3 center, Vector3 radius, float seed)
    {
        fine ??= Split(Split(Ico));
        Vector3 At(Vector3 p)
        {
            float lump = 1f + 0.13f * Mathf.Sin(p.x * 5.1f + seed) * Mathf.Cos(p.z * 4.3f - seed) + 0.09f * Mathf.Sin(p.y * 9.7f + p.x * 6.1f + seed * 2f);
            return Vector3.Scale(p * lump, radius);
        }

        for (int i = 0; i < fine.Length; i += 3)
        {
            Vector3 a = At(fine[i]);
            Vector3 b = At(fine[i + 1]);
            Vector3 c = At(fine[i + 2]);
            int start = vertices.Count;
            Triangle(center + a, center + b, center + c);
            // The way out from the middle, not the face, so the clump reads as one round mass.
            normals[start] = fine[i];
            normals[start + 1] = fine[i + 1];
            normals[start + 2] = fine[i + 2];
        }
    }

    private static Vector3[] Split(Vector3[] faces)
    {
        List<Vector3> result = new List<Vector3>(faces.Length * 4);
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = faces[i], b = faces[i + 1], c = faces[i + 2];
            Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
            result.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
        }

        return result.ToArray();
    }

    /// <summary>Twenty faces as loose triangles, wound clockwise from outside.</summary>
    private static Vector3[] BuildIcosahedron()
    {
        float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] p =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        int[] faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        Vector3[] result = new Vector3[faces.Length];
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = p[faces[i]].normalized;
            Vector3 b = p[faces[i + 1]].normalized;
            Vector3 c = p[faces[i + 2]].normalized;
            bool outward = Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) > 0f;
            result[i] = a;
            result[i + 1] = outward ? b : c;
            result[i + 2] = outward ? c : b;
        }

        return result;
    }
}

/// <summary>Facade textures painted in code: walls, window frames and which rooms have the light on.</summary>
public static class CityFacades
{
    /// <summary>One picture of shop fronts covers this many metres of street.</summary>
    public const float ShopWidth = 6f;
    public const int Windows = 8;                                 // Windows across and up one tile.
    public static readonly Vector2 Tile = new Vector2(24f, 28.8f);   // 3 m bays, 3.6 m floors.

    private const int Cell = 128;
    private const int Size = Windows * Cell;

    /// <summary>What is behind one lit window: a back wall in perspective, a lamp, some furniture, perhaps somebody.</summary>
    private readonly struct Room
    {
        private readonly float lampX, lampY, sheer, wall, seed, person, slats;

        public Room(System.Random random)
        {
            lampX = (float)random.NextDouble() * 1.3f - 0.65f;
            lampY = 0.55f + 0.35f * (float)random.NextDouble();
            sheer = random.NextDouble() < 0.28 ? 1f : 0f;
            wall = 0.40f + 0.30f * (float)random.NextDouble();
            seed = (float)random.NextDouble() * 50f;
            person = random.NextDouble() < 0.09 ? (float)random.NextDouble() * 1.1f - 0.55f : 9f;
            slats = random.NextDouble() < 0.30 ? 1f : 0f;
        }

        /// <param name="across">-1 to 1 over the glass.</param>
        /// <param name="high">0 at the sill, 1 at the top.</param>
        public Color See(Color light, float across, float high, float blind, float drape)
        {
            float near = Mathf.Exp(-((across - lampX) * (across - lampX) * 2.2f + (high - lampY) * (high - lampY) * 5f));
            float side = Mathf.Abs(across);
            float shade;
            if (high > 0.86f - 0.16f * (1f - side)) shade = 0.62f;                 // Ceiling.
            else if (side > 0.62f + 0.38f * Mathf.Abs(high * 2f - 1f) * 0.6f) shade = 0.36f;   // Side walls.
            else if (high < 0.16f) shade = 0.15f;                                   // Floor.
            else shade = wall;
            float cupboard = Mathf.PerlinNoise(Mathf.Floor(across * 3.2f + seed) * 3.7f, seed);
            if (high > 0.05f && high < 0.12f + 0.55f * cupboard * cupboard) shade *= 0.30f;
            if (Mathf.Abs(across - person) < 0.14f && high < 0.52f || new Vector2((across - person) * 1.1f, high - 0.60f).magnitude < 0.085f) shade = 0.05f;
            shade *= 0.30f + 1.05f * near;
            shade += 1.4f * Mathf.Exp(-((across - lampX) * (across - lampX) * 60f + (high - lampY) * (high - lampY) * 130f));

            float folds = 0.72f + 0.28f * Mathf.Sin(across * 34f + seed + 1.2f * Mathf.Sin(high * 6f));
            if (sheer > 0f) shade = Mathf.Lerp(shade, 0.50f * folds * (0.55f + 0.7f * near), 0.80f);
            if (high > 1f - blind) shade = slats > 0f ? shade * (Mathf.Repeat(high * 22f, 1f) < 0.62f ? 0.16f : 0.85f) : 0.17f + 0.10f * near;
            else if (side > 1f - drape) shade = 0.20f * folds;
            Color seen = light * Mathf.Min(1f, shade);
            seen.g *= 1f - 0.10f * (1f - Mathf.Min(1f, shade));                     // Dark corners go warmer, not grey.
            seen.b *= 1f - 0.22f * (1f - Mathf.Min(1f, shade));
            return seen;
        }
    }

    /// <param name="photo">The wall photo from the art library, or null for flat metal and glass.</param>
    /// <param name="metres">How much wall that photo covers.</param>
    public static Material Create(List<Object> owned, CitySurfaces surfaces, string name, Color wall, Color pane,
        float paneWidth, float paneHeight, float litChance, float metallic, float smoothness, int seed,
        string photo = null, float metres = 2.4f)
    {
        System.Random random = new System.Random(seed);   // Its own dice: repainting a wall must never move a building.
        Color32[] albedo = new Color32[Size * Size];   // Alpha is how much each part shines.
        Color32[] glow = new Color32[Size * Size];     // Alpha marks the walls, where the photo shows.
        float[] depth = new float[Size * Size];
        Color warm = new Color(1f, 0.72f, 0.4f);
        Color cool = new Color(0.55f, 0.78f, 1f);
        Color bare = surfaces.Has(photo) ? surfaces.Tone(photo, wall, 2f) : wall;
        bool curtainWall = paneWidth > 0.8f;           // All glass: no stone sills or courses.

        for (int wy = 0; wy < Windows; wy++)
        {
            for (int wx = 0; wx < Windows; wx++)
            {
                bool lit = random.NextDouble() < litChance;
                // Most rooms are dim. A few are bright, and few of those are cold.
                Color light = (random.NextDouble() < 0.80 ? Color.Lerp(warm, new Color(1f, 0.58f, 0.28f), (float)random.NextDouble()) : Color.Lerp(cool, Color.white, 0.55f * (float)random.NextDouble()))
                    * (0.30f + 0.70f * Mathf.Pow((float)random.NextDouble(), 1.5f));
                Room room = new Room(random);
                float tint = 0.8f + 0.4f * (float)random.NextDouble();
                float blind = random.NextDouble() < 0.45 ? 0.15f + 0.6f * (float)random.NextDouble() : 0f;
                float drape = !curtainWall && random.NextDouble() < 0.5 ? 0.12f + 0.2f * (float)random.NextDouble() : 0f;
                for (int y = 0; y < Cell; y++)
                {
                    for (int x = 0; x < Cell; x++)
                    {
                        int index = (wy * Cell + y) * Size + wx * Cell + x;
                        float across = (x + 0.5f) / Cell * 2f - 1f;
                        float up = (y + 0.5f) / Cell * 2f - 1f;
                        float u = Mathf.Abs(across);
                        float v = Mathf.Abs(up);
                        bool inside = u < paneWidth && v < paneHeight;
                        bool frame = !inside && u < paneWidth + 0.07f && v < paneHeight + 0.06f;
                        bool bar = inside && (u < 0.03f || !curtainWall && Mathf.Abs(up - paneHeight * 0.3f) < 0.025f);
                        bool sill = !curtainWall && !inside && u < paneWidth + 0.14f && up < 0f &&
                                    v >= paneHeight + 0.06f && v < paneHeight + 0.15f;
                        bool course = !curtainWall && up < -0.95f;
                        bool glass = inside && !bar;

                        Color color;
                        float shine;
                        if (glass)
                        {
                            float high = Mathf.InverseLerp(-paneHeight, paneHeight, up);
                            bool cloth = high > 1f - blind || u > paneWidth * (1f - drape);
                            color = pane * (tint * (0.75f + 0.6f * high));   // The sky sits in the upper glass.
                            float fold = 0.78f + 0.22f * Mathf.Sin(across * 46f + tint * 20f + 1.5f * Mathf.Sin(high * 5f));
                            if (cloth) color = Color.Lerp(color, new Color(0.40f, 0.36f, 0.31f) * fold, 0.55f);
                            color *= 0.90f + 0.20f * Mathf.PerlinNoise(across * 3f + wx * 7.3f, up * 5f + wy * 3.1f);   // Old glass is never clean.
                            shine = cloth ? 0.62f : 0.80f + 0.18f * Mathf.PerlinNoise(across * 6f + wy * 5.7f, up * 6f);
                            depth[index] = 0f;
                        }
                        else if (frame || bar)
                        {
                            color = wall * 0.5f;
                            shine = 0.5f;
                            depth[index] = bar ? 0.25f : 0.45f;
                        }
                        else
                        {
                            float grain = 0.95f + 0.1f * (float)random.NextDouble();
                            // Rain leaves a darker streak under every sill.
                            float run = Mathf.PerlinNoise((wx + across * 0.5f) * 9f, wy * 0.7f + up * 0.35f);
                            float stain = !curtainWall && up < -paneHeight && u < paneWidth + 0.1f ? Mathf.Lerp(0.55f, 0.95f, run) : 1f;
                            float patch = 0.80f + 0.36f * Mathf.PerlinNoise(wx * 0.9f + across * 0.45f + 13f, wy * 0.9f + up * 0.45f);
                            color = (sill || course ? Color.Lerp(bare, Color.white, 0.14f) : bare) * (grain * stain * patch);
                            shine = curtainWall ? 0.75f : 0.3f;
                            depth[index] = sill || course ? 1.35f : 1f;
                        }

                        color.a = shine;
                        albedo[index] = color;
                        Color lamp = glass && lit
                            ? room.See(light, across / paneWidth, Mathf.InverseLerp(-paneHeight, paneHeight, up), blind, drape)
                            : Color.black;
                        lamp.a = glass || frame || bar ? 0f : 1f;
                        glow[index] = lamp;
                    }
                }
            }
        }

        // The corner texel is what roofs sample, so keep it plain and unlit.
        Material material = Prims.NewLit(name, Color.white, metallic, smoothness);
        Texture2D glowMap = Texture(owned, name + " Glow", glow, false);
        material.SetTexture("_BaseMap", Texture(owned, name + " Base", albedo, false));
        material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        material.SetFloat("_SmoothnessTextureChannel", 1f);
        material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_BumpMap", Texture(owned, name + " Depth", Bumps(depth), true));
        material.EnableKeyword("_EMISSION");
        material.SetTexture("_EmissionMap", glowMap);
        material.SetColor("_EmissionColor", Color.white * 3.2f);
        surfaces.AddWallGrain(material, photo, metres, Tile, glowMap);
        owned.Add(material);
        return material;
    }

    /// <summary>
    /// Lit shop fronts: a warm room behind glass with shelves, goods, hanging lamps and a counter, instead of a blank
    /// glowing panel. One picture covers six metres of street and shows two different shops.
    /// </summary>
    public static Material CreateShop(List<Object> owned, string name, Color light, float glowPower)
    {
        const int wide = 512;
        const int tall = 256;
        System.Random random = new System.Random(77);
        Color[] room = new Color[wide * tall];
        for (int i = 0; i < room.Length; i++)
        {
            float up = (float)(i / wide) / tall;
            room[i] = light * (0.16f + 0.42f * up * up);   // Bright at the ceiling, dim at the floor.
        }

        void Fill(int x, int y, int w, int h, Color color)
        {
            for (int row = Mathf.Max(0, y); row < Mathf.Min(tall, y + h); row++)
            {
                for (int column = Mathf.Max(0, x); column < Mathf.Min(wide, x + w); column++) room[row * wide + column] = color;
            }
        }

        for (int shop = 0; shop < 2; shop++)
        {
            int left = shop * wide / 2;
            for (int shelf = 0; shelf < 4; shelf++)
            {
                int y = 74 + shelf * 34;
                for (int x = left + 14; x < left + 236;)
                {
                    int w = 5 + random.Next(shop == 0 ? 9 : 20);
                    int h = 9 + random.Next(17);
                    Color goods = Color.HSVToRGB((float)random.NextDouble(), 0.25f + 0.4f * (float)random.NextDouble(),
                        0.12f + 0.4f * (float)random.NextDouble());
                    if (random.NextDouble() < 0.86) Fill(x, y, w, h, Color.Lerp(goods, light * 0.4f, 0.35f));
                    x += w + 1 + random.Next(4);
                }

                Fill(left + 10, y - 4, 232, 4, light * 0.07f);
            }

            Fill(left + 30 + shop * 60, 0, 120, 52, new Color(0.07f, 0.045f, 0.03f));     // Counter, against the light.
            Fill(left + 26 + shop * 60, 50, 128, 5, light * 0.6f);
            int person = left + 74 + shop * 96;
            Fill(person, 52, 20, 46, new Color(0.03f, 0.025f, 0.025f));                    // Somebody behind it.
            Fill(person + 5, 98, 10, 13, new Color(0.03f, 0.025f, 0.025f));
            for (int lamp = 0; lamp < 3; lamp++)
            {
                int cx = left + 44 + lamp * 84;
                Fill(cx - 1, 222, 2, 34, Color.black);
                for (int y = 160; y < 232; y++)
                {
                    for (int x = cx - 50; x < cx + 50; x++)
                    {
                        if (x < 0 || x >= wide) continue;
                        float far = new Vector2(x - cx, (y - 214) * 1.1f).magnitude;
                        room[y * wide + x] += light * (0.5f * Mathf.Exp(-far * far / 420f));
                    }
                }

                Fill(cx - 8, 209, 16, 10, light * 1.1f);
            }
        }

        // The window frame, and a low solid panel under the glass.
        Color metal = new Color(0.025f, 0.025f, 0.03f);
        for (int x = 0; x <= wide; x += 128) Fill(x - 3, 0, 6, tall, metal);
        Fill(0, 0, wide, 14, metal);
        Fill(0, tall - 6, wide, 6, metal);
        Fill(0, 200, wide, 4, metal);

        Color32[] pixels = new Color32[room.Length];
        for (int i = 0; i < room.Length; i++)
        {
            Color c = room[i];
            c.a = 1f;
            pixels[i] = c;
        }

        Texture2D picture = new Texture2D(wide, tall, TextureFormat.RGBA32, true, false)
        {
            name = name + " Room", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8
        };
        picture.SetPixels32(pixels);
        picture.Apply(true, true);
        owned.Add(picture);
        Material material = Prims.NewLit(name, new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.95f);
        material.EnableKeyword("_EMISSION");
        material.SetTexture("_BaseMap", picture);
        material.SetTexture("_EmissionMap", picture);
        material.SetColor("_EmissionColor", Color.white * glowPower);
        owned.Add(material);
        return material;
    }

    /// <summary>Slopes of the depth picture as a normal map, so windows sit back in the wall.</summary>
    private static Color32[] Bumps(float[] depth)
    {
        Color32[] bumps = new Color32[depth.Length];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float At(int dx, int dy) => depth[(y + dy + Size) % Size * Size + (x + dx + Size) % Size];
                Vector3 normal = new Vector3((At(-1, 0) - At(1, 0)) * 0.9f, (At(0, -1) - At(0, 1)) * 0.9f, 1f).normalized;
                bumps[y * Size + x] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
            }
        }

        return bumps;
    }

    private static Texture2D Texture(List<Object> owned, string name, Color32[] pixels, bool data)
    {
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, data)
        {
            name = name,
            wrapMode = TextureWrapMode.Repeat,
            anisoLevel = 8
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        owned.Add(texture);
        return texture;
    }
}
