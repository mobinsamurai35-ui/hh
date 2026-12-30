using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The way to the King's house, north of the city at the end of the main street. The asphalt stops at a square where people
/// used to wait to be heard; then a bridge over black water, a wall with one great gate, and a long court of broken columns
/// around a still pool. Only after all of that does the stair of the palace begin.
/// </summary>
public sealed partial class CityDistricts
{
    private const float WaySquare = 38f;        // Metres north of the city's edge: the square ends, the water begins.
    private const float WayWater = 66f;         // The far bank, and the foot of the wall.
    private const float WayCourt = 82f;         // Behind the gate.
    private const float WayTerrace = 174f;      // Low steps up to the ground the palace stands on.
    private const float WayStair = 197.5f;      // The first step of the palace.
    private const float SquareHalf = 58f;
    private const float CourtHalf = 92f;
    private const float WallReach = 236f;
    private const float WayTop = 0.15f;

    private Material gateStone, gateDark, gateIron, gateCloth;

    /// <summary>A point on the way: u metres north of the city's edge, x metres east of its middle.</summary>
    private static Vector3 K(float u, float y, float x) => new Vector3(x, y, CityMap.Extent + u);

    /// <summary>A box between two corners, that can also be stood on or bumped into.</summary>
    private void Bulk(Material material, float u0, float u1, float y0, float y1, float x0, float x1, bool solid = true)
    {
        Vector3 center = K((u0 + u1) * 0.5f, (y0 + y1) * 0.5f, (x0 + x1) * 0.5f);
        Vector3 size = new Vector3(Mathf.Abs(x1 - x0), y1 - y0, Mathf.Abs(u1 - u0));
        Far(material).Box(center, size);
        if (solid) Solid(center, size);
    }

    private void BuildKingsGate()
    {
        block = new BlockPlan();
        gardener = new System.Random(77);
        gateStone = Surface("Gate Stone", CitySurfaces.Concrete, 4f, new Color(0.245f, 0.222f, 0.21f), 0f, 0.36f)
            ?? Mat("Gate Stone", new Color(0.135f, 0.122f, 0.118f), 0f, 0.36f);
        gateDark = Mat("Gate Dark", new Color(0.026f, 0.023f, 0.024f), 0f, 0.3f);
        gateIron = Mat("Gate Iron", new Color(0.052f, 0.046f, 0.044f), 0.85f, 0.5f);
        gateCloth = Mat("Gate Cloth", new Color(0.085f, 0.008f, 0.010f), 0f, 0.16f);

        WayGround();
        PetitionSquare();
        WayBridge();
        GreatWall();
        GreatGate();
        ColumnCourt();

        GameObject root = Settle("The King's Gate");

        // The way is open from the main street; everywhere else the north side stays the edge of the world.
        const float e = CityMap.Extent;
        GameObject limits = new GameObject("Gate Limits");
        limits.transform.SetParent(root.transform, false);
        foreach (int side in new[] { -1, 1 })
        {
            float length = e + 4f - SquareHalf;
            AddCollider(limits, new Blocker(new Vector3(side * (SquareHalf + length * 0.5f), 120f, e + 0.5f), new Vector3(length, 250f, 1f), 0f));
            AddCollider(limits, new Blocker(K(WaySquare * 0.5f, 120f, side * (SquareHalf + 0.5f)), new Vector3(1f, 250f, WaySquare + 1f), 0f));
            AddCollider(limits, new Blocker(K(WaySquare + 0.5f, 120f, side * (SquareHalf + 9f) * 0.5f), new Vector3(SquareHalf - 9f, 250f, 1f), 0f));
            AddCollider(limits, new Blocker(K((WaySquare + WayWater) * 0.5f, 120f, side * 9.5f), new Vector3(1f, 250f, WayWater - WaySquare), 0f));
            AddCollider(limits, new Blocker(K((WayWater + 460f) * 0.5f, 220f, side * (CourtHalf + 0.6f)), new Vector3(1f, 460f, 460f - WayWater), 0f));
        }

        AddCollider(limits, new Blocker(K(WayWater + 460f, 200f, 0f), new Vector3(520f, 460f, 1f), 0f));
    }

