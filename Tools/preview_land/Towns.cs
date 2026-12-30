using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The plan of every town and village outside Vesper: streets that follow river, shore and slope, lanes that grew out of them,
/// and the plots that were left between. Pure arithmetic, always the same. HouseMaker turns a plan into walls and roofs.
/// No two places share a rule for how they grew, and no two houses share a seed.
/// </summary>
public static class Towns
{
    public enum Ways { High, Street, Lane, Stair, Path }

    public enum Built { Tenement, Shop, Warehouse, Works, Villa, Terrace, MudHouse, Cottage, Tarred, Longhouse, Dome, Barn, Landmark }

    public enum Kind
    {
        Lamp, Tree, Cypress, Pine, Birch, Willow, Bush, Hedge, Wall, Rail, Stall, Cart, Barrels, Crates, Bench, Well, Fountain, Boat, Nets, Woodpile, Washing, Pots, Bridge, Pier, Retaining, Steps, Post, Hay, Kiln,
        Statue, Rock, Field, Arch
    }

    public sealed class Street
    {
        public Vector2[] Line;
        public float Half;
        public Ways Kind;
    }

    public sealed class House
    {
        public int Number;
        public Built Kind;
        public Vector2 Front, Out;                  // Middle of the front wall, and the way it looks.
        public float Wide, Deep, Floor, Lowest;     // Level of the ground floor, and the lowest ground under the house.
        public bool Left, Right;                    // A neighbour's wall stands against this side.
        public int Storeys;
        public uint Seed;
        public string Name;                         // Landmarks only.
        public Vector2 Side => new Vector2(-Out.y, Out.x);
        public Vector2 Middle => Front - Out * (Deep * 0.5f);
    }

    public struct Thing
    {
        public Kind Kind;
        public Vector3 At, To;
        public float Yaw, Size;
        public uint Seed;
    }

    public sealed class Plan
    {
        public string Id, Name;
        public Vector2 Center;
        public float Radius;
        public readonly List<Street> Streets = new List<Street>();
        public readonly List<House> Houses = new List<House>();
        public readonly List<Thing> Things = new List<Thing>();
        internal Soil Soil;
        internal Dice Dice;
        internal Land.Grid Ground;

        public float Level(Vector2 p) => Ground.At(p.x, p.y);
        public Surface At(Vector2 p) => Soil.At(p);
    }

    public enum Surface : byte { Free, Street, House, Yard, Water, Green, Square }

    public struct Dice
    {
        private uint s;
        public Dice(uint seed) => s = seed * 2654435761u + 0x9E3779B9u;

        public uint Bits()
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            return s;
        }

