using UnityEngine;
using UnityEngine.UI;

/// <summary>The body page [P]: fighting styles, grafts, signs and beings, plus the choice after each boss.</summary>
public sealed partial class FullMenusUI
{
    private enum BodyTab { Styles, Tree, Grafts, Signs, Beings }

    private BodyTab bodyTab;
    private GraftSlot bodySlot;

    private void BuildBody(string message)
    {
        BodySystem build = BodySystem.Instance;
        MassProgression growth = MassProgression.Instance;
        if (build == null || growth == null || level == null) return;

        string next = growth.ToNextDepth > 0 ? "   (" + growth.ToNextDepth + " to go deeper)" : string.Empty;
        Prepare("BODY", build.Style.Color, "$" + level.Money + "     MASS  " + growth.Mass + "     SEALS  " + growth.Seals + "     DEPTH  " +
            growth.DepthName + next + "     " + message);

        string[] tabs = { "STYLES", "TREE", "GRAFTS", "SIGNS", "BEINGS" };
        for (int i = 0; i < tabs.Length; i++)
        {
            BodyTab tab = (BodyTab)i;
            UITheme.MakeButton(content, -434f + i * 142f, 222f, 132f, 42f, tabs[i],
                bodyTab == tab ? build.Style.Color : UITheme.Muted, () =>
                {
                    bodyTab = tab;
                    BuildBody(string.Empty);
                }, 17);
        }

        string strain = "STRAIN  " + build.Strain + " / " + build.StrainLimit +
                        (build.Overload > 0 ? "   OVERLOAD " + build.Overload : string.Empty);
        AddText(content, 385f, 222f, 230f, 30f, 16, build.Overload > 0 ? UITheme.Danger : UITheme.White,
            TextAnchor.MiddleRight).text = strain;

        switch (bodyTab)
        {
            case BodyTab.Styles: BuildStyles(build); break;
            case BodyTab.Tree: BuildTree(build); break;
            case BodyTab.Grafts: BuildGrafts(build, growth); break;
            case BodyTab.Signs: BuildSigns(); break;
            default: BuildBeings(growth); break;
        }
    }

    private void BuildStyles(BodySystem build)
    {
        for (int i = 0; i < FightStyles.All.Length; i++)
        {
            StyleInfo style = FightStyles.All[i];
            StyleId id = style.Id;
            int mastery = build.Mastery(id);
            bool active = build.Style.Id == id;

            Image row = AddRow(158f - i * 73f, 66f);
            UITheme.Icon(row.transform, id.ToString().ToLowerInvariant(), -466f, 0f, 48f, active ? Color.Lerp(style.Color, UITheme.Brass, 0.3f) : UITheme.Brass);
            AddText(row.transform, -160f, 14f, 530f, 28f, 22, active ? style.Color : UITheme.White).text = style.Name + "   -   " + build.TitleOf(style);
            AddText(row.transform, -160f, -15f, 530f, 22f, 16, UITheme.Muted).text = style.Nature;
            AddText(row.transform, 195f, 14f, 270f, 24f, 16, UITheme.White).text = "Mastery " + mastery + " / " + BodySystem.MaxMastery;
            AddText(row.transform, 195f, -15f, 270f, 22f, 15, mastery >= BodySystem.PerkMastery ? style.Color : UITheme.Muted).text =
                mastery < BodySystem.FinisherMastery ? "Mastery " + BodySystem.FinisherMastery + ": new finisher"
                : (mastery < BodySystem.PerkMastery ? "Mastery " + BodySystem.PerkMastery + ": " : string.Empty) + style.PerkText;
            AddMeter(row.transform, 195f, 0f, 270f, build.MasteryProgress(id), style.Color);

            Button use = UITheme.MakeButton(row.transform, 418f, 0f, 130f, 42f, active ? "ACTIVE" : "USE", style.Color, () =>
            {
                build.SetStyle(id);
                BuildBody("Z changes style in the street.");
            }, 17);
            use.interactable = !active;
        }
    }

