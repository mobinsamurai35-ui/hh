using System; using System.Collections.Generic; using UnityEngine;
public static class SummonX {
    public static List<string> Guests(BodySystem build, MassProgression growth)
    {
        List<string> guests = new List<string>();
        foreach (string id in build.Vowed(build.Style.Id)) if (growth.IsBound(id)) guests.Add(id);

        List<BeingInfo> rest = new List<BeingInfo>(MassProgression.Beings);
        rest.Sort((a, b) => growth.Trust(b.Id) != growth.Trust(a.Id)
            ? growth.Trust(b.Id).CompareTo(growth.Trust(a.Id))
            : b.Depth.CompareTo(a.Depth));
        foreach (BeingInfo being in rest) if (growth.IsBound(being.Id) && !guests.Contains(being.Id)) guests.Add(being.Id);

        if (guests.Count > build.Mods.SummonSlots) guests.RemoveRange(build.Mods.SummonSlots, guests.Count - build.Mods.SummonSlots);
        return guests;
    }

}
public static class HuntX {
    private static readonly int[] WeightAt = { 0, 150, 450, 1100, 2400 };
    public static int WeightOf(int mass)
    {
        int weight = 0;
        for (int i = 0; i < WeightAt.Length; i++) if (mass >= WeightAt[i]) weight = i;
        return weight;
    }

    public static float MinutesToFind(int weight) => weight <= 0 ? float.PositiveInfinity : 9f - weight * 0.9f;
    public static int[] Party(int weight)
    {
        switch (weight)
        {
            case 1: return new[] { 0 };
            case 2: return new[] { 0, 0 };
            case 3: return new[] { 1, 0, 0 };
            default: return new[] { 2, 1, 1 };
        }
    }

}
