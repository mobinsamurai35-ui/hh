using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Appends simple solids to one mesh. UVs are in metres divided by the tile size,
/// so window and brick textures keep the same scale on every building.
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
            uvs.Add(Vector2.zero);
        }

        triangles.AddRange(new[] { start, start + 1, start + 2 });
    }

    public void Box(Vector3 center, Vector3 size, float yaw = 0f, Vector2 tile = default, Vector2 shift = default)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Vector3 h = size * 0.5f;
        Vector3 P(float x, float y, float z) => center + turn * new Vector3(x * h.x, y * h.y, z * h.z);
        Vector2 S(float across, float up) => tile.x > 0f ? new Vector2(across / tile.x, up / tile.y) : Vector2.one;

        Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), S(size.x, size.y), shift);
        Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), S(size.x, size.y), shift);
        Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), S(size.z, size.y), shift);
        Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), S(size.z, size.y), shift);

        // The roof takes one plain texel, so windows never tile across it. Undersides are never seen.
        Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), Vector2.zero, Vector2.zero);
    }

    /// <summary>A flat rectangle facing up.</summary>
    public void Plate(float minX, float minZ, float maxX, float maxZ, float y)
    {
        Quad(new Vector3(minX, y, minZ), new Vector3(minX, y, maxZ), new Vector3(maxX, y, maxZ),
            new Vector3(maxX, y, minZ), new Vector2(maxX - minX, maxZ - minZ) * 0.25f, Vector2.zero);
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

            Quad(foot + from * bottomRadius, top + from * topRadius, top + to * topRadius, foot + to * bottomRadius,
                Vector2.one, Vector2.zero);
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
                Vector2.one, Vector2.zero);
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
        Quad(P(-w, 0f, l), P(peak, height, l), P(peak, height, -l), P(-w, 0f, -l), Vector2.one, Vector2.zero);
        Quad(P(w, 0f, -l), P(peak, height, -l), P(peak, height, l), P(w, 0f, l), Vector2.one, Vector2.zero);
        Triangle(P(-w, 0f, -l), P(peak, height, -l), P(w, 0f, -l));
        Triangle(P(w, 0f, l), P(peak, height, l), P(-w, 0f, l));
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
    public const int Windows = 8;                                 // Windows across and up one tile.
    public static readonly Vector2 Tile = new Vector2(24f, 28.8f);   // 3 m bays, 3.6 m floors.

    public static Material Create(List<Object> owned, string name, Color wall, Color pane, float paneWidth,
        float paneHeight, float litChance, float metallic, float smoothness, System.Random random)
    {
        const int cell = 32;
        const int size = Windows * cell;
        Color32[] albedo = new Color32[size * size];
        Color32[] glow = new Color32[size * size];
        Color warm = new Color(1f, 0.72f, 0.4f);
        Color cool = new Color(0.55f, 0.78f, 1f);

        for (int wy = 0; wy < Windows; wy++)
        {
            for (int wx = 0; wx < Windows; wx++)
            {
                bool lit = random.NextDouble() < litChance;
                Color light = (random.NextDouble() < 0.72 ? warm : cool) * (0.45f + 0.55f * (float)random.NextDouble());
                float tint = 0.8f + 0.4f * (float)random.NextDouble();
                for (int y = 0; y < cell; y++)
                {
                    for (int x = 0; x < cell; x++)
                    {
                        int index = (wy * cell + y) * size + wx * cell + x;
                        float u = Mathf.Abs((x + 0.5f) / cell - 0.5f) * 2f;
                        float v = Mathf.Abs((y + 0.5f) / cell - 0.5f) * 2f;
                        bool inside = u < paneWidth && v < paneHeight;
                        bool frame = !inside && u < paneWidth + 0.1f && v < paneHeight + 0.1f;
                        bool mullion = inside && Mathf.Abs((x + 0.5f) / cell - 0.5f) < 0.03f;
                        float grain = 0.93f + 0.14f * (float)random.NextDouble();
                        Color color = frame || mullion ? wall * 0.55f : inside ? pane * tint : wall * grain;
                        color.a = 1f;
                        albedo[index] = color;
                        float falloff = 0.65f + 0.35f * y / cell;   // Ceiling lights are brighter at the top.
                        Color shine = inside && !mullion && lit ? light * falloff : Color.black;
                        shine.a = 1f;
                        glow[index] = shine;
                    }
                }
            }
        }

        // The corner texel is what roofs sample, so keep it plain and unlit.
        Material material = Prims.NewLit(name, Color.white, metallic, smoothness);
        material.SetTexture("_BaseMap", Texture(owned, name + " Base", size, albedo));
        material.EnableKeyword("_EMISSION");
        material.SetTexture("_EmissionMap", Texture(owned, name + " Glow", size, glow));
        material.SetColor("_EmissionColor", Color.white * 1.6f);
        owned.Add(material);
        return material;
    }

    private static Texture2D Texture(List<Object> owned, string name, int size, Color32[] pixels)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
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
