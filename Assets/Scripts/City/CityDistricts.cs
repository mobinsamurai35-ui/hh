using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds every block outside the original street: six districts, the road grid, the harbour and the horizon.
/// Each block is one LODGroup. Up close it draws everything; far away only the large shapes, with no shadows.
/// </summary>
public sealed partial class CityDistricts
{
    private const float DetailDistance = 150f;

    /// <summary>One solid box. Collected first, so geometry can be tested without a scene.</summary>
    public readonly struct Blocker
    {
        public readonly Vector3 Center;
        public readonly Vector3 Size;
        public readonly float Yaw;

        public Blocker(Vector3 center, Vector3 size, float yaw)
        {
            Center = center;
            Size = size;
            Yaw = yaw;
        }
    }

    /// <summary>A building model from an asset pack, placed on a plot.</summary>
    public readonly struct Placed
    {
        public readonly CityBuilding Building;
        public readonly Vector3 Foot;
        public readonly float Yaw;
        public readonly float Scale;

        public Placed(CityBuilding building, Vector3 foot, float yaw, float scale)
        {
            Building = building;
            Foot = foot;
            Yaw = yaw;
            Scale = scale;
        }
    }

    public sealed class BlockPlan
    {
        public readonly List<Placed> Models = new List<Placed>();
        public int Column;
        public int Row;
        public readonly Dictionary<Material, MeshSink> Far = new Dictionary<Material, MeshSink>();
        public readonly Dictionary<Material, MeshSink> Near = new Dictionary<Material, MeshSink>();
        public readonly List<Blocker> Solids = new List<Blocker>();
    }

    private readonly Transform world;
    private readonly List<Object> owned;
    private readonly System.Random random;
    private readonly Material puddle, paintWhite, paintYellow;
    private readonly Material asphalt;
    private readonly HashSet<Material> flat = new HashSet<Material>();   // Never casts shadows.
    private readonly List<Vector3> lamps = new List<Vector3>();

    private Material pavement, plaza, grass, bark, steel, darkSteel, roofTile, roofSlate, water, lampHead, shopGlow, homeGlow;
    private Material signAmber, signTeal, signRose, beaconRed, wood, plaster, skyline, craneSteel;
    private int paintings;
    private Material deadLeaves;
    private DistrictLife life;
    private Color deadGrass, deadCrown;
    private readonly CitySurfaces surfaces = new CitySurfaces();
    private Material[] towers, bricks, sheds, leaves, containers, awnings;
    private BlockPlan block;

    /// <summary>Set before Build to use models from asset packs.</summary>
    public CityBuildingLibrary Library;

    public IReadOnlyList<Vector3> Lamps => lamps;

    public CityDistricts(Transform world, List<Object> owned, int seed, Material asphalt, Material puddle,
        Material paintWhite, Material paintYellow)
    {
        this.world = world;
        this.owned = owned;
        this.asphalt = Surface("City Road", CitySurfaces.Tar, 5.7f, null, 0.05f, 0.7f, false) ?? asphalt;
        this.puddle = puddle;
        this.paintWhite = paintWhite;
        this.paintYellow = paintYellow;
        random = new System.Random(seed);
        CreateMaterials();
    }

    /// <summary>Builds the whole city under the world transform.</summary>
    public void Build()
    {
        life = new GameObject("DistrictLife").AddComponent<DistrictLife>();
        BuildGround();
        BuildRoads();
        for (int row = 0; row < CityMap.Cells; row++)
        {
            for (int column = 0; column < CityMap.Cells; column++)
            {
                if (CityMap.DistrictOf(column, row) != CityDistrict.Core) Realise(Plan(column, row));
            }
        }

        BuildHorizon();
        BuildKingsGarden();
        BuildKingsGate();
        new GameObject("CityLamps").AddComponent<CityLightPool>().Initialise(lamps);
    }

    // ---------------------------------------------------------------- Palette

    private Material Mat(string name, Color color, float metallic, float smoothness, float glow = 0f,
        bool castsShadows = true)
    {
        Material material = Prims.NewLit(name, color, metallic, smoothness, glow);
        owned.Add(material);
        if (!castsShadows || glow > 0f) flat.Add(material);
        return material;
    }

    /// <summary>A photo surface, or null when the art library is not in the project.</summary>
    private Material Surface(string name, string photo, float metres, Color? color, float metallic, float smoothness,
        bool castsShadows = true)
    {
        Material material = surfaces.Make(name, photo, metres, color, metallic, smoothness);
        if (material == null) return null;

        owned.Add(material);
        if (!castsShadows) flat.Add(material);
        return material;
    }

    private Material Facade(string name, Color wall, Color pane, float width, float height, float lit,
        float metallic, float smoothness, string photo = null, float metres = 2.4f)
    {
        return CityFacades.Create(owned, surfaces, name, wall, pane, width, height, lit, metallic, smoothness, 77 + 31 * paintings++,
            photo, metres);
    }

    private Material Leaf(string name, Color color)
    {
        return Surface(name, CitySurfaces.Ground, 1.8f, color, 0f, 0.15f) ?? Mat(name, color, 0f, 0.15f);
    }

