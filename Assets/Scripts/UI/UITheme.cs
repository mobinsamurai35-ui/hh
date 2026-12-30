using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// One place for colours, type, shapes and widgets. Every screen builds from this,
/// so a change here restyles the whole game.
/// </summary>
public static class UITheme
{
    // Soot, bone and old bronze. Every other colour belongs to the being he carries. The names are roles from the first
    // version: Lime and Cyan are quiet accents, Pink is what costs or hurts, Metal is the hairline round everything.
    public static readonly Color Ink = new Color32(0x0e, 0x0b, 0x09, 0xd8);
    public static readonly Color InkSolid = new Color32(0x0b, 0x09, 0x08, 0xf6);
    public static readonly Color Raised = new Color32(0x2a, 0x22, 0x1a, 0xff);
    public static readonly Color Line = new Color32(0x8f, 0x73, 0x48, 0x46);
    public static readonly Color Lime = new Color32(0xd9, 0xb7, 0x77, 0xff);
    public static readonly Color Cyan = new Color32(0xb9, 0x98, 0x62, 0xff);
    public static readonly Color Gold = new Color32(0xff, 0xe2, 0xa0, 0xff);
    public static readonly Color Pink = new Color32(0xc2, 0x3a, 0x40, 0xff);
    public static readonly Color Danger = new Color32(0xc4, 0x2a, 0x32, 0xff);
    public static readonly Color White = new Color32(0xee, 0xe3, 0xd0, 0xff);
    public static readonly Color Muted = new Color32(0xa8, 0x9a, 0x86, 0xff);
    public static readonly Color Metal = new Color32(0x8f, 0x73, 0x48, 0xff);

    private static Font typeface;
    private static Sprite hex;
    private static Sprite hexFrame;
    private static Sprite ring;
    private static Sprite soft;
    private static Sprite arrow;
    private static Sprite diamond;
    private static Sprite diamondFrame;

    /// <summary>A book face with old proportions. All of these come with Windows; elsewhere Unity's own font is used.</summary>
    public static Font Typeface
    {
        get
        {
            if (typeface != null) return typeface;

            string[] installed = Font.GetOSInstalledFontNames();
            foreach (string wanted in new[] { "Marcellus", "Palatino Linotype", "Book Antiqua", "Georgia" })
            {
                if (Array.IndexOf(installed, wanted) >= 0) return typeface = Font.CreateDynamicFontFromOSFont(wanted, 32);
            }

            return typeface = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }

    private static readonly System.Text.RegularExpressions.Regex Shouted = new System.Text.RegularExpressions.Regex(@"(?<![#\w])[A-Z]{2,}(?!\w)");
    private static readonly string[] Kept = { "ESC", "UI", "XP", "VIP", "LMB", "RMB", "HUD", "OK", "SP" };

    /// <summary>The interface speaks quietly: words in capitals become words with one capital. Key names stay.</summary>
    public static string Calm(string text)
    {
        return string.IsNullOrEmpty(text)
            ? text
            : Shouted.Replace(text, m => Array.IndexOf(Kept, m.Value) >= 0 ? m.Value : m.Value[0] + m.Value.Substring(1).ToLowerInvariant());
    }

    public static void CalmAll(Transform root)
    {
        foreach (Text text in root.GetComponentsInChildren<Text>(true)) text.text = Calm(text.text);
    }

    // ---------------------------------------------------------------- Shapes

    public static Sprite Panel => UIArt.Panel;

    public static Sprite Frame => UIArt.Frame;

    public static Sprite Hex => hex != null ? hex : (hex = Draw(128, 0f, p => Convex(p, Hexagon(64f, 62f))));

    public static Sprite HexFrame => hexFrame != null
        ? hexFrame
        : (hexFrame = Draw(128, 0f, p => Hollow(Convex(p, Hexagon(64f, 62f)), 5f)));

    public static Sprite Ring => ring != null
        ? ring
        : (ring = Draw(256, 0f, p => Mathf.Abs(Vector2.Distance(p, new Vector2(128f, 128f)) - 116f) - 8f));

    public static Sprite Soft => soft != null
        ? soft
        : (soft = Draw(8, 3f, p => Mathf.Max(Mathf.Abs(p.x - 4f), Mathf.Abs(p.y - 4f)) - 3f));

    public static Sprite Diamond => diamond != null
        ? diamond
        : (diamond = Draw(64, 0f, p => Convex(p, Rhombus)));

    public static Sprite DiamondFrame => diamondFrame != null
        ? diamondFrame
        : (diamondFrame = Draw(64, 0f, p => Hollow(Convex(p, Rhombus), 4f)));

    private static readonly Vector2[] Rhombus =
        { new Vector2(32f, 2f), new Vector2(62f, 32f), new Vector2(32f, 62f), new Vector2(2f, 32f) };

    /// <summary>Points up. Rotate the RectTransform for the other directions.</summary>
    public static Sprite Arrow => arrow != null
        ? arrow
        : (arrow = Draw(128, 0f, p => Convex(p,
            new[] { new Vector2(20f, 36f), new Vector2(108f, 36f), new Vector2(64f, 104f) })));

    private static Vector2[] Hexagon(float centre, float radius)
    {
        Vector2[] points = new Vector2[6];
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f * Mathf.Deg2Rad;
            points[i] = new Vector2(centre + Mathf.Cos(angle) * radius, centre + Mathf.Sin(angle) * radius);
        }

        return points;
    }

