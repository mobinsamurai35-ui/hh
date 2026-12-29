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

/// <summary>One look per form. Edit a line here to retune a being. Deep is always close to black.</summary>
public static class UIFormStyles
{
    public static readonly FxStyle Health = Make("24030a", "b8142c", "ff6a45", FxMotion.Drift, 0.5f);
    public static readonly FxStyle Boss = Make("1d0207", "a80f22", "ff7a2a", FxMotion.Rise, 0.6f,
        AuraKind.Flame, AuraKind.Motes);
    public static readonly FxStyle Stamina = Make("2b1500", "cf8a22", "ffdf96", FxMotion.Drift, 0.7f);
    public static readonly FxStyle Experience = Make("331d00", "d9a53a", "ffe9ad", FxMotion.Twinkle, 0.5f);
    public static readonly FxStyle LowEnergy = Make("2a0004", "ff1f33", "ff9a3a", FxMotion.Jitter, 1.4f,
        AuraKind.Bolts, AuraKind.Flame);

    private static readonly FxStyle Human = Make("041f1c", "249c8b", "a9efe0", FxMotion.Twinkle, 0.5f,
        AuraKind.Motes);

    private static readonly Dictionary<string, FxStyle> Forms = new Dictionary<string, FxStyle>
    {
        { "flicker", Make("070605", "ffb45c", "fff0c8", FxMotion.Rise, 1.1f, AuraKind.Flame, AuraKind.Motes) },
        { "kitewright", Make("0d070b", "d98a9e", "ffe3e8", FxMotion.Drift, 1.1f, AuraKind.Comets, AuraKind.Motes) },
        { "reefbound", Make("04100f", "2fa39c", "ff9d7a", FxMotion.Rise, 0.4f, AuraKind.Motes) },
        { "palimpsest", Make("0c0a07", "cdbf9f", "fff6df", FxMotion.Fall, 0.7f, AuraKind.Leaves, AuraKind.Motes) },
        { "tollwarden", Make("0d0704", "ff8a33", "ffd9a0", FxMotion.Ripple, 0.6f, AuraKind.Waves, AuraKind.Motes) },
        { "stillheron", Make("05070f", "8fa9f0", "e6edff", FxMotion.Twinkle, 0.4f, AuraKind.Frost) },
        { "orrery", Make("0a0612", "a583f0", "e6d8ff", FxMotion.Twinkle, 1.2f, AuraKind.Comets, AuraKind.Waves) },
        { "oldnight", Make("050203", "ff4d5e", "ffd0d4", FxMotion.Ripple, 0.35f, AuraKind.Waves, AuraKind.Bolts) }
    };

    public static FxStyle For(string formId, bool awakened = false)
    {
        FxStyle style = formId != null && Forms.TryGetValue(formId, out FxStyle found) ? found : Human;
        if (!awakened) return style;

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