    private void BuildGrafts(BodySystem build, MassProgression growth)
    {
        for (int i = 0; i < 7; i++)
        {
            GraftSlot slot = (GraftSlot)i;
            GraftInfo set = build.In(slot);
            float y = 160f - i * 62f;
            Button place = UITheme.MakeButton(content, -400f, y, 200f, 50f, string.Empty,
                bodySlot == slot ? build.Style.Color : UITheme.Muted, () =>
                {
                    bodySlot = slot;
                    BuildBody(string.Empty);
                }, 17);
            UITheme.Icon(place.transform, slot.ToString().ToLowerInvariant(), -72f, 0f, 36f, UITheme.Brass);
            AddText(place.transform, 28f, 0f, 130f, 28f, 19, UITheme.White).text = slot.ToString();
            AddText(content, -195f, y, 190f, 24f, 15, set != null ? UITheme.White : UITheme.Muted).text =
                set != null ? set.Name : "empty";
        }

        float top = 142f;
        foreach (GraftInfo graft in BodySystem.Grafts)
        {
            if (graft.Slot != bodySlot) continue;

            string id = graft.Id;
            bool owned = build.Owns(id);
            bool installed = build.IsInstalled(id);
            bool reachable = owned || growth.Depth >= graft.Depth;
            Color tint = FightStyles.Get(graft.Style).Color;

            Image card = Surface(content);
            UITheme.At(card, 205f, top, 590f, 92f);
            AddText(card.transform, -80f, 24f, 400f, 28f, 21, reachable ? UITheme.White : UITheme.Muted).text = graft.Name;
            AddText(card.transform, -80f, -2f, 400f, 22f, 15, UITheme.Muted).text = graft.Effect;
            AddText(card.transform, -80f, -27f, 400f, 22f, 16, tint).text = FightStyles.Get(graft.Style).Name + "     Strain " + graft.Strain +
                (reachable ? string.Empty : "     needs " + MassProgression.DepthNames[graft.Depth]);

            string label = installed ? "REMOVE" : owned ? "INSTALL" : "$" + graft.Money + "  +  " + graft.Mass + " M";
            Button act = UITheme.MakeButton(card.transform, 205f, 0f, 160f, 46f, label,
                installed ? UITheme.Danger : tint, () =>
                {
                    string result = string.Empty;
                    if (installed) build.Remove(id);
                    else if (owned) build.Install(id, out result);
                    else build.Buy(id, out result);
                    BuildBody(result);
                }, 16);
            act.interactable = reachable;
            top -= 102f;
        }

        AddText(content, 205f, -250f, 590f, 24f, 16, UITheme.Muted).text =
            "Two grafts of your style: +8% strength. Three: +16%.  Now " + build.Matching + ".";
    }

    private void BuildSigns()
    {
        GuestAbilityController hands = FindAnyObjectByType<GuestAbilityController>();
        if (hands == null) return;

        for (int i = 0; i < hands.Signs.Count; i++)
        {
            GuestAbilityController.SignInfo sign = hands.Signs[i];
            bool known = hands.Knows(sign);
            Image row = AddRow(162f - i * 62f, 55f);
            AddText(row.transform, -300f, 12f, 360f, 26f, 20, known ? UITheme.White : UITheme.Muted).text = sign.Name;
            AddText(row.transform, -300f, -13f, 360f, 20f, 16, UITheme.Muted).text = sign.Effect;

            string names = string.Empty;
            for (int k = 0; k < sign.Word.Length; k++)
            {
                Image key = UITheme.Lozenge(row.transform, 10f + k * 48f, 0f, 44f, false, UITheme.Gold);
                UITheme.Stretch(UITheme.Label(key.transform, sign.Word.Substring(k, 1), 18, known ? UITheme.White : UITheme.Muted));
                names += (k > 0 ? " " : string.Empty) + GuestAbilityController.LetterName(sign.Word[k]);
            }

            AddText(row.transform, 345f, 0f, 270f, 24f, 16, known ? UITheme.Lime : UITheme.Muted, TextAnchor.MiddleRight).text =
                known ? names : sign.Word.Length >= 4 ? "Shinobi, " + MassProgression.DepthNames[sign.Depth]
                : "needs " + MassProgression.DepthNames[sign.Depth];
        }

        AddText(content, 0f, -262f, 1000f, 20f, 16, UITheme.Muted, TextAnchor.MiddleCenter).text =
            "Hold X, write the letters, let go. You stand still while writing.";
    }

    private void BuildBeings(MassProgression growth)
    {
        for (int i = 0; i < MassProgression.Beings.Length; i++)
        {
            BeingInfo being = MassProgression.Beings[i];
            string id = being.Id;
            bool bound = growth.IsBound(id);
            bool deep = growth.Depth >= being.Depth;
            Color glow = UIFormStyles.For(id).Bright;

            Image row = AddRow(162f - i * 56f, 50f);
            AddText(row.transform, -260f, 11f, 440f, 24f, 19, bound ? glow : deep ? UITheme.White : UITheme.Muted).text = being.Name;
            AddText(row.transform, -260f, -12f, 440f, 20f, 15, UITheme.Muted).text = being.Nature;

            if (bound)
            {
                AddPips(row.transform, 45f, growth.Rank(id), MassProgression.MaxRank, glow);
                AddText(row.transform, 195f, 0f, 90f, 20f, 15, UITheme.Muted).text =
                    growth.CanAwaken(id) ? "can awaken" : "trust " + growth.Trust(id);
                BodySystem build = BodySystem.Instance;
                bool vowed = build.IsVowed(build.Style.Id, id);
                UITheme.MakeButton(row.transform, 292f, 0f, 92f, 38f, vowed ? "VOWED" : "VOW",
                    vowed ? build.Style.Color : UITheme.Muted, () =>
                    {
                        build.ToggleVow(id);
                        BuildBody(build.IsVowed(build.Style.Id, id)
                            ? build.Style.Name + " and " + being.Name + ": +15%.  " + build.Style.VowText + "."
                            : "The vow is over.");
                    }, 13);
            }
            else
            {
                AddText(row.transform, 150f, 0f, 340f, 20f, 16, UITheme.Muted).text =
                    deep ? "It is listening." : "Cannot hear you until " + MassProgression.DepthNames[being.Depth];
            }

            Button act = UITheme.MakeButton(row.transform, 418f, 0f, 140f, 38f,
                bound ? "SHARE  " + MassProgression.ShareCost + " M" : "BIND  " + being.Cost + " M", glow, () =>
                {
                    bool done = bound ? growth.Share(id) : growth.Bind(id);
                    BuildBody(done ? (bound ? being.Name + " remembers this." : being.Name + " walks with you.")
                        : "Not enough Mass.");
                }, 14);
            act.interactable = bound ? !growth.CanAwaken(id) : deep;
        }
    }