    private void CreateMaterials()
    {
        // Cool indigo and teal glass against warm brick and tungsten light.
        pavement = Surface("Pavement", CitySurfaces.Pavement, 5f, null, 0f, 0.35f, false)
            ?? Mat("Pavement", new Color(0.24f, 0.24f, 0.27f), 0f, 0.35f, 0f, false);
        plaza = Surface("Plaza", CitySurfaces.Pavers, 5f, null, 0f, 0.45f, false)
            ?? Mat("Plaza", new Color(0.33f, 0.31f, 0.33f), 0f, 0.45f, 0f, false);
        grass = Surface("Grass", CitySurfaces.Ground, 3f, new Color(0.17f, 0.29f, 0.13f), 0f, 0.1f, false)
            ?? Mat("Grass", new Color(0.1f, 0.2f, 0.11f), 0f, 0.1f, 0f, false);
        grass.SetFloat("_EnvironmentReflections", 0f);      // Far earth seen flat along must not mirror the sky.
        grass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        water = Mat("Water", new Color(0.03f, 0.09f, 0.13f), 0.2f, 0.96f, 0f, false);
        bark = Mat("Bark", new Color(0.2f, 0.14f, 0.1f), 0f, 0.1f);
        steel = Mat("Steel", new Color(0.4f, 0.43f, 0.47f), 0.7f, 0.45f);
        darkSteel = Mat("Dark Steel", new Color(0.07f, 0.08f, 0.1f), 0.8f, 0.5f);
        wood = Mat("Timber", new Color(0.32f, 0.21f, 0.12f), 0f, 0.2f);
        plaster = Surface("Plaster", CitySurfaces.Plaster, 3f, new Color(0.62f, 0.58f, 0.52f), 0f, 0.2f)
            ?? Mat("Plaster", new Color(0.62f, 0.58f, 0.52f), 0f, 0.2f);
        roofTile = Surface("Clay Roof", CitySurfaces.Tiles, 3f, new Color(0.36f, 0.15f, 0.11f), 0f, 0.25f)
            ?? Mat("Clay Roof", new Color(0.36f, 0.15f, 0.11f), 0f, 0.25f);
        roofSlate = Surface("Slate Roof", CitySurfaces.Tiles, 3f, new Color(0.16f, 0.18f, 0.24f), 0.1f, 0.35f)
            ?? Mat("Slate Roof", new Color(0.16f, 0.18f, 0.24f), 0.1f, 0.35f);
        deadGrass = surfaces.Tone(CitySurfaces.Ground, new Color(0.17f, 0.155f, 0.135f));
        deadCrown = surfaces.Tone(CitySurfaces.Ground, new Color(0.2f, 0.15f, 0.1f));
        lampHead = Mat("Lamp Head", new Color(1f, 0.7f, 0.38f), 0f, 0.5f, 5f);
        shopGlow = CityFacades.CreateShop(owned, "Shop Window", new Color(1f, 0.74f, 0.44f), 2.2f);
        homeGlow = Mat("Home Window", new Color(1f, 0.74f, 0.44f), 0f, 0.6f, 1.1f);
        signAmber = Mat("Sign Amber", new Color(1f, 0.62f, 0.2f), 0f, 0.5f, 3f);
        signTeal = Mat("Sign Teal", new Color(1f, 0.70f, 0.34f), 0f, 0.5f, 2.2f);
        signRose = Mat("Sign Rose", new Color(0.95f, 0.42f, 0.18f), 0f, 0.5f, 2.4f);
        beaconRed = Mat("Beacon", new Color(1f, 0.12f, 0.08f), 0f, 0.5f, 6f);

        towers = new[]
        {
            Facade("Indigo Tower", new Color(0.1f, 0.13f, 0.24f), new Color(0.1f, 0.19f, 0.34f), 0.86f, 0.8f, 0.3f, 0.65f, 0.84f),
            Facade("Teal Tower", new Color(0.09f, 0.2f, 0.24f), new Color(0.08f, 0.27f, 0.32f), 0.9f, 0.7f, 0.26f, 0.65f, 0.86f),
            Facade("Stone Tower", new Color(0.44f, 0.42f, 0.44f), new Color(0.08f, 0.12f, 0.2f), 0.5f, 0.72f, 0.38f, 0.1f, 0.6f, CitySurfaces.Concrete, 3f)
        };
        bricks = new[]
        {
            Facade("Red Brick", new Color(0.4f, 0.19f, 0.15f), new Color(0.07f, 0.09f, 0.13f), 0.42f, 0.6f, 0.42f, 0f, 0.6f, CitySurfaces.Brick),
            Facade("Sand Brick", new Color(0.5f, 0.4f, 0.29f), new Color(0.07f, 0.09f, 0.13f), 0.46f, 0.62f, 0.4f, 0f, 0.6f, CitySurfaces.Brick),
            Facade("Plum Brick", new Color(0.29f, 0.2f, 0.27f), new Color(0.07f, 0.09f, 0.13f), 0.4f, 0.66f, 0.44f, 0f, 0.6f, CitySurfaces.Brick)
        };
        sheds = new[]
        {
            Facade("Shed Steel", new Color(0.27f, 0.33f, 0.38f), new Color(0.12f, 0.16f, 0.2f), 0.7f, 0.22f, 0.3f, 0.4f, 0.4f),
            Facade("Shed Rust", new Color(0.36f, 0.24f, 0.17f), new Color(0.12f, 0.14f, 0.16f), 0.7f, 0.22f, 0.3f, 0.3f, 0.3f)
        };
        skyline = Facade("Skyline", new Color(0.11f, 0.13f, 0.21f), new Color(0.08f, 0.11f, 0.18f), 0.6f, 0.6f, 0.2f, 0f, 0.2f);
        leaves = new[]
        {
            Leaf("Leaves Green", new Color(0.13f, 0.29f, 0.14f)),
            Leaf("Leaves Olive", new Color(0.25f, 0.31f, 0.11f)),
            Leaf("Leaves Amber", new Color(0.5f, 0.27f, 0.08f))
        };
        deadLeaves = Mat("Leaves Dead", new Color(0.13f, 0.095f, 0.07f), 0f, 0.05f);
        containers = new[]
        {
            Mat("Container Red", new Color(0.42f, 0.11f, 0.09f), 0.4f, 0.4f),
            Mat("Container Blue", new Color(0.1f, 0.24f, 0.42f), 0.4f, 0.4f),
            Mat("Container Ochre", new Color(0.55f, 0.36f, 0.1f), 0.4f, 0.4f)
        };
        craneSteel = Mat("Crane Steel", new Color(0.62f, 0.36f, 0.08f), 0.5f, 0.4f);
        awnings = new[]
        {
            Mat("Awning Wine", new Color(0.4f, 0.08f, 0.12f), 0f, 0.2f),
            Mat("Awning Navy", new Color(0.09f, 0.14f, 0.32f), 0f, 0.2f)
        };
    }

    // ---------------------------------------------------------------- Helpers

    private float Range(float low, float high) => low + (high - low) * (float)random.NextDouble();

    private bool Chance(float probability) => random.NextDouble() < probability;

    private T Pick<T>(T[] options) => options[random.Next(options.Length)];

    private static MeshSink Sink(Dictionary<Material, MeshSink> layer, Material material)
    {
        if (!layer.TryGetValue(material, out MeshSink sink)) layer.Add(material, sink = new MeshSink());
        return sink;
    }

    private MeshSink Far(Material material) => Sink(block.Far, material);

    private MeshSink Near(Material material) => Sink(block.Near, material);

    private void Solid(Vector3 center, Vector3 size, float yaw = 0f) => block.Solids.Add(new Blocker(center, size, yaw));

    /// <summary>Uses a pack model if one fits the plot without being stretched. Front is the way it faces.</summary>
    private bool TryModel(CityBuildingKind kind, Vector3 foot, float width, float depth, Vector3 front)
    {
        if (Library == null || Library.buildings.Count == 0 || !Chance(Library.share)) return false;

        float yaw = Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg;
        bool turned = Mathf.Abs(front.x) > 0.5f;
        float wide = turned ? depth : width;
        float deep = turned ? width : depth;
        int start = random.Next(Library.buildings.Count);
        for (int i = 0; i < Library.buildings.Count; i++)
        {
            CityBuilding building = Library.buildings[(start + i) % Library.buildings.Count];
            if (building.kind != kind || building.prefab == null) continue;

            bool sideways = Mathf.Abs(Mathf.Sin(building.frontYaw * Mathf.Deg2Rad)) > 0.7f;
            float scale = Mathf.Min(wide / (sideways ? building.size.z : building.size.x),
                deep / (sideways ? building.size.x : building.size.z));
            if (scale < 0.78f) continue;   // Doors and storeys would look wrong any smaller.

            block.Models.Add(new Placed(building, foot, yaw + building.frontYaw, Mathf.Min(scale, 1.15f)));
            return true;
        }

        return false;
    }

