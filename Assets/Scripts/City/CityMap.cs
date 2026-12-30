using System.Collections.Generic;
using UnityEngine;

public enum CityDistrict { Core, Uptown, OldTown, Harbor, Gardens, Heights, Works }

/// <summary>
/// The one description of the whole city: road lines, blocks, districts and story places.
/// The builder, map, minimap, traffic, citizens and quests all read this, so they cannot disagree.
/// The original street (the core) fills the four middle cells.
/// </summary>
public static class CityMap
{
    public const float Extent = 364f;      // Half the width of the city, in metres.
    public const float RoadHalf = 7f;
    public const float CoreHalf = 70f;
    public const float SidewalkTop = 0.15f;
    public const int Cells = 10;

    /// <summary>Road centre lines, the same on X and Z.</summary>
    public static readonly float[] Lines = { -357f, -287f, -217f, -147f, -77f, 0f, 77f, 147f, 217f, 287f, 357f };

    // One letter per block. The first row is the north edge, the first column the west edge.
    private static readonly string[] Plan =
    {
        "HHHGGGUUBB",
        "HHHGGGUUBB",
        "HHHGGUUUBB",
        "HHOOUUUUBB",
        "HHOOccUUBB",
        "HHOOccUUBB",
        "HHOOOOUWBB",
        "HHOOOWWWBB",
        "HHHWWWWWBB",
        "HHHWWWWWBB"
    };

    // Story places. Each one is the middle of an open block (see IsArena).
    public static readonly Vector3 HarborYard = new Vector3(252f, 0.25f, 112f);
    public static readonly Vector3 ParkGreen = new Vector3(-38.5f, 0.25f, 182f);
    public static readonly Vector3 OldTownCourt = new Vector3(-112f, 0.25f, -112f);
    public static readonly Vector3 CivicSquare = new Vector3(38.5f, 0.25f, 112f);
    public static readonly Vector3 BreachYard = new Vector3(38.5f, 0.25f, -252f);
    public static readonly Vector3 BackLot = new Vector3(-182f, 0.25f, 38.5f);

    private static readonly Vector3[] Arenas =
        { HarborYard, ParkGreen, OldTownCourt, CivicSquare, BreachYard, BackLot };

    public static bool InCore(Vector3 position)
    {
        return Mathf.Abs(position.x) <= CoreHalf && Mathf.Abs(position.z) <= CoreHalf;
    }

    /// <summary>The block between the roads. Y of the rect is world Z.</summary>
    public static Rect Block(int column, int row)
    {
        return Rect.MinMaxRect(Lines[column] + RoadHalf, Lines[row] + RoadHalf,
            Lines[column + 1] - RoadHalf, Lines[row + 1] - RoadHalf);
    }

    public static CityDistrict DistrictOf(int column, int row)
    {
        switch (Plan[Cells - 1 - row][column])
        {
            case 'U': return CityDistrict.Uptown;
            case 'O': return CityDistrict.OldTown;
            case 'B': return CityDistrict.Harbor;
            case 'G': return CityDistrict.Gardens;
            case 'H': return CityDistrict.Heights;
            case 'W': return CityDistrict.Works;
            default: return CityDistrict.Core;
        }
    }

    public static bool IsArena(int column, int row)
    {
        Rect block = Block(column, row);
        foreach (Vector3 arena in Arenas)
        {
            if (block.Contains(new Vector2(arena.x, arena.z))) return true;
        }

        return false;
    }

    /// <summary>Which road interval a coordinate falls in, clamped to the city.</summary>
    public static int CellIndex(float coordinate)
    {
        for (int i = 1; i < Lines.Length - 1; i++)
        {
            if (coordinate < Lines[i]) return i - 1;
        }

        return Cells - 1;
    }

    public static CityDistrict DistrictAt(Vector3 position)
    {
        return InCore(position)
            ? CityDistrict.Core
            : DistrictOf(CellIndex(position.x), CellIndex(position.z));
    }

    public static string DistrictName(Vector3 position)
    {
        if (position.x < -Extent - 6f) return "The King's Garden";
        if (position.z > Extent + 6f) return position.z < Extent + 66f ? "The Petition Square" : position.z < 562f ? "The Court of Columns" : "The King's Stair";

        switch (DistrictAt(position))
        {
            case CityDistrict.Uptown: return "Uptown";
            case CityDistrict.OldTown: return "Old Town";
            case CityDistrict.Harbor: return "Beacon Docks";
            case CityDistrict.Gardens: return "Lantern Park";
            case CityDistrict.Heights: return "West Heights";
            case CityDistrict.Works: return "Foundry Works";
            default:
                return position.z < -25f ? "Cloud Cup Plaza"
                    : position.z < 15f ? "Downtown Vesper"
                    : position.z < 45f ? "Arcade Row"
                    : "North Row";
        }
    }