    /// <summary>Seven branches of five. Everything about a step is written on it, so nothing hides behind a hover.</summary>
    private void BuildTree(BodySystem build)
    {
        for (int branch = 0; branch <= TechTree.PactBranch; branch++)
        {
            bool pact = branch == TechTree.PactBranch;
            Color tint = pact ? UITheme.Gold : FightStyles.All[branch].Color;
            bool current = pact || (int)build.Style.Id == branch;
            float x = -432f + branch * 144f;
            AddText(content, x, 180f, 136f, 22f, 15, current ? tint : UITheme.Muted, TextAnchor.MiddleCenter).text =
                pact ? "PACT" : FightStyles.All[branch].Name;

            for (int tier = 1; tier <= TechTree.Tiers; tier++)
            {
                TreeNode node = TechTree.At(branch, tier);
                bool owned = build.HasNode(node.Id);
                bool ready = !owned && build.Blocked(node) == null;
                float y = 124f - (tier - 1) * 82f;
                Color edge = owned ? tint : ready ? UITheme.White : UITheme.Muted;
                Button cell = UITheme.MakeButton(content, x, y, 138f, 76f, string.Empty, edge, () =>
                {
                    build.TakeNode(node, out string result);
                    BuildBody(node.Effect + ".  " + result);
                }, 12);
                AddText(cell.transform, 0f, 25f, 128f, 18f, 15, owned ? tint : UITheme.White, TextAnchor.MiddleCenter).text = node.Name;
                Text effect = AddText(cell.transform, 0f, 1f, 126f, 32f, 13, UITheme.Muted, TextAnchor.MiddleCenter);
                effect.horizontalOverflow = HorizontalWrapMode.Wrap;
                effect.text = node.Effect;
                AddText(cell.transform, 0f, -27f, 128f, 16f, 13, owned ? tint : ready ? UITheme.Lime : UITheme.Muted, TextAnchor.MiddleCenter).text =
                    owned ? "YOURS" : node.Mass + " M" + (node.Seals > 0 ? "  +  " + node.Seals + " Seals" : string.Empty);
            }
        }

        AddText(content, 0f, -262f, 1000f, 20f, 15, UITheme.Muted, TextAnchor.MiddleCenter).text =
            "Steps work in their own style. The last step of a branch, and the Pact, work in every style. Seals come from bosses and hunters.";
    }

    private static void AddMeter(Transform parent, float x, float y, float width, float value, Color color)
    {
        UITheme.At(UITheme.Box(parent, null, UITheme.Line), x, y, width, 3f);
        float filled = Mathf.Max(1f, width * Mathf.Clamp01(value));
        UITheme.At(UITheme.Box(parent, null, color), x - (width - filled) * 0.5f, y, filled, 3f);
    }

    // ---------------------------------------------------------------- After a boss

    private void BuildCore()
    {
        MassProgression growth = MassProgression.Instance;
        if (growth == null || growth.PendingCore <= 0) return;

        int mass = growth.PendingCore;
        Prepare("THE CORE", UITheme.Gold, "The King carries " + MassProgression.KingMass.ToString("N0") + ". You have carried " + growth.Lifetime.ToString("N0") + ".     Kept " + growth.Kept + "     Given back " + growth.GivenBack +
            "     This cannot be undone.");
        AddCentered(0f, 150f, 30, UITheme.White).text = "It is still warm. Hundreds of people are in it, a little of each.";

        AddText(content, -250f, 40f, 420f, 30f, 22, UITheme.White, TextAnchor.MiddleCenter).text = "+" + mass + " Mass, now";
        AddText(content, -250f, 8f, 420f, 24f, 16, UITheme.Muted, TextAnchor.MiddleCenter).text = "You go deeper. The district stays grey.";
        UITheme.MakeButton(content, -250f, -70f, 300f, 70f, "KEEP IT", UITheme.Danger, () => ChooseCore(true), 24);

        AddText(content, 250f, 40f, 420f, 30f, 22, UITheme.White, TextAnchor.MiddleCenter).text =
            "+" + mass / 4 + " Mass, Hope, and trust";
        AddText(content, 250f, 8f, 420f, 24f, 16, UITheme.Muted, TextAnchor.MiddleCenter).text = "The district it was taken from comes back to life.";
        UITheme.MakeButton(content, 250f, -70f, 300f, 70f, "GIVE IT BACK", UITheme.Lime, () => ChooseCore(false), 24);
    }

    private void ChooseCore(bool keep)
    {
        if (MassProgression.Instance != null) MassProgression.Instance.ResolveCore(keep);
        Close();
    }
}