        public float Next() => (Bits() & 0xffffff) / 16777216f;
        public float Range(float a, float b) => a + (b - a) * Next();
        public int Pick(int count) => (int)(Next() * count);
        public bool Chance(float p) => Next() < p;
        public float Sway(float width) => (Next() + Next() - 1f) * width;
    }

    /// <summary>What lies on every square metre of a town, and how near the nearest street is.</summary>
    internal sealed class Soil
    {
        public readonly int Count;
        public readonly Vector2 Corner;
        public readonly Surface[] What;
        public readonly float[] Near;               // Metres to the middle of the nearest street.
        public readonly short[] Whose;

        public Soil(Vector2 center, float radius)
        {
            Count = Mathf.CeilToInt(radius * 2f) + 2;
            Corner = center - new Vector2(Count * 0.5f, Count * 0.5f);
            What = new Surface[Count * Count];
            Near = new float[Count * Count];
            Whose = new short[Count * Count];
            for (int i = 0; i < Near.Length; i++)
            {
                Near[i] = 999f;
                Whose[i] = -1;
            }
        }

        public int Index(Vector2 p)
        {
            int i = Mathf.FloorToInt(p.x - Corner.x), j = Mathf.FloorToInt(p.y - Corner.y);
            return i < 0 || j < 0 || i >= Count || j >= Count ? -1 : j * Count + i;
        }

        public Surface At(Vector2 p)
        {
            int k = Index(p);
            return k < 0 ? Surface.Water : What[k];
        }

        public void Disc(Vector2 p, float reach, Action<int, float> visit)
        {
            int i0 = Mathf.Max(0, Mathf.FloorToInt(p.x - reach - Corner.x)), i1 = Mathf.Min(Count - 1, Mathf.FloorToInt(p.x + reach - Corner.x));
            int j0 = Mathf.Max(0, Mathf.FloorToInt(p.y - reach - Corner.y)), j1 = Mathf.Min(Count - 1, Mathf.FloorToInt(p.y + reach - Corner.y));
            for (int j = j0; j <= j1; j++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    float dx = Corner.x + i + 0.5f - p.x, dy = Corner.y + j + 0.5f - p.y, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= reach) visit(j * Count + i, d);
                }
            }
        }

        /// <summary>Every cell under a turned box. Out is its forward, from the middle of the front edge backwards.</summary>
        public bool Box(Vector2 front, Vector2 outward, float wide, float deep, float inset, Func<int, bool> visit)
        {
            Vector2 side = new Vector2(-outward.y, outward.x);
            for (float v = inset; v <= deep - inset + 0.01f; v += 0.7f)
            {
                for (float u = -wide * 0.5f + inset; u <= wide * 0.5f - inset + 0.01f; u += 0.7f)
                {
                    int k = Index(front - outward * v + side * u);
                    if (k < 0 || !visit(k)) return false;
                }
            }

            return true;
        }
    }

    /// <summary>How a place grew.</summary>
    internal sealed class Habit
    {
        public float Every = 30f, Wander = 0.5f, Gap = 20f, LaneHalf = 1.7f, Longest = 130f, Shortest = 24f, Climb = 0.22f;
        public int Rounds = 3;
        public float WideFrom = 6f, WideTo = 11f, DeepFrom = 8f, DeepTo = 13f, Joined = 0.9f, Between = 2.4f, Setback = 0.4f, Crooked = 0.03f;
        public int Low = 2, High = 4;
        public float Garden;                        // A garden all round: metres.
        public Func<Dice, Ways, Vector2, Built> Kind;
    }

    private static List<Plan> all;

    public static readonly (string id, string name, float x, float z, float radius)[] Villages =
    {
        ("ashfold", "Ashfold", -1335f, -418f, 120f),            // Timber and thatch in the great forest.
        ("millgorge", "Millgorge", 905f, -205f, 110f),          // Stone houses hung over the gorge, a mill on the water.
        ("reedmere", "Reedmere", 1040f, -2395f, 150f),          // A green with a pond, barns and fields.
        ("greywater", "Greywater", -790f, -3560f, 130f),        // Tarred boards, nets and boats.
        ("lastlamp", "Last Lamp", -452f, -3780f, 90f),          // The lighthouse and those who keep it.
        ("kilnhollow", "Kiln Hollow", 2150f, -3035f, 130f)      // Mud domes and wind towers among the red hills.
    };

    /// <summary>All places, made once. The ground is brought to meet the streets, so call this before the terrain is built.</summary>
    public static List<Plan> All(Land.Grid ground)
    {
        if (all != null && all[0].Ground == ground) return all;

        all = new List<Plan> { Tallow(ground), Merrow(ground), Pelleh(ground) };
        foreach ((string id, string name, float x, float z, float radius) in Villages) all.Add(Village(ground, id, name, new Vector2(x, z), radius));
        int number = 0;
        foreach (Plan plan in all)
        {
            foreach (House house in plan.Houses)
            {
                house.Number = ++number;
                house.Seed = (uint)(number * 7919 + 13) * 2246822519u;
            }
        }

        return all;
    }

    // ---------------------------------------------------------------- Tools

    private static Plan Begin(Land.Grid ground, string id, string name, Vector2 center, float radius, uint seed)
    {
        Plan plan = new Plan { Id = id, Name = name, Center = center, Radius = radius, Ground = ground, Soil = new Soil(center, radius + 30f), Dice = new Dice(seed) };
        Soil soil = plan.Soil;
        for (int j = 0; j < soil.Count; j++)
        {
            for (int i = 0; i < soil.Count; i++)
            {
                float x = soil.Corner.x + i + 0.5f, z = soil.Corner.y + j + 0.5f;
                float water = ground.Water[ground.Index(x, z)];
                if (water > -900f && ground.At(x, z) < water + 0.7f) soil.What[j * soil.Count + i] = Surface.Water;
            }
        }

        return plan;
    }

    private static Vector2[] Smooth(float every, params float[] v)
    {
        Vector3[] p = new Vector3[v.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new Vector3(v[i * 2], v[i * 2 + 1], 0f);
        return Flat(Land.Curve(p, every));
    }

    private static Vector2[] Flat(Vector3[] p)
    {
        Vector2[] line = new Vector2[p.Length];
        for (int i = 0; i < p.Length; i++) line[i] = new Vector2(p[i].x, p[i].y);
        return line;
    }

    private static Street Lay(Plan plan, Vector2[] line, float half, Ways kind, bool overWater = false)
    {
        Street street = new Street { Line = line, Half = half, Kind = kind };
        short mine = (short)plan.Streets.Count;
        plan.Streets.Add(street);
        Soil soil = plan.Soil;
        for (int i = 0; i < line.Length - 1; i++)
        {
            float length = Vector2.Distance(line[i], line[i + 1]);
            for (float t = 0f; t < length; t += 0.8f)
            {
                Vector2 p = Vector2.Lerp(line[i], line[i + 1], t / Mathf.Max(0.01f, length));
                soil.Disc(p, 34f, (k, d) =>
                {
                    if (d < soil.Near[k])
                    {
                        soil.Near[k] = d;
                        soil.Whose[k] = mine;
                    }

                    if (d < half && (soil.What[k] == Surface.Free || soil.What[k] == Surface.Yard)) soil.What[k] = Surface.Street;
                });
            }
        }

        return street;
    }

    private static Vector2 Along(Vector2[] line, int i) => (line[Mathf.Min(line.Length - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized;

    private static Vector2 Turn(Vector2 v, float radians)
    {
        float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    /// <summary>Lanes leave the streets, wander, and end in another street or in a yard.</summary>
    private static void Grow(Plan plan, Habit habit)
    {
        Dice dice = plan.Dice;
        for (int round = 0; round < habit.Rounds; round++)
        {
            int count = plan.Streets.Count;
            for (int s = 0; s < count; s++)
            {
                Street from = plan.Streets[s];
                if (from.Kind == Ways.Stair || from.Kind == Ways.Path) continue;
                float walked = 0f, next = dice.Range(6f, habit.Every);
                for (int i = 1; i < from.Line.Length - 1; i++)
                {
                    walked += Vector2.Distance(from.Line[i], from.Line[i - 1]);
                    if (walked < next) continue;
                    next = walked + dice.Range(habit.Every * 0.6f, habit.Every * 1.5f);
                    float side = dice.Chance(0.5f) ? 1f : -1f;
                    Vector2 along = Along(from.Line, i), off = new Vector2(-along.y, along.x) * side;
                    Lane(plan, habit, ref dice, from.Line[i], Turn(off, dice.Sway(0.5f)), s, round);
                    if (dice.Chance(0.35f)) Lane(plan, habit, ref dice, from.Line[i], Turn(-off, dice.Sway(0.5f)), s, round);
                }
            }
        }

        plan.Dice = dice;
    }

    private static void Lane(Plan plan, Habit habit, ref Dice dice, Vector2 start, Vector2 heading, int parent, int round)
    {
        Soil soil = plan.Soil;
        List<Vector2> line = new List<Vector2> { start };
        Vector2 p = start;
        float gone = 0f, bend = dice.Sway(habit.Wander) * 0.05f;
        float longest = habit.Longest * dice.Range(0.5f, 1f);
        bool met = false;
        while (gone < longest)
        {
            if (dice.Chance(0.16f)) bend = dice.Sway(habit.Wander) * 0.11f;
            heading = Turn(heading, bend + dice.Sway(habit.Wander) * 0.05f);
            Vector2 to = p + heading * 2.5f;
            float climb = Mathf.Abs(plan.Level(to) - plan.Level(p)) / 2.5f;
            if (climb > habit.Climb)                                             // Too steep: bear away along the slope.
            {
                Vector2 a = Turn(heading, 0.5f), b = Turn(heading, -0.5f);
                float ca = Mathf.Abs(plan.Level(p + a * 2.5f) - plan.Level(p)), cb = Mathf.Abs(plan.Level(p + b * 2.5f) - plan.Level(p));
                heading = ca < cb ? a : b;
                to = p + heading * 2.5f;
                if (Mathf.Abs(plan.Level(to) - plan.Level(p)) / 2.5f > habit.Climb * 2.2f) break;
            }

            if (Vector2.Distance(to, plan.Center) > plan.Radius) break;
            int k = soil.Index(to);
            if (k < 0 || soil.What[k] == Surface.Water || soil.What[k] == Surface.House || soil.What[k] == Surface.Square) break;
            gone += 2.5f;
            bool own = gone < habit.Gap && soil.Whose[k] == parent;
            if (!own && soil.Near[k] < habit.Gap * 0.8f)
            {
                // Is a street ahead? Then go and meet it. Beside it? Then there is no room here.
                bool ahead = false;
                for (float t = 2f; t < habit.Gap; t += 1f)
                {
                    int q = soil.Index(to + heading * t);
                    if (q < 0 || soil.What[q] == Surface.Water) break;
                    if (soil.What[q] != Surface.Street) continue;
                    line.Add(to);
                    line.Add(to + heading * (t + 1f));
                    ahead = met = true;
                    gone += t;
                    break;
                }

                if (!ahead) break;
                break;
            }

            line.Add(to);
            p = to;
        }

        if (gone < (met ? habit.Shortest * 0.6f : habit.Shortest) || line.Count < 4) return;
        if (!met && !dice.Chance(0.6f)) return;
        Lay(plan, line.ToArray(), habit.LaneHalf * dice.Range(0.75f, 1.25f), Ways.Lane);
    }

    /// <summary>Plots along both sides of every street, widest streets first. Fronts meet corner to corner, so a row never shows a gap.</summary>
    private static void Settle(Plan plan, Habit habit)
    {
        Dice dice = plan.Dice;
        Soil soil = plan.Soil;
        foreach (Street street in plan.Streets.ToArray())
        {
            if (street.Kind == Ways.Path || street.Kind == Ways.Stair) continue;
            foreach (float side in new[] { 1f, -1f })
            {
                float total = 0f;
                float[] at = new float[street.Line.Length];
                for (int i = 1; i < at.Length; i++) at[i] = total += Vector2.Distance(street.Line[i], street.Line[i - 1]);
                Vector2 Point(float d, float off)
                {
                    int i = 1;
                    while (i < at.Length - 1 && at[i] < d) i++;
                    Vector2 a = street.Line[i - 1], b = street.Line[i], n = Vector2.Lerp(Along(street.Line, i - 1), Along(street.Line, i), Mathf.InverseLerp(at[i - 1], at[i], d)).normalized;
                    return Vector2.Lerp(a, b, Mathf.InverseLerp(at[i - 1], at[i], d)) + new Vector2(-n.y, n.x) * (side * off);
                }

                float d0 = dice.Range(0f, 3f);
                House last = null;
                while (d0 < total - habit.WideFrom)
                {
                    float set = street.Half + habit.Setback + habit.Garden * dice.Range(0.4f, 0.9f) + (dice.Chance(0.12f) ? dice.Range(0.5f, 1.8f) : 0f);
                    if (last != null && habit.Garden <= 0f && last.Right) set = street.Half + habit.Setback;
                    float wide = dice.Range(habit.WideFrom, habit.WideTo) * (street.Kind == Ways.Lane ? 0.88f : 1f);
                    Vector2 a = Point(d0, set), b = Point(Mathf.Min(total, d0 + wide), set);
                    float chord = Vector2.Distance(a, b);
                    if (chord < habit.WideFrom * 0.75f)
                    {
                        d0 += 1.5f;
                        last = null;
                        continue;
                    }

                    Vector2 front = (a + b) * 0.5f, line = (b - a) / chord, outward = new Vector2(line.y, -line.x) * side;       // Towards the street.
                    if (habit.Garden > 0f || habit.Crooked > 0.05f) outward = Turn(outward, dice.Sway(habit.Crooked));
                    float deep = dice.Range(habit.DeepFrom, habit.DeepTo);
                    bool stands = false;
                    float reach = habit.Garden;
                    for (int attempt = 0; attempt < 4 && !stands; attempt++)
                    {
                        stands = soil.Box(front + outward * reach * 0.5f, outward, chord + reach, deep + reach, 0.9f, k => soil.What[k] == Surface.Free || soil.What[k] == Surface.Yard && habit.Garden <= 0f);
                        if (!stands) deep -= (habit.DeepTo - habit.DeepFrom) * 0.3f + 0.8f;
                        if (deep < habit.DeepFrom * 0.55f) break;
                    }

                    if (stands) stands = Even(plan, front, outward, chord, deep, habit.Climb * 14f, out _, out _);
                    if (!stands)
                    {
                        d0 += 2f;
                        last = null;
                        continue;
                    }

                    House house = Put(plan, habit.Kind(dice, street.Kind, front), front, outward, chord, deep, habit.Low + dice.Pick(habit.High - habit.Low + 1));
                    dice.Next();
                    if (habit.Garden > 0f)
                        soil.Box(front + outward * habit.Garden * 0.5f, outward, chord + habit.Garden * 1.3f, deep + habit.Garden * 1.3f, 0f, k =>
                        {
                            if (soil.What[k] == Surface.Free) soil.What[k] = Surface.Green;
                            return true;
                        });
                    if (last != null)
                    {
                        if (side > 0f) last.Right = house.Left = true;
                        else last.Left = house.Right = true;
                    }

                    bool joined = dice.Chance(habit.Joined);
                    last = joined && habit.Garden <= 0f ? house : null;
                    d0 += wide + (joined ? 0f : habit.Between * dice.Range(0.6f, 1.6f)) + habit.Garden * dice.Range(0.8f, 1.6f);
                }
            }
        }

        plan.Dice = dice;
    }

    /// <summary>Is the ground under a plot level enough, and how high and how low does it go?</summary>
    private static bool Even(Plan plan, Vector2 front, Vector2 outward, float wide, float deep, float most, out float floor, out float lowest)
    {
        Vector2 side = new Vector2(-outward.y, outward.x);
        lowest = 1e9f;
        float highest = -1e9f;
        for (int i = 0; i <= 2; i++)
        {
            for (int j = 0; j <= 2; j++)
            {
                float h = plan.Level(front + side * ((i - 1) * wide * 0.5f) - outward * (deep * j * 0.5f));
                lowest = Mathf.Min(lowest, h);
                highest = Mathf.Max(highest, h);
            }
        }

        float door = Mathf.Max(plan.Level(front + outward * 0.8f), Mathf.Max(plan.Level(front + side * wide * 0.35f), plan.Level(front - side * wide * 0.35f)));
        floor = door + 0.12f;
        return highest - lowest < most;
    }

    private static House Put(Plan plan, Built kind, Vector2 front, Vector2 outward, float wide, float deep, int storeys, string name = null)
    {
        Even(plan, front, outward, wide, deep, 99f, out float floor, out float lowest);
        House house = new House { Kind = kind, Front = front, Out = outward.normalized, Wide = wide, Deep = deep, Floor = floor, Lowest = lowest - 0.6f, Storeys = storeys, Name = name };
        plan.Houses.Add(house);
        plan.Soil.Box(front, house.Out, wide, deep, 0f, k =>
        {
            plan.Soil.What[k] = Surface.House;
            return true;
        });
        return house;
    }

    /// <summary>An open place: paved, kept clear, sometimes with something in the middle.</summary>
    private static void Clear(Plan plan, Vector2 at, float radius, Surface surface)
    {
        plan.Soil.Disc(at, radius * 1.25f, (k, d) =>
        {
            Vector2 p = plan.Soil.Corner + new Vector2(k % plan.Soil.Count, k / plan.Soil.Count);
            float edge = radius * (0.86f + 0.28f * Land.Noise(p.x * 0.07f, p.y * 0.07f));
            if (d < edge && plan.Soil.What[k] != Surface.Water && plan.Soil.What[k] != Surface.Street) plan.Soil.What[k] = surface;
        });
    }

    private static void Add(Plan plan, Kind kind, Vector2 at, float yaw = 0f, float size = 1f, Vector3? to = null)
    {
        plan.Things.Add(new Thing { Kind = kind, At = new Vector3(at.x, plan.Level(at), at.y), To = to ?? Vector3.zero, Yaw = yaw, Size = size, Seed = plan.Dice.Bits() });
    }

    private static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

    /// <summary>Lamps, and whatever people leave in front of their houses.</summary>
    private static void Furnish(Plan plan, float lampEvery, float clutter, params Kind[] left)
    {
        Dice dice = plan.Dice;
        foreach (Street street in plan.Streets)
        {
            if (street.Kind == Ways.Path) continue;
            float walked = 0f, lamp = dice.Range(4f, 14f), next = dice.Range(3f, 9f);
            float side = 1f;
            for (int i = 1; i < street.Line.Length; i++)
            {
                walked += Vector2.Distance(street.Line[i], street.Line[i - 1]);
                Vector2 along = Along(street.Line, i), off = new Vector2(-along.y, along.x);
                if (walked > lamp)
                {
                    side = -side;
                    Vector2 at = street.Line[i] + off * (side * (street.Half - 0.35f));
                    if (plan.At(at) != Surface.House && plan.At(at) != Surface.Water) Add(plan, Kind.Lamp, at, Yaw(-off * side));
                    lamp = walked + lampEvery * dice.Range(0.7f, 1.4f) * (street.Kind == Ways.Lane ? 1.3f : 1f);
                }

                if (walked > next && left.Length > 0)
                {
                    float s = dice.Chance(0.5f) ? 1f : -1f;
                    Vector2 at = street.Line[i] + off * (s * (street.Half - 0.55f));
                    if (plan.At(at) != Surface.House && plan.At(at) != Surface.Water && street.Half > 1.5f) Add(plan, left[dice.Pick(left.Length)], at, Yaw(-off * s) + dice.Sway(14f), dice.Range(0.85f, 1.15f));
                    next = walked + dice.Range(3f, 14f) / clutter;
                }
            }
        }

        plan.Dice = dice;
    }

    /// <summary>Trees and bushes on ground nobody built on.</summary>
    private static void Plant(Plan plan, int tries, float apart, Func<Dice, Vector2, Kind> what, float keep = 2.6f)
    {
        Dice dice = plan.Dice;
        List<Vector2> stand = new List<Vector2>();
        for (int n = 0; n < tries; n++)
        {
            float a = dice.Range(0f, 6.2832f), r = Mathf.Sqrt(dice.Next()) * plan.Radius;
            Vector2 at = plan.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            int k = plan.Soil.Index(at);
            if (k < 0 || plan.Soil.What[k] != Surface.Free && plan.Soil.What[k] != Surface.Green && plan.Soil.What[k] != Surface.Yard || plan.Soil.Near[k] < keep) continue;
            bool room = true;
            foreach (Vector2 other in stand)
            {
                if ((other - at).sqrMagnitude > apart * apart) continue;
                room = false;
                break;
            }

            for (int i = 0; i < 8 && room; i++) room = plan.At(at + new Vector2(Mathf.Cos(i * 0.785f), Mathf.Sin(i * 0.785f)) * keep) != Surface.House;
            if (!room) continue;
            stand.Add(at);
            Add(plan, what(dice, at), at, dice.Range(0f, 360f), dice.Range(0.75f, 1.3f));
            dice.Next();
        }

        plan.Dice = dice;
    }

    /// <summary>The ground is eased towards each street's own even run.</summary>
    private static void Ease(Plan plan, float reach)
    {
        Land.Grid g = plan.Ground;
        Dictionary<int, Vector2> near = new Dictionary<int, Vector2>();
        foreach (Street street in plan.Streets)
        {
            if (street.Kind == Ways.Stair) continue;
            float[] level = new float[street.Line.Length];
            for (int i = 0; i < level.Length; i++) level[i] = plan.Level(street.Line[i]);
            for (int pass = 0; pass < 14; pass++)
            {
                float[] next = (float[])level.Clone();
                for (int i = 1; i < level.Length - 1; i++) next[i] = (level[i - 1] + level[i] * 2f + level[i + 1]) * 0.25f;
                level = next;
            }

            for (int i = 0; i < level.Length; i++)
            {
                Land.Near(g, street.Line[i].x, street.Line[i].y, street.Half + reach, (k, d) =>
                {
                    float past = Mathf.Max(0f, d - street.Half);
                    if (!near.TryGetValue(k, out Vector2 old) || past < old.x) near[k] = new Vector2(past, level[i]);
                });
            }
        }

        foreach (KeyValuePair<int, Vector2> pair in near)
        {
            if (g.Water[pair.Key] > -900f && g.Height[pair.Key] < g.Water[pair.Key] + 0.3f) continue;
            float t = Mathf.Clamp01(pair.Value.x / reach);
            g.Height[pair.Key] = Mathf.Lerp(pair.Value.y, g.Height[pair.Key], t * t * (3f - 2f * t));
        }
    }

    // ---------------------------------------------------------------- Tallow: brick on a bending river

    private static Plan Tallow(Land.Grid ground)
    {
        Land.Town town = Land.Towns[1];
        Plan plan = Begin(ground, "tallow", "Tallow", town.Center, town.Radius, 11u);
        Vector2[] river = Array.FindAll(Flat(Land.Curve(Land.River, 6f)), p => Vector2.Distance(p, town.Center) < town.Radius - 20f);
        foreach (float side in new[] { 1f, -1f })                                // A quay on each bank.
        {
            List<Vector2> quay = new List<Vector2>();
            for (int i = 0; i < river.Length; i++)
            {
                Vector2 along = Along(river, i);
                quay.Add(river[i] + new Vector2(-along.y, along.x) * (side * 31f));
            }

            Lay(plan, quay.ToArray(), 4.6f, Ways.High);
        }

        Lay(plan, Smooth(3f, -300, -2460, -318, -2530, -352, -2590, -372, -2650), 4.6f, Ways.High);                            // From Vesper down to the bridge.
        Lay(plan, Smooth(3f, -432, -2752, -470, -2800, -545, -2835, -620, -2880), 4.4f, Ways.High);                            // And on to the coast.
        Lay(plan, Smooth(3f, -60, -2760, -130, -2770, -215, -2790, -300, -2800, -380, -2826, -470, -2800), 4.0f, Ways.Street);  // The south side's long street.
        Lay(plan, Smooth(3f, -318, -2530, -400, -2515, -480, -2535, -560, -2585, -640, -2660, -700, -2760), 3.8f, Ways.Street); // The north side's bend, once the wall.
        Lay(plan, Smooth(3f, -318, -2530, -240, -2520, -160, -2535, -90, -2520), 3.6f, Ways.Street);
        Lay(plan, Smooth(3f, -352, -2590, -430, -2600, -510, -2640, -560, -2690), 3.2f, Ways.Street);
        Lay(plan, Smooth(3f, -215, -2790, -240, -2860, -300, -2930, -340, -3010), 3.2f, Ways.Street);
        Lay(plan, Smooth(3f, -380, -2826, -400, -2900, -450, -2970), 3.0f, Ways.Street);
        Clear(plan, new Vector2(-352f, -2606f), 21f, Surface.Square);            // The market, a bent wedge.
        Clear(plan, new Vector2(-300f, -2812f), 15f, Surface.Square);
        Clear(plan, new Vector2(-520f, -2560f), 13f, Surface.Square);
        Habit habit = new Habit
        {
            Every = 27f, Wander = 0.75f, Gap = 21f, LaneHalf = 1.6f, Longest = 120f, Shortest = 20f, Rounds = 3, WideFrom = 5.2f, WideTo = 11.5f, DeepFrom = 8f, DeepTo = 13.5f, Joined = 0.93f, Between = 1.7f,
            Setback = 0.25f, Low = 2, High = 5, Climb = 0.25f,
            Kind = (dice, way, at) =>
            {
                float bank = 999f;
                foreach (Vector2 p in river) bank = Mathf.Min(bank, Vector2.Distance(p, at));
                float roll = dice.Next();
                if (bank < 46f) return roll < 0.55f ? Built.Warehouse : roll < 0.62f ? Built.Works : Built.Tenement;
                if (way == Ways.High || way == Ways.Street) return roll < 0.55f ? Built.Shop : roll < 0.60f ? Built.Works : Built.Tenement;
                return roll < 0.07f ? Built.Warehouse : Built.Tenement;
            }
        };
        // Landmarks take their ground first.
        Put(plan, Built.Landmark, new Vector2(-331f, -2622f), new Vector2(-1f, 0.35f).normalized, 15f, 30f, 3, "chandlers");       // The Chandlers' Hall and its clock.
        Put(plan, Built.Landmark, new Vector2(-300f, -2828f), new Vector2(0.1f, 1f).normalized, 13f, 27f, 3, "steeple");
        Grow(plan, habit);
        Ease(plan, 7f);
        Settle(plan, habit);
        // Bridges: one of stone where the road crosses, two of planks.
        Vector2 b0 = new Vector2(-380f, -2664f), b1 = new Vector2(-424f, -2743f);
        Bridge(plan, b0, b1, 5.0f);
        Lay(plan, new[] { b0 + (b0 - b1).normalized * 10f, b0, Vector2.Lerp(b0, b1, 0.5f), b1, b1 + (b1 - b0).normalized * 10f }, 3.6f, Ways.Path);
        foreach (float t in new[] { 0.16f, 0.8f })
        {
            int i = (int)(river.Length * t);
            Vector2 along = Along(river, i), off = new Vector2(-along.y, along.x);
            Bridge(plan, river[i] + off * 27f, river[i] - off * 27f, 2.4f);
        }

        Quays(plan, river, 25.5f);
        Furnish(plan, 24f, 1.5f, Kind.Barrels, Kind.Crates, Kind.Barrels, Kind.Cart, Kind.Bench, Kind.Pots, Kind.Crates, Kind.Post);
        Market(plan, new Vector2(-352f, -2606f), 15f, 11);
        Market(plan, new Vector2(-300f, -2806f), 10f, 5);
        Washing(plan, 0.35f);
        Plant(plan, 1500, 9f, (dice, at) => dice.Chance(0.25f) ? Kind.Bush : dice.Chance(0.25f) ? Kind.Birch : Kind.Tree, 3.4f);
        return plan;
    }

    private static void Bridge(Plan plan, Vector2 a, Vector2 b, float half)
    {
        plan.Things.Add(new Thing { Kind = Kind.Bridge, At = new Vector3(a.x, plan.Level(a) + 0.15f, a.y), To = new Vector3(b.x, plan.Level(b) + 0.15f, b.y), Size = half, Seed = plan.Dice.Bits() });
    }

    /// <summary>Stone walls down to the water, with stairs and mooring posts, and boats below.</summary>
    private static void Quays(Plan plan, Vector2[] river, float off)
    {
        Dice dice = plan.Dice;
        foreach (float side in new[] { 1f, -1f })
        {
            for (int i = 1; i < river.Length - 1; i++)
            {
                Vector2 n0 = Along(river, i), n1 = Along(river, i + 1);
                Vector2 a = river[i] + new Vector2(-n0.y, n0.x) * (side * off), b = river[i + 1] + new Vector2(-n1.y, n1.x) * (side * off);
                float top = Mathf.Max(plan.Level(a + new Vector2(-n0.y, n0.x) * (side * 4f)), plan.Level(b + new Vector2(-n1.y, n1.x) * (side * 4f))) + 0.1f;
                Vector3 from = new Vector3(a.x, top, a.y), to = new Vector3(b.x, top, b.y);
                plan.Things.Add(new Thing { Kind = Kind.Retaining, At = side > 0f ? from : to, To = side > 0f ? to : from, Size = 9f, Seed = dice.Bits() });
                if (dice.Chance(0.24f)) Add(plan, Kind.Post, a + new Vector2(-n0.y, n0.x) * (side * 0.9f));
                if (dice.Chance(0.16f))
                {
                    Vector2 at = river[i] + new Vector2(-n0.y, n0.x) * (side * (off - 4.2f));
                    float water = plan.Ground.Water[plan.Ground.Index(river[i].x, river[i].y)];
                    plan.Things.Add(new Thing { Kind = Kind.Boat, At = new Vector3(at.x, water, at.y), Yaw = Yaw(n0) + dice.Sway(9f), Size = dice.Range(0.8f, 1.7f), Seed = dice.Bits() });
                }
            }
        }

        plan.Dice = dice;
    }

    private static void Market(Plan plan, Vector2 at, float radius, int stalls)
    {
        Dice dice = plan.Dice;
        for (int i = 0; i < stalls; i++)
        {
            float a = i * 6.2832f / stalls + dice.Sway(0.3f), r = radius * dice.Range(0.45f, 0.95f);
            Vector2 p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            if (plan.At(p) == Surface.Square) Add(plan, Kind.Stall, p, a * -Mathf.Rad2Deg + 90f + dice.Sway(30f), dice.Range(0.9f, 1.15f));
        }

        Add(plan, Kind.Well, at, dice.Range(0f, 90f));
        plan.Dice = dice;
    }

    /// <summary>Lines across the narrow lanes.</summary>
    private static void Washing(Plan plan, float chance)
    {
        Dice dice = plan.Dice;
        foreach (Street street in plan.Streets)
        {
            if (street.Kind != Ways.Lane) continue;
            for (int i = 3; i < street.Line.Length - 2; i += 3)
            {
                if (!dice.Chance(chance)) continue;
                Vector2 along = Along(street.Line, i), off = new Vector2(-along.y, along.x) * (street.Half + 0.35f), a = street.Line[i] + off, b = street.Line[i] - off;
                if (plan.At(a + off * 0.4f) != Surface.House || plan.At(b - off * 0.4f) != Surface.House) continue;
                float h = plan.Level(street.Line[i]) + dice.Range(3.4f, 6f);
                plan.Things.Add(new Thing { Kind = Kind.Washing, At = new Vector3(a.x, h, a.y), To = new Vector3(b.x, h + dice.Sway(0.7f), b.y), Size = 1f, Seed = dice.Bits() });
            }
        }

        plan.Dice = dice;
    }

    // ---------------------------------------------------------------- Merrow: villas above a lake

    private static Plan Merrow(Land.Grid ground)
    {
        Land.Town town = Land.Towns[2];
        Plan plan = Begin(ground, "merrow", "Merrow", town.Center, town.Radius, 23u);
        Lay(plan, Smooth(3f, 2010, -1130, 2032, -1190, 2005, -1255, 2040, -1330, 2022, -1410, 2062, -1480, 2080, -1560), 4.2f, Ways.High);        // The high road, along the hill.
        Lay(plan, Smooth(3f, 1868, -1090, 1846, -1170, 1862, -1260, 1838, -1345, 1858, -1430, 1850, -1520, 1880, -1610), 3.8f, Ways.Street);      // The walk above the lake.
        Lay(plan, Smooth(3f, 2150, -1060, 2178, -1150, 2160, -1240, 2196, -1330, 2170, -1420, 2205, -1510, 2180, -1590), 3.2f, Ways.Street);
        Lay(plan, Smooth(3f, 2300, -1120, 2322, -1220, 2296, -1320, 2330, -1420, 2305, -1500), 3.0f, Ways.Street);
        Lay(plan, Smooth(3f, 1846, -1170, 1905, -1200, 1950, -1182, 2005, -1255), 2.8f, Ways.Street);                                            // Ways up, never straight.
        Lay(plan, Smooth(3f, 1838, -1345, 1890, -1322, 1935, -1365, 1980, -1340, 2040, -1330), 2.8f, Ways.Street);
        Lay(plan, Smooth(3f, 1850, -1520, 1915, -1500, 1965, -1540, 2020, -1505, 2062, -1480), 2.8f, Ways.Street);
        Lay(plan, Smooth(3f, 2005, -1255, 2065, -1228, 2105, -1262, 2160, -1240), 2.6f, Ways.Street);
        Lay(plan, Smooth(3f, 2022, -1410, 2080, -1392, 2120, -1430, 2170, -1420), 2.6f, Ways.Street);
        Lay(plan, Smooth(3f, 2196, -1330, 2245, -1300, 2296, -1320), 2.4f, Ways.Street);
        Clear(plan, new Vector2(2030f, -1335f), 22f, Surface.Square);
        Put(plan, Built.Landmark, new Vector2(2050f, -1346f), new Vector2(-1f, 0.15f).normalized, 16f, 18f, 2, "rotunda");                        // Under the dome they read the water.
        Put(plan, Built.Landmark, new Vector2(1830f, -1300f), new Vector2(1f, 0.05f).normalized, 26f, 11f, 2, "bathhouse");
        Habit habit = new Habit
        {
            Every = 60f, Wander = 0.55f, Gap = 40f, LaneHalf = 1.5f, Longest = 110f, Shortest = 34f, Rounds = 1, WideFrom = 10f, WideTo = 18f, DeepFrom = 8f, DeepTo = 12.5f, Joined = 0f, Between = 5f,
            Setback = 1.6f, Garden = 7f, Crooked = 0.22f, Low = 2, High = 3, Climb = 0.36f, Kind = (dice, way, at) => dice.Chance(0.16f) ? Built.Terrace : Built.Villa
        };
        Grow(plan, habit);
        Ease(plan, 9f);
        Settle(plan, habit);
        // A row of joined shops only round the square.
        habit.Garden = 0f;
        habit.WideFrom = 5.5f;
        habit.WideTo = 9f;
        habit.DeepFrom = 7f;
        habit.DeepTo = 10f;
        habit.Joined = 0.9f;
        habit.Setback = 0.4f;
        habit.Crooked = 0.02f;
        habit.Kind = (dice, way, at) => Built.Terrace;
        Settle(plan, habit);
        Furnish(plan, 26f, 0.8f, Kind.Bench, Kind.Pots, Kind.Pots, Kind.Statue, Kind.Bush);
        Add(plan, Kind.Fountain, new Vector2(2026f, -1332f), 0f, 1.5f);
        Gardens(plan);
        foreach (float z in new[] { -1210f, -1385f, -1470f }) Pier(plan, new Vector2(1846f, z), new Vector2(-1f, 0f));
        Plant(plan, 5200, 5.2f, (dice, at) =>
        {
            float r = dice.Next();
            return plan.At(at) == Surface.Green ? r < 0.42f ? Kind.Cypress : r < 0.7f ? Kind.Bush : Kind.Tree : r < 0.18f ? Kind.Cypress : r < 0.45f ? Kind.Bush : r < 0.75f ? Kind.Tree : Kind.Pine;
        }, 2.4f);
        return plan;
    }

    /// <summary>Every villa keeps its own ground: a wall with a gate, or a hedge, or a rail.</summary>
    private static void Gardens(Plan plan)
    {
        Dice dice = plan.Dice;
        foreach (House house in plan.Houses)
        {
            if (house.Kind != Built.Villa) continue;
            int fence = dice.Pick(4);
            Kind kind = fence == 0 ? Kind.Hedge : fence == 1 ? Kind.Rail : Kind.Wall;
            float w = house.Wide * 0.5f + dice.Range(3.6f, 5.2f), f = dice.Range(3.2f, 4.6f), b = house.Deep + dice.Range(3.5f, 6f);
            Vector2 P(float u, float v) => house.Front + house.Side * u + house.Out * v;
            Vector2[] ring = { P(-1.5f, f), P(-w, f * dice.Range(0.8f, 1.1f)), P(-w * 1.02f, -b), P(w * 0.98f, -b * dice.Range(0.9f, 1.05f)), P(w, f * dice.Range(0.8f, 1.1f)), P(1.5f, f) };
            for (int i = 0; i < ring.Length - 1; i++)
            {
                float length = Vector2.Distance(ring[i], ring[i + 1]);
                int parts = Mathf.Max(1, Mathf.RoundToInt(length / 3f));
                for (int k = 0; k < parts; k++)
                {
                    Vector2 a = Vector2.Lerp(ring[i], ring[i + 1], k / (float)parts), c = Vector2.Lerp(ring[i], ring[i + 1], (k + 1f) / parts), m = (a + c) * 0.5f;
                    if (plan.At(m) == Surface.Street || plan.At(m) == Surface.House || plan.At(a) == Surface.Street || plan.At(c) == Surface.Street) continue;
                    plan.Things.Add(new Thing { Kind = kind, At = new Vector3(a.x, plan.Level(a), a.y), To = new Vector3(c.x, plan.Level(c), c.y), Size = kind == Kind.Wall ? 1.9f : 1.2f, Seed = house.Seed + (uint)house.Front.x });
                }
            }

            if (dice.Chance(0.5f)) Add(plan, dice.Chance(0.5f) ? Kind.Fountain : Kind.Statue, P(dice.Range(-w, w) * 0.6f, f * 0.45f), Yaw(house.Out), 0.7f);
            Add(plan, Kind.Pots, P(1.9f, 0.7f), Yaw(house.Out));
        }

        plan.Dice = dice;
    }

    private static void Pier(Plan plan, Vector2 from, Vector2 way)
    {
        Vector2 p = from;
        for (int i = 0; i < 120 && plan.At(p) != Surface.Water && Vector2.Distance(p, plan.Center) < plan.Radius + 20f; i++) p += way;
        float water = plan.Ground.Water[plan.Ground.Index(p.x + way.x * 6f, p.y + way.y * 6f)];
        if (water < -900f) return;
        Vector2 a = p - way * 5f, b = p + way * 26f;
        plan.Things.Add(new Thing { Kind = Kind.Pier, At = new Vector3(a.x, water + 1.1f, a.y), To = new Vector3(b.x, water + 1.1f, b.y), Size = 1.3f, Seed = plan.Dice.Bits() });
        foreach (float s in new[] { 9f, 17f, 24f })
        {
            Vector2 at = p + way * s + new Vector2(-way.y, way.x) * (plan.Dice.Chance(0.5f) ? 3f : -3f);
            plan.Things.Add(new Thing { Kind = Kind.Boat, At = new Vector3(at.x, water, at.y), Yaw = Yaw(way) + plan.Dice.Sway(20f), Size = plan.Dice.Range(0.7f, 1.2f), Seed = plan.Dice.Bits() });
        }
    }

    // ---------------------------------------------------------------- Pelleh: every roof is the yard of the house above

    public const float Step = 5.4f;

    /// <summary>Which terrace a point is on, and how far across it (0 at the edge, 1 at the foot of the next).</summary>
    public static float Terrace(Vector2 p) => (108f + 0.34f * (-1990f - p.x) + 0.10f * (p.y + 560f)) / Step;

    private static Plan Pelleh(Land.Grid ground)
    {
        Land.Town town = Land.Towns[3];
        Plan plan = Begin(ground, "pelleh", "Pelleh", town.Center, town.Radius, 37u);
        Dice dice = plan.Dice;
        Vector2 up = new Vector2(-0.34f, 0.10f).normalized, along = new Vector2(up.y, -up.x);
        float run = Step / new Vector2(0.34f, 0.10f).magnitude;                 // Metres from one terrace to the next.
        float middle = Terrace(town.Center);
        int first = Mathf.CeilToInt(middle - 150f / run), last = Mathf.FloorToInt(middle + 165f / run);
        Vector2 Spot(float terrace, float s) => town.Center + up * ((terrace - middle) * run) + along * s;

        // Stairs first: they climb straight, shift sideways on a landing, and climb again.
        List<float>[] cuts = new List<float>[last + 2];
        for (int t = 0; t < cuts.Length; t++) cuts[t] = new List<float>();
        foreach (float start in new[] { -118f, -52f, 8f, 66f, 128f })
        {
            float s = start;
            for (int t = first; t < last; t++)
            {
                cuts[t].Add(s);
                plan.Streets.Add(new Street { Line = new[] { Spot(t + 0.02f, s), Spot(t + 1.06f, s) }, Half = 1.25f, Kind = Ways.Stair });
                Vector2 a = Spot(t + 0.20f, s), b = Spot(t + 1.02f, s);
                plan.Things.Add(new Thing { Kind = Kind.Steps, At = new Vector3(a.x, t * Step, a.y), To = new Vector3(b.x, (t + 1) * Step, b.y), Size = 1.3f, Seed = dice.Bits() });
                if (dice.Chance(0.55f)) s += dice.Range(7f, 15f) * (dice.Chance(0.5f) ? 1f : -1f);
            }
        }

        for (int t = first; t <= last; t++)
        {
            float half = Mathf.Sqrt(Mathf.Max(0f, town.Radius * town.Radius - (t - middle) * run * (t - middle) * run)) * dice.Range(0.80f, 0.94f);
            List<Vector2> lane = new List<Vector2>();
            for (float s = -half; s <= half; s += 3f) lane.Add(Spot(t + 0.13f, s));
            if (lane.Count < 6) continue;
            Lay(plan, lane.ToArray(), 1.7f, Ways.Lane);
            float at = -half + 1f;
            House beside = null;
            while (at < half - 4f)
            {
                float wide = dice.Range(5.4f, 11.5f);
                bool stair = false;
                foreach (float cut in cuts[t]) stair |= at + wide > cut - 1.6f && at < cut + 1.6f;
                if (stair)
                {
                    float edge = at;
                    foreach (float cut in cuts[t]) if (at + wide > cut - 1.6f && at < cut + 1.6f) edge = cut - 1.7f;
                    wide = edge - at;
                    if (wide < 4.2f)
                    {
                        Hold(plan, Spot, t, at, edge + 3.4f, ref dice, true);
                        at = edge + 3.4f;
                        beside = null;
                        continue;
                    }
                }
                else if (dice.Chance(0.15f))                                    // A gap: the wall that holds the terrace shows, with a tree before it.
                {
                    float gap = dice.Range(3f, 9f);
                    Hold(plan, Spot, t, at, at + gap, ref dice, false);
                    if (gap > 4f) Add(plan, dice.Chance(0.6f) ? Kind.Tree : Kind.Pots, Spot(t + 0.55f, at + gap * 0.5f), dice.Range(0f, 360f), 0.7f);
                    at += gap;
                    beside = null;
                    continue;
                }

                float set = dice.Range(0.25f, 0.34f);
                Vector2 front = Spot(t + set, at + wide * 0.5f);
                House house = new House
                {
                    Kind = Built.MudHouse, Front = front, Out = -up, Wide = wide, Deep = (0.99f - set) * run, Floor = t * Step + 0.12f, Lowest = t * Step - 1.2f, Storeys = dice.Chance(0.22f) ? 3 : 2
                };
                plan.Houses.Add(house);
                plan.Soil.Box(front, house.Out, wide, house.Deep, 0f, k =>
                {
                    plan.Soil.What[k] = Surface.House;
                    return true;
                });
                if (beside != null)
                {
                    beside.Left = true;                                          // Side points along -along here.
                    house.Right = true;
                }

                beside = house;
                at += wide;
            }
        }

        plan.Dice = dice;
        Vector2 gate = Spot(first - 0.35f, 30f);
        Lay(plan, Smooth(3f, -1860, -560, -1920, -590, -1965, -585, gate.x, gate.y), 3.2f, Ways.High);
        Put(plan, Built.Landmark, Spot(last + 0.35f, -8f), -up, 15f, 13f, 2, "shrine");
        Put(plan, Built.Landmark, Spot(first - 0.45f, 52f), up, 7f, 7f, 4, "watchtower");
        Furnish(plan, 19f, 2.2f, Kind.Pots, Kind.Pots, Kind.Woodpile, Kind.Barrels, Kind.Bench, Kind.Crates);
        Plant(plan, 900, 6f, (d, at) => d.Chance(0.5f) ? Kind.Tree : d.Chance(0.5f) ? Kind.Pine : Kind.Bush, 2.2f);
        return plan;
    }

    private static void Hold(Plan plan, Func<float, float, Vector2> spot, int t, float from, float to, ref Dice dice, bool stair)
    {
        Vector2 a = spot(t + 0.80f, from), b = spot(t + 0.80f, to);
        float top = (t + 1) * Step;
        if (stair) return;                                                       // The stair brings its own walls.
        plan.Things.Add(new Thing { Kind = Kind.Retaining, At = new Vector3(b.x, top, b.y), To = new Vector3(a.x, top, a.y), Size = Step + 0.8f, Seed = dice.Bits(), Yaw = 1f });
    }

    // ---------------------------------------------------------------- The villages

    private static Plan Village(Land.Grid ground, string id, string name, Vector2 center, float radius)
    {
        Plan plan = Begin(ground, id, name, center, radius, (uint)(id.Length * 131 + id[0] * 17 + id[2]));
        Habit habit = new Habit { Every = 26f, Wander = 1.0f, Gap = 24f, LaneHalf = 1.4f, Longest = 80f, Shortest = 20f, Rounds = 2, Joined = 0.12f, Between = 6f, Setback = 1.4f, Crooked = 0.35f, Low = 1, High = 2, Climb = 0.40f };
        float x = center.x, z = center.y;
        Kind[] left = { Kind.Woodpile, Kind.Cart, Kind.Barrels, Kind.Bench };
        Func<Dice, Vector2, Kind> trees = (dice, at) => Kind.Tree;
        int plants = 500;
        switch (id)
        {
            case "ashfold":                                                      // Along the forest road, in clearings.
                Lay(plan, Smooth(3f, x + 118, z + 60, x + 60, z + 26, x + 8, z - 4, x - 50, z + 2, x - 116, z + 26), 3.2f, Ways.High);
                Lay(plan, Smooth(3f, x + 8, z - 4, x + 20, z - 44, x + 2, z - 86), 2.0f, Ways.Street);
                Lay(plan, Smooth(3f, x - 20, z + 0, x - 34, z + 40, x - 12, z + 84), 2.0f, Ways.Street);
                Clear(plan, new Vector2(x + 4f, z + 14f), 12f, Surface.Square);
                Put(plan, Built.Landmark, new Vector2(x + 2f, z + 30f), new Vector2(0f, -1f), 11f, 22f, 1, "hall");
                habit.WideFrom = 6f;
                habit.WideTo = 10f;
                habit.DeepFrom = 7f;
                habit.DeepTo = 13f;
                habit.Kind = (dice, way, at) => dice.Chance(0.3f) ? Built.Longhouse : dice.Chance(0.15f) ? Built.Barn : Built.Cottage;
                trees = (dice, at) => dice.Chance(0.62f) ? Kind.Pine : dice.Chance(0.4f) ? Kind.Birch : Kind.Bush;
                left = new[] { Kind.Woodpile, Kind.Woodpile, Kind.Cart, Kind.Barrels, Kind.Post };
                plants = 2600;
                break;
            case "millgorge":
                Lay(plan, Smooth(3f, x - 104, z + 88, x - 50, z + 42, x - 5, z - 5, x + 52, z - 24, x + 100, z - 32), 3.2f, Ways.High);
                Lay(plan, Smooth(3f, x - 5, z - 5, x + 8, z + 40, x + 44, z + 78), 1.9f, Ways.Street);
                Lay(plan, Smooth(3f, x + 22, z - 14, x + 30, z - 52, x + 62, z - 84), 1.9f, Ways.Street);
                Put(plan, Built.Landmark, new Vector2(x + 84f, z - 12f), new Vector2(-0.3f, -1f).normalized, 10f, 14f, 3, "mill");
                habit.WideFrom = 5.5f;
                habit.WideTo = 9f;
                habit.DeepFrom = 6.5f;
                habit.DeepTo = 10f;
                habit.Joined = 0.35f;
                habit.High = 3;
                habit.Kind = (dice, way, at) => dice.Chance(0.12f) ? Built.Barn : Built.Cottage;
                trees = (dice, at) => dice.Chance(0.35f) ? Kind.Pine : dice.Chance(0.5f) ? Kind.Birch : dice.Chance(0.5f) ? Kind.Rock : Kind.Bush;
                plants = 900;
                break;
            case "reedmere":                                                     // Round a green with a pond.
                Lay(plan, Smooth(3f, x + 148, z + 74, x + 80, z + 34, x + 34, z + 26, x - 6, z + 34, x - 40, z + 14, x - 90, z - 12, x - 146, z - 40), 3.4f, Ways.High);
                Lay(plan, Smooth(3f, x + 34, z + 26, x + 44, z - 8, x + 22, z - 38, x - 18, z - 36, x - 40, z + 14), 2.2f, Ways.Street);
                Lay(plan, Smooth(3f, x + 22, z - 38, x + 36, z - 80, x + 20, z - 130), 2.0f, Ways.Street);
                Lay(plan, Smooth(3f, x - 6, z + 34, x - 14, z + 76, x + 10, z + 128), 2.0f, Ways.Street);
                Clear(plan, new Vector2(x + 2f, z - 4f), 24f, Surface.Green);
                Put(plan, Built.Landmark, new Vector2(x + 56f, z + 6f), new Vector2(-1f, 0.1f).normalized, 8f, 17f, 2, "church");
                habit.WideFrom = 6f;
                habit.WideTo = 11f;
                habit.DeepFrom = 6f;
                habit.DeepTo = 9f;
                habit.Between = 9f;
                habit.Kind = (dice, way, at) => dice.Chance(0.24f) ? Built.Barn : Built.Cottage;
                trees = (dice, at) => dice.Chance(0.3f) ? Kind.Willow : dice.Chance(0.55f) ? Kind.Tree : dice.Chance(0.4f) ? Kind.Hay : Kind.Bush;
                left = new[] { Kind.Cart, Kind.Hay, Kind.Woodpile, Kind.Barrels, Kind.Bench };
                plants = 700;
                break;
            case "greywater":
                Lay(plan, Smooth(3f, x + 128, z + 70, x + 70, z + 30, x + 20, z - 6, x - 40, z - 22, x - 110, z - 14), 2.8f, Ways.High);
                Lay(plan, Smooth(3f, x + 20, z - 6, x + 18, z - 50, x + 40, z - 100), 2.0f, Ways.Street);
                Lay(plan, Smooth(3f, x - 40, z - 22, x - 34, z - 64, x - 60, z - 104), 1.8f, Ways.Street);
                Put(plan, Built.Landmark, new Vector2(x - 6f, z + 8f), new Vector2(0.3f, -1f).normalized, 9f, 14f, 2, "smokehouse");
                habit.WideFrom = 4.4f;
                habit.WideTo = 7.5f;
                habit.DeepFrom = 6f;
                habit.DeepTo = 10f;
                habit.Between = 3.2f;
                habit.Joined = 0.3f;
                habit.Kind = (dice, way, at) => dice.Chance(0.1f) ? Built.Barn : Built.Tarred;
                trees = (dice, at) => dice.Chance(0.4f) ? Kind.Bush : dice.Chance(0.4f) ? Kind.Nets : dice.Chance(0.5f) ? Kind.Boat : Kind.Rock;
                left = new[] { Kind.Nets, Kind.Barrels, Kind.Crates, Kind.Boat, Kind.Nets, Kind.Post };
                plants = 420;
                break;
            case "lastlamp":
                Lay(plan, Smooth(3f, x + 34, z + 88, x + 14, z + 40, x - 4, z + 4, x - 14, z - 40, x - 16, z - 84), 2.4f, Ways.High);
                Lay(plan, Smooth(3f, x - 4, z + 4, x + 34, z - 8, x + 68, z - 2), 1.7f, Ways.Street);
                Put(plan, Built.Landmark, new Vector2(x - 24f, z - 66f), new Vector2(1f, 0f), 9f, 9f, 7, "lighthouse");
                habit.WideFrom = 5f;
                habit.WideTo = 9f;
                habit.DeepFrom = 5f;
                habit.DeepTo = 7f;
                habit.High = 1;
                habit.Kind = (dice, way, at) => Built.Cottage;
                trees = (dice, at) => dice.Chance(0.6f) ? Kind.Rock : Kind.Bush;
                left = new[] { Kind.Barrels, Kind.Boat, Kind.Nets, Kind.Bench };
                plants = 260;
                break;
            default:
                Lay(plan, Smooth(3f, x - 126, z + 40, x - 70, z + 22, x - 20, z + 8, x + 24, z - 14, x + 70, z - 8, x + 124, z - 36), 3.0f, Ways.High);
                Lay(plan, Smooth(3f, x - 20, z + 8, x - 8, z + 46, x + 30, z + 84), 1.9f, Ways.Street);
                Lay(plan, Smooth(3f, x + 24, z - 14, x + 8, z - 52, x + 30, z - 96), 1.9f, Ways.Street);
                Clear(plan, new Vector2(x + 8f, z + 10f), 13f, Surface.Square);
                Put(plan, Built.Landmark, new Vector2(x + 18f, z + 26f), new Vector2(-0.4f, -1f).normalized, 14f, 14f, 2, "cistern");
                habit.WideFrom = 5.5f;
                habit.WideTo = 10f;
                habit.DeepFrom = 6f;
                habit.DeepTo = 10f;
                habit.Between = 2.2f;
                habit.Joined = 0.5f;
                habit.Climb = 0.5f;
                habit.Setback = 0.4f;
                habit.Kind = (dice, way, at) => dice.Chance(0.72f) ? Built.Dome : Built.MudHouse;
                trees = (dice, at) => dice.Chance(0.3f) ? Kind.Kiln : dice.Chance(0.5f) ? Kind.Bush : dice.Chance(0.4f) ? Kind.Cypress : Kind.Rock;
                left = new[] { Kind.Pots, Kind.Pots, Kind.Cart, Kind.Woodpile };
                plants = 240;
                break;
        }

        Grow(plan, habit);
        Ease(plan, 6f);
        Settle(plan, habit);
        Furnish(plan, 30f, 1.2f, left);
        if (id == "reedmere" || id == "kilnhollow" || id == "ashfold") Add(plan, Kind.Well, new Vector2(x + 6f, z + 8f));
        if (id == "millgorge") Bridge(plan, new Vector2(x + 128f, z - 36f), new Vector2(x + 196f, z - 52f), 3.2f);
        if (id == "greywater") foreach (float px in new[] { x - 70f, x - 20f, x + 36f }) Pier(plan, new Vector2(px, z - 90f), new Vector2(0.1f, -1f).normalized);
        if (id == "reedmere") Fields(plan);
        Plant(plan, plants, id == "ashfold" ? 4.2f : 7f, trees, 2.8f);
        return plan;
    }

    /// <summary>Strips of ploughed ground behind the farms.</summary>
    private static void Fields(Plan plan)
    {
        Dice dice = plan.Dice;
        for (int n = 0; n < 40; n++)
        {
            float a = dice.Range(0f, 6.2832f), r = dice.Range(0.55f, 0.92f) * plan.Radius, w = dice.Range(14f, 30f), d = dice.Range(18f, 44f);
            Vector2 at = plan.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, way = Turn(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), dice.Sway(0.4f));
            if (!plan.Soil.Box(at + way * d * 0.5f, way, w, d, 0f, k => plan.Soil.What[k] == Surface.Free && plan.Soil.Near[k] > 4f)) continue;
            plan.Soil.Box(at + way * d * 0.5f, way, w, d, 0f, k =>
            {
                plan.Soil.What[k] = Surface.Yard;
                return true;
            });
            plan.Things.Add(new Thing { Kind = Kind.Field, At = new Vector3(at.x, plan.Level(at), at.y), To = new Vector3(w, 0f, d), Yaw = Yaw(way), Size = 1f, Seed = dice.Bits() });
        }

        plan.Dice = dice;
    }
}
