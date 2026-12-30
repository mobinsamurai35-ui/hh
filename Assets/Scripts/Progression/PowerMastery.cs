using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class PowerUse
{
    public string id;
    public int uses;
}

/// <summary>
/// The more a power is used, the more of it can be seen. Five ranks for every power: at first it is a small thing in his hand, at the
/// end the street stands in it. Only the show grows: damage, reach and cost belong to the being's trust and the tree.
/// </summary>
public static class PowerMastery
{
    public const int Highest = 5;
    private static readonly int[] Needs = { 0, 10, 30, 70, 150 };
    private static readonly Dictionary<string, int> Uses = new Dictionary<string, int>();

    /// <summary>Developer mode: every power at this rank. 0 is off.</summary>
    public static int Forced;

    /// <summary>(power, its new rank)</summary>
    public static event Action<string, int> Grew;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Uses.Clear();
        Forced = 0;
        Grew = null;
    }

    public static int UsesOf(string id) => Uses.TryGetValue(id, out int count) ? count : 0;

    public static int RankOf(string id)
    {
        if (Forced > 0) return Mathf.Min(Forced, Highest);

        int count = UsesOf(id), rank = 1;
        while (rank < Highest && count >= Needs[rank]) rank++;
        return rank;
    }

    /// <summary>How many more times until it grows. 0 at the highest rank.</summary>
    public static int Left(string id)
    {
        int count = UsesOf(id);
        foreach (int need in Needs) if (count < need) return need - count;
        return 0;
    }

    /// <summary>It has been used once more. Returns the rank it is shown at.</summary>
    public static int Use(string id)
    {
        if (Forced > 0) return RankOf(id);

        int before = RankOf(id);
        Uses[id] = UsesOf(id) + 1;
        int now = RankOf(id);
        if (now > before) Grew?.Invoke(id, now);
        return now;
    }

    public static List<PowerUse> Capture()
    {
        List<PowerUse> all = new List<PowerUse>();
        foreach (KeyValuePair<string, int> power in Uses) all.Add(new PowerUse { id = power.Key, uses = power.Value });
        return all;
    }

    public static void Restore(List<PowerUse> all)
    {
        Uses.Clear();
        if (all == null) return;
        foreach (PowerUse power in all) if (!string.IsNullOrEmpty(power.id)) Uses[power.id] = Mathf.Max(0, power.uses);
    }
}
