using System;
using UnityEngine;

/// <summary>Every part of the interface that the player can switch on or off.</summary>
public enum UIElement
{
    Vitals,
    EnergyRing,
    FormName,
    LockMarker,
    TargetHealth,
    BossBar,
    DamageVignette,
    TransformFlash,
    ProgressCard,
    QuestTracker,
    InteractPrompt,
    Notifications,
    DistrictBanner,
    NameTags,
    QuickDock,
    ControlHints,
    Minimap,
    Waypoint
}

/// <summary>Saved interface toggles, plus the F2 photo mode that hides the whole HUD.</summary>
public static class UISettings
{
    private const string Prefix = "lamplit.ui.";

    private static readonly string[] Names =
    {
        "Health & stamina", "Energy core & timer", "Form name", "Lock-on marker", "Enemy health",
        "Boss bar", "Low health vignette", "Transform flash", "Level & cash card", "Quest tracker",
        "Interact prompt", "Notifications", "District banner", "World name tags", "Quick menu dock",
        "Control hints", "Minimap", "Story waypoint"
    };

    private static bool[] enabled;

    public static event Action Changed;

    public static bool HudHidden { get; private set; }

    /// <summary>A full window is open: what stands beside it on the world steps back.</summary>
    public static bool WindowOpen { get; set; }

    public static int Count => Names.Length;

    public static string Label(UIElement element) => Names[(int)element];

    /// <summary>What the HUD should draw right now.</summary>
    public static bool IsVisible(UIElement element) 
        => !HudHidden && IsEnabled(element) && !(WindowOpen && element != UIElement.Notifications);

    /// <summary>The saved switch position, ignoring photo mode.</summary>
    public static bool IsEnabled(UIElement element)
    {
        Load();
        return enabled[(int)element];
    }

    public static void Set(UIElement element, bool value)
    {
        Load();
        enabled[(int)element] = value;
        PlayerPrefs.SetInt(Prefix + element, value ? 1 : 0);
        Changed?.Invoke();
    }

    public static void SetAll(bool value)
    {
        for (int i = 0; i < Count; i++) Set((UIElement)i, value);
        PlayerPrefs.Save();
    }

    public static void ToggleHud()
    {
        HudHidden = !HudHidden;
        Changed?.Invoke();
    }

    private static void Load()
    {
        if (enabled != null) return;

        enabled = new bool[Names.Length];
        for (int i = 0; i < enabled.Length; i++)
        {
            enabled[i] = PlayerPrefs.GetInt(Prefix + (UIElement)i, 1) == 1;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        enabled = null;
        HudHidden = false;
        WindowOpen = false;
        Changed = null;
    }
}
