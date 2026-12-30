using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Finding your way in a whole city: a round-cornered minimap with the time, weather and district,
/// and a waypoint that points to the current chapter from anywhere.
/// </summary>
[DefaultExecutionOrder(210)]
[DisallowMultipleComponent]
public sealed class CityNavigatorUI : MonoBehaviour
{
    private const float MapSize = 212f;
    private const float ViewMetres = 190f;
    private const int BlipCount = 10;

    private readonly List<RectTransform> blips = new List<RectTransform>();
    private readonly List<Image> glows = new List<Image>();
    private readonly List<Transform> threats = new List<Transform>();
    private Image goalGlow, goalFlame, waypointFlame;

    private ActionPlayerController player;
    private QuestAndStoryManager quests;
    private AtmosphereAndWeather sky;
    private Camera view;

    private GameObject mapRoot;
    private UIForge frame;
    private GuestManager forms;
    private string worn = "?";
    private RawImage map;
    private RectTransform arrow;
    private RectTransform goalBlip;
    private Text place;
    private Text clock;
    private RectTransform waypoint;
    private Text distanceText;
    private RectTransform pointer;
    private float nextScan;

    private void Start()
    {
        Transform canvas = UITheme.MakeCanvas(transform, "NavigatorCanvas", 92, false);
        BuildMinimap(canvas);
        BuildWaypoint(canvas);
    }

    private void BuildMinimap(Transform canvas)
    {
        RectTransform card = UITheme.Group(canvas, "Minimap");
        UITheme.Pin(card, new Vector2(1f, 0f), new Vector2(-40f, 146f), new Vector2(MapSize, MapSize + 62f));
        mapRoot = card.gameObject;

        RectTransform window = UITheme.Group(card.transform, "Window");
        UITheme.Pin(window, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(MapSize, MapSize));
        window.gameObject.AddComponent<RectMask2D>();

        map = new GameObject("City", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        map.transform.SetParent(window, false);
        map.texture = CityMap.Surroundings;
        map.raycastTarget = false;
        UITheme.Stretch(map);

        for (int i = 0; i < BlipCount; i++)
        {
            // Two eyes in the dark, and the little light they give.
            RectTransform blip = UITheme.At(UITheme.Group(window, "Foe"), 0f, 0f, 24f, 24f);
            Image glow = UIArt.Light(blip, UIArt.Glow, Color.clear);
            UITheme.At(glow, 0f, 0f, 38f, 38f);
            UITheme.Icon(blip, "mark_foe", 0f, 0f, 25f, new Color(1f, 0.50f, 0.26f));
            blip.gameObject.SetActive(false);
            blips.Add(blip);
            glows.Add(glow);
        }

        goalBlip = UITheme.At(UITheme.Group(window, "Goal"), 0f, 0f, 30f, 30f);
        goalGlow = UIArt.Light(goalBlip, UIArt.Glow, Color.clear);
        UITheme.At(goalGlow, 0f, 0f, 58f, 58f);
        goalFlame = UITheme.Icon(goalBlip, "lampflame", 0f, 3f, 46f, new Color(1f, 0.84f, 0.50f));
        frame = UIForge.Window(card, new Vector2(MapSize, MapSize));
        frame.Root.anchorMin = frame.Root.anchorMax = new Vector2(0.5f, 1f);
        frame.Root.anchoredPosition = new Vector2(0f, -MapSize * 0.5f);
        arrow = UITheme.At(UITheme.Group(window, "Self"), 0f, 0f, 30f, 30f);
        Image beam = UIArt.Light(arrow, UIArt.Glow, new Color(1f, 0.72f, 0.36f, 0.34f));     // His lantern, thrown the way he looks.
        UITheme.At(beam, 0f, 22f, 46f, 74f);
        UITheme.Icon(arrow, "mark_self", 0f, 0f, 29f, new Color(1f, 0.93f, 0.76f));

        UITheme.At(UITheme.Shade(UITheme.Label(window, "N", 14, UITheme.Gold)), 0f, MapSize * 0.5f - 12f, 20f, 18f);

        place = UITheme.Shade(UITheme.Label(card, string.Empty, 21, UITheme.White, TextAnchor.MiddleLeft));
        UITheme.Pin(place, Vector2.zero, new Vector2(4f, 20f), new Vector2(MapSize, 26f));
        clock = UITheme.Shade(UITheme.Label(card, string.Empty, 16, UITheme.Muted, TextAnchor.MiddleLeft));
        UITheme.Pin(clock, Vector2.zero, new Vector2(4f, 0f), new Vector2(MapSize, 20f));
    }

    private void BuildWaypoint(Transform canvas)
    {
        RectTransform root = UITheme.Group(canvas, "Waypoint");
        waypoint = UITheme.Pin(root, Vector2.zero, Vector2.zero, new Vector2(40f, 40f));
        waypoint.pivot = new Vector2(0.5f, 0.5f);

        UITheme.At(UIArt.Light(root, UIArt.Glow, UITheme.Gold * new Color(1f, 1f, 1f, 0.5f)), 0f, 0f, 90f, 90f);
        waypointFlame = UITheme.Icon(root, "lampflame", 0f, 8f, 78f, new Color(1f, 0.84f, 0.50f));      // The same flame as on the map.
        distanceText = UITheme.Shade(UITheme.Label(root, string.Empty, 17, UITheme.White));
        UITheme.At(distanceText, 0f, -34f, 120f, 22f);

        RectTransform pivot = UITheme.Group(root, "Pointer");
        pointer = UITheme.At(pivot, 0f, 0f, 10f, 10f);
        UITheme.Icon(pivot, "mark_self", 0f, 38f, 17f, new Color(1f, 0.80f, 0.46f));
        root.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (quests == null) quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (sky == null) sky = FindAnyObjectByType<AtmosphereAndWeather>();
        if (view == null) view = Camera.main;
        if (player == null || view == null) return;

        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.35f;
            ScanThreats();
            if (forms == null) forms = FindAnyObjectByType<GuestManager>();
            string now = forms != null && forms.CurrentForm != null ? forms.CurrentForm.id : null;
            if (now != worn)
            {
                worn = now;
                frame.Paint(UIFormStyles.For(now));
            }

            place.text = CityMap.DistrictName(player.transform.position);
            int minutes = Mathf.FloorToInt(CityClock.Hour * 60f);
            clock.text = $"{minutes / 60:00}:{minutes % 60:00}   {(sky != null ? sky.Weather.ToString() : string.Empty)}";
        }

        bool hasGoal = CityMap.TryGetObjective(quests, out Vector3 goal);
        mapRoot.SetActive(UISettings.IsVisible(UIElement.Minimap));
        if (mapRoot.activeSelf) DrawMinimap(hasGoal, goal);
        DrawWaypoint(hasGoal && UISettings.IsVisible(UIElement.Waypoint), goal);
    }