    /// <summary>A main building volume standing on 'foot', with its windows starting on a random bay.</summary>
    private void Volume(Vector3 foot, Vector3 size, Material facade, float yaw = 0f)
    {
        Vector3 center = foot + Vector3.up * (size.y * 0.5f);
        Vector2 shift = new Vector2(random.Next(CityFacades.Windows), random.Next(CityFacades.Windows)) /
                        CityFacades.Windows;
        Far(facade).Box(center, size, yaw, CityFacades.Tile, shift);
        Solid(center, size, yaw);
    }

    private void Tree(Vector3 foot, float scale)
    {
        Near(bark).Cylinder(foot, 0.16f * scale, 0.1f * scale, 2.2f * scale, 6);
        MeshSink crown = Near(Pick(leaves));
        Vector3 radius = new Vector3(1.5f, 1.3f, 1.5f) * scale;
        Range(0f, 360f);   // The random stream is kept as it was, so every other prop stays in place.
        Vector3 lean = new Vector3(Range(-0.6f, 0.6f), 0f, Range(-0.6f, 0.6f)) * scale;
        Range(0f, 360f);
        crown.Clump(foot + Vector3.up * (3.1f * scale), radius * 0.78f, foot.x);
        crown.Clump(foot + lean + Vector3.up * (4.1f * scale), radius * 0.66f, foot.z);
        for (int i = 0; i < 4; i++)
        {
            Vector3 way = Quaternion.Euler(0f, foot.x * 37f + foot.z * 53f + i * 90f, 0f) * Vector3.forward;
            crown.Clump(foot + way * (1.05f * scale) + Vector3.up * ((2.75f + 0.28f * (i % 3)) * scale), radius * (0.52f + 0.04f * i), foot.x + i * 2f);
        }

        Solid(foot + Vector3.up * scale, new Vector3(0.3f, 2f, 0.3f) * scale);

        // Under the leaves: bare branches, and the few dead clumps that show while the district is drained.
        // The turn comes from the position, not from the city's random stream, so the layout stays the same.
        float turn = foot.x * 37f + foot.z * 53f;
        MeshSink dead = Near(deadLeaves);
        for (int i = 0; i < 6; i++)
        {
            Vector3 way = Quaternion.Euler(0f, turn + i * 61f, 0f) * Vector3.forward;
            Vector3 root = foot + Vector3.up * ((1.5f + 0.14f * i) * scale);
            Vector3 elbow = root + (way * (0.55f + 0.05f * i) + Vector3.up * 0.7f) * scale;
            Vector3 tip = elbow + (Quaternion.Euler(0f, 34f, 0f) * way * 0.55f + Vector3.up * (0.75f - 0.05f * i)) * scale;
            Near(bark).Stick(root, elbow, 0.06f * scale, 0.035f * scale);
            Near(bark).Stick(elbow, tip, 0.035f * scale, 0.008f * scale, 3);
            Near(bark).Stick(elbow, elbow + (Quaternion.Euler(0f, -48f, 0f) * way * 0.5f + Vector3.up * 0.3f) * scale, 0.025f * scale, 0.006f * scale, 3);
            if (i % 3 == 0) dead.Blob(tip, new Vector3(0.24f, 0.13f, 0.24f) * scale, turn + i * 40f);
        }
    }