    public static bool OnRoad(float x, float z)
    {
        if (Mathf.Abs(x) < CoreHalf && Mathf.Abs(z) < CoreHalf) return Mathf.Abs(x) <= RoadHalf;

        foreach (float line in Lines)
        {
            if (Mathf.Abs(x - line) <= RoadHalf || Mathf.Abs(z - line) <= RoadHalf) return true;
        }

        return false;
    }

    /// <summary>A stretch of pavement whose middle is within the given distances of a point.</summary>
    public static bool TryFindSidewalk(Vector3 near, float minimum, float maximum, out Vector3 from, out Vector3 to)
    {
        const float inset = 2f;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * maximum;
            int column = CellIndex(near.x + offset.x);
            int row = CellIndex(near.z + offset.y);
            if (DistrictOf(column, row) == CityDistrict.Core)
            {
                // The core has pavement beside its one street only. The park sits west of z = 2.
                bool east = Random.value < 0.5f;
                from = new Vector3(east ? 9f : -9f, SidewalkTop, east ? -60f : 2f);
                to = new Vector3(from.x, SidewalkTop, 60f);
            }
            else
            {
                Rect block = Block(column, row);
                float west = block.xMin + inset, eastSide = block.xMax - inset;
                float south = block.yMin + inset, north = block.yMax - inset;
                bool alongX = Random.value < 0.5f;
                bool low = Random.value < 0.5f;
                from = alongX ? new Vector3(west, SidewalkTop, low ? south : north)
                    : new Vector3(low ? west : eastSide, SidewalkTop, south);
                to = alongX ? new Vector3(eastSide, SidewalkTop, from.z) : new Vector3(from.x, SidewalkTop, north);
            }

            Vector3 middle = (from + to) * 0.5f;
            middle.y = near.y;
            float distance = Vector3.Distance(middle, near);
            if (distance >= minimum && distance <= maximum) return true;
        }