    // ---------------------------------------------------------------- Minimap

    private void DrawMinimap(bool hasGoal, Vector3 goal)
    {
        Vector3 here = player.transform.position;
        Vector2 middle = new Vector2(here.x, here.z) / (CityMap.Beyond * 2f) + Vector2.one * 0.5f;
        float span = ViewMetres / (CityMap.Beyond * 2f);
        map.uvRect = new Rect(middle.x - span * 0.5f, middle.y - span * 0.5f, span, span);
        arrow.localRotation = Quaternion.Euler(0f, 0f, -view.transform.eulerAngles.y);

        goalBlip.gameObject.SetActive(hasGoal);
        if (hasGoal)
        {
            Vector2 spot = ToMinimap(goal - here);
            float edge = MapSize * 0.5f - 12f;
            float far = Mathf.Max(Mathf.Abs(spot.x), Mathf.Abs(spot.y));
            goalBlip.anchoredPosition = far > edge ? spot * (edge / far) : spot;   // Slides along the rim.
            float breath = 0.8f + 0.2f * Mathf.PerlinNoise(Time.unscaledTime * 2.7f, 5f);
            goalGlow.color = new Color(1f, 0.66f, 0.28f, 0.75f * breath);
            goalFlame.rectTransform.localScale = new Vector3(1f, 0.92f + 0.14f * breath, 1f);
        }

        for (int i = 0; i < blips.Count; i++)
        {
            Vector2 spot = i < threats.Count && threats[i] != null ? ToMinimap(threats[i].position - here) : Vector2.one * MapSize;
            bool inside = Mathf.Abs(spot.x) < MapSize * 0.5f && Mathf.Abs(spot.y) < MapSize * 0.5f;
            blips[i].gameObject.SetActive(inside);
            if (!inside) continue;
            blips[i].anchoredPosition = spot;
            float close = 1f - Mathf.Clamp01(spot.magnitude / (MapSize * 0.5f));
            glows[i].color = new Color(1f, 0.30f, 0.12f, (0.30f + 0.5f * close) * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * (2f + 5f * close) + i * 1.7f)));
        }
    }

    private static Vector2 ToMinimap(Vector3 offset)
    {
        return new Vector2(offset.x, offset.z) * (MapSize / ViewMetres);
    }

    private void ScanThreats()
    {
        threats.Clear();
        GameObject[] found;
        try
        {
            found = GameObject.FindGameObjectsWithTag("Enemy");
        }
        catch (UnityException)
        {
            return;   // The tag has not been created yet.
        }

        Vector3 here = player.transform.position;
        foreach (GameObject enemy in found)
        {
            if (threats.Count >= BlipCount) break;
            if ((enemy.transform.position - here).sqrMagnitude > ViewMetres * ViewMetres * 0.5f) continue;
            if (enemy.TryGetComponent(out IHealthBarSource source) && source.HealthNormalized <= 0f) continue;

            threats.Add(enemy.transform);
        }
    }

    // ---------------------------------------------------------------- Waypoint

    private void DrawWaypoint(bool show, Vector3 goal)
    {
        float distance = Vector3.Distance(player.transform.position, goal);
        show &= distance > 12f;   // Close enough to see the place itself.
        waypoint.gameObject.SetActive(show);
        if (!show) return;

        Vector3 screen = view.WorldToScreenPoint(goal + Vector3.up * 4f);
        if (screen.z < 0f)
        {
            // Behind the camera the projection is mirrored.
            screen.x = Screen.width - screen.x;
            screen.y = 0f;
        }

        // Keeps clear of the HUD panels along the edges.
        float marginX = Screen.width * 0.16f;
        float marginY = Screen.height * 0.2f;
        Vector2 clamped = new Vector2(Mathf.Clamp(screen.x, marginX, Screen.width - marginX),
            Mathf.Clamp(screen.y, marginY, Screen.height - marginY));
        waypoint.position = clamped;
        waypointFlame.rectTransform.localScale = new Vector3(1f, 0.92f + 0.14f * Mathf.PerlinNoise(Time.unscaledTime * 2.7f, 5f), 1f);

        Vector2 push = new Vector2(screen.x, screen.y) - clamped;
        bool offScreen = push.sqrMagnitude > 4f;
        pointer.gameObject.SetActive(offScreen);
        if (offScreen)
        {
            pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(push.y, push.x) * Mathf.Rad2Deg - 90f);
        }

        distanceText.text = Mathf.RoundToInt(distance) + " m";
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 3f) * 0.04f;
        waypoint.localScale = new Vector3(pulse, pulse, 1f);
    }
}
