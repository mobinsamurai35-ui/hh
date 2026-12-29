using System;
using System.Collections.Generic;
using UnityEngine;

public enum CityBuildingKind { Tower, Street, House }

[Serializable]
public sealed class CityBuilding
{
    public GameObject prefab;
    public CityBuildingKind kind;
    public Vector3 size;      // Metres, measured when it was linked.
    public Vector3 pivot;     // Bottom centre of the model, relative to its origin.
    [Tooltip("Turn this until the front faces +Z.")]
    public float frontYaw;
}

/// <summary>Building models from packs in the project. Lives at Resources/CityBuildings. Optional.</summary>
public sealed class CityBuildingLibrary : ScriptableObject
{
    public List<CityBuilding> buildings = new List<CityBuilding>();

    [Tooltip("Share of plots that use a pack model when one fits. The rest stay generated, for variety.")]
    [Range(0f, 1f)] public float share = 0.85f;

    public static CityBuildingLibrary Load() => Resources.Load<CityBuildingLibrary>("CityBuildings");
}