    /// <summary>Turns the plan into one object with two levels of detail and its colliders.</summary>
    private GameObject Settle(string name)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(world, false);
        List<Renderer> parts = Emit(root.transform, block.Far, true);
        List<Renderer> fine = Emit(root.transform, block.Near, true);
        fine.AddRange(parts);
        LODGroup group = root.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(0.5f, fine.ToArray()), new LOD(0.001f, parts.ToArray()) });
        group.RecalculateBounds();
        float near = group.size / (2f * 380f * 0.637f) * QualitySettings.lodBias;
        group.SetLODs(new[] { new LOD(Mathf.Clamp(near, 0.05f, 0.95f), fine.ToArray()), new LOD(0.001f, parts.ToArray()) });
        GameObject solids = new GameObject("Solids");
        solids.transform.SetParent(root.transform, false);
        foreach (Blocker solid in block.Solids) AddCollider(solids, solid);
        return root;
    }

    // ---------------------------------------------------------------- Ground and square

    private void WayGround()
    {
        const float e = CityMap.Extent;
        foreach (int side in new[] { -1, 1 })
        {
            // Earth beside the square, beyond the ends of the water, and inside the wall.
            Far(grass).Plate(side < 0 ? -e : SquareHalf, e, side < 0 ? -SquareHalf : e + 5f, e + WaySquare, -0.05f);
            Far(grass).Plate(side < 0 ? -e : WallReach, e + WaySquare, side < 0 ? -WallReach : e + 5f, e + WayWater, -0.05f);
            Far(grass).Plate(side < 0 ? -e : CourtHalf, e + WayWater, side < 0 ? -CourtHalf : e + 5f, 900f, -0.05f);
        }

        Bulk(plaza, 0f, WaySquare, -1f, WayTop, -SquareHalf, SquareHalf);
        Bulk(plaza, WayWater, WayStair + 14f, -1f, WayTop, -CourtHalf, CourtHalf);

        // The water, between two stone banks.
        Far(water).Plate(-WallReach, e + WaySquare, WallReach, e + WayWater, -2.1f);
        Bulk(gateStone, WaySquare - 1.4f, WaySquare, -5f, 0.32f, -WallReach, WallReach);
        Bulk(gateStone, WayWater, WayWater + 1.4f, -5f, 0.32f, -WallReach, -9f);
        Bulk(gateStone, WayWater, WayWater + 1.4f, -5f, 0.32f, 9f, WallReach);
        foreach (int side in new[] { -1, 1 }) Bulk(gateStone, WaySquare, WayWater, -5f, 0.32f, side * WallReach, side * (WallReach + 1.4f));
    }

    private void PetitionSquare()
    {
        // The middle line of the street goes on as one dark stripe with brass either side.
        Bulk(gateDark, 0f, WaySquare - 1.4f, WayTop, WayTop + 0.012f, -3.2f, 3.2f, false);
        foreach (int side in new[] { -1, 1 })
        {
            Bulk(courtBrass, 0f, WaySquare - 1.4f, WayTop, WayTop + 0.018f, side * 3.2f, side * 3.36f, false);
            for (float u = 8f; u < WaySquare - 4f; u += 9f) Bulk(gateDark, u, u + 0.5f, WayTop, WayTop + 0.012f, side * 8f, side * (SquareHalf - 2f), false);

            // Tall stones with a fire in each: the avenue.
            for (int i = 0; i < 4; i++) FireStone(K(5f + i * 9f, WayTop, side * 11.5f), i % 2 == 0 ? 8.5f : 7.2f, i != 2);

            // A low wall around it, with a bench of stone the whole way: people used to wait here for days.
            Bulk(gateStone, 0f, WaySquare, WayTop, 2.3f, side * (SquareHalf - 1.2f), side * SquareHalf);
            Bulk(courtBrass, 0f, WaySquare, 2.3f, 2.4f, side * (SquareHalf - 1.3f), side * SquareHalf, false);
            Bulk(gateStone, 3f, WaySquare - 3f, WayTop, 0.62f, side * (SquareHalf - 2.4f), side * (SquareHalf - 1.2f));
            for (int i = 0; i < 5; i++) Cypress(K(4f + i * 7.4f, WayTop, side * 21f), Vary(9f, 12.5f));
            for (int i = 0; i < 5; i++) Cypress(K(7.5f + i * 7.4f, WayTop, side * 28f), Vary(8f, 11f));

            // Slabs that carry the King's sentences, taller than any reader.
            for (int i = 0; i < 3; i++)
            {
                Vector3 foot = K(9f + i * 10f, WayTop, side * 41f);
                float high = 5.6f + i * 0.9f;
                Far(gateStone).Box(foot + Vector3.up * 0.35f, new Vector3(1.6f, 0.7f, 4.6f));
                Far(gateDark).Box(foot + Vector3.up * (0.7f + high * 0.5f), new Vector3(0.7f, high, 3.4f), side * (i - 1) * 2.5f);
                for (int line = 0; line < 9; line++)
                {
                    float wide = 2.5f - 1.2f * (float)gardener.NextDouble();
                    Near(courtBrass).Box(foot + new Vector3(-side * 0.36f, 1.7f + line * (high - 1.8f) / 9f, (wide - 2.5f) * 0.5f), new Vector3(0.03f, 0.10f, wide), side * (i - 1) * 2.5f);
                }

                Solid(foot + Vector3.up * 3f, new Vector3(1.4f, 6f, 4.4f));
            }
        }
    }

    /// <summary>A tapering stone with a bowl of fire on top. Some went out and nobody lit them again.</summary>
    private void FireStone(Vector3 foot, float high, bool burns)
    {
        Far(gateStone).Box(foot + Vector3.up * 0.3f, new Vector3(2.3f, 0.6f, 2.3f));
        Far(gateStone).Box(foot + Vector3.up * 0.8f, new Vector3(1.8f, 0.4f, 1.8f));
        Far(gateStone).Cylinder(foot + Vector3.up, 0.98f, 0.66f, high - 1f, 4);
        Far(courtTile).Cylinder(foot + Vector3.up * (high * 0.72f), 0.80f, 0.77f, 0.5f, 4);
        Far(gateStone).Cylinder(foot + Vector3.up * high, 0.55f, 1.15f, 0.42f, 12);
        FireBowl(foot + Vector3.up * (high + 0.42f), 1f, burns);
        Solid(foot + Vector3.up * high * 0.5f, new Vector3(1.9f, high, 1.9f));
    }

    private void FireBowl(Vector3 foot, float size, bool burns)
    {
        Far(gateIron).Cylinder(foot, 0.5f * size, 1.15f * size, 0.55f * size, 14);
        Far(gateIron).Cylinder(foot + Vector3.up * (0.55f * size), 1.15f * size, 1.02f * size, 0.14f * size, 14);
        Far(gateDark).Disc(foot + Vector3.up * (0.56f * size), 1.05f * size, 14);
        if (!burns) return;

        Far(lampHead).Cylinder(foot + Vector3.up * (0.5f * size), 0.62f * size, 0.78f * size, 0.4f * size, 9);
        Far(lampHead).Cylinder(foot + Vector3.up * (0.9f * size), 0.78f * size, 0.34f * size, 0.8f * size, 9);
        Far(lampHead).Cylinder(foot + new Vector3(0.05f, 1.7f, 0.04f) * size, 0.34f * size, 0f, 1.0f * size, 7);
        Far(lampHead).Cylinder(foot + new Vector3(0.38f, 0.75f, -0.2f) * size, 0.3f * size, 0f, 1.0f * size, 6);
        Far(lampHead).Cylinder(foot + new Vector3(-0.36f, 0.75f, 0.22f) * size, 0.28f * size, 0f, 0.8f * size, 6);
        lamps.Add(foot + Vector3.up * (1.6f * size));
    }

    // ---------------------------------------------------------------- Bridge

    private void WayBridge()
    {
        const float half = 8.4f;
        Bulk(plaza, WaySquare - 1.4f, WayWater + 1.4f, -0.9f, WayTop + 0.02f, -half, half);
        for (int i = 0; i < 3; i++)
        {
            float u = WaySquare + (i + 0.5f) * (WayWater - WaySquare) / 3f;
            Far(gateStone).Arch(K(u, -5f, 0f), 90f, 7.2f, 1.6f, 2.2f, 4.1f, half * 2f, 14);
            if (i == 0) continue;
            float pier = WaySquare + i * (WayWater - WaySquare) / 3f;
            Bulk(gateStone, pier - 1.1f, pier + 1.1f, -5f, -0.9f, -half - 1.1f, half + 1.1f, false);
            foreach (int side in new[] { -1, 1 }) Far(gateStone).Cylinder(K(pier, -5f, side * (half + 1.1f)), 1.1f, 0.9f, 4.4f, 10);
        }

        Bulk(gateDark, WaySquare - 1.4f, WayWater, WayTop + 0.02f, WayTop + 0.034f, -3.2f, 3.2f, false);
        foreach (int side in new[] { -1, 1 })
        {
            Bulk(gateStone, WaySquare - 2.4f, WayWater + 1.4f, -1.2f, 1.25f, side * half, side * (half + 0.7f));
            Bulk(courtBrass, WaySquare - 2.4f, WayWater + 1.4f, 1.25f, 1.33f, side * (half - 0.08f), side * (half + 0.78f), false);
            for (int i = 0; i < 5; i++)
            {
                Vector3 foot = K(WaySquare - 1.6f + i * (WayWater - WaySquare + 2f) / 4f, 1.25f, side * (half + 0.35f));
                Far(gateStone).Box(foot + Vector3.up * 0.7f, new Vector3(1.3f, 1.4f, 1.3f));
                FireBowl(foot + Vector3.up * 1.4f, 0.62f, i % 3 != 1);
            }
        }
    }

    // ---------------------------------------------------------------- Wall and gate

    /// <summary>Battlements that step up and down, along X.</summary>
    private void Crenels(float u, float y, float x0, float x1, float size)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(x1 - x0) / (size * 1.6f)));
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(x0, x1, (i + 0.5f) / count);
            int steps = gardener.NextDouble() < 0.14 ? 1 : 3;     // Some have fallen.
            for (int k = 0; k < steps; k++) Far(gateStone).Box(K(u, y + size * (0.36f * k + 0.18f), x), new Vector3(size * (1f - 0.3f * k), size * 0.36f, 0.9f));
        }
    }

    private void GreatWall()
    {
        const float high = 15f;
        const float face = WayWater + 4f;
        const float back = WayWater + 10f;
        foreach (int side in new[] { -1, 1 })
        {
            Bulk(gateStone, face, back, 0f, high, side * 22f, side * WallReach);
            Bulk(gateStone, face - 0.8f, back, 0f, 1.6f, side * 22f, side * WallReach, false);
            Bulk(courtTile, face - 0.10f, face, high - 2.7f, high - 1.5f, side * 22f, side * WallReach, false);
            Bulk(courtBrass, face - 0.35f, back + 0.35f, high, high + 0.3f, side * 22f, side * WallReach, false);
            Crenels(face + 0.6f, high + 0.3f, side * 30f, side * WallReach, 2.5f);

            for (int i = 0; i < 7; i++)
            {
                // Round towers, and between them blind arches.
                Vector3 tower = K(face, 0f, side * (54f + i * 30f));
                Far(gateStone).Cylinder(tower, 4.9f, 4.1f, high + 4f, 20);
                Far(courtBrass).Cylinder(tower + Vector3.up * (high + 4f), 4.5f, 4.5f, 0.35f, 20);
                Far(gateStone).Disc(tower + Vector3.up * (high + 4.36f), 4.5f, 20);
                for (int m = 0; m < 9; m++)
                {
                    float a = m * Mathf.PI * 2f / 9f;
                    Far(gateStone).Box(tower + new Vector3(Mathf.Cos(a) * 3.9f, high + 5.1f, Mathf.Sin(a) * 3.9f), new Vector3(1.3f, 1.5f, 1.3f), -a * Mathf.Rad2Deg);
                }

                Far(gateDark).Box(tower + new Vector3(0f, high * 0.62f, -4.42f), new Vector3(0.5f, 2.6f, 0.3f));
                for (int k = 0; k < 4; k++)
                {
                    float x = side * (54f + i * 30f - 21.6f + k * 4.8f);
                    if (Mathf.Abs(x) < 30f) continue;
                    Far(gateStone).Arch(K(face - 0.35f, 1.6f, x), 0f, 3.5f, 5.2f, 2.3f, 9.8f, 0.7f, 10);
                    Bulk(gateDark, face - 0.05f, face - 0.01f, 1.6f, 9.4f, x - 1.75f, x + 1.75f, false);
                }
            }

            // Along the court, as far as the palace.
            Bulk(gateStone, back, WayStair + 40f, 0f, 11f, side * CourtHalf, side * (CourtHalf + 4f));
            Bulk(courtBrass, back, WayStair + 40f, 11f, 11.25f, side * (CourtHalf - 0.3f), side * (CourtHalf + 4.3f), false);
            Bulk(courtTile, back, WayStair + 40f, 8.7f, 9.6f, side * (CourtHalf - 0.08f), side * CourtHalf, false);
            for (float u = back + 4f; u < WayStair + 36f; u += 6.6f)
            {
                Far(gateStone).Arch(K(u, WayTop, side * (CourtHalf - 0.45f)), 90f, 4.9f, 4.2f, 2.6f, 8.2f, 0.9f, 10);
                Far(gateStone).Box(K(u + 3.3f, 4.6f, side * (CourtHalf - 0.5f)), new Vector3(1f, 9f, 1.7f));
                Far(gateDark).Box(K(u, 3.8f, side * (CourtHalf - 0.03f)), new Vector3(0.04f, 7.2f, 4.9f));
            }

            // Between the wall and the palace something still grows.
            for (int i = 0; i < 26; i++) Cypress(K(Vary(back + 8f, WayStair + 20f), 0f, side * Vary(CourtHalf + 12f, WallReach - 10f)), Vary(9f, 15f));
        }
    }

    private void GreatGate()
    {
        const float front = WayWater - 0.2f;
        const float rear = WayCourt;
        const float top = 31f;
        const float half = 23f;

        // Three arches one inside the other: a deep porch, the gate itself, and a porch to the court.
        Far(gateStone).Arch(K(front + 2.5f, WayTop, 0f), 0f, 18.4f, 13.5f, 9.8f, top, 5f, 34);
        Far(gateStone).Arch(K(front + 6f, WayTop, 0f), 0f, 14.8f, 12.2f, 8.0f, top, 2f, 30);
        Far(gateStone).Arch(K((front + rear) * 0.5f + 1.5f, WayTop, 0f), 0f, 11.6f, 10.6f, 6.6f, top, rear - front - 10f, 28);
        Far(gateStone).Arch(K(rear - 2f, WayTop, 0f), 0f, 16f, 12.6f, 8.6f, top, 4f, 30);
        foreach (int side in new[] { -1, 1 })
        {
            Bulk(gateStone, front, front + 5f, 0f, top, side * 9.2f, side * half);
            Bulk(gateStone, front + 5f, front + 7f, 0f, top, side * 7.4f, side * half);
            Bulk(gateStone, front + 7f, rear - 4f, 0f, top, side * 5.8f, side * half);
            Bulk(gateStone, rear - 4f, rear, 0f, top, side * 8f, side * half);

            // A frame of glazed tile between two lines of brass, all the way round.
            foreach (float face in new[] { front - 0.1f, rear })
            {
                Bulk(courtTile, face, face + 0.1f, 1.4f, 27.4f, side * 10.4f, side * 12f, false);
                Bulk(courtBrass, face - 0.05f, face + 0.15f, 1.4f, 27.4f, side * 10.1f, side * 10.35f, false);
                Bulk(courtBrass, face - 0.05f, face + 0.15f, 1.4f, 27.4f, side * 12.05f, side * 12.3f, false);
                Bulk(courtTile, face, face + 0.1f, 25.8f, 27.4f, 0f, side * 12f, false);
                Bulk(courtBrass, face - 0.05f, face + 0.15f, 27.4f, 27.65f, 0f, side * 12.3f, false);
                Bulk(courtBrass, face - 0.05f, face + 0.15f, 25.5f, 25.75f, 0f, side * 10.35f, false);
            }

            // Three storeys of small deep arches beside it. In a few of them somebody keeps watch.
            for (int level = 0; level < 3; level++)
            {
                for (int k = 0; k < 2; k++)
                {
                    float x = side * (14.9f + k * 4.8f);
                    float y = 2.2f + level * 9f;
                    Far(gateStone).Arch(K(front - 0.45f, y, x), 0f, 3.2f, 4.4f, 2.1f, 8.0f, 0.9f, 10);
                    Bulk(level == 1 && k == 0 || level == 2 && k == 1 && side > 0 ? homeGlow : gateDark, front - 0.06f, front - 0.02f, y, y + 6.4f, x - 1.6f, x + 1.6f, false);
                    for (float bar = -1.2f; bar < 1.3f; bar += 0.6f) Near(gateIron).Box(K(front - 0.3f, y + 3.1f, x + bar), new Vector3(0.09f, 6.2f, 0.09f));
                }

                Bulk(gateStone, front - 0.9f, front, 1.2f + level * 9f, 2.0f + level * 9f, side * 12.6f, side * half, false);
            }

            // Bastions at the corners, higher than the gate, with a fire on each.
            Vector3 tower = K(front + 7f, 0f, side * (half + 4.2f));
            Far(gateStone).Cylinder(tower, 6.6f, 5.2f, 36f, 26);
            for (int ring = 0; ring < 3; ring++) Far(courtTile).Cylinder(tower + Vector3.up * (11f + ring * 9.4f), 6.26f - ring * 0.37f, 6.24f - ring * 0.37f, 1.1f, 26);
            Far(gateStone).Cylinder(tower + Vector3.up * 36f, 5.2f, 6.4f, 1.6f, 26);
            Far(courtBrass).Cylinder(tower + Vector3.up * 37.6f, 6.5f, 6.5f, 0.4f, 26);
            Far(gateStone).Disc(tower + Vector3.up * 38.02f, 6.5f, 26);
            for (int m = 0; m < 12; m++)
            {
                float a = m * Mathf.PI / 6f;
                Far(gateStone).Box(tower + new Vector3(Mathf.Cos(a) * 5.7f, 39f, Mathf.Sin(a) * 5.7f), new Vector3(1.3f, 2f, 1.5f), -a * Mathf.Rad2Deg);
            }

            FireBowl(tower + Vector3.up * 38f, 2.6f, true);
            Solid(tower + Vector3.up * 18f, new Vector3(10f, 36f, 10f));

            // His colours: two long cloths, the only colour here.
            Far(gateCloth).Box(K(front - 1.1f, 17.5f, side * 11.2f), new Vector3(2.3f, 18f, 0.08f));
            Far(gateIron).Box(K(front - 1.1f, 26.6f, side * 11.2f), new Vector3(2.9f, 0.22f, 0.22f));
            Near(courtBrass).Box(K(front - 1.16f, 9.0f, side * 11.2f), new Vector3(2.3f, 0.35f, 0.05f));

            // The doors stand open. They are as thick as a man is wide.
            float swing = side * 74f;
            Vector3 hinge = K(rear - 6.5f, 0f, side * 5.7f);
            Vector3 along = Quaternion.Euler(0f, swing, 0f) * new Vector3(-side, 0f, 0f);
            Far(gateIron).Box(hinge + along * 2.9f + Vector3.up * 5.6f, new Vector3(5.8f, 11f, 0.7f), swing);
            for (int row = 0; row < 6; row++)
            {
                Near(courtBrass).Box(hinge + along * 2.9f + Vector3.up * (1.2f + row * 1.8f), new Vector3(5.7f, 0.16f, 0.8f), swing);
                for (int k = 0; k < 6; k++) Near(courtBrass).Box(hinge + along * (0.6f + k * 0.92f) + Vector3.up * (2.1f + row * 1.8f), new Vector3(0.24f, 0.24f, 0.9f), swing + 0.01f);
            }

            FireBowl(K(front - 2.4f, WayTop + 1.4f, side * 13.6f), 1.25f, true);
            Far(gateStone).Box(K(front - 2.4f, WayTop + 0.7f, side * 13.6f), new Vector3(2f, 1.4f, 2f));
            Solid(K(front - 2.4f, 1.2f, side * 13.6f), new Vector3(2f, 2.4f, 2f));
            lamps.Add(K((front + rear) * 0.5f, 6f, side * 3f));
        }

        // The grille hangs over everyone who goes in.
        for (float x = -5.2f; x <= 5.3f; x += 1.3f)
        {
            Far(gateIron).Box(K(front + 9f, 14.6f, x), new Vector3(0.26f, 8.4f, 0.26f));
            Far(gateIron).Cylinder(K(front + 9f, 9.4f, x), 0.02f, 0.24f, 1.0f, 4);
        }

        for (int i = 0; i < 4; i++) Far(gateIron).Box(K(front + 9f, 11.2f + i * 2f, 0f), new Vector3(11.4f, 0.24f, 0.3f));

        Bulk(courtTile, front - 0.3f, rear + 0.3f, top, top + 1.8f, -half - 0.3f, half + 0.3f, false);
        Bulk(courtBrass, front - 0.9f, rear + 0.9f, top + 1.8f, top + 2.2f, -half - 0.8f, half + 0.8f, false);
        Crenels(front - 0.2f, top + 2.2f, -half - 0.6f, half + 0.6f, 3.4f);
        Crenels(rear + 0.2f, top + 2.2f, -half - 0.6f, half + 0.6f, 3.4f);
        Solid(K((front + rear) * 0.5f, top - 3f, 0f), new Vector3(20f, 6f, rear - front));
    }

    // ---------------------------------------------------------------- The court

    private void ColumnCourt()
    {
        const float from = WayCourt + 10f;
        const float to = WayTerrace - 12f;
        const float half = 7.5f;

        // Water with nothing moving in it.
        foreach (int side in new[] { -1, 1 })
        {
            Bulk(gateStone, from - 1f, to + 1f, WayTop, 0.72f, side * half, side * (half + 1.1f));
            Bulk(courtBrass, from - 1f, to + 1f, 0.72f, 0.76f, side * (half + 0.35f), side * (half + 0.6f), false);
        }

        Bulk(gateStone, from - 1.1f, from, WayTop, 0.72f, -half, half);
        Bulk(gateStone, to, to + 1.1f, WayTop, 0.72f, -half, half);
        Far(gateDark).Plate(-half, CityMap.Extent + from, half, CityMap.Extent + to, WayTop + 0.02f);
        Far(water).Plate(-half, CityMap.Extent + from, half, CityMap.Extent + to, 0.56f);
        Solid(K((from + to) * 0.5f, 0.3f, 0f), new Vector3(half * 2f, 0.5f, to - from));

        foreach (int side in new[] { -1, 1 })
        {
            // A dark strip leads round the pool.
            Bulk(gateDark, WayCourt, WayTerrace, WayTop, WayTop + 0.012f, side * 12.6f, side * 16.2f, false);
            for (int i = 0; i < 8; i++)
            {
                float u = WayCourt + 6f + i * 10.6f;
                GreatColumn(K(u, WayTop, side * 21f), i * 2 + (side > 0 ? 1 : 0));
                GreatColumn(K(u + 5.3f, WayTop, side * 32f), i * 2 + (side > 0 ? 7 : 4));
                if (i % 2 == 1) FireStone(K(u - 5.3f, WayTop, side * 21f), 4.4f, i != 5);
            }

            for (int i = 0; i < 9; i++)
            {
                float u = WayCourt + 5f + i * 9.4f;
                Cypress(K(u, WayTop, side * 46f), Vary(10f, 14f));
                Cypress(K(u + 4.7f, WayTop, side * 55f), Vary(9f, 13f));
                if (i % 2 == 0) Tree(K(u + 2f, WayTop, side * Vary(66f, 82f)), Vary(1.1f, 1.6f));
                Far(leaves[0]).Box(K(u, 0.55f, side * 41f), new Vector3(1.1f, 0.8f, 7.6f));
                Solid(K(u, 0.5f, side * 41f), new Vector3(0.9f, 0.9f, 7.6f));
            }
        }

        // Up to the ground the palace stands on.
        const float deck = 1.45f;
        const int steps = 6;
        for (int i = 0; i < steps; i++)
        {
            float y = WayTop + (deck - WayTop) * (i + 1f) / steps;
            Bulk(i % 2 == 0 ? gateStone : plaza, WayTerrace + i * 0.55f, WayStair + 14f, 0f, y, -CourtHalf, CourtHalf);
        }

        foreach (int side in new[] { -1, 1 })
        {
            foreach (float x in new[] { 18f, 46f, 74f })
            {
                Vector3 foot = K(WayTerrace + 6f, deck, side * x);
                Far(gateStone).Box(foot + Vector3.up * 1.1f, new Vector3(4.2f, 2.2f, 4.2f));
                Far(courtTile).Box(foot + Vector3.up * 1.75f, new Vector3(4.28f, 0.36f, 4.28f));
                Far(courtBrass).Box(foot + Vector3.up * 2.28f, new Vector3(4.6f, 0.16f, 4.6f));
                FireBowl(foot + Vector3.up * 2.3f, 1.9f, x < 60f || side > 0);
                Solid(foot + Vector3.up * 1.2f, new Vector3(4.2f, 2.4f, 4.2f));
            }
        }
    }

    /// <summary>A fluted column of a roof that is gone. Most are broken, each at its own height, and what fell still lies there.</summary>
    private void GreatColumn(Vector3 foot, int seed)
    {
        const float full = 15f;
        float dice = Mathf.Repeat(Mathf.Sin(seed * 12.99f + 3f) * 437.6f, 1f);
        bool whole = dice > 0.62f;
        float high = whole ? full : full * (0.22f + 0.95f * dice);
        Far(gateStone).Box(foot + Vector3.up * 0.25f, new Vector3(3.2f, 0.5f, 3.2f));
        Far(gateStone).Cylinder(foot + Vector3.up * 0.5f, 1.45f, 1.28f, 0.75f, 20);
        Far(gateStone).Cylinder(foot + Vector3.up * 1.25f, 1.28f, 0.92f, 0.5f, 20);
        Far(gateStone).Cylinder(foot + Vector3.up * 1.7f, 0.86f, Mathf.Lerp(0.86f, 0.68f, high / full), high - 1.7f, 18);
        for (int k = 0; k < 18; k += 2)
        {
            float a = k * Mathf.PI / 9f;
            Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Near(gateStone).Stick(foot + way * 0.88f + Vector3.up * 1.8f, foot + way * Mathf.Lerp(0.88f, 0.70f, high / full) + Vector3.up * (high - 0.1f), 0.075f, 0.06f, 4);
        }

        Solid(foot + Vector3.up * (high * 0.5f), new Vector3(1.9f, high, 1.9f));
        if (whole)
        {
            Vector3 head = foot + Vector3.up * high;
            Far(gateStone).Cylinder(head, 0.7f, 1.15f, 0.7f, 18);
            Far(gateStone).Cylinder(head + Vector3.up * 0.7f, 1.15f, 0.8f, 0.5f, 18);
            Far(gateStone).Box(head + Vector3.up * 1.55f, new Vector3(1.5f, 0.8f, 3.6f));
            foreach (int end in new[] { -1, 1 })
            {
                Far(gateStone).Box(head + new Vector3(0f, 2.3f, end * 1.7f), new Vector3(1.3f, 1.4f, 0.95f));
                Far(gateStone).Box(head + new Vector3(0f, 2.1f, end * 2.4f), new Vector3(0.9f, 0.75f, 0.8f));
            }

            return;
        }

        // The broken edge, and its drums on the ground.
        for (int k = 0; k < 5; k++)
        {
            float a = k * 1.26f + dice * 6f;
            Far(gateStone).Cylinder(foot + new Vector3(Mathf.Cos(a) * 0.4f, high - 0.15f, Mathf.Sin(a) * 0.4f), 0.36f, 0.04f, 0.4f + 0.9f * Mathf.Repeat(dice * (k + 3f) * 7.3f, 1f), 5);
        }

        for (int k = 0; k < 2; k++)
        {
            float a = dice * 40f + k * 2.2f;
            Vector3 lie = foot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (2.6f + 1.1f * k) + Vector3.up * 0.72f;
            Vector3 way = new Vector3(Mathf.Sin(a * 1.7f), 0f, Mathf.Cos(a * 1.7f)) * 0.95f;
            Far(gateStone).Stick(lie - way, lie + way, 0.8f, 0.78f, 14);
            Far(gateStone).Stick(lie - way * 1.01f, lie - way, 0.02f, 0.8f, 14);
            Far(gateStone).Stick(lie + way, lie + way * 1.01f, 0.78f, 0.02f, 14);
            Solid(lie, new Vector3(1.7f, 1.4f, 1.7f), a * 57.3f);
        }
    }
}
