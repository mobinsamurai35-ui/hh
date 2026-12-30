using System.Collections.Generic;
using UnityEngine;

/// <summary>How the particles inside a bar or the energy core move.</summary>
public enum FxMotion { None, Drift, Rise, Fall, Streak, Twinkle, Jitter, Ripple, Slash }

/// <summary>Colours and effects of one form.</summary>
public readonly struct FxStyle
{
    public readonly Color Deep;
    public readonly Color Bright;
    public readonly Color Accent;
    public readonly FxMotion Motion;
    public readonly float Speed;
    public readonly ForgeElement Element;

    public FxStyle(Color deep, Color bright, Color accent, FxMotion motion, float speed, ForgeElement element = ForgeElement.Lamp)
    {
        Element = element;
        Deep = deep;
        Bright = bright;
        Accent = accent;
        Motion = motion;
        Speed = speed;
    }
}

/// <summary>One look per form. Edit a line here to retune a being. Deep is always close to black.</summary>
public static class UIFormStyles
{
    public static readonly FxStyle Health = Make("24030a", "b8142c", "ff6a45", FxMotion.Drift, 0.5f);
    public static readonly FxStyle Boss = Make("1d0207", "a80f22", "ff7a2a", FxMotion.Rise, 0.6f, ForgeElement.Night);
    public static readonly FxStyle Stamina = Make("2b1500", "cf8a22", "ffdf96", FxMotion.Drift, 0.7f);
    public static readonly FxStyle Experience = Make("331d00", "d9a53a", "ffe9ad", FxMotion.Twinkle, 0.5f);
    public static readonly FxStyle LowEnergy = Make("2a0004", "ff1f33", "ff9a3a", FxMotion.Jitter, 1.4f, ForgeElement.Slag);

    private static readonly FxStyle Human = Make("1a0f04", "c98f3e", "ffe7b8", FxMotion.Twinkle, 0.5f);

    private static readonly Dictionary<string, FxStyle> Forms = new Dictionary<string, FxStyle>
    {
        { "flicker", Make("2a0b02", "ff8a2a", "ffe2a0", FxMotion.Rise, 1.1f, ForgeElement.Flame) },
        { "kitewright", Make("090b13", "93a2cc", "edf1ff", FxMotion.Drift, 1.1f, ForgeElement.Silk) },
        { "reefbound", Make("02201f", "1f9c8e", "ffab86", FxMotion.Rise, 0.4f, ForgeElement.Coral) },
        { "palimpsest", Make("140d06", "d98d3a", "fff0c4", FxMotion.Fall, 0.7f, ForgeElement.Paper) },
        { "tollwarden", Make("240a02", "ff7420", "ffdc9a", FxMotion.Ripple, 0.6f, ForgeElement.Slag) },
        { "stillheron", Make("06122e", "6fa6f2", "e6f1ff", FxMotion.Twinkle, 0.4f, ForgeElement.Ice) },
        { "orrery", Make("10062a", "8a5cf0", "e2d2ff", FxMotion.Twinkle, 1.2f, ForgeElement.Pull) },
        { "oldnight", Make("120203", "d8202e", "ffc2b0", FxMotion.Ripple, 0.35f, ForgeElement.Night) }
    };

    public static FxStyle For(string formId, bool awakened = false)
    {
        FxStyle style = formId != null && Forms.TryGetValue(formId, out FxStyle found) ? found : Human;
        if (!awakened) return style;

        return new FxStyle(style.Deep, Color.Lerp(style.Bright, Color.white, 0.12f), style.Accent, style.Motion,
            style.Speed * 1.6f, style.Element);
    }

    private static FxStyle Make(string deep, string bright, string accent, FxMotion motion, float speed = 1f,
        ForgeElement element = ForgeElement.Lamp)
    {
        return new FxStyle(Hex(deep), Hex(bright), Hex(accent), motion, speed, element);
    }

    private static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString("#" + value, out Color colour);
        return colour;
    }
}