    /// <summary>Signed distance to a convex, counter-clockwise polygon. Negative is inside.</summary>
    private static float Convex(Vector2 point, Vector2[] corners)
    {
        float distance = float.MinValue;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 edge = corners[(i + 1) % corners.Length] - corners[i];
            Vector2 normal = new Vector2(edge.y, -edge.x).normalized;
            distance = Mathf.Max(distance, Vector2.Dot(point - corners[i], normal));
        }

        return distance;
    }

    private static float Hollow(float distance, float thickness)
    {
        return Mathf.Abs(distance + thickness * 0.5f) - thickness * 0.5f;
    }

    private static Sprite Draw(int size, float slice, Func<Vector2, float> distance)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float alpha = Mathf.Clamp01(0.5f - distance(new Vector2(x + 0.5f, y + 0.5f)));
                float lit = 0.55f + 0.45f * (y / (size - 1f)) + (Mathf.PerlinNoise(x * 0.21f, y * 0.21f) - 0.5f) * 0.2f;
                byte shade = size > 16 ? (byte)(Mathf.Clamp01(lit) * 255f) : (byte)255;
                pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, Vector4.one * slice);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    // ---------------------------------------------------------------- Layout

    public static Transform MakeCanvas(Transform owner, string name, int order, bool clickable)
    {
        GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(owner, false);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        if (clickable)
        {
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
        }

        return go.transform;
    }

    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;

        GameObject go = new GameObject("EventSystem", typeof(EventSystem));
        go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    public static RectTransform Group(Transform parent, string name)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect);
        return rect;
    }

    /// <summary>Pins a widget to a screen or parent corner. The pivot matches the anchor.</summary>
    public static RectTransform Pin(Component widget, Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform rect = (RectTransform)widget.transform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    /// <summary>Places a widget relative to its parent's centre.</summary>
    public static RectTransform At(Component widget, float x, float y, float width, float height)
    {
        Vector2 middle = new Vector2(0.5f, 0.5f);
        return Pin(widget, middle, new Vector2(x, y), new Vector2(width, height));
    }

    public static void Stretch(Component widget, float inset = 0f)
    {
        RectTransform rect = (RectTransform)widget.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    public static void Clear(Transform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
    }

    // ---------------------------------------------------------------- Widgets

    public static Image Box(Transform parent, Sprite sprite, Color color)
    {
        Image image = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>A dark plate with a bronze hairline.</summary>
    public static Image Card(Transform parent, Color fill, bool edge = true)
    {
        Image back = Box(parent, Panel, Color.white);
        back.gameObject.AddComponent<UIGradient>().Set(fill, new Color(fill.r * 2.1f, fill.g * 2f, fill.b * 1.8f, fill.a), true);
        if (edge) Stretch(Box(back.transform, Frame, Metal * new Color(1f, 1f, 1f, 0.7f)));
        return back;
    }

    /// <summary>The square on its point that marks everything here: ranks, places, switches.</summary>
    public static Image Lozenge(Transform parent, float x, float y, float size, bool lit, Color light)
    {
        if (lit) At(UIArt.Light(parent, UIArt.Glow, light * new Color(1f, 1f, 1f, 0.75f)), x, y, size * 2.6f, size * 2.6f);
        Image body = Box(parent, Diamond, lit ? light : InkSolid);
        At(body, x, y, size, size);
        Stretch(Box(body.transform, DiamondFrame, lit ? Color.Lerp(light, Gold, 0.7f) : Cyan));
        return body;
    }

    /// <summary>A sign cut from bronze. Nothing is drawn when there is no such sign.</summary>
    public static Image Icon(Transform parent, string id, float x, float y, float size, Color tint)
    {
        Sprite sprite = UIIcons.Get(id);
        if (sprite == null) return null;

        Image icon = Box(parent, sprite, tint);
        At(icon, x, y, size, size);
        return icon;
    }

    public static readonly Color Brass = new Color32(0xe2, 0xbf, 0x86, 0xff);

    public static Text Label(Transform parent, string value, int size, Color color,
        TextAnchor alignment = TextAnchor.MiddleCenter, float tracking = 0f)
    {
        Text text = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = Typeface;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = Calm(value);
        if (tracking > 0f) text.gameObject.AddComponent<UITracking>().spacing = tracking * 0.2f;   // Letters of a book face stand close.
        return text;
    }

    /// <summary>Soft drop shadow for text that sits directly on the 3D world.</summary>
    public static Text Shade(Text text)
    {
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }

    public static Button Clickable(Image target, Graphic highlight, Action onClick)
    {
        target.raycastTarget = true;
        Button button = target.gameObject.AddComponent<Button>();
        button.targetGraphic = highlight;

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0.72f);
        colors.selectedColor = colors.normalColor;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.15f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            // A selected button would otherwise be re-triggered by Enter.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            onClick();
        });
        target.gameObject.AddComponent<UIHover>();
        return button;
    }

    public static Button MakeButton(Transform parent, float x, float y, float width, float height, string label,
        Color accent, Action onClick, int fontSize = 18)
    {
        Image face = Box(parent, Panel, Color.white);
        At(face, x, y, width, height);
        face.gameObject.AddComponent<UIGradient>().Set(new Color32(0x14, 0x10, 0x0d, 0xff), new Color32(0x2a, 0x22, 0x1a, 0xff), true);
        Image edge = Box(face.transform, Frame, Color.Lerp(Metal, accent, 0.6f));
        Stretch(edge);
        Stretch(Label(face.transform, label, fontSize, Color.Lerp(White, accent, 0.18f), TextAnchor.MiddleCenter));
        return Clickable(face, edge, onClick);
    }

    /// <summary>A setting is a small lamp: lit when it is on, cold when it is off. A click lights it or puts it out.</summary>
    public static UISwitch MakeSwitch(Transform parent, float x, float y, bool value, Action<bool> onChanged)
    {
        Image touch = Box(parent, null, Color.clear);
        At(touch, x, y, 60f, 38f);
        Image glow = UIArt.Light(touch.transform, UIArt.Glow, Color.clear);
        At(glow, 0f, -4f, 40f, 40f);
        Image iron = Icon(touch.transform, "lampcase", 0f, 0f, 36f, Metal);
        Image flame = Icon(touch.transform, "lampflame", 0f, 0f, 36f, Color.clear);

        UISwitch lamp = touch.gameObject.AddComponent<UISwitch>();
        lamp.Bind(iron, flame, glow, value);

        bool state = value;
        touch.raycastTarget = true;
        Button button = touch.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            // Keeps Space and Enter from flipping the last clicked switch.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            state = !state;
            lamp.Set(state);
            onChanged(state);
        });
        return lamp;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        typeface = null;
    }
}
