using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The King's tower: seen from every street, larger than the city, never reachable from here. By night thin threads of
/// darkness rise from the roofs and lean towards it. That is what the Court takes, and the player can watch it happen.
/// It ignores fog, because fog at this distance would hide it; its own colours fade into the haze instead.
/// </summary>
public sealed class KingSpire : MonoBehaviour
{
    private const float Height = 430f;
    private const int Threads = 18;
    private const int Knots = 22;

    private static readonly Vector3 Foot = new Vector3(-60f, -20f, 640f);

    private readonly List<Object> owned = new List<Object>();
    private readonly LineRenderer[] threads = new LineRenderer[Threads];
    private readonly Vector3[] roofs = new Vector3[Threads];
    private readonly Vector3[] line = new Vector3[Knots];
    private Material stone, seam, thread;
    private float nextLook;

    private void Start()
    {
        Shader shader = Shader.Find("Sprites/Default");   // Unlit, blended, no fog.
        stone = New(shader, "Spire Stone");
        seam = New(shader, "Spire Seam");
        seam.renderQueue += 2;   // Over the stone.
        thread = New(shader, "Spire Thread");

        Build("Stone", stone, Body());
        Build("Seam", seam, Seams());

        System.Random random = new System.Random(9);
        for (int i = 0; i < Threads; i++)
        {
            float x = (float)(random.NextDouble() * 2.0 - 1.0) * CityMap.Extent * 0.9f;
            float z = (float)(random.NextDouble() * 2.0 - 1.0) * CityMap.Extent * 0.8f;
            roofs[i] = new Vector3(x, 26f + 22f * (float)random.NextDouble(), z);
            LineRenderer view = new GameObject("Thread").AddComponent<LineRenderer>();
            view.transform.SetParent(transform, false);
            view.sharedMaterial = thread;
            view.positionCount = Knots;
            view.textureMode = LineTextureMode.Stretch;
            view.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.15f, 0.7f), new Keyframe(1f, 3f));
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            threads[i] = view;
        }
    }

    private void OnDestroy()
    {
        foreach (Object item in owned) Destroy(item);
    }

    private Material New(Shader shader, string materialName)
    {
        Material material = new Material(shader) { name = materialName, renderQueue = (int)RenderQueue.Transparent - 40 };
        owned.Add(material);
        return material;
    }

    private void Build(string partName, Material material, Mesh mesh)
    {
        owned.Add(mesh);
        GameObject part = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(transform, false);
        part.transform.position = Foot;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer view = part.GetComponent<MeshRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off;
        view.receiveShadows = false;
    }

    // One needle too tall to be sane, and lesser ones crowding it like organ pipes: x, z, height, width, lean, twist.
    private static readonly float[,] Needles =
    {
        { 0f, 0f, 1f, 30f, 10f, 0.9f }, { -34f, -8f, 0.66f, 19f, 12f, -1.2f }, { 31f, -12f, 0.74f, 18f, -11f, 1.4f },
        { -62f, 6f, 0.4f, 17f, 17f, 0.8f }, { 60f, 4f, 0.47f, 16f, -16f, -0.9f }, { 14f, -30f, 0.52f, 15f, -4f, 1.7f },
        { -17f, -34f, 0.33f, 14f, 6f, -1.5f }, { 88f, 10f, 0.24f, 15f, -14f, 1.1f }, { -90f, 12f, 0.21f, 15f, 15f, 1f }
    };

    private static Vector3 Skin(int needle, float t, float angle)
    {
        float width = Needles[needle, 3];
        float twist = Needles[needle, 5];
        float girth = width * (0.75f * Mathf.Exp(-t * 6f) + Mathf.Pow(1f - t, 0.8f) * (0.82f + 0.12f * Mathf.Cos(t * 38f + needle)));
        float ribs = 1f + 0.2f * Mathf.Cos(angle * 6f + t * 7f * twist) + 0.07f * Mathf.Cos(angle * 17f - t * 9f);
        float lean = Needles[needle, 4] * t * t;
        return new Vector3(Needles[needle, 0] + lean + Mathf.Cos(angle) * girth * ribs, t * Height * Needles[needle, 2],
            Needles[needle, 1] + Mathf.Sin(angle) * girth * ribs);
    }

    private static Mesh Body()
    {
        const int rings = 70;
        const int sides = 60;
        List<Vector3> vertices = new List<Vector3>();
        List<Color> colors = new List<Color>();
        List<int> triangles = new List<int>();
        // Far ones first: the material does not write depth, so the order they are drawn in is the order they stand in.
        int[] order = { 8, 7, 3, 4, 0, 1, 2, 5, 6 };
        foreach (int needle in order)
        {
            int start = vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float up = t * Needles[needle, 2];
                for (int s = 0; s < sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    vertices.Add(Skin(needle, t, angle));
                    float side = 0.74f + 0.2f * Mathf.Cos(angle - 2.4f) + 0.16f * Mathf.Cos(angle * 6f + t * 7f * Needles[needle, 5]);   // Painted light.
                    colors.Add(new Color(side, side, side, Mathf.SmoothStep(0f, 1f, up * 2.8f)));   // The roots stand in haze.
                    if (r == rings || Mathf.Sin(angle + Mathf.PI / sides) > 0.25f) continue;          // The far side is never seen.

                    int next = (s + 1) % sides;
                    int low = start + r * sides;
                    int high = low + sides;
                    triangles.AddRange(new[] { low + s, high + s, low + next, low + next, high + s, high + next });
                }
            }
        }

        Mesh mesh = new Mesh { name = "King Spire", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Thin cracks of gold that climb the stone and die out towards the tips.</summary>
    private static Mesh Seams()
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Color> colors = new List<Color>();
        List<int> triangles = new List<int>();
        for (int k = 0; k < 5; k++)
        {
            int needle = k < 3 ? 0 : k - 2;
            float angle = Mathf.PI * (needle == 0 ? 1.3f + k * 0.2f : 1.5f);   // On the side that faces the city.
            const int steps = 80;
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Lerp(0.12f, needle == 0 ? 0.97f : 0.86f, i / (float)steps);
                float wander = angle + 0.16f * Mathf.Sin(t * 29f + k * 2f) + 0.08f * Mathf.Sin(t * 83f + k);
                float gap = Mathf.Clamp01(Mathf.PerlinNoise(t * 22f, k * 3.7f) * 3f - 1.2f);   // Broken, not a drawn line.
                Vector3 across = new Vector3(-Mathf.Sin(wander), 0f, Mathf.Cos(wander)) * (0.35f + 0.75f * gap);
                Vector3 at = Skin(needle, t, wander) + new Vector3(Mathf.Cos(wander), 0f, Mathf.Sin(wander)) * 0.8f;
                vertices.Add(at - across);
                vertices.Add(at + across);
                Color color = new Color(1f, 1f, 1f, gap * Mathf.Clamp01(t * Needles[needle, 2] * 4f) * Mathf.Clamp01((1f - t) * 8f));
                colors.Add(color);
                colors.Add(color);
                if (i == steps) continue;

                int v = vertices.Count - 2;
                triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3, v, v + 1, v + 2, v + 1, v + 3, v + 2 });
            }
        }

        Mesh mesh = new Mesh { name = "King Seams" };
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private void Update()
    {
        if (Time.time < nextLook) return;

        nextLook = Time.time + 0.05f;
        float elevation = Mathf.Sin((CityClock.Hour - 6f) / 12f * Mathf.PI);
        float night = 1f - Mathf.Clamp01(elevation * 2.5f + 0.25f);
        Color haze = RenderSettings.fogColor;
        Color body = Color.Lerp(haze * 0.27f, new Color(0.012f, 0.012f, 0.018f), 0.35f + 0.25f * night);
        body.a = Mathf.Lerp(0.82f, 0.95f, night);
        stone.color = body;
        float beat = 0.82f + 0.18f * Mathf.Sin(Time.time * 0.7f);
        seam.color = new Color(1f, 0.66f, 0.26f) * (Mathf.Lerp(1.2f, 2.8f, night) * beat);

        Vector3 crown = Foot + new Vector3(8f, Height * 0.7f, -10f);
        thread.color = new Color(0.01f, 0.008f, 0.014f, 0.55f * night);
        for (int i = 0; i < Threads; i++)
        {
            // A district that has its darkness back gives nothing more.
            bool taking = night > 0.05f && !DistrictLife.IsAlive(CityMap.DistrictAt(roofs[i]));
            threads[i].enabled = taking;
            if (!taking) continue;

            for (int k = 0; k < Knots; k++)
            {
                float t = k / (Knots - 1f);
                Vector3 at = Vector3.Lerp(roofs[i], crown, t * t * (0.4f + 0.6f * t));
                at.y = Mathf.Lerp(roofs[i].y, crown.y, 1f - Mathf.Pow(1f - t, 1.25f));
                float sway = Mathf.Sin(t * Mathf.PI) * 9f;
                float clock = Time.time * 0.35f + i * 1.7f;
                line[k] = at + new Vector3(Mathf.Sin(clock + t * 7f), Mathf.Sin(clock * 0.8f + t * 5f) * 0.4f, Mathf.Cos(clock * 1.1f + t * 6f)) * sway;
            }

            threads[i].SetPositions(line);
        }
    }
}