    private void Bench(Vector3 foot, float yaw)
    {
        Near(wood).Box(foot + Vector3.up * 0.45f, new Vector3(1.8f, 0.1f, 0.5f), yaw);
        Near(wood).Box(foot + Vector3.up * 0.8f + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -0.24f),
            new Vector3(1.8f, 0.45f, 0.08f), yaw);
        Near(darkSteel).Box(foot + Vector3.up * 0.2f, new Vector3(1.5f, 0.4f, 0.4f), yaw);
        Solid(foot + Vector3.up * 0.35f, new Vector3(1.8f, 0.7f, 0.55f), yaw);
    }

    // ---------------------------------------------------------------- Blocks

    /// <summary>Works out one block without touching the scene.</summary>
    public BlockPlan Plan(int column, int row)
    {
        block = new BlockPlan { Column = column, Row = row };
        Rect area = CityMap.Block(column, row);
        Vector3 center = new Vector3(area.center.x, CityMap.SidewalkTop, area.center.y);
        CityDistrict district = CityMap.DistrictOf(column, row);
        bool arena = CityMap.IsArena(column, row);

        Far(pavement).Box(new Vector3(center.x, -0.175f, center.z), new Vector3(area.width, 0.65f, area.height));
        Solid(new Vector3(center.x, -0.425f, center.z), new Vector3(area.width, 1.15f, area.height));
        StreetLamps(area);

        switch (district)
        {
            case CityDistrict.Uptown: Uptown(area, center, arena); break;
            case CityDistrict.OldTown: OldTown(area, center, arena); break;
            case CityDistrict.Harbor: Harbor(area, center, arena, column); break;
            case CityDistrict.Gardens: Gardens(area, center, arena); break;
            case CityDistrict.Heights: Heights(area, center); break;
            case CityDistrict.Works: Works(area, center, arena); break;
        }

        return block;
    }

    private void StreetLamps(Rect area)
    {
        foreach (float t in new[] { 0.25f, 0.75f })
        {
            float x = Mathf.Lerp(area.xMin, area.xMax, t);
            float z = Mathf.Lerp(area.yMin, area.yMax, t);
            Lamp(new Vector3(x, CityMap.SidewalkTop, area.yMin + 0.6f), Vector3.back);
            Lamp(new Vector3(x, CityMap.SidewalkTop, area.yMax - 0.6f), Vector3.forward);
            Lamp(new Vector3(area.xMin + 0.6f, CityMap.SidewalkTop, z), Vector3.left);
            Lamp(new Vector3(area.xMax - 0.6f, CityMap.SidewalkTop, z), Vector3.right);
        }
    }

    private void Lamp(Vector3 foot, Vector3 toRoad)
    {
        float yaw = Mathf.Atan2(toRoad.x, toRoad.z) * Mathf.Rad2Deg;
        Near(darkSteel).Cylinder(foot, 0.11f, 0.07f, 5.6f, 6);
        Near(darkSteel).Box(foot + toRoad * 0.7f + Vector3.up * 5.55f, new Vector3(0.09f, 0.09f, 1.5f), yaw);
        Near(lampHead).Box(foot + toRoad * 1.3f + Vector3.up * 5.46f, new Vector3(0.3f, 0.1f, 0.7f), yaw);
        Solid(foot + Vector3.up * 1.5f, new Vector3(0.25f, 3f, 0.25f));
        lamps.Add(foot + toRoad * 1.3f + Vector3.up * 5.2f);
    }

    /// <summary>Glass towers with setbacks around a planted plaza.</summary>
    private void Uptown(Rect area, Vector3 center, bool arena)
    {
        Far(plaza).Plate(area.xMin + 4f, area.yMin + 4f, area.xMax - 4f, area.yMax - 4f, CityMap.SidewalkTop + 0.02f);
        foreach (int sx in new[] { -1, 1 })
        {
            foreach (int sz in new[] { -1, 1 })
            {
                float reachX = area.width * 0.5f - 5f;
                float reachZ = area.height * 0.5f - 5f;
                float width = arena ? 10f : Range(15f, 19f);
                float depth = arena ? 10f : Range(15f, 19f);
                Vector3 foot = center + new Vector3(sx * (reachX - width * 0.5f), 0f, sz * (reachZ - depth * 0.5f));
                float height = Mathf.Round(arena ? Range(6f, 9f) : Range(12f, 30f)) * 3.6f;
                Tower(foot, width, depth, height, new Vector2(-sx, -sz));
            }
        }

        if (arena)
        {
            // Low planters are cover without closing the square in.
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f + 0.5f;
                Vector3 spot = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 16f;
                Near(plaster).Box(spot + Vector3.up * 0.45f, new Vector3(3f, 0.9f, 1.4f), -angle * Mathf.Rad2Deg + 90f);
                Near(leaves[0]).Blob(spot + Vector3.up * 1.1f, new Vector3(1.3f, 0.6f, 0.9f), Range(0f, 360f));
                Solid(spot + Vector3.up * 0.45f, new Vector3(3f, 0.9f, 1.4f), -angle * Mathf.Rad2Deg + 90f);
            }

            return;
        }

        Tree(center + new Vector3(Range(-3f, 3f), 0f, 5f), 1.2f);
        Tree(center + new Vector3(Range(-3f, 3f), 0f, -5f), 1.2f);
        Bench(center + new Vector3(3f, 0f, 0f), 90f);
        Bench(center + new Vector3(-3f, 0f, 0f), -90f);
    }

    private void Tower(Vector3 foot, float width, float depth, float height, Vector2 inward)
    {
        Vector3 outward = Mathf.Abs(inward.x) > 0f ? new Vector3(-inward.x, 0f, 0f) : Vector3.forward;
        if (TryModel(CityBuildingKind.Tower, foot, width + 1f, depth + 1f, outward)) return;

        Material skin = Pick(towers);
        float lower = Mathf.Round(height * Range(0.55f, 0.8f) / 3.6f) * 3.6f;
        Volume(foot + Vector3.up * 4.4f, new Vector3(width, lower - 4.4f, depth), skin);

        // A recessed lobby under the tower, lit from inside.
        Vector3 lobby = new Vector3(width - 1.6f, 4.4f, depth - 1.6f);
        Far(darkSteel).Box(foot + Vector3.up * 2.2f, lobby);
        Near(shopGlow).Box(foot + Vector3.up * 1.9f, new Vector3(width - 3f, 2.9f, depth - 1.5f), 0f,
            new Vector2(CityFacades.ShopWidth, 2.9f), new Vector2(random.Next(4) * 0.25f, 0f));
        Near(shopGlow).Box(foot + Vector3.up * 1.9f, new Vector3(width - 1.5f, 2.9f, depth - 3f), 0f,
            new Vector2(CityFacades.ShopWidth, 2.9f), new Vector2(random.Next(4) * 0.25f, 0f));
        Solid(foot + Vector3.up * 2.2f, lobby);

        Vector3 roof = foot + Vector3.up * lower;
        Far(darkSteel).Box(roof + Vector3.up * 0.15f, new Vector3(width + 0.4f, 0.3f, depth + 0.4f));
        if (height - lower > 7f)
        {
            Volume(roof, new Vector3(width * 0.68f, height - lower, depth * 0.68f), skin);
            roof += Vector3.up * (height - lower);
        }

        Near(steel).Box(roof + new Vector3(1.5f, 0.9f, 1f), new Vector3(3f, 1.8f, 2.4f));
        if (height > 80f)
        {
            Far(darkSteel).Cylinder(roof, 0.35f, 0.08f, 14f, 6);
            Far(beaconRed).Box(roof + Vector3.up * 14.1f, Vector3.one * 0.6f);
        }

        // Vertical sign on the corner that faces the plaza.
        if (Chance(0.4f))
        {
            Near(Chance(0.5f) ? signTeal : signRose).Box(
                foot + new Vector3(inward.x * (width * 0.5f + 0.15f), 10f, inward.y * depth * 0.3f),
                new Vector3(0.25f, 7f, 1.1f));
        }
    }

    /// <summary>Brick walk-ups with shops at street level, around a courtyard reached by alleys.</summary>
    private void OldTown(Rect area, Vector3 center, bool arena)
    {
        const float depth = 11f;
        float reach = area.width * 0.5f - 4.5f;
        float reachZ = area.height * 0.5f - 4.5f;
        float lot = reach * 2f / 3f;
        for (int i = -1; i <= 1; i++)
        {
            float width = lot - (i == 0 ? 0.2f : 3.2f);
            float shift = i * lot;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 foot = center + new Vector3(Mathf.Clamp(shift, -reach + width * 0.5f, reach - width * 0.5f), 0f,
                    side * (reachZ - depth * 0.5f));
                WalkUp(foot, new Vector3(width, 0f, depth), new Vector3(0f, 0f, side));
            }
        }

        if (!arena)
        {
            float length = (reachZ - depth) * 2f - 6f;
            foreach (int side in new[] { -1, 1 })
            {
                WalkUp(center + new Vector3(side * (reach - depth * 0.5f), 0f, 0f), new Vector3(depth, 0f, length),
                    new Vector3(side, 0f, 0f));
            }

            Tree(center + new Vector3(2f, 0f, -2f), 1.1f);
            Bench(center + new Vector3(-2.5f, 0f, 1f), 90f);
        }

        // Courtyard clutter: bins and crates against the back walls.
        for (int i = 0; i < 4; i++)
        {
            float x = Range(-reach + 6f, reach - 6f);
            float z = (i % 2 == 0 ? 1f : -1f) * (reachZ - depth - 1f);
            Vector3 size = new Vector3(Range(1.2f, 2.2f), Range(1f, 1.4f), 1.1f);
            Near(i < 2 ? steel : wood).Box(center + new Vector3(x, size.y * 0.5f, z), size);
            Solid(center + new Vector3(x, size.y * 0.5f, z), size);
        }

        Near(darkSteel).Cylinder(center + new Vector3(0f, 0.01f, reachZ - depth - 4f), 0.5f, 0.5f, 0.03f);
    }

    private void WalkUp(Vector3 foot, Vector3 plan, Vector3 front)
    {
        if (TryModel(CityBuildingKind.Street, foot, plan.x, plan.z, front)) return;

        float height = random.Next(3, 7) * 3.6f + 4f;
        Volume(foot, new Vector3(plan.x, height, plan.z), Pick(bricks));
        Far(plaster).Box(foot + Vector3.up * (height + 0.2f), new Vector3(plan.x + 0.7f, 0.5f, plan.z + 0.7f));

        bool alongX = Mathf.Abs(front.z) > 0.5f;
        float width = alongX ? plan.x : plan.z;
        float reach = (alongX ? plan.z : plan.x) * 0.5f;
        Vector3 across = alongX ? Vector3.right : Vector3.forward;
        Vector3 Size(float along, float up, float thick) => alongX
            ? new Vector3(along, up, thick)
            : new Vector3(thick, up, along);

        Vector3 face = foot + front * reach;
        Near(darkSteel).Box(face + front * 0.04f + Vector3.up * 1.7f, Size(width - 1f, 3.4f, 0.12f));
        Near(shopGlow).Box(face + front * 0.08f + Vector3.up * 1.6f + across * (width * 0.12f), Size(width * 0.55f, 2.2f, 0.12f), 0f,
            new Vector2(CityFacades.ShopWidth, 2.2f), new Vector2(random.Next(4) * 0.25f, 0f));
        Near(wood).Box(face + front * 0.1f + Vector3.up * 1.25f - across * (width * 0.32f), Size(1.1f, 2.4f, 0.12f));
        Near(Pick(awnings)).Box(face + front * 0.75f + Vector3.up * 3.1f, Size(width - 1.6f, 0.14f, 1.4f));
        if (Chance(0.6f))
        {
            Near(Pick(new[] { signAmber, signTeal, signRose })).Box(face + front * 0.12f + Vector3.up * 3.75f,
                Size(width * 0.45f, 0.5f, 0.12f));
        }

        // Rooftop water tank or air handler.
        Vector3 roof = foot + Vector3.up * (height + 0.4f);
        if (Chance(0.35f))
        {
            Near(darkSteel).Box(roof + Vector3.up * 0.8f, new Vector3(1.6f, 1.6f, 1.6f));
            Near(wood).Cylinder(roof + Vector3.up * 1.6f, 1.4f, 1.4f, 2.4f, 10);
            Near(darkSteel).Cylinder(roof + Vector3.up * 4f, 1.6f, 0f, 0.9f, 10);
        }
        else
        {
            Near(steel).Box(roof + new Vector3(1f, 0.6f, 0.8f), new Vector3(1.8f, 1.2f, 1.4f));
        }
    }

    /// <summary>Warehouses, container stacks and cranes. The last column meets the water.</summary>
    private void Harbor(Rect area, Vector3 center, bool arena, int column)
    {
        Far(plaza).Plate(area.xMin + 3.5f, area.yMin + 3.5f, area.xMax - 3.5f, area.yMax - 3.5f, CityMap.SidewalkTop + 0.02f);
        float edge = area.height * 0.5f - 10f;
        if (!arena)
        {
            Vector3 foot = center + new Vector3(Range(-4f, 4f), 0f, Chance(0.5f) ? -12f : 12f);
            Shed(foot, new Vector3(34f, 8f, 17f));
            edge = foot.z > center.z ? -10f : 10f;
        }

        // Stacks in rows. An open yard keeps them on its rim.
        for (int i = 0; i < (arena ? 8 : 5); i++)
        {
            Vector3 spot = arena
                ? center + new Vector3((i % 4 - 1.5f) * 11f, 0f, i < 4 ? -edge : edge)
                : center + new Vector3((i - 2f) * 8.6f, 0f, edge + Range(-3f, 3f));
            int high = random.Next(1, 4);
            for (int level = 0; level < high; level++)
            {
                Vector3 size = new Vector3(6.4f, 2.6f, 2.5f);
                Vector3 middle = spot + Vector3.up * (1.3f + level * 2.6f);
                float yaw = level == 0 ? 0f : Range(-3f, 3f);
                Far(Pick(containers)).Box(middle, size, yaw);
                Solid(middle, size, yaw);
            }
        }

        if (column != CityMap.Cells - 1) return;

        Vector3 crane = center + new Vector3(area.width * 0.5f - 6f, 0f, Range(-8f, 8f));
        foreach (int sz in new[] { -1, 1 })
        {
            Far(craneSteel).Box(crane + new Vector3(-2f, 12f, sz * 4f), new Vector3(0.9f, 24f, 0.9f));
            Far(craneSteel).Box(crane + new Vector3(2f, 12f, sz * 4f), new Vector3(0.9f, 24f, 0.9f));
            Solid(crane + new Vector3(0f, 12f, sz * 4f), new Vector3(5f, 24f, 1f));
        }

        Far(craneSteel).Box(crane + new Vector3(6f, 24.6f, 0f), new Vector3(44f, 1.2f, 2.4f));
        Far(darkSteel).Box(crane + new Vector3(0f, 26.5f, 0f), new Vector3(5f, 2.8f, 4f));
        Near(darkSteel).Box(crane + new Vector3(20f, 19f, 0f), new Vector3(0.12f, 10.5f, 0.12f));
        Far(beaconRed).Box(crane + new Vector3(28f, 25.5f, 0f), Vector3.one * 0.6f);
    }

    private void Shed(Vector3 foot, Vector3 size)
    {
        Volume(foot, size, Pick(sheds));
        Far(roofSlate).Roof(foot + Vector3.up * size.y, size.z + 0.8f, 2.6f, size.x + 0.8f, 90f);
        foreach (int side in new[] { -1, 1 })
        {
            for (int door = -1; door <= 1; door++)
            {
                Near(steel).Box(foot + new Vector3(door * size.x * 0.3f, 2.2f, side * (size.z * 0.5f + 0.05f)),
                    new Vector3(5f, 4.4f, 0.15f));
            }

            Near(signAmber).Box(foot + new Vector3(0f, 5.4f, side * (size.z * 0.5f + 0.1f)), new Vector3(3f, 0.3f, 0.2f));
        }
    }

    /// <summary>Lawns, crossing paths, trees and ponds.</summary>
    private void Gardens(Rect area, Vector3 center, bool arena)
    {
        float top = CityMap.SidewalkTop + 0.02f;
        Far(grass).Plate(area.xMin + 3.5f, area.yMin + 3.5f, area.xMax - 3.5f, area.yMax - 3.5f, top);
        Far(plaza).Plate(center.x - 1.6f, area.yMin + 3.5f, center.x + 1.6f, area.yMax - 3.5f, top + 0.02f);
        Far(plaza).Plate(area.xMin + 3.5f, center.z - 1.6f, area.xMax - 3.5f, center.z + 1.6f, top + 0.03f);

        bool pond = !arena && Chance(0.5f);
        if (pond)
        {
            Vector3 middle = center + new Vector3(13f, 0f, 13f);
            Far(plaster).Cylinder(middle, 7.4f, 7.2f, 0.3f, 24);
            Far(water).Cylinder(middle, 6.8f, 6.8f, 0.34f, 24);
            Solid(middle + Vector3.up * 0.15f, new Vector3(10f, 0.3f, 10f));
        }

        for (int i = 0; i < 18; i++)
        {
            Vector3 spot = new Vector3(Range(-1f, 1f) * (area.width * 0.5f - 6f), 0f,
                Range(-1f, 1f) * (area.height * 0.5f - 6f));
            bool onPath = Mathf.Abs(spot.x) < 3.4f || Mathf.Abs(spot.z) < 3.4f;
            bool inPond = pond && (spot - new Vector3(13f, 0f, 13f)).magnitude < 9.5f;
            if (onPath || inPond || (arena && spot.magnitude < 19f)) continue;

            Tree(center + spot, Range(0.9f, 1.6f));
        }

        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f;
            Vector3 along = Quaternion.Euler(0f, angle, 0f) * new Vector3(2.6f, 0f, arena ? 20f : 9f);
            Bench(center + along, angle + 90f);
        }
    }

    /// <summary>Six gabled houses with hedges, back to back.</summary>
    private void Heights(Rect area, Vector3 center)
    {
        Far(grass).Plate(area.xMin + 3.5f, area.yMin + 3.5f, area.xMax - 3.5f, area.yMax - 3.5f, CityMap.SidewalkTop + 0.02f);
        for (int i = -1; i <= 1; i++)
        {
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 foot = center + new Vector3(i * 17f, 0f, side * (area.height * 0.5f - 13f));
                House(foot, side);
                Tree(foot + new Vector3(6.6f, 0f, side * 5.5f), Range(0.8f, 1.2f));
            }
        }

        Near(leaves[0]).Box(center + Vector3.up * 0.6f, new Vector3(area.width - 10f, 1.2f, 0.7f));
        Solid(center + Vector3.up * 0.6f, new Vector3(area.width - 10f, 1.2f, 0.7f));
    }

    private void House(Vector3 foot, int side)
    {
        if (TryModel(CityBuildingKind.House, foot, 13f, 12f, new Vector3(0f, 0f, side))) return;

        Vector3 size = new Vector3(Range(9f, 11f), random.Next(1, 3) * 2.9f + 0.4f, Range(8f, 9.5f));
        Far(Chance(0.5f) ? plaster : Pick(awnings)).Box(foot + Vector3.up * (size.y * 0.5f), size);
        Solid(foot + Vector3.up * (size.y * 0.5f), size);

        bool gable = Chance(0.5f);
        Material tiles = Chance(0.5f) ? roofTile : roofSlate;
        Far(tiles).Roof(foot + Vector3.up * size.y, (gable ? size.x : size.z) + 1f, 3f, (gable ? size.z : size.x) + 1f,
            gable ? 0f : 90f);
        Near(roofTile).Box(foot + new Vector3(size.x * 0.28f, size.y + 2.4f, 0f), new Vector3(0.9f, 2.8f, 0.9f));

        float front = side * (size.z * 0.5f + 0.04f);
        Near(wood).Box(foot + new Vector3(0f, 1.1f, front), new Vector3(1.1f, 2.2f, 0.12f));
        Near(plaster).Box(foot + new Vector3(0f, 2.6f, front + side * 0.8f), new Vector3(2.4f, 0.14f, 1.7f));
        for (float y = 1.6f; y < size.y; y += 2.9f)
        {
            foreach (int x in new[] { -1, 1 })
            {
                Material pane = Chance(0.65f) ? homeGlow : darkSteel;
                Near(pane).Box(foot + new Vector3(x * size.x * 0.3f, y, front), new Vector3(1.6f, 1.3f, 0.1f));
            }
        }

        Far(pavement).Plate(foot.x - 0.8f, Mathf.Min(foot.z + front, foot.z + side * 9.5f),
            foot.x + 0.8f, Mathf.Max(foot.z + front, foot.z + side * 9.5f), CityMap.SidewalkTop + 0.04f);
    }

    /// <summary>Sawtooth workshops, tanks and chimneys.</summary>
    private void Works(Rect area, Vector3 center, bool arena)
    {
        Far(plaza).Plate(area.xMin + 3.5f, area.yMin + 3.5f, area.xMax - 3.5f, area.yMax - 3.5f, CityMap.SidewalkTop + 0.02f);
        float depth = arena ? 9f : 20f;
        Vector3 hall = center + new Vector3(0f, 0f, area.height * 0.5f - 5f - depth * 0.5f);
        Vector3 size = new Vector3(area.width - 14f, 9f, depth);
        Volume(hall, size, Pick(sheds));
        for (int i = 0; i < 4; i++)
        {
            float bay = size.x / 4f;
            Far(roofSlate).Roof(hall + new Vector3((i - 1.5f) * bay, size.y, 0f), bay, 3f, size.z, 0f, 0.9f);
        }

        Vector3 yard = center - new Vector3(0f, 0f, area.height * 0.5f - 11f);
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 tank = yard + new Vector3(side * (area.width * 0.5f - 11f), 0f, 0f);
            Far(steel).Cylinder(tank, 4f, 4f, 8f, 18);
            Far(darkSteel).Cylinder(tank + Vector3.up * 8f, 4.2f, 0.4f, 1.4f, 18);
            Solid(tank + Vector3.up * 4f, new Vector3(6.6f, 8f, 6.6f));
        }

        Vector3 stack = yard + new Vector3(0f, 0f, -1f);
        Far(bricks[0]).Cylinder(stack, 1.7f, 1.1f, 27f, 12);
        Far(beaconRed).Box(stack + Vector3.up * 27.2f, Vector3.one * 0.7f);
        Solid(stack + Vector3.up * 13f, new Vector3(2.8f, 26f, 2.8f));
        Near(steel).Box(yard + new Vector3(0f, 5f, 2f), new Vector3(area.width - 26f, 0.5f, 0.5f));
    }

    // ---------------------------------------------------------------- Scene objects

    private void Realise(BlockPlan plan)
    {
        GameObject root = new GameObject($"Block {plan.Column},{plan.Row} {CityMap.DistrictOf(plan.Column, plan.Row)}");
        root.transform.SetParent(world, false);

        CityDistrict district = CityMap.DistrictOf(plan.Column, plan.Row);
        Rect area = CityMap.Block(plan.Column, plan.Row);
        life.BeginBlock(district, new Vector3(area.center.x, 0f, area.center.y));
        List<Renderer> far = Emit(root.transform, plan.Far, true);
        List<Renderer> all = Emit(root.transform, plan.Near, true);
        all.AddRange(far);
        foreach (Renderer part in all) Enliven(part);

        LODGroup group = root.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(0.5f, all.ToArray()), new LOD(0.01f, far.ToArray()) });
        group.RecalculateBounds();

        // Turn a distance in metres into the screen height that LODGroup wants, for a 65 degree camera.
        float height = group.size / (2f * DetailDistance * 0.637f) * QualitySettings.lodBias;
        group.SetLODs(new[]
        {
            new LOD(Mathf.Clamp(height, 0.05f, 0.95f), all.ToArray()),
            new LOD(0.01f, far.ToArray())
        });

        foreach (Placed placed in plan.Models) Place(root.transform, placed);

        GameObject solids = new GameObject("Solids");
        solids.transform.SetParent(root.transform, false);
        foreach (Blocker solid in plan.Solids) AddCollider(solids, solid);
    }

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    /// <summary>Hands the parts that can wither to DistrictLife.</summary>
    private void Enliven(Renderer part)
    {
        Material material = part.sharedMaterial;
        if (System.Array.IndexOf(leaves, material) >= 0) life.AddCrown(part, material.GetColor("_BaseColor"), deadCrown);
        else if (material == deadLeaves) life.AddDeadCrown(part);
        else if (material == grass) life.AddGrass(part, material.GetColor("_BaseColor"), deadGrass);
        else if (material == lampHead || material == shopGlow || material == homeGlow) life.AddGlow(part, material.GetColor(EmissionId));
    }

    private static void Place(Transform parent, Placed placed)
    {
        Quaternion turn = Quaternion.Euler(0f, placed.Yaw, 0f);
        GameObject go = Object.Instantiate(placed.Building.prefab, parent);
        go.transform.SetPositionAndRotation(placed.Foot - turn * (placed.Building.pivot * placed.Scale), turn);
        go.transform.localScale *= placed.Scale;

        if (go.GetComponentInChildren<LODGroup>(true) == null)
        {
            LODGroup group = go.AddComponent<LODGroup>();   // At least skip it when it is a speck.
            group.SetLODs(new[] { new LOD(0.02f, go.GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
        }

        if (go.GetComponentInChildren<Collider>(true) == null)
        {
            BoxCollider box = go.AddComponent<BoxCollider>();   // Local space, so it follows the scale.
            box.center = placed.Building.pivot + Vector3.up * (placed.Building.size.y * 0.5f);
            box.size = placed.Building.size;
        }
    }

    /// <summary>Upright boxes share one object. Turned ones need their own transform.</summary>
    private static void AddCollider(GameObject host, Blocker solid)
    {
        if (Mathf.Abs(solid.Yaw) < 0.01f)
        {
            BoxCollider box = host.AddComponent<BoxCollider>();
            box.center = solid.Center;
            box.size = solid.Size;
            return;
        }

        GameObject turned = new GameObject("Turned");
        turned.transform.SetParent(host.transform, false);
        turned.transform.SetPositionAndRotation(solid.Center, Quaternion.Euler(0f, solid.Yaw, 0f));
        turned.AddComponent<BoxCollider>().size = solid.Size;
    }

    private List<Renderer> Emit(Transform parent, Dictionary<Material, MeshSink> layer, bool shadows)
    {
        List<Renderer> result = new List<Renderer>();
        foreach (KeyValuePair<Material, MeshSink> part in layer)
        {
            Mesh mesh = part.Value.ToMesh(part.Key.name);
            mesh.UploadMeshData(true);
            owned.Add(mesh);
            GameObject go = new GameObject(part.Key.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer view = go.GetComponent<MeshRenderer>();
            view.sharedMaterial = part.Key;
            view.shadowCastingMode = shadows && !flat.Contains(part.Key) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            result.Add(view);
        }

        return result;
    }

    private void BuildGround()
    {
        // One floor in four pieces around the core, which has its own.
        const float e = CityMap.Extent;
        const float c = CityMap.CoreHalf;
        GameObject floor = new GameObject("Floor");
        floor.transform.SetParent(world, false);
        AddCollider(floor, new Blocker(new Vector3(-(e + c) * 0.5f, -1f, 0f), new Vector3(e - c, 2f, e * 2f), 0f));
        AddCollider(floor, new Blocker(new Vector3((e + c) * 0.5f, -1f, 0f), new Vector3(e - c, 2f, e * 2f), 0f));
        AddCollider(floor, new Blocker(new Vector3(0f, -1f, -(e + c) * 0.5f), new Vector3(c * 2f, 2f, e - c), 0f));
        AddCollider(floor, new Blocker(new Vector3(0f, -1f, (e + c) * 0.5f), new Vector3(c * 2f, 2f, e - c), 0f));
    }

    private void BuildRoads()
    {
        block = new BlockPlan();
        const float e = CityMap.Extent;
        const float r = CityMap.RoadHalf;
        const float c = CityMap.CoreHalf;
        MeshSink tar = Far(asphalt);

        foreach (float line in CityMap.Lines)
        {
            if (line == 0f)
            {
                tar.Plate(-r, c, r, e, 0f);
                tar.Plate(-r, -e, r, -c, 0f);
            }
            else
            {
                tar.Plate(line - r, -e, line + r, e, 0f);
            }

            // East-west roads fill the gaps between the north-south ones.
            for (int i = 0; i < CityMap.Cells; i++)
            {
                float from = CityMap.Lines[i] + r;
                float to = CityMap.Lines[i + 1] - r;
                bool throughCore = line == 0f && from > -c - 1f && to < c + 1f;
                if (throughCore) continue;

                tar.Plate(from, line - r, to, line + r, 0f);
                Markings(from, to, line, true);
            }

            for (int i = 0; i < CityMap.Cells; i++)
            {
                float from = CityMap.Lines[i] + r;
                float to = CityMap.Lines[i + 1] - r;
                bool throughCore = line == 0f && from > -c - 1f && to < c + 1f;
                if (!throughCore) Markings(from, to, line, false);
            }
        }

        // Puddles only show when it rains.
        for (int i = 0; i < 170; i++)
        {
            float line = Pick(CityMap.Lines);
            float along = Range(-e, e);
            Vector3 spot = Chance(0.5f)
                ? new Vector3(line + Range(-5f, 5f), 0.004f, along)
                : new Vector3(along, 0.004f, line + Range(-5f, 5f));
            if (!CityMap.InCore(spot)) Near(puddle).Cylinder(spot, Range(0.7f, 1.9f), 0.6f, 0.005f, 14);
        }

        GameObject root = new GameObject("Roads");
        root.transform.SetParent(world, false);
        Emit(root.transform, block.Far, false);
        Emit(root.transform, block.Near, false);
    }

    private void Markings(float from, float to, float line, bool alongX)
    {
        void Paint(Material paint, float a, float b, float side, float halfWidth)
        {
            if (alongX) Near(paint).Plate(a, line + side - halfWidth, b, line + side + halfWidth, 0.012f);
            else Near(paint).Plate(line + side - halfWidth, a, line + side + halfWidth, b, 0.012f);
        }

        Paint(paintYellow, from + 6f, to - 6f, -0.18f, 0.06f);
        Paint(paintYellow, from + 6f, to - 6f, 0.18f, 0.06f);
        for (float dash = from + 7f; dash < to - 9f; dash += 6f)
        {
            Paint(paintWhite, dash, dash + 3f, -3.5f, 0.07f);
            Paint(paintWhite, dash, dash + 3f, 3.5f, 0.07f);
        }

        // Zebra crossings at both ends.
        for (float stripe = -5.6f; stripe <= 5.7f; stripe += 1.4f)
        {
            Paint(paintWhite, from + 1f, from + 4f, stripe, 0.35f);
            Paint(paintWhite, to - 4f, to - 1f, stripe, 0.35f);
        }
    }

    /// <summary>Open water to the east, low hills of buildings on the other sides, and the city limits.</summary>
    private void BuildHorizon()
    {
        block = new BlockPlan();
        const float e = CityMap.Extent;
        const float r = CityMap.RoadHalf;
        Far(water).Plate(e + 5f, -900f, 1400f, 900f, -1.4f);
        Far(pavement).Box(new Vector3(e + 2.5f, -0.6f, 0f), new Vector3(5f, 1.2f, e * 2f));
        Far(grass).Plate(-900f, -900f, -e, 900f, -0.05f);
        Far(grass).Plate(-e, -900f, e + 5f, -e, -0.05f);

        for (int i = 0; i < 90; i++)
        {
            float along = Range(-e, e);
            float away = Range(e + 40f, e + 170f);
            Vector3 size = new Vector3(Range(16f, 34f), Range(4f, 15f) * 3.6f, Range(16f, 34f));
            Vector3 foot = i % 3 == 0 ? new Vector3(-away, 0f, along) : new Vector3(along, 0f, i % 3 == 1 ? away : -away);
            Vector2 bay = new Vector2(random.Next(8), random.Next(8)) / 8f;
            if (foot.z > e && Mathf.Abs(foot.x) < 300f) continue;                             // The palace and the way to it.
            if (foot.x < -e && Mathf.Abs(foot.z) < GardenHalf + 40f) continue;                 // And his garden here.
            Far(skyline).Box(foot + Vector3.up * (size.y * 0.5f), size, 0f, CityFacades.Tile, bay);
        }

        GameObject root = new GameObject("Horizon");
        root.transform.SetParent(world, false);
        Emit(root.transform, block.Far, false);

        // Tall enough that fliers cannot leave by accident.
        GameObject limits = new GameObject("City Limits");
        limits.transform.SetParent(world, false);
        foreach (int side in new[] { -1, 1 })
        {
            if (side > 0) AddCollider(limits, new Blocker(new Vector3(e + 0.5f, 120f, 0f), new Vector3(1f, 250f, e * 2f + r), 0f));
            if (side < 0) AddCollider(limits, new Blocker(new Vector3(0f, 120f, side * (e + 0.5f)), new Vector3(e * 2f + r, 250f, 1f), 0f));
        }
    }
}

/// <summary>
/// Hundreds of lamps, a fixed number of real lights. The pool moves to the lamps nearest the camera,
/// so night costs the same everywhere in the city.
/// </summary>
public sealed class CityLightPool : MonoBehaviour
{
    private const int Count = 20;
    private const float Reach = 75f;
    private const float Brightness = 36f;

    private readonly List<int> order = new List<int>();
    private Light[] pool;
    private int[] assigned;
    private Vector3[] lamps = new Vector3[0];
    private float nextSort;
    private int faulty = -1;

    public void Initialise(IReadOnlyList<Vector3> positions)
    {
        lamps = new Vector3[positions.Count];
        for (int i = 0; i < lamps.Length; i++) lamps[i] = positions[i];

        pool = new Light[Count];
        assigned = new int[Count];
        for (int i = 0; i < Count; i++)
        {
            Light light = new GameObject("PooledLamp").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.68f, 0.38f);
            light.range = 19f;
            light.shadows = LightShadows.None;
            light.intensity = 0f;
            pool[i] = light;
            assigned[i] = -1;
        }

        // One lamp in the back streets has a loose wire.
        float best = float.MaxValue;
        for (int i = 0; i < lamps.Length; i++)
        {
            float distance = (lamps[i] - CityMap.OldTownCourt).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                faulty = i;
            }
        }
    }

    private void Update()
    {
        Camera view = Camera.main;
        if (pool == null || view == null) return;

        if (Time.unscaledTime >= nextSort)
        {
            nextSort = Time.unscaledTime + 0.3f;
            Assign(view.transform.position);
        }

        bool night = CityClock.IsNight;
        for (int i = 0; i < pool.Length; i++)
        {
            float wanted = 0f;
            if (night && assigned[i] >= 0)
            {
                // Fade with distance, so a light never pops when it is handed to another lamp.
                float distance = Vector3.Distance(pool[i].transform.position, view.transform.position);
                wanted = Brightness * Mathf.Clamp01((Reach - distance) / 25f);
                if (DistrictLife.Instance != null) wanted *= DistrictLife.Instance.LampStrength(pool[i].transform.position);
                if (assigned[i] == faulty && Mathf.PerlinNoise(Time.time * 9f, 0.5f) < 0.42f) wanted *= 0.08f;
            }

            pool[i].intensity = assigned[i] == faulty ? wanted
                : Mathf.MoveTowards(pool[i].intensity, wanted, Brightness * 2f * Time.deltaTime);
            pool[i].enabled = pool[i].intensity > 0.01f;
        }
    }

    private void Assign(Vector3 eye)
    {
        order.Clear();
        for (int i = 0; i < lamps.Length; i++)
        {
            if ((lamps[i] - eye).sqrMagnitude < Reach * Reach) order.Add(i);
        }

        order.Sort((a, b) => (lamps[a] - eye).sqrMagnitude.CompareTo((lamps[b] - eye).sqrMagnitude));
        if (order.Count > Count) order.RemoveRange(Count, order.Count - Count);

        // Keep lights that are still wanted where they are; move only the spare ones.
        for (int i = 0; i < Count; i++)
        {
            if (!order.Remove(assigned[i])) assigned[i] = -1;
        }

        for (int i = 0; i < Count && order.Count > 0; i++)
        {
            if (assigned[i] >= 0) continue;

            assigned[i] = order[0];
            order.RemoveAt(0);
            pool[i].transform.position = lamps[assigned[i]];
            pool[i].intensity = 0f;
        }
    }
}
