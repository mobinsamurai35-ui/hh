using System.Collections.Generic;
using UnityEngine;

/// <summary>How the particles inside a bar or the energy core move.</summary>
public enum FxMotion { None, Drift, Rise, Fall, Streak, Twinkle, Jitter, Ripple, Slash }

/// <summary>What happens around the outside of a frame.</summary>
public enum AuraKind { None, Flame, Comets, Frost, Bolts, Leaves, Waves, Motes }

/// <summary>Colours and effects of one form.</summary>
public readonly struct FxStyle
{
    public readonly Color Deep;
    public readonly Color Bright;
    public readonly Color Accent;
    public readonly FxMotion Motion;
    public readonly float Speed;
    public readonly AuraKind Aura;
    public readonly AuraKind Second;

    public FxStyle(Color deep, Color bright, Color accent, FxMotion motion, float speed, AuraKind aura,
        AuraKind second)
    {
        Deep = deep;
        Bright = bright;
        Accent = accent;
        Motion = motion;
        Speed = speed;
        Aura = aura;
        Second = second;
    }
}

/// <summary>One look per form. Edit a line here to retune an alien.</summary>
public static class UIFormStyles
{
    public static readonly FxStyle Health = Make("3d0210", "ff2f4d", "ff9a7a", FxMotion.Drift, 0.5f);
    public static readonly FxStyle Boss = Make("3d0210", "ff2f4d", "ff8a3a", FxMotion.Rise, 0.6f,
        AuraKind.Flame, AuraKind.Motes);
    public static readonly FxStyle Stamina = Make("4a2600", "ffc02e", "fff0a8", FxMotion.Drift, 0.7f);
    public static readonly FxStyle Experience = Make("5a3600", "ffd95c", "fff6c0", FxMotion.Twinkle, 0.5f);
    public static readonly FxStyle LowEnergy = Make("2a0004", "ff1f33", "ff9a3a", FxMotion.Jitter, 1.4f,
        AuraKind.Bolts, AuraKind.Flame);

    private static readonly FxStyle Human = Make("06342c", "46f2b6", "c8fff0", FxMotion.Twinkle, 0.5f,
        AuraKind.Motes);

    private static readonly Dictionary<string, FxStyle> Forms = new Dictionary<string, FxStyle>
    {
        { "heatblast", Make("4e0600", "ff7a14", "ffd25a", FxMotion.Rise, 1.2f, AuraKind.Flame, AuraKind.Motes) },
        { "four_arms", Make("36040a", "ff3f34", "ffa070", FxMotion.Ripple, 0.8f, AuraKind.Waves, AuraKind.Motes) },
        { "xlr8", Make("021240", "1fb8ff", "9df4ff", FxMotion.Streak, 1.8f, AuraKind.Comets, AuraKind.Motes) },
        { "diamondhead", Make("033842", "5cf2d8", "e2fffa", FxMotion.Twinkle, 1f, AuraKind.Frost) },
        { "humungousaur", Make("261705", "e09a3c", "8a6a42", FxMotion.Fall, 0.7f, AuraKind.Waves, AuraKind.Motes) },
        { "swampfire", Make("0d2404", "8fe61c", "ff7a14", FxMotion.Rise, 0.7f, AuraKind.Leaves, AuraKind.Flame) },
        { "big_chill", Make("040f36", "6ccfff", "f0fbff", FxMotion.Fall, 0.45f, AuraKind.Frost, AuraKind.Motes) },
        { "jetray", Make("21042f", "ff37c8", "5ce8ff", FxMotion.Streak, 1.3f, AuraKind.Comets, AuraKind.Bolts) },
        { "chromastone", Make("15083e", "a45cff", "5cf0ff", FxMotion.Twinkle, 1.5f, AuraKind.Frost,
            AuraKind.Comets) },
        { "brainstorm", Make("2e1a00", "ffd91f", "9fd8ff", FxMotion.Jitter, 1f, AuraKind.Bolts) },
        { "rath", Make("3a1000", "ff7410", "fff0c0", FxMotion.Slash, 1f, AuraKind.Flame, AuraKind.Comets) },
        { "cannonbolt", Make("332600", "ffc413", "fff2a0", FxMotion.Streak, 0.7f, AuraKind.Comets) },
        { "way_big", Make("280410", "ff4f66", "ffd0d8", FxMotion.Ripple, 0.45f, AuraKind.Waves) },
        { "echo_echo", Make("101e2a", "bfe8ff", "ffffff", FxMotion.Ripple, 1.5f, AuraKind.Waves) },
        { "spidermonkey", Make("080a32", "4a63ff", "b8c4ff", FxMotion.Drift, 1.2f, AuraKind.Motes,
            AuraKind.Comets) },
        { "tollwarden", Make("2a1606", "d98c3f", "ffe2a8", FxMotion.Ripple, 0.6f, AuraKind.Waves, AuraKind.Motes) },
        { "kitewright", Make("2b1020", "f2a7b8", "fff1e2", FxMotion.Drift, 1.1f, AuraKind.Comets, AuraKind.Motes) },
        { "reefbound", Make("072a33", "35b7b0", "ff9d7a", FxMotion.Rise, 0.4f, AuraKind.Motes) },
        { "grey_matter", Make("042814", "3dff80", "d0ffe0", FxMotion.Rise, 0.35f, AuraKind.Motes) }
    };

    public static FxStyle For(string formId, bool ultimate = false)
    {
        FxStyle style = formId != null && Forms.TryGetValue(formId, out FxStyle found) ? found : Human;
        if (!ultimate) return style;

        AuraKind extra = style.Second == AuraKind.None ? AuraKind.Comets : style.Second;
        return new FxStyle(style.Deep, Color.Lerp(style.Bright, Color.white, 0.3f), style.Accent, style.Motion,
            style.Speed * 1.6f, style.Aura, extra);
    }

    private static FxStyle Make(string deep, string bright, string accent, FxMotion motion, float speed = 1f,
        AuraKind aura = AuraKind.None, AuraKind second = AuraKind.None)
    {
        return new FxStyle(Hex(deep), Hex(bright), Hex(accent), motion, speed, aura, second);
    }

    private static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString("#" + value, out Color colour);
        return colour;
    }
}
