using System;
using UnityEngine;

/// <summary>One step of the tree. Five in a branch, each needing the one before it.</summary>
public sealed class TreeNode
{
    public string Id;
    public string Name;
    public string Effect;
    public int Branch;      // 0 to 5 are the fighting styles, 6 is the Pact with the beings.
    public int Tier;        // 1 to 5.
    public Action<BodyMods> Apply;

    public int Mass => TechTree.MassCost[Tier - 1];
    public int Seals => TechTree.SealCost[Tier - 1];
}

/// <summary>
/// The long road. Mass alone is not enough: Seals come only from bosses and from the hunters that a heavy
/// purse attracts. The last step of a style works in every style, so each branch is worth finishing.
/// </summary>
public static class TechTree
{
    public const int Tiers = 5;
    public const int PactBranch = 6;

    public static readonly int[] MassCost = { 80, 180, 380, 750, 1400 };
    public static readonly int[] SealCost = { 0, 1, 3, 6, 10 };
    public static readonly int[] MasteryNeeded = { 1, 3, 5, 8, 10 };   // For style branches.
    public static readonly int[] DepthNeeded = { 1, 2, 3, 4, 5 };      // For the Pact.

    public static readonly TreeNode[] Nodes =
    {
        Node(0, 1, "Quick Fingers", "Signs cost 10% less", m => m.SignCost *= 0.9f),
        Node(0, 2, "Deep Ink", "+10% sign power", m => m.SignPower *= 1.1f),
        Node(0, 3, "Cold Ink", "Signs return 20% sooner", m => m.SignHaste *= 0.8f),
        Node(0, 4, "Black Brush", "+15% sign power", m => m.SignPower *= 1.15f),
        Node(0, 5, "Nine Signs", "Four-letter signs in every style", m => m.Perks |= BodyPerk.FourSigns),

        Node(1, 1, "Broken Knuckles", "+12% guard break", m => m.Poise *= 1.12f),
        Node(1, 2, "Second Wind", "+15% stamina recovery", m => m.StaminaRegen *= 1.15f),
        Node(1, 3, "Red Hour", "+20% damage under a third of health", m => m.Perks |= BodyPerk.RedHour),
        Node(1, 4, "Iron Diet", "+10% melee damage", m => m.Melee *= 1.1f),
        Node(1, 5, "Blood Debt", "Kills heal in every style", m => m.Perks |= BodyPerk.BlackBlood),

        Node(2, 1, "Still Water", "Wider parry window", m => m.ParryBonus += 0.03f),
        Node(2, 2, "Long Shadow", "+8% reach", m => m.Reach *= 1.08f),
        Node(2, 3, "One Cut", "+15% heavy damage", m => m.HeavyDamage *= 1.15f),
        Node(2, 4, "No Master", "+8% attack speed", m => m.AttackSpeed *= 1.08f),
        Node(2, 5, "Empty Sheath", "After a perfect roll the next hit doubles, in every style", m => m.Perks |= BodyPerk.EmptySheath),

        Node(3, 1, "Light Step", "+5% speed", m => m.MoveSpeed *= 1.05f),
        Node(3, 2, "Smoke Lungs", "Rolls cost 15% less", m => m.RollCost *= 0.85f),
        Node(3, 3, "Blur", "+8% attack speed", m => m.AttackSpeed *= 1.08f),
        Node(3, 4, "Thousand Cuts", "+10% melee damage", m => m.Melee *= 1.1f),
        Node(3, 5, "Nobody There", "Rolling through a blow slows enemies, in every style", m => m.Perks |= BodyPerk.Afterimage),

        Node(4, 1, "Bedrock", "+20 health", m => m.Health += 20f),
        Node(4, 2, "Wall", "Stronger guard", m => m.Guard += 0.06f),
        Node(4, 3, "Slow Mountain", "Much harder to stagger", m => m.Toughness += 20f),
        Node(4, 4, "Landslide", "+15% heavy damage", m => m.HeavyDamage *= 1.15f),
        Node(4, 5, "Unmoved", "Light hits cannot stop your swing, in every style", m => m.Perks |= BodyPerk.Steadfast),

        Node(5, 1, "Longer Leash", "Called beings stay 25% longer", m => m.SummonTime *= 1.25f),
        Node(5, 2, "Louder Call", "+15% damage from called beings", m => m.SummonPower *= 1.15f),
        Node(5, 3, "Third Chair", "Call one more being", m => m.SummonSlots += 1),
        Node(5, 4, "Shared Hunger", "Beings use 12% less light", m => m.Drain *= 0.88f),
        Node(5, 5, "Full House", "Call one more being, in every style", m => m.SummonSlots += 1),

        Node(6, 1, "First Promise", "+5% being damage", m => m.BeingPower *= 1.05f),
        Node(6, 2, "Shared Light", "Beings use 8% less light", m => m.Drain *= 0.92f),
        Node(6, 3, "Second Vow", "Each style can vow to two beings", m => m.VowSlots += 1),
        Node(6, 4, "Deep Promise", "+8% being damage", m => m.BeingPower *= 1.08f),
        Node(6, 5, "One Breath", "Vows are half again as strong", m => m.VowPower *= 1.5f)
    };

    public static TreeNode At(int branch, int tier) => Nodes[branch * Tiers + tier - 1];
    public static TreeNode Find(string id) => Array.Find(Nodes, n => n.Id == id);

    private static TreeNode Node(int branch, int tier, string name, string effect, Action<BodyMods> apply)
    {
        return new TreeNode
        {
            Id = name.ToLowerInvariant().Replace(' ', '_'), Name = name, Effect = effect, Branch = branch, Tier = tier, Apply = apply
        };
    }
}
