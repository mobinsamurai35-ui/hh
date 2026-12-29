using System.Collections.Generic;
using UnityEngine;

/// <summary>Tree progress and vows: which beings each style has promised itself to.</summary>
public sealed partial class BodySystem
{
    private const char VowMark = ':';

    public bool HasNode(string id) => data.nodes.Contains(id);

    /// <summary>Why a step cannot be taken yet, or null when it can.</summary>
    public string Blocked(TreeNode node)
    {
        MassProgression growth = MassProgression.Instance;
        if (growth == null) return "Not available.";
        if (HasNode(node.Id)) return "Already yours.";
        if (node.Tier > 1 && !HasNode(TechTree.At(node.Branch, node.Tier - 1).Id)) return "Take the step before it first.";

        if (node.Branch == TechTree.PactBranch)
        {
            int depth = TechTree.DepthNeeded[node.Tier - 1];
            if (growth.Depth < depth) return "Reach " + MassProgression.DepthNames[depth] + " first.";
        }
        else
        {
            int mastery = TechTree.MasteryNeeded[node.Tier - 1];
            if (Mastery((StyleId)node.Branch) < mastery)
            {
                return FightStyles.All[node.Branch].Name + " mastery " + mastery + " first.";
            }
        }

        if (growth.Seals < node.Seals) return "It takes " + node.Seals + " Seals.";
        return growth.Mass < node.Mass ? "It takes " + node.Mass + " Mass." : null;
    }

    public bool TakeNode(TreeNode node, out string message)
    {
        message = Blocked(node);
        if (message != null) return false;

        MassProgression.Instance.TrySpendMass(node.Mass);
        MassProgression.Instance.TrySpendSeals(node.Seals);
        data.nodes.Add(node.Id);
        Rebuild();
        message = node.Name + ".";
        return true;
    }

    /// <summary>Steps in the current style, the Pact, and every finished branch's last step.</summary>
    private void ApplyTree(BodyMods mods)
    {
        foreach (TreeNode node in TechTree.Nodes)
        {
            bool active = node.Branch == data.style || node.Branch == TechTree.PactBranch || node.Tier == TechTree.Tiers;
            if (active && HasNode(node.Id)) node.Apply(mods);
        }
    }

    // ---------------------------------------------------------------- Vows

    private static string VowKey(StyleId style, string being) => (int)style + VowMark.ToString() + being;

    /// <summary>Any style can choose any being.</summary>
    public bool IsVowed(StyleId style, string being) => data.vows.Contains(VowKey(style, being));

    public List<string> Vowed(StyleId style)
    {
        List<string> result = new List<string>();
        string start = (int)style + VowMark.ToString();
        foreach (string vow in data.vows) if (vow.StartsWith(start)) result.Add(vow.Substring(start.Length));
        return result;
    }

    /// <summary>Makes or breaks the current style's vow. A full style lets go of its oldest.</summary>
    public void ToggleVow(string being)
    {
        StyleId style = (StyleId)data.style;
        if (!data.vows.Remove(VowKey(style, being)))
        {
            List<string> held = Vowed(style);
            while (held.Count >= Mods.VowSlots)
            {
                data.vows.Remove(VowKey(style, held[0]));
                held.RemoveAt(0);
            }

            data.vows.Add(VowKey(style, being));
        }

        Rebuild();
    }

    /// <summary>0 without a vow. Otherwise how much stronger this being is in the current style.</summary>
    public float VowBonus(string being) => IsVowed((StyleId)data.style, being) ? 0.15f * Mods.VowPower : 0f;

    /// <summary>What the style teaches a being it has vowed to.</summary>
    public bool Teaches(StyleId style, string being) => (StyleId)data.style == style && IsVowed(style, being);

    /// <summary>The name the city uses: Stray Blade, Ronin, Kensei, Sword Saint...</summary>
    public string Title => TitleOf(Style);

    public string TitleOf(StyleInfo style)
    {
        int mastery = Mastery(style.Id);
        return style.Titles[mastery >= MaxMastery ? 3 : mastery >= PerkMastery ? 2 : mastery >= FinisherMastery ? 1 : 0];
    }
}
