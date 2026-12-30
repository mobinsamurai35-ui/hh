using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The King's Garden, west of the city at the end of the middle road. A Persian garden in four parts: raised walks,
/// water that runs down the middle, cypresses, and a pavilion on slender columns that stands in its own reflection.
/// What he drains out of the districts grows here, so it stays alive while everything outside withers.
/// </summary>
public sealed partial class CityDistricts
{
    private const float GardenHalf = 80f;       // Half its width, north to south.
    private const float GardenLong = 236f;
    private const float GardenGate = -392f;     // The line of the gate. The garden runs west from here.
    private const float WalkTop = 0.6f;         // The walks stand above the beds, as they do in Iran.

    private Material courtStone, courtBrass, courtTile, roses;
    private System.Random gardener;

    /// <summary>A point in the garden: u metres in from the gate, v metres north of the middle.</summary>
    private static Vector3 G(float u, float y, float v) => new Vector3(GardenGate - u, y, v);

    private float Vary(float low, float high) => low + (high - low) * (float)gardener.NextDouble();

    private void BuildKingsGarden()
    {
        block = new BlockPlan();
        gardener = new System.Random(41);
        courtStone = Surface("Court Stone", CitySurfaces.Concrete, 3f, new Color(0.30f, 0.27f, 0.25f), 0f, 0.42f)
            ?? Mat("Court Stone", new Color(0.17f, 0.155f, 0.15f), 0f, 0.42f);
        courtBrass = Mat("Court Brass", new Color(0.42f, 0.25f, 0.09f), 0.9f, 0.62f);
        courtTile = Mat("Court Tile", new Color(0.02f, 0.11f, 0.13f), 0.1f, 0.88f);
        roses = Mat("Garden Roses", new Color(0.17f, 0.012f, 0.022f), 0f, 0.3f);

        // Road from the city and one floor under everything.
        Far(asphalt).Plate(GardenGate, -CityMap.RoadHalf, -CityMap.Extent, CityMap.RoadHalf, 0f);
        float middle = GardenGate - GardenLong * 0.5f;
        Solid(new Vector3(middle + 14f, -1f, 0f), new Vector3(GardenLong + 40f, 2f, GardenHalf * 2f + 10f));
        Far(grass).Plate(GardenGate - GardenLong, -GardenHalf, GardenGate, GardenHalf, 0.02f);

        GardenWalls();
        GardenGateway();
        GardenWater();
        GardenBeds();
        Pavilion();

        GameObject root = new GameObject("The King's Garden");
        root.transform.SetParent(world, false);
        List<Renderer> parts = Emit(root.transform, block.Far, true);
        List<Renderer> fine = Emit(root.transform, block.Near, true);
        fine.AddRange(parts);
        LODGroup group = root.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(0.5f, fine.ToArray()), new LOD(0.01f, parts.ToArray()) });
        group.RecalculateBounds();
        float near = group.size / (2f * 420f * 0.637f) * QualitySettings.lodBias;
        group.SetLODs(new[] { new LOD(Mathf.Clamp(near, 0.05f, 0.95f), fine.ToArray()), new LOD(0.01f, parts.ToArray()) });
        GameObject solids = new GameObject("Solids");
        solids.transform.SetParent(root.transform, false);
        foreach (Blocker solid in block.Solids) AddCollider(solids, solid);

        // The western city limit, now with a road through it, and the garden's own sky.
        const float e = CityMap.Extent;
        GameObject limits = new GameObject("Garden Limits");
        limits.transform.SetParent(root.transform, false);
        float open = CityMap.RoadHalf + 1f;
        foreach (int side in new[] { -1, 1 })
        {
            float length = e + 4f - open;
            AddCollider(limits, new Blocker(new Vector3(-(e + 0.5f), 120f, side * (open + length * 0.5f)), new Vector3(1f, 250f, length), 0f));
            AddCollider(limits, new Blocker(new Vector3((GardenGate - e) * 0.5f, 120f, side * (open + 0.5f)), new Vector3(-(GardenGate + e), 250f, 1f), 0f));
            AddCollider(limits, new Blocker(new Vector3(middle, 120f, side * (GardenHalf + 1.5f)), new Vector3(GardenLong + 4f, 250f, 1f), 0f));
        }

        AddCollider(limits, new Blocker(new Vector3(GardenGate - GardenLong - 1.5f, 120f, 0f), new Vector3(1f, 250f, GardenHalf * 2f + 4f), 0f));
        AddCollider(limits, new Blocker(new Vector3(GardenGate, 135f, 0f), new Vector3(1f, 230f, GardenHalf * 2f + 4f), 0f));
    }

    /// <summary>A box between two corners, that can also be stood on or bumped into.</summary>
    private void Mass(Material material, float u0, float u1, float y0, float y1, float v0, float v1, bool solid = true)
    {
        Vector3 center = G((u0 + u1) * 0.5f, (y0 + y1) * 0.5f, (v0 + v1) * 0.5f);
        Vector3 size = new Vector3(Mathf.Abs(u1 - u0), y1 - y0, Mathf.Abs(v1 - v0));
        Far(material).Box(center, size);
        if (solid) Solid(center, size);
    }

    /// <summary>A slab that overhangs, so its underside shows.</summary>
    private void Slab(Material material, float u0, float u1, float y0, float y1, float half)
    {
        Mass(material, u0, u1, y0, y1, -half, half, false);
        Far(material).Ceiling(GardenGate - u1, -half, GardenGate - u0, half, y0);
    }

    // ---------------------------------------------------------------- Walls and gate

    private void GardenWalls()
    {
        const float high = 8.4f;
        foreach (int side in new[] { -1, 1 })
        {
            Mass(courtStone, -0.8f, GardenLong + 0.8f, 0f, high, side * GardenHalf, side * (GardenHalf + 1.2f));
            Mass(courtBrass, -0.8f, GardenLong + 0.8f, high, high + 0.16f, side * (GardenHalf - 0.75f), side * (GardenHalf + 1.35f), false);
            Mass(courtStone, -0.8f, 0.8f, 0f, high, side * 9f, side * GardenHalf);
            Mass(courtStone, GardenLong - 0.8f, GardenLong + 0.8f, 0f, high, side * GardenHalf, 0f);

            // Blind arches the whole way along, with a band of tile above them.
            for (float u = 4f; u < GardenLong - 3f; u += 6f)
            {
                Mass(courtStone, u - 3f - 0.55f, u - 3f + 0.55f, 0f, high, side * (GardenHalf - 0.6f), side * GardenHalf, false);
                Far(courtStone).Arch(G(u, 0f, side * (GardenHalf - 0.3f)), 0f, 4.9f, 3.4f, 2.1f, high, 0.6f, 12);
            }

            Mass(courtTile, 0f, GardenLong, 6.35f, 7.0f, side * (GardenHalf - 0.66f), side * (GardenHalf - 0.58f), false);
            Mass(courtStone, 0.8f, GardenLong - 0.8f, 0f, WalkTop, side * (GardenHalf - 7f), side * GardenHalf);
        }
    }

    private void GardenGateway()
    {
        const float top = 17f;
        foreach (int side in new[] { -1, 1 })
        {
            Mass(courtStone, -4f, 4f, 0f, top, side * 5.2f, side * 11.5f);
            Mass(courtTile, -4.08f, 4.08f, 2.2f, 14.6f, side * 6.1f, side * 6.75f, false);
            Mass(courtTile, -4.08f, 4.08f, 14.6f, 15.25f, side * 0f, side * 6.75f, false);
            Vector3 turret = G(0f, 0f, side * 13.2f);
            Far(courtStone).Cylinder(turret, 2.3f, 1.9f, 19f, 20);
            Far(courtBrass).Cylinder(turret + Vector3.up * 19f, 2.15f, 2.15f, 0.35f, 20);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Far(courtStone).Cylinder(turret + new Vector3(Mathf.Cos(a) * 1.55f, 19.35f, Mathf.Sin(a) * 1.55f), 0.16f, 0.13f, 2.6f, 8);
            }

            Far(lampHead).Cylinder(turret + Vector3.up * 19.5f, 0.35f, 0.2f, 1.5f, 10);
            Far(courtStone).Cylinder(turret + Vector3.up * 21.95f, 2.1f, 1.3f, 0.9f, 20);
            Far(courtStone).Disc(turret + Vector3.up * 21.95f, 2.1f, 20);
            Far(courtBrass).Disc(turret + Vector3.up * 19f, 2.15f, 20);
            Far(courtBrass).Cylinder(turret + Vector3.up * 22.85f, 1.3f, 0f, 2.6f, 20);
            Solid(turret + Vector3.up * 9f, new Vector3(4f, 18f, 4f));
        }

        Far(courtStone).Arch(G(0f, 0f, 0f), 90f, 10.4f, 7.2f, 5.4f, top, 8f, 28);
        Slab(courtBrass, -4.4f, 4.4f, top, top + 0.4f, 11.9f);
        Mass(courtStone, -3.6f, 3.6f, top + 0.4f, top + 1.5f, -11f, 11f, false);
        lamps.Add(G(6f, 5f, 0f));
    }

    // ---------------------------------------------------------------- Water and walks

    private void GardenWater()
    {
        // Steps up onto the walks, split around the head of the channel.
        for (int i = 0; i < 4; i++) Mass(courtStone, 6f + i * 0.5f, 12f, 0f, 0.15f * (i + 1), -11.5f, 11.5f);

        Channel(12f, 100f, 2.6f);
        Channel(136f, 184f, 5.2f);
        CrossChannel(1);
        CrossChannel(-1);

        // The eight sided pool where the four waters meet.
        Vector3 heart = G(118f, 0f, 0f);
        Far(plaza).Cylinder(heart, 23f, 23f, WalkTop, 8);
        Solid(heart + Vector3.up * (WalkTop * 0.5f), new Vector3(42.4f, WalkTop, 17.6f));
        Solid(heart + Vector3.up * (WalkTop * 0.5f), new Vector3(17.6f, WalkTop, 42.4f));
        Solid(heart + Vector3.up * (WalkTop * 0.5f), new Vector3(42.4f, WalkTop, 17.6f), 45f);
        Solid(heart + Vector3.up * (WalkTop * 0.5f), new Vector3(17.6f, WalkTop, 42.4f), 45f);
        Far(courtStone).Cylinder(heart, 14.6f, 14.4f, 1.0f, 8);
        Far(courtBrass).Cylinder(heart, 13.9f, 13.9f, 1.02f, 8);
        Far(water).Cylinder(heart, 13.6f, 13.6f, 1.04f, 8);
        Solid(heart + Vector3.up * 0.5f, new Vector3(26f, 1f, 11f));
        Solid(heart + Vector3.up * 0.5f, new Vector3(11f, 1f, 26f));
        Solid(heart + Vector3.up * 0.5f, new Vector3(26f, 1f, 11f), 45f);
        Solid(heart + Vector3.up * 0.5f, new Vector3(11f, 1f, 26f), 45f);
        float lift = 1.0f;
        foreach (float radius in new[] { 3.4f, 2.0f, 1.0f })
        {
            Far(courtStone).Cylinder(heart + Vector3.up * lift, radius * 0.24f, radius * 0.16f, 0.9f, 16);
            Far(courtStone).Cylinder(heart + Vector3.up * (lift + 0.9f), radius * 0.3f, radius, 0.32f, 24);
            Far(water).Cylinder(heart + Vector3.up * (lift + 1.2f), radius * 0.93f, radius * 0.93f, 0.04f, 24);
            lift += 1.1f;
        }

        for (int i = 0; i < 8; i++)
        {
            Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            GardenLamp(heart + way * 19.5f + Vector3.up * WalkTop, i % 2 == 0);
        }
    }

    private void Channel(float from, float to, float half)
    {
        foreach (int side in new[] { -1, 1 })
        {
            Mass(plaza, from, to, 0f, WalkTop, side * (half + 0.3f), side * (half + 6.6f));
            Mass(courtStone, from, to, 0f, WalkTop + 0.14f, side * half, side * (half + 0.42f));
            Mass(courtBrass, from, to, WalkTop + 0.14f, WalkTop + 0.17f, side * (half + 0.12f), side * (half + 0.24f), false);
            int count = 0;
            for (float u = from + 4f; u < to - 1f; u += 7f)
            {
                Cypress(G(u, 0f, side * (half + 8.6f)), Vary(8.2f, 10.4f));
                if (count++ % 2 == 0) GardenLamp(G(u + 3.5f, WalkTop, side * (half + 5.7f)), count % 4 == 1);
            }
        }

        Far(water).Plate(GardenGate - to, -half, GardenGate - from, half, WalkTop - 0.16f);
        Solid(G((from + to) * 0.5f, 0.1f, 0f), new Vector3(to - from, 0.2f, half * 2f));
        for (float u = from + 3f; u < to; u += 6f)
        {
            Vector3 jet = G(u, 0.1f, 0f);
            Near(courtBrass).Cylinder(jet, 0.09f, 0.05f, 0.62f, 8);
            Near(courtStone).Cylinder(jet, 0.42f, 0.36f, 0.42f, 12);
        }
    }

    private void CrossChannel(int side)
    {
        const float half = 2.6f;
        const float from = 20f;
        const float to = GardenHalf - 7f;
        foreach (int hand in new[] { -1, 1 })
        {
            Mass(plaza, 118f + hand * (half + 0.3f), 118f + hand * (half + 6.6f), 0f, WalkTop, side * from, side * to);
            Mass(courtStone, 118f + hand * half, 118f + hand * (half + 0.42f), 0f, WalkTop + 0.14f, side * from, side * to);
            for (float v = from + 7f; v < to - 2f; v += 7f) Cypress(G(118f + hand * (half + 8.6f), 0f, side * v), Vary(7.6f, 9.6f));
        }

        Far(water).Plate(GardenGate - 118f - half, Mathf.Min(side * from, side * to), GardenGate - 118f + half,
            Mathf.Max(side * from, side * to), WalkTop - 0.16f);
        Solid(G(118f, 0.1f, side * (from + to) * 0.5f), new Vector3(half * 2f, 0.2f, to - from));
    }

    private void Cypress(Vector3 foot, float height)
    {
        Near(bark).Cylinder(foot, 0.17f, 0.12f, height * 0.16f, 8);
        MeshSink crown = Far(leaves[0]);
        crown.Clump(foot + Vector3.up * (height * 0.36f), new Vector3(0.098f, 0.27f, 0.098f) * height, foot.x);
        crown.Clump(foot + Vector3.up * (height * 0.60f), new Vector3(0.080f, 0.26f, 0.080f) * height, foot.z);
        crown.Clump(foot + Vector3.up * (height * 0.80f), new Vector3(0.048f, 0.21f, 0.048f) * height, foot.x + foot.z);
        Solid(foot + Vector3.up * 1.2f, new Vector3(0.7f, 2.4f, 0.7f));
    }

    private void GardenLamp(Vector3 foot, bool lit)
    {
        Far(courtStone).Box(foot + Vector3.up * 0.14f, new Vector3(0.42f, 0.28f, 0.42f));
        Far(courtBrass).Cylinder(foot + Vector3.up * 0.28f, 0.07f, 0.05f, 0.72f, 8);
        Far(lampHead).Cylinder(foot + Vector3.up * 1.02f, 0.09f, 0.13f, 0.26f, 8);
        Far(courtBrass).Cylinder(foot + Vector3.up * 1.28f, 0.2f, 0f, 0.2f, 8);
        Solid(foot + Vector3.up * 0.6f, new Vector3(0.4f, 1.2f, 0.4f));
        if (lit) lamps.Add(foot + Vector3.up * 1.6f);
    }

    // ---------------------------------------------------------------- Beds

    private void GardenBeds()
    {
        foreach (int side in new[] { -1, 1 })
        {
            Quarter(16f, 104f, side * 13f, side * (GardenHalf - 9f));
            Quarter(132f, 180f, side * 16f, side * (GardenHalf - 9f));
        }
    }

    /// <summary>One quarter of the garden: square beds inside low hedges, roses at the corners, fruit trees in the middle.</summary>
    private void Quarter(float u0, float u1, float v0, float v1)
    {
        int across = Mathf.Max(2, Mathf.RoundToInt((u1 - u0) / 15f));
        int along = Mathf.Max(2, Mathf.RoundToInt(Mathf.Abs(v1 - v0) / 15f));
        float w = (u1 - u0) / across;
        float d = (v1 - v0) / along;
        for (int i = 0; i < across; i++)
        {
            for (int j = 0; j < along; j++)
            {
                float a = u0 + w * i + 1.3f, b = u0 + w * (i + 1) - 1.3f;
                float s = Mathf.Sign(d);
                float c = v0 + d * j + 1.3f * s, e = v0 + d * (j + 1) - 1.3f * s;
                float gu = 118f - (a + b) * 0.5f, gv = (c + e) * 0.5f;
                if (gu * gu + gv * gv < 32f * 32f) continue;   // The pool's own ground.

                MeshSink hedge = Far(leaves[0]);
                float cu = (a + b) * 0.5f, cv = (c + e) * 0.5f, lu = b - a, lv = Mathf.Abs(e - c);
                hedge.Box(G(cu, 0.34f, c), new Vector3(lu, 0.64f, 0.6f));
                hedge.Box(G(cu, 0.34f, e), new Vector3(lu, 0.64f, 0.6f));
                hedge.Box(G(a, 0.34f, cv), new Vector3(0.6f, 0.64f, lv));
                hedge.Box(G(b, 0.34f, cv), new Vector3(0.6f, 0.64f, lv));
                Solid(G(cu, 0.3f, c), new Vector3(lu, 0.6f, 0.5f));
                Solid(G(cu, 0.3f, e), new Vector3(lu, 0.6f, 0.5f));
                Solid(G(a, 0.3f, cv), new Vector3(0.5f, 0.6f, lv));
                Solid(G(b, 0.3f, cv), new Vector3(0.5f, 0.6f, lv));

                for (int k = 0; k < 9; k++)
                {
                    Vector3 spot = G(Vary(a + 1.3f, b - 1.3f), 0.28f, Mathf.Lerp(c, e, Vary(0.14f, 0.86f)));
                    float big = Vary(0.42f, 0.8f);
                    Near(k % 3 == 0 ? leaves[0] : roses).Clump(spot, new Vector3(big, big * 0.62f, big), k * 3f + i);
                }

                if ((i + j) % 2 == 0) Tree(G(cu, 0.02f, cv), Vary(0.95f, 1.25f));
            }
        }
    }

    // ---------------------------------------------------------------- Pavilion

    private void Pavilion()
    {
        const float front = 188f;
        const float deck = 1.8f;
        for (int i = 0; i < 6; i++) Mass(courtStone, front - 3f + i * 0.5f, front + 1f, 0f, WalkTop + 0.2f * (i + 1), -9f, 9f);
        Mass(courtStone, front, front + 40f, 0f, deck, -23f, 23f);
        Mass(courtTile, front - 0.05f, front + 40f, deck - 0.55f, deck - 0.2f, -23.05f, 23.05f, false);
        Mass(plaza, front + 0.6f, front + 21f, deck, deck + 0.04f, -22.4f, 22.4f, false);

        // The hall of columns, open on three sides.
        const float shaft = 10.4f;
        for (int row = 0; row < 3; row++)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 foot = G(front + 2.6f + row * 6.6f, deck, -19f + i * 7.6f);
                Far(courtStone).Cylinder(foot, 0.72f, 0.60f, 0.42f, 8);
                Far(courtBrass).Cylinder(foot + Vector3.up * 0.42f, 0.44f, 0.40f, 0.14f, 16);
                Far(wood).Cylinder(foot + Vector3.up * 0.5f, 0.33f, 0.24f, shaft - 2.1f, 12);
                float up = shaft - 1.6f;
                foreach (float radius in new[] { 0.36f, 0.54f, 0.78f, 1.06f })   // Opens like a flower under the roof.
                {
                    Far(wood).Cylinder(foot + Vector3.up * up, radius * 0.66f, radius, 0.4f, 8);
                    Far(wood).Disc(foot + Vector3.up * up, radius * 0.66f, 8);
                    up += 0.4f;
                }

                Solid(foot + Vector3.up * 3f, new Vector3(0.8f, 6f, 0.8f));
            }
        }

        float roof = deck + shaft;
        Slab(wood, front - 0.6f, front + 21f, roof, roof + 0.7f, 23.6f);
        Slab(courtBrass, front - 1.1f, front + 21f, roof + 0.7f, roof + 0.95f, 24.1f);
        Slab(courtTile, front - 0.9f, front + 21f, roof + 0.95f, roof + 1.75f, 23.9f);
        Slab(courtStone, front - 1.3f, front + 21f, roof + 1.75f, roof + 2.05f, 24.3f);

        // The house behind it: a great doorway between two smaller ones, all lit from inside.
        const float hall = front + 21f;
        float tall = roof + 3.4f;
        Mass(courtStone, hall + 5f, front + 40f, deck, tall, -23f, 23f);
        Doorway(hall, 0f, 9.6f, 6.1f, 3.9f, tall);
        foreach (int side in new[] { -1, 1 })
        {
            Doorway(hall, side * 13f, 6.0f, 4.1f, 2.4f, tall);
            Mass(courtStone, hall, hall + 5f, deck, tall, side * 4.8f, side * 10f);
            Mass(courtStone, hall, hall + 5f, deck, tall, side * 16f, side * 23f);
            Mass(courtTile, hall - 0.06f, hall, deck + 0.8f, tall - 1.2f, side * 5.4f, side * 6.0f, false);
            Mass(courtTile, hall - 0.06f, hall, deck + 0.8f, tall - 1.2f, side * 8.8f, side * 9.4f, false);
            lamps.Add(G(front + 11f, deck + 5f, side * 11f));
        }

        Slab(courtBrass, hall - 0.4f, front + 40.4f, tall, tall + 0.3f, 23.4f);
        Mass(courtStone, hall, front + 40f, tall + 0.3f, tall + 1.3f, -23f, 23f, false);

        // Lantern room over the middle, the highest point of the garden.
        Vector3 crown = G(hall + 10f, tall + 1.3f, 0f);
        Far(courtStone).Cylinder(crown, 5.4f, 5.4f, 1.2f, 8);
        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 0.25f;
            Far(courtStone).Cylinder(crown + new Vector3(Mathf.Cos(a) * 4.4f, 1.2f, Mathf.Sin(a) * 4.4f), 0.34f, 0.28f, 4.2f, 8);
        }

        Far(lampHead).Cylinder(crown + Vector3.up * 1.4f, 0.8f, 0.5f, 2.6f, 12);
        Far(courtStone).Cylinder(crown + Vector3.up * 5.4f, 5.3f, 5.0f, 0.8f, 8);
        Far(courtStone).Disc(crown + Vector3.up * 5.4f, 5.3f, 8);
        Far(courtTile).Cylinder(crown + Vector3.up * 6.2f, 4.7f, 3.6f, 1.7f, 16);
        Far(courtTile).Cylinder(crown + Vector3.up * 7.9f, 3.6f, 1.6f, 1.9f, 16);
        Far(courtTile).Cylinder(crown + Vector3.up * 9.8f, 1.6f, 0f, 2.2f, 16);
        Far(courtBrass).Cylinder(crown + Vector3.up * 11.6f, 0.12f, 0.02f, 2.4f, 8);
        lamps.Add(G(hall - 2f, deck + 4f, 0f));
    }

    private void Doorway(float u, float v, float width, float spring, float rise, float top)
    {
        const float deck = 1.8f;
        Far(courtStone).Arch(G(u + 2.5f, deck, v), 90f, width, spring, rise, top - deck, 5f, 24);
        Mass(homeGlow, u + 4.9f, u + 5.05f, deck, deck + (spring + rise), v - width * 0.5f, v + width * 0.5f, false);
        // Lattice in front of the light.
        for (float x = -width * 0.5f + 0.3f; x < width * 0.5f; x += 0.6f)
        {
            Near(wood).Box(G(u + 4.5f, deck + (spring + rise) * 0.5f, v + x), new Vector3(0.12f, spring + rise, 0.1f));
        }

        for (float y = 0.5f; y < spring + rise; y += 0.6f)
        {
            Near(wood).Box(G(u + 4.5f, deck + y, v), new Vector3(0.12f, 0.1f, width));
        }
    }
}
