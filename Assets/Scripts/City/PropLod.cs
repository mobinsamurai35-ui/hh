using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Shrinks dense meshes by merging vertices that share a grid cell. Keeps submeshes and UVs.</summary>
public static class MeshDecimator
{
    /// <param name="cells">Grid cells along the longest side. Fewer cells give a lighter mesh.</param>
    public static Mesh Decimate(Mesh source, int cells)
    {
        Vector3[] vertices = source.vertices;
        Vector3[] normals = source.normals;
        Vector2[] uvs = source.uv;
        bool hasNormals = normals.Length == vertices.Length;
        bool hasUvs = uvs.Length == vertices.Length;
        Vector3 origin = source.bounds.min;
        Vector3 size = source.bounds.size;
        float step = Mathf.Max(1e-5f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)) / Mathf.Max(2, cells));

        Dictionary<long, int> lookup = new Dictionary<long, int>();
        List<Vector3> outVertices = new List<Vector3>();
        List<Vector3> outNormals = new List<Vector3>();
        List<Vector2> outUvs = new List<Vector2>();
        List<int> weights = new List<int>();
        int[] remap = new int[vertices.Length];

        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = (vertices[i] - origin) / step;
            // The facing direction is part of the key, so both sides of a thin plate survive.
            long key = ((long)(int)p.x << 42) | ((long)(int)p.y << 21) | (long)(int)p.z;
            key = key * 7 + (hasNormals ? Facing(normals[i]) : 0);
            if (!lookup.TryGetValue(key, out int slot))
            {
                slot = outVertices.Count;
                lookup.Add(key, slot);
                outVertices.Add(Vector3.zero);
                outNormals.Add(Vector3.zero);
                outUvs.Add(hasUvs ? uvs[i] : Vector2.zero);   // First UV wins: averaging would cross seams.
                weights.Add(0);
            }

            outVertices[slot] += vertices[i];
            if (hasNormals) outNormals[slot] += normals[i];
            weights[slot]++;
            remap[i] = slot;
        }

        for (int i = 0; i < outVertices.Count; i++)
        {
            outVertices[i] /= weights[i];
            outNormals[i] = outNormals[i].normalized;
        }

        Mesh mesh = new Mesh { name = source.name + "_LOD" + cells, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(outVertices);
        if (hasNormals) mesh.SetNormals(outNormals);
        if (hasUvs) mesh.SetUVs(0, outUvs);
        mesh.subMeshCount = source.subMeshCount;

        List<int> kept = new List<int>();
        for (int part = 0; part < source.subMeshCount; part++)
        {
            kept.Clear();
            if (source.GetTopology(part) == MeshTopology.Triangles)
            {
                int[] triangles = source.GetTriangles(part);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = remap[triangles[i]];
                    int b = remap[triangles[i + 1]];
                    int c = remap[triangles[i + 2]];
                    if (a == b || b == c || a == c) continue;

                    kept.Add(a);
                    kept.Add(b);
                    kept.Add(c);
                }
            }

            mesh.SetTriangles(kept, part);
        }

        if (!hasNormals) mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static int Facing(Vector3 normal)
    {
        float x = Mathf.Abs(normal.x), y = Mathf.Abs(normal.y), z = Mathf.Abs(normal.z);
        if (x >= y && x >= z) return normal.x > 0f ? 1 : 2;
        if (y >= z) return normal.y > 0f ? 3 : 4;
        return normal.z > 0f ? 5 : 6;
    }
}

/// <summary>
/// Gives heavy small props an LODGroup with two lighter meshes. Results are shared between copies.
/// Bake them ahead of time with Lamplit > Bake Prop LODs; otherwise they are made once, on load.
/// </summary>
public static class PropLod
{
    public const int HeavyTriangles = 8000;
    public const float SmallProp = 9f;      // Metres. Larger objects are buildings and keep their own setup,
    private const float DenseProp = 30f;    // unless they are far too dense for that, like a scanned tree.
    private const int DenseTriangles = 100000;
    private const int NearCells = 48;
    private const int FarCells = 20;

    private static readonly Dictionary<Mesh, Mesh[]> Cache = new Dictionary<Mesh, Mesh[]>();

    /// <summary>Checks every prop under a root that has no LODGroup yet. Returns how many were changed.</summary>
    public static int OptimizeChildren(Transform root)
    {
        int changed = 0;
        foreach (Transform child in root)
        {
            if (child.GetComponentInChildren<LODGroup>(true) == null && Apply(child.gameObject)) changed++;
        }

        return changed;
    }

    /// <summary>Adds LOD1 and LOD2 to one prop. Does nothing for light, large, skinned or unreadable meshes.</summary>
    public static bool Apply(GameObject prop, System.Func<Mesh, Mesh[]> provider = null)
    {
        if (prop.GetComponentInChildren<LODGroup>(true) != null) return false;

        List<MeshRenderer> full = new List<MeshRenderer>();
        long triangles = 0;
        foreach (MeshRenderer view in prop.GetComponentsInChildren<MeshRenderer>())
        {
            Mesh mesh = view.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null || mesh.lodCount > 1) continue;     // Meshes with levels of their own need no group.

            full.Add(view);
            for (int part = 0; part < mesh.subMeshCount; part++) triangles += mesh.GetIndexCount(part) / 3;
        }

        if (triangles < HeavyTriangles) return false;

        Bounds bounds = full[0].bounds;
        foreach (MeshRenderer view in full) bounds.Encapsulate(view.bounds);
        if (bounds.size.magnitude > (triangles > DenseTriangles ? DenseProp : SmallProp)) return false;

        provider ??= Lighter;
        List<Renderer> near = new List<Renderer>();
        List<Renderer> far = new List<Renderer>();
        foreach (MeshRenderer view in full)
        {
            Mesh[] lighter = provider(view.GetComponent<MeshFilter>().sharedMesh);
            if (lighter == null)
            {
                near.Add(view);
                far.Add(view);
                continue;
            }

            near.Add(Copy(view, lighter[0], "LOD1", ShadowCastingMode.On));
            far.Add(Copy(view, lighter[1], "LOD2", ShadowCastingMode.Off));
        }

        LODGroup group = prop.AddComponent<LODGroup>();
        group.SetLODs(new[]
        {
            new LOD(0.35f, full.ToArray()), new LOD(0.1f, near.ToArray()), new LOD(0.012f, far.ToArray())
        });
        group.RecalculateBounds();
        return true;
    }

    private static Renderer Copy(MeshRenderer source, Mesh mesh, string suffix, ShadowCastingMode shadows)
    {
        GameObject go = new GameObject(source.name + "_" + suffix, typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = source.gameObject.layer;
        go.transform.SetParent(source.transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer view = go.GetComponent<MeshRenderer>();
        view.sharedMaterials = source.sharedMaterials;
        view.shadowCastingMode = shadows;
        return view;
    }

    private static Mesh[] Lighter(Mesh source)
    {
        if (source.lodCount > 1) return null;                    // It has its own.
        if (Cache.TryGetValue(source, out Mesh[] ready) && (ready == null || ready[0] != null)) return ready;

        if (!source.isReadable)
        {
            Debug.LogWarning(source.name + " is not readable, so it keeps full detail. " +
                             "Run Lamplit > Bake Prop LODs once, or enable Read/Write on the model.");
            Cache[source] = null;
            return null;
        }

        return Cache[source] = Make(source);
    }

    public static Mesh[] Make(Mesh source)
    {
        return new[] { MeshDecimator.Decimate(source, NearCells), MeshDecimator.Decimate(source, FarCells) };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Cache.Clear();
    }
}