        from = to = default;
        return false;
    }

    /// <summary>
    /// Closed driving loops for the whole city. They are nested rings, one in each direction,
    /// so no two of them ever cross and traffic cannot lock up at a junction.
    /// </summary>
    public static List<Vector3[]> TrafficLoops()
    {
        const float lane = 1.9f;
        List<Vector3[]> loops = new List<Vector3[]>();
        for (int i = 6; i < Lines.Length; i++)
        {
            float outer = Lines[i] + lane;
            float inner = Lines[i] - lane;
            loops.Add(new[]
            {
                new Vector3(outer, 0f, -outer), new Vector3(outer, 0f, outer),
                new Vector3(-outer, 0f, outer), new Vector3(-outer, 0f, -outer)
            });
            loops.Add(new[]
            {
                new Vector3(-inner, 0f, -inner), new Vector3(-inner, 0f, inner),
                new Vector3(inner, 0f, inner), new Vector3(inner, 0f, -inner)
            });
        }

        return loops;
    }

    /// <summary>Where the current chapter happens, for the waypoint, minimap and city map.</summary>
    public static bool TryGetObjective(QuestAndStoryManager quests, out Vector3 position)
    {
        position = default;
        if (quests == null || quests.StoryComplete) return false;

        switch (quests.ChapterNumber)
        {
            case 1: position = new Vector3(8.5f, 0.2f, -44f); break;
            case 2: position = HarborYard; break;
            case 3: position = new Vector3(8.5f, 0.2f, -14f); break;
            case 4: position = ParkGreen; break;
            case 5: position = new Vector3(-8.5f, 0.2f, -46f); break;
            case 6: position = OldTownCourt; break;
            case 7: position = CivicSquare; break;
            default: position = HarborYard; break;
        }

        return true;
    }

    // ---------------------------------------------------------------- Map picture

    private static Texture2D picture;
    private static Texture2D wide;

    /// <summary>Half the width of the wide picture, which also holds the garden and the way to the palace.</summary>
    public const float Beyond = 660f;

    /// <summary>The city and what lies around it, for the small map.</summary>
    public static Texture2D Surroundings
    {
        get
        {
            if (wide != null) return wide;
            const int size = 1024;
            wide = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "CityMapWide", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float wx = ((x + 0.5f) / size * 2f - 1f) * Beyond, wz = ((y + 0.5f) / size * 2f - 1f) * Beyond;
                    pixels[y * size + x] = Mathf.Abs(wx) <= Extent && Mathf.Abs(wz) <= Extent ? Shade(wx, wz) : Outside(wx, wz);
                }
            }

            wide.SetPixels32(pixels);
            wide.Apply(true, false);
            return wide;
        }
    }

    /// <summary>Square, water, wall, court and stair to the north; walls, channel and pool of the garden to the west; earth and sea.</summary>
    private static Color Outside(float x, float z)
    {
        Color earth = new Color(0.060f, 0.056f, 0.046f), stone = new Color(0.235f, 0.205f, 0.165f), wall = new Color(0.46f, 0.37f, 0.25f), pool = new Color(0.030f, 0.055f, 0.070f), path = new Color(0.10f, 0.085f, 0.07f);
        float u = z - Extent, side = Mathf.Abs(x);
        if (u > 0f)
        {
            if (u < 38f) return side < 3.4f ? path : side < 57f ? stone : side < 60f ? wall : earth;
            if (u < 66f) return side < 9.5f ? side < 3.4f ? path : side > 7.6f ? wall : stone : side < 236f ? pool : earth;
            if (u < 82f) return side < 6f ? path : side < 30f ? wall : u > 69f && u < 77f && side < 236f ? wall : side < 92f && u > 76f ? stone : earth;
            if (side > 92f && side < 97f && u < 237f) return wall;
            if (u < 197f) return side < 92f ? side < 7.5f && u > 92f && u < 162f ? pool : side < 16.4f && side > 12.4f ? path : stone : earth;
            if (side < 252f - (u - 200f) * 0.1f)
            {
                float step = Mathf.Repeat(u - 226f, 56f);
                return side < 24f ? stone : step < 4f ? wall : Color.Lerp(new Color(0.12f, 0.072f, 0.055f), new Color(0.22f, 0.11f, 0.07f), Mathf.Clamp01((u - 226f) / 280f));
            }

            return earth;
        }

        if (x > Extent) return pool;
        float g = -392f - x, v = Mathf.Abs(z);
        if (x < -Extent)
        {
            if (g < 0f) return v < RoadHalf ? path : earth;
            if (g < 236f && v < 82f)
            {
                if (v > 79f || g < 2f && v > 9f || g > 234f) return wall;
                float heart = (g - 118f) * (g - 118f) + v * v;
                if (heart < 190f) return pool;
                if (v < 3f || Mathf.Abs(g - 118f) < 3f) return pool;
                return v < 9.5f || Mathf.Abs(g - 118f) < 9f || heart < 540f ? stone : new Color(0.075f, 0.105f, 0.055f);
            }
        }

        return earth;
    }

    /// <summary>North-up picture of the city, shared by the minimap and the full map.</summary>
    public static Texture2D Picture
    {
        get
        {
            if (picture != null) return picture;

            const int size = 512;
            picture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "CityMap",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = Shade(((x + 0.5f) / size * 2f - 1f) * Extent,
                        ((y + 0.5f) / size * 2f - 1f) * Extent);
                }
            }

            picture.SetPixels32(pixels);
            picture.Apply(true, false);
            return picture;
        }
    }

    /// <summary>World position to 0..1 across the picture.</summary>
    public static Vector2 ToUv(Vector3 world)
    {
        return new Vector2(world.x / Extent * 0.5f + 0.5f, world.z / Extent * 0.5f + 0.5f);
    }

    public static Color DistrictColor(CityDistrict district)
    {
        switch (district)
        {
            case CityDistrict.Uptown: return new Color(0.150f, 0.146f, 0.138f);
            case CityDistrict.OldTown: return new Color(0.205f, 0.150f, 0.112f);
            case CityDistrict.Harbor: return new Color(0.112f, 0.142f, 0.132f);
            case CityDistrict.Gardens: return new Color(0.128f, 0.150f, 0.098f);
            case CityDistrict.Heights: return new Color(0.168f, 0.152f, 0.142f);
            case CityDistrict.Works: return new Color(0.196f, 0.152f, 0.090f);
            default: return new Color(0.235f, 0.196f, 0.142f);
        }
    }

    private static Color Shade(float x, float z)
    {
        if (OnRoad(x, z)) return new Color(0.032f, 0.027f, 0.022f);

        int column = CellIndex(x);
        int row = CellIndex(z);
        CityDistrict district = DistrictOf(column, row);
        Color color = DistrictColor(district);
        if (district == CityDistrict.Core) return color;

        // A lighter rim reads as pavement; open story blocks stay brighter.
        Rect block = Block(column, row);
        float edge = Mathf.Min(Mathf.Min(x - block.xMin, block.xMax - x), Mathf.Min(z - block.yMin, block.yMax - z));
        if (edge < 3f) return Color.Lerp(color, new Color(0.62f, 0.50f, 0.32f), 0.34f);
        return IsArena(column, row) ? Color.Lerp(color, new Color(0.62f, 0.50f, 0.32f), 0.2f) : color;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        picture = null;
        wide = null;
    }
}

public static class CityMapPoints
{
    /// <summary>A point of the plan, on the ground.</summary>
    public static Vector3 ToGround(this Vector2 plan) => new Vector3(plan.x, 0f, plan.y);
}
