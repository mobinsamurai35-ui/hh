using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Editor-generated catalog that points at the URP materials, model prefabs and HDRI skies
/// created by Ben10ArtPipeline. Lives in Resources so the runtime builder can load it with Resources.Load.
/// </summary>
public sealed class CityArtCatalog : ScriptableObject
{
    [Header("URP Lit world materials (AC_*, PH_*, Decal_*, Asphalt, Puddle, emit/solid helpers)")]
    public Material[] materials = new Material[0];

    [Header("Model prefabs re-authored to URP Lit (one per PolyHaven model id)")]
    public GameObject[] prefabs = new GameObject[0];

    [Header("4K equirectangular HDRI skies")]
    public Texture2D[] skies = new Texture2D[0];

    private Dictionary<string, Material> materialLookup;
    private Dictionary<string, GameObject> prefabLookup;
    private Dictionary<string, Texture2D> skyLookup;

    public void EnsureInit()
    {
        if (materialLookup != null) return;

        materialLookup = new Dictionary<string, Material>();
        if (materials != null)
        {
            foreach (Material material in materials)
            {
                if (material != null) materialLookup[material.name] = material;
            }
        }

        prefabLookup = new Dictionary<string, GameObject>();
        if (prefabs != null)
        {
            foreach (GameObject prefab in prefabs)
            {
                if (prefab != null) prefabLookup[prefab.name] = prefab;
            }
        }

        skyLookup = new Dictionary<string, Texture2D>();
        if (skies != null)
        {
            foreach (Texture2D sky in skies)
            {
                if (sky != null) skyLookup[sky.name] = sky;
            }
        }
    }

    public Material Mat(string name)
    {
        EnsureInit();
        return materialLookup.TryGetValue(name, out Material material) ? material : null;
    }

    public GameObject Prefab(string id)
    {
        EnsureInit();
        return prefabLookup.TryGetValue(id, out GameObject prefab) ? prefab : null;
    }

    public Texture2D Sky(string name)
    {
        EnsureInit();
        return skyLookup.TryGetValue(name, out Texture2D sky) ? sky : null;
    }
}
