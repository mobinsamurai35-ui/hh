using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns the photo materials in Resources "Generated/CityArtCatalog" into city surfaces at real-world scale.
/// Mesh UVs are in metres, so a photo that covers three metres repeats every three metres on every building.
/// Every method falls back to a plain colour when the art library is not in the project.
/// </summary>
public sealed class CitySurfaces
{
    public const string Brick = "PH_brick_wall_02";
    public const string Concrete = "PH_concrete_wall_008";
    public const string Plaster = "AC_PaintedPlaster017";
    public const string Tiles = "AC_RoofingTiles013A";
    public const string Pavement = "PH_concrete_pavement";
    public const string Pavers = "PH_concrete_pavers_02";
    public const string Ground = "PH_leafy_grass";
    public const string Tar = "Asphalt";

    // The measured average colour of each photo, linear. Dividing by it keeps the game's own palette:
    // the photo adds the grain, the design still decides the colour.
    private static readonly Dictionary<string, Vector3> Averages = new Dictionary<string, Vector3>
    {
        { Brick, new Vector3(0.385f, 0.302f, 0.205f) },
        { Concrete, new Vector3(0.266f, 0.237f, 0.161f) },
        { Plaster, new Vector3(0.516f, 0.52f, 0.497f) },
        { Tiles, new Vector3(0.032f, 0.03f, 0.037f) },
        { Ground, new Vector3(0.316f, 0.232f, 0.103f) }
    };

    private readonly CityArtCatalog art = Resources.Load<CityArtCatalog>("Generated/CityArtCatalog");

    public bool Has(string photo) => Photo(photo) != null;

    private Material Photo(string photo)
    {
        Material material = art != null && photo != null ? art.Mat(photo) : null;
        return material != null && material.GetTexture("_BaseMap") != null ? material : null;
    }

    /// <summary>The tint that makes a photo average out to the wanted colour. 'gain' is 2 for detail maps.</summary>
    public Color Tone(string photo, Color wanted, float gain = 1f)
    {
        if (!Has(photo) || !Averages.TryGetValue(photo, out Vector3 average)) return wanted;

        Color target = wanted.linear;
        Color tint = new Color(Mathf.Min(target.r / (average.x * gain), 4f), Mathf.Min(target.g / (average.y * gain), 4f),
            Mathf.Min(target.b / (average.z * gain), 4f), 1f).gamma;
        tint.a = 1f;
        return tint;
    }

    /// <summary>
    /// A photo surface that repeats every 'metres', or null when that photo is missing. With no wanted colour
    /// it keeps the photo's own, so roads and pavements run on from the core without a seam.
    /// </summary>
    public Material Make(string name, string photo, float metres, Color? wanted, float metallic, float smoothness)
    {
        Material source = Photo(photo);
        if (source == null) return null;

        Material material = new Material(source) { name = name };
        material.SetTextureScale("_BaseMap", Vector2.one / metres);
        if (wanted.HasValue) material.SetColor("_BaseColor", Tone(photo, wanted.Value));
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    /// <summary>Lays a photo over the walls of a painted facade. The alpha of 'mask' keeps it off the glass.</summary>
    public void AddWallGrain(Material facade, string photo, float metres, Vector2 tile, Texture2D mask)
    {
        Material source = Photo(photo);
        if (source == null) return;

        facade.EnableKeyword("_DETAIL_MULX2");
        facade.SetTexture("_DetailMask", mask);
        facade.SetTexture("_DetailAlbedoMap", source.GetTexture("_BaseMap"));
        facade.SetTextureScale("_DetailAlbedoMap", tile / metres);
        Texture bumps = source.GetTexture("_BumpMap");
        if (bumps != null) facade.SetTexture("_DetailNormalMap", bumps);
    }
}
