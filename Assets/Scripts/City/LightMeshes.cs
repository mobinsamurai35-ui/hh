using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Copies of the heavy scanned models that carry their own lighter versions inside (Unity 7 mesh detail levels), so a lamp far down the
/// street is not drawn with thirty thousand triangles. Made once by Lamplit > Make Light Meshes. The packs' own files stay as they are.
/// </summary>
public sealed class LightMeshes : ScriptableObject
{
    [Serializable]
    public struct Pair
    {
        public Mesh Heavy;
        public Mesh Light;
    }

    public List<Pair> pairs = new List<Pair>();

    private const float Speck = 0.8f;       // Metres. Smaller things throw no shadow anyone would miss.

    /// <summary>Swaps every heavy mesh under a root. Returns how many.</summary>
    public static int Use(Transform root)
    {
        LightMeshes book = Resources.Load<LightMeshes>("LightMeshes");
#if UNITY_EDITOR
        // The self test can ask for the heavy city, to compare.
        string plan = System.IO.Path.Combine(Application.dataPath, "../TestPictures/plan.txt");
        if (UnityEditor.SessionState.GetBool(SaveManager.TestFlag, false) && System.IO.File.Exists(plan) && System.IO.File.ReadAllText(plan).Contains("heavy")) return 0;
#endif
        Dictionary<Mesh, Mesh> light = new Dictionary<Mesh, Mesh>();
        if (book != null)
        {
            foreach (Pair pair in book.pairs)
            {
                if (pair.Heavy != null && pair.Light != null) light[pair.Heavy] = pair.Light;
            }
        }

        int swapped = 0;
#if UNITY_EDITOR
        HashSet<string> used = new HashSet<string>();
#endif
        foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>(true))
        {
#if UNITY_EDITOR
            if (part.sharedMesh != null) used.Add(part.sharedMesh.name);
#endif
            if (part.sharedMesh != null && light.TryGetValue(part.sharedMesh, out Mesh lighter))
            {
                part.sharedMesh = lighter;
                swapped++;
            }

            if (part.TryGetComponent(out MeshRenderer view) && view.shadowCastingMode == ShadowCastingMode.On && view.bounds.size.magnitude < Speck) view.shadowCastingMode = ShadowCastingMode.Off;
        }

#if UNITY_EDITOR
        // So that the menu only makes copies of what the city really places.
        string note = System.IO.Path.Combine(Application.dataPath, "../TestPictures");
        if (System.IO.Directory.Exists(note)) System.IO.File.WriteAllLines(System.IO.Path.Combine(note, "used_meshes.txt"), used);
#endif
        return swapped;
    }
}
