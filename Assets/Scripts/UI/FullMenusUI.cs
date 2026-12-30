using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Modal menus: dialog, food shop, skills [K], relationships [J], map [M], arcade and interface settings [F1],
/// plus the quick menu dock, toasts and banners. F2 hides the HUD for screenshots.
/// Opening any menu pauses the game and blocks player and camera input.
/// </summary>
[DefaultExecutionOrder(300)]
[DisallowMultipleComponent]
public sealed partial class FullMenusUI : MonoBehaviour
{
    private enum MenuKind { None, Dialog, Shop, Skills, Relations, Arcade, Map, Settings, Body, Core }

    private const float ArcadeLength = 15f;
    private const float CharactersPerSecond = 45f;

    private static readonly string[] Arrows = { "UP", "DOWN", "LEFT", "RIGHT" };
    private static readonly float[] ArrowAngles = { 0f, 180f, 90f, -90f };

    private readonly Queue<string> dialogLines = new Queue<string>();

    private LevelSystem level;
    private RelationshipSystem bonds;
    private FoodStallsAndBuffs shop;
    private ActionPlayerController player;
    private TargetLockCamera cameraRig;
    private GuestManager forms;
    private QuestAndStoryManager quests;

    private GuestWheelUI dialMenu;
    private GameObject window;
    private GameObject dialog;
    private RectTransform content;
    private bool rebuilt;
    private int rows;
    private UIForge windowForge;
    private UIForge dialogForge;
    private CanvasGroup windowGroup;
    private GameObject dock;
    private GameObject dockHint;
    private GameObject toastCard;
    private CanvasGroup toastGroup;
    private CanvasGroup bannerGroup;
    private Image arrowImage;
    private Image arcadeTimer;
    private Text continueHint;
    private Text title;
    private Text footer;
    private Text speakerText;
    private Text dialogText;
    private Text arcadeText;
    private Text toast;
    private Text banner;

    private MenuKind current;
    private ShopVenue venue;
    private string fullLine = string.Empty;
    private string district = string.Empty;
    private float typed;
    private float savedTimeScale = 1f;
    private float toastUntil;
    private float bannerUntil;
    private float nextDistrictCheck;
    private float arcadeLeft;
    private float arcadeReadyAt;
    private int arcadeTarget;
    private int arcadeScore;
    private int arcadeCombo;
    private float openedAt;
    private int openedFrame;
    private bool closeRequested;
    private bool forceToast;

    public event Action DialogFinished;

    public bool IsOpen => current != MenuKind.None;

    private void Awake()
    {
        BuildInterface();
    }

    private void Start()
    {
        Resolve();
    }

    private void OnDisable()
    {
        CloseNow();
    }

    private void Resolve()
    {
        if (level == null) level = FindAnyObjectByType<LevelSystem>();
        if (bonds == null) bonds = FindAnyObjectByType<RelationshipSystem>();
        if (shop == null) shop = FindAnyObjectByType<FoodStallsAndBuffs>();
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (cameraRig == null) cameraRig = FindAnyObjectByType<TargetLockCamera>();
        if (forms == null) forms = FindAnyObjectByType<GuestManager>();
        if (dialMenu == null) dialMenu = FindAnyObjectByType<GuestWheelUI>();
    }

    // ---------------------------------------------------------------- Public API

    /// <returns>False when another menu or a fight kept it from opening.</returns>
    public bool ShowDialog(string speaker, params string[] lines)
    {
        if (lines == null || lines.Length == 0 || !Open(MenuKind.Dialog)) return false;

        dialogLines.Clear();
        foreach (string line in lines) dialogLines.Enqueue(line);
        speakerText.text = speaker;
        dialogForge.Paint(CurrentLook());
        NextLine();
        return true;
    }

    public void OpenShop(ShopVenue shopVenue)
    {
        venue = shopVenue;
        if (Open(MenuKind.Shop)) BuildShop(string.Empty);
    }

    public void OpenSkills()
    {
        if (Open(MenuKind.Skills)) BuildSkills();
    }

    public void OpenRelationships()
    {
        if (Open(MenuKind.Relations)) BuildRelations(string.Empty);
    }

    public void OpenMap()
    {
        if (Open(MenuKind.Map)) BuildMap(string.Empty);
    }

    public void OpenArcade()
    {
        if (Open(MenuKind.Arcade)) BuildArcadeIntro();
    }

    public void OpenSettings()
    {
        if (Open(MenuKind.Settings)) BuildSettings();
    }

    public void OpenBody()
    {
        if (Open(MenuKind.Body)) BuildBody(string.Empty);
    }

    public void OpenCore()
    {
        if (Open(MenuKind.Core)) BuildCore();
    }

    public void Close()
    {
        closeRequested = true;
    }

    public void ShowToast(string message)
    {
        forceToast = false;
        toast.text = message;
        toastUntil = Time.unscaledTime + 3f;
    }

    public void ShowDistrictBanner(string districtName)
    {
        banner.text = districtName;
        bannerUntil = Time.unscaledTime + 3.5f;
    }

    // ---------------------------------------------------------------- Open and close

    private bool Open(MenuKind kind)
    {
        Resolve();
        if (player == null) return false;

        if (current == MenuKind.None)
        {
            bool dialBusy = forms != null && forms.IsDialOpen;
            if (player.IsDead || player.InputBlocked || dialBusy || Time.timeScale <= 0f) return false;

            Hitstop.Cancel();
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            player.InputBlocked = true;
            if (cameraRig != null) cameraRig.SetInputEnabled(false);
        }

        if (current != kind) openedAt = Time.unscaledTime;
        current = kind;
        UISettings.WindowOpen = kind != MenuKind.Dialog;
        closeRequested = false;
        openedFrame = Time.frameCount;
        dialog.SetActive(kind == MenuKind.Dialog);
        window.SetActive(kind != MenuKind.Dialog);
        return true;
    }

    private void CloseNow()
    {
        closeRequested = false;
        if (current == MenuKind.None) return;

        bool wasDialog = current == MenuKind.Dialog;
        current = MenuKind.None;
        UISettings.WindowOpen = false;
        if (window != null) window.SetActive(false);
        if (dialog != null) dialog.SetActive(false);
        Time.timeScale = savedTimeScale;
        if (player != null) player.InputBlocked = false;
        if (cameraRig != null) cameraRig.SetInputEnabled(true);
        if (wasDialog) DialogFinished?.Invoke();
    }

    private void Update()
    {
        Animate();
        UpdateDistrict();

        Keyboard keys = Keyboard.current;
        if (keys == null) return;

        if (keys.f2Key.wasPressedThisFrame) TogglePhotoMode();
        if (Time.frameCount == openedFrame) return;

        if (current == MenuKind.None)
        {
            if (keys.kKey.wasPressedThisFrame) OpenSkills();
            else if (keys.jKey.wasPressedThisFrame) OpenRelationships();
            else if (keys.mKey.wasPressedThisFrame) OpenMap();
            else if (keys.pKey.wasPressedThisFrame) OpenBody();
            else if (keys.f1Key.wasPressedThisFrame) OpenSettings();
            return;
        }

        bool sameKey = (current == MenuKind.Skills && keys.kKey.wasPressedThisFrame) ||
                       (current == MenuKind.Relations && keys.jKey.wasPressedThisFrame) ||
                       (current == MenuKind.Body && keys.pKey.wasPressedThisFrame) ||
                       (current == MenuKind.Map && keys.mKey.wasPressedThisFrame) ||
                       (current == MenuKind.Settings && keys.f1Key.wasPressedThisFrame);
        if (keys.escapeKey.wasPressedThisFrame || sameKey)
        {
            Close();
        }
        else if (current == MenuKind.Dialog)
        {
            TickDialog(keys);
        }
        else if (current == MenuKind.Arcade)
        {
            TickArcade(keys);
        }
    }

    private void LateUpdate()
    {
        // Runs after the camera, so Esc or a click that closes a menu is not read twice.
        if (closeRequested) CloseNow();
        if (!rebuilt) return;

        rebuilt = false;
        UITheme.CalmAll(content);
    }

    private void TogglePhotoMode()
    {
        UISettings.ToggleHud();
        if (!UISettings.HudHidden) return;

        ShowToast("HUD hidden.  F2 brings it back.");
        forceToast = true;
    }

    private void Animate()
    {
        float eased = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.18f);
        eased = 1f - Mathf.Pow(1f - eased, 3f);
        windowGroup.alpha = eased;
        window.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, eased);

        bool toastOn = forceToast || UISettings.IsVisible(UIElement.Notifications);
        toastGroup.alpha = toastOn ? Mathf.Clamp01((toastUntil - Time.unscaledTime) * 2f) : 0f;
        if (toastGroup.alpha > 0f)
        {
            ((RectTransform)toastCard.transform).sizeDelta = new Vector2(toast.preferredWidth + 56f, 42f);
        }

        bool bannerOn = UISettings.IsVisible(UIElement.DistrictBanner) && current == MenuKind.None;
        bannerGroup.alpha = bannerOn ? Mathf.Clamp01((bannerUntil - Time.unscaledTime) * 1.5f) : 0f;

        bool idle = current == MenuKind.None && player != null && !player.InputBlocked &&
                    !(forms != null && forms.IsDialOpen);
        dock.SetActive(idle && UISettings.IsVisible(UIElement.QuickDock));
        dockHint.SetActive(idle && UISettings.IsVisible(UIElement.ControlHints));

        if (current == MenuKind.Dialog)
        {
            float blink = typed >= fullLine.Length ? 0.55f + Mathf.Sin(Time.unscaledTime * 6f) * 0.45f : 0.25f;
            continueHint.canvasRenderer.SetAlpha(blink);
        }
    }

    private void UpdateDistrict()
    {
        if (player == null || Time.unscaledTime < nextDistrictCheck) return;

        nextDistrictCheck = Time.unscaledTime + 0.5f;
        string here = CityMap.DistrictName(player.transform.position);

        if (here != district)
        {
            district = here;
            ShowDistrictBanner(here);
        }
    }

    // ---------------------------------------------------------------- Dialog

    private void NextLine()
    {
        if (dialogLines.Count == 0)
        {
            Close();
            return;
        }

        fullLine = dialogLines.Dequeue();
        VoiceBook.SayText(fullLine);
        typed = 0f;
        dialogText.text = string.Empty;
    }

    private void TickDialog(Keyboard keys)
    {
        Mouse mouse = Mouse.current;
        bool advance = keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                       (mouse != null && mouse.leftButton.wasPressedThisFrame);

        if (typed < fullLine.Length)
        {
            typed = advance ? fullLine.Length : typed + CharactersPerSecond * Time.unscaledDeltaTime;
            dialogText.text = fullLine.Substring(0, Mathf.Min(fullLine.Length, (int)typed));
        }
        else if (advance)
        {
            NextLine();
        }
    }

    // ---------------------------------------------------------------- Shop, skills, relationships

    private void Prepare(string heading, Color accent, string footnote)
    {
        UITheme.Clear(content);
        rows = 0;
        title.text = UITheme.Calm(heading);
        title.color = Color.Lerp(CurrentLook().Accent, UITheme.White, 0.15f);
        windowForge.Paint(CurrentLook());
        footer.text = UITheme.Calm(footnote);
        rebuilt = true;
    }

    /// <summary>Menus are framed in whatever he is carrying.</summary>
    private FxStyle CurrentLook()
    {
        return UIFormStyles.For(forms != null && forms.CurrentForm != null ? forms.CurrentForm.id : null);
    }

    private void BuildShop(string message)
    {
        if (shop == null || level == null) return;

        string heading = FoodStallsAndBuffs.NameOf(venue);
        Prepare(heading, UITheme.Pink, "CASH  $" + level.Money + "        " + message);

        float y = 190f;
        foreach (ShopItem item in FoodStallsAndBuffs.Items)
        {
            if (item.Venue != venue) continue;

            int price = shop.GetPrice(item);
            string id = item.Id;
            string quote = item.Quote;

            Image row = AddRow(y, 72f);
            AddText(row.transform, -190f, 13f, 560f, 30f, 23, UITheme.White).text = item.Name;
            AddText(row.transform, -190f, -17f, 560f, 24f, 16, UITheme.Muted).text = item.Effect;
            if (price < item.Price)
            {
                AddText(row.transform, 175f, 0f, 160f, 24f, 15, UITheme.Pink, TextAnchor.MiddleRight).text =
                    "VIP  -30%";
            }

            UITheme.MakeButton(row.transform, 385f, 0f, 150f, 46f, "$" + price, UITheme.Gold,
                () => BuildShop(shop.Buy(id) ? quote : "Not enough cash."), 22);
            y -= 84f;
        }
    }

    private void BuildSkills()
    {
        if (level == null) return;

        Prepare("SKILLS", UITheme.Lime,
            level.RankName + "     LEVEL " + level.Level + "     SKILL POINTS  " + level.SkillPoints);
        string[] names = { "Vitality", "Charge", "Power", "Agility", "Magic" };
        string[] signs = { "vitality", "charge", "power", "agility", "awakened" };
        string[] effects = { "+10 health", "+10 energy", "+5% damage", "+3% speed", Magic.Describe() };

        for (int i = 0; i < names.Length; i++)
        {
            HeroSkill skill = (HeroSkill)i;
            int rank = level.GetRank(skill);

            Image row = AddRow(190f - i * 84f, 72f);
            UITheme.Icon(row.transform, signs[i], -462f, 0f, 54f, UITheme.Brass);
            AddText(row.transform, -195f, 13f, 460f, 30f, 24, UITheme.White).text = names[i];
            AddText(row.transform, -195f, -17f, 460f, 24f, 16, UITheme.Muted).text = effects[i];
            AddPips(row.transform, 215f, rank, LevelSystem.MaxSkillRank, CurrentLook().Bright);

            Button upgrade = UITheme.MakeButton(row.transform, 425f, 0f, 70f, 46f, "+", UITheme.Lime, () =>
            {
                level.TrySpendSkillPoint(skill);
                BuildSkills();
            }, 28);
            upgrade.interactable = level.SkillPoints > 0 && rank < LevelSystem.MaxSkillRank;
        }
    }

    private void BuildRelations(string message)
    {
        if (bonds == null || level == null) return;

        Prepare("RELATIONSHIPS", UITheme.Cyan, "CASH  $" + level.Money + "        " + message);
        for (int i = 0; i < RelationshipSystem.Ids.Length; i++)
        {
            string id = RelationshipSystem.Ids[i];
            string displayName = char.ToUpperInvariant(id[0]) + id.Substring(1);

            Image row = AddRow(215f - i * 68f, 60f);
            Image badge = UITheme.Lozenge(row.transform, -462f, 0f, 46f, false, UITheme.Gold);
            UITheme.Stretch(UITheme.Label(badge.transform, displayName.Substring(0, 1), 21, UITheme.Gold));

            AddText(row.transform, -270f, 0f, 260f, 30f, 22, UITheme.White).text = displayName;
            AddPips(row.transform, -20f, bonds.GetLevel(id), 5, CurrentLook().Bright);
            AddText(row.transform, 175f, 0f, 120f, 24f, 15, UITheme.Muted).text = bonds.GetPoints(id) + " pts";

            UITheme.MakeButton(row.transform, 385f, 0f, 170f, 42f, "GIFT  $" + RelationshipSystem.GiftCost,
                UITheme.Pink, () => BuildRelations(bonds.GiftSnack(id)
                    ? displayName + " appreciates it!"
                    : "Not now: check your cash or wait a moment."), 17);
        }
    }

    // ---------------------------------------------------------------- Interface settings

    private int settingsTab;

    /// <summary>0: the interface, 1: graphics.</summary>
    public void ShowSettings(int tab)
    {
        settingsTab = tab;
        BuildSettings();
    }

    private void BuildSettings()
    {
        Prepare("SETTINGS", UITheme.Lime, settingsTab == 0 ? "F1 closes this.    F2 hides the whole HUD.    Choices are saved." : "F1 closes this.    Choices are saved.    " + SystemInfo.graphicsDeviceName);
        string[] tabs = { "INTERFACE", "GRAPHICS" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int tab = i;
            UITheme.MakeButton(content, 150f + i * 170f, 268f, 160f, 38f, tabs[i], settingsTab == i ? UITheme.Gold : UITheme.Muted, () =>
            {
                settingsTab = tab;
                BuildSettings();
            }, 16);
        }

        if (settingsTab == 1 && GraphicsChoice.Instance != null)
        {
            BuildGraphics(GraphicsChoice.Instance);
            return;
        }

        int half = (UISettings.Count + 1) / 2;
        for (int i = 0; i < UISettings.Count; i++)
        {
            UIElement element = (UIElement)i;
            float x = i < half ? -255f : 255f;
            AddSetting(x, 220f - i % half * 44f, UISettings.Label(element), UISettings.IsEnabled(element), value =>
            {
                UISettings.Set(element, value);
                PlayerPrefs.Save();
            });
        }

        AudioManager sound = AudioManager.Instance;
        if (sound != null)
        {
            AddSetting(-255f, -190f, "Sound  (N)", !sound.Muted, value =>
            {
                if (sound.Muted == value) sound.ToggleMute();
            });
        }

        UITheme.MakeButton(content, 160f, -190f, 180f, 40f, "SHOW ALL", UITheme.Lime, () =>
        {
            UISettings.SetAll(true);
            BuildSettings();
        }, 16);
        UITheme.MakeButton(content, 370f, -190f, 180f, 40f, "HIDE ALL", UITheme.Danger, () =>
        {
            UISettings.SetAll(false);
            BuildSettings();
        }, 16);
    }

    private void BuildGraphics(GraphicsChoice choice)
    {
        void Set(Action change)
        {
            change();
            BuildSettings();
        }

        for (int i = 0; i < GraphicsChoice.Looks.Length; i++)
        {
            int look = i;
            bool own = i == (int)GraphicsChoice.Suggest();
            UITheme.MakeButton(content, -345f + i * 230f, 205f, 214f, 46f, GraphicsChoice.Looks[i].ToUpperInvariant() + (own ? "  *" : string.Empty), choice.Preset == i ? UITheme.Gold : UITheme.Muted, () => Set(() => choice.SetPreset(look)), 18);
        }

        AddText(content, 0f, 163f, 900f, 24f, 14, UITheme.Muted, TextAnchor.MiddleCenter).text = "* suits this card.   Light, colour and the size of the effects are the same in all four.";
        AddChoice(-255f, 118f, "Sharpness", GraphicsChoice.Sharpness, choice.Scale, value => Set(() => choice.SetScale(value)));
        AddChoice(-255f, 70f, "Shadows", GraphicsChoice.Shadows, choice.Shadow, value => Set(() => choice.SetShadow(value)));
        AddChoice(-255f, 22f, "Reflections", GraphicsChoice.Mirrors, choice.Mirror, value => Set(() => choice.SetMirror(value)));
        AddChoice(-255f, -26f, "Smooth edges", GraphicsChoice.Edges, choice.Smoothing, value => Set(() => choice.SetEdges(value)));
        AddChoice(-255f, -74f, "Detail", GraphicsChoice.Details, choice.Detail, value => Set(() => choice.SetDetail(value)));
        AddChoice(255f, 118f, "Frame limit", GraphicsChoice.Caps, choice.Cap, value => Set(() => choice.SetCap(value)));
        AddSetting(255f, 70f, "Follow the screen", choice.Sync, value => Set(() => choice.SetSync(value)));
        AddSetting(255f, 22f, "Hold the frame rate", choice.Hold, value => Set(() => choice.SetHold(value)));
        AddSetting(255f, -26f, "Motion blur", choice.Blur, value => Set(() => choice.SetBlur(value)));
        AddSetting(255f, -74f, "Freeze at every blow", Hitstop.Whole, value => Hitstop.Whole = value);
        AddText(content, 0f, -140f, 940f, 60f, 15, UITheme.Muted, TextAnchor.MiddleCenter).text =
            "Hold the frame rate gives up a little sharpness when a frame takes too long, and takes it back when there is room.";
    }

    /// <summary>A name, and its value between two arrows.</summary>
    private void AddChoice(float x, float y, string label, string[] options, int value, Action<int> onChanged)
    {
        Image row = UITheme.Box(content, null, Color.clear);
        UITheme.At(row, x, y, 490f, 42f);
        AddText(row.transform, -120f, 0f, 220f, 28f, 19, UITheme.White).text = label;
        value = Mathf.Clamp(value, 0, options.Length - 1);
        UITheme.MakeButton(row.transform, 30f, 0f, 38f, 34f, "<", value > 0 ? UITheme.Lime : UITheme.Muted, () => { if (value > 0) onChanged(value - 1); }, 18);
        AddText(row.transform, 120f, 0f, 130f, 28f, 18, UITheme.Gold, TextAnchor.MiddleCenter).text = options[value];
        UITheme.MakeButton(row.transform, 210f, 0f, 38f, 34f, ">", value < options.Length - 1 ? UITheme.Lime : UITheme.Muted, () => { if (value < options.Length - 1) onChanged(value + 1); }, 18);
    }

    private void AddSetting(float x, float y, string label, bool value, Action<bool> onChanged)
    {
        Image row = UITheme.Box(content, null, Color.clear);
        UITheme.At(row, x, y, 490f, 39f);
        var words = AddText(row.transform, -55f, 0f, 340f, 28f, 19, UITheme.White);
        words.text = label;
        UITheme.MakeSwitch(row.transform, 200f, 0f, value, onChanged).Reads(words);
    }

    // ---------------------------------------------------------------- Map

    private const float MapPixels = 500f;
    private const float MapX = -262f;
    private const float MapY = -8f;

    private void BuildMap(string message)
    {
        Prepare("CITY MAP", UITheme.Lime, "Pick a place to fast travel.        " + message);

        RawImage picture = new GameObject("City", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        picture.transform.SetParent(content, false);
        picture.texture = CityMap.Picture;
        picture.raycastTarget = false;
        UITheme.At(picture, MapX, MapY, MapPixels, MapPixels);
        UITheme.At(UITheme.Box(content, UITheme.Frame, UITheme.Metal), MapX, MapY, MapPixels + 8f, MapPixels + 8f);

        AddZone(new Vector3(-287f, 0f, 290f), "WEST HEIGHTS");
        AddZone(new Vector3(-75f, 0f, 262f), "PARK");
        AddZone(new Vector3(147f, 0f, 262f), "UPTOWN");
        AddZone(new Vector3(287f, 0f, 20f), "DOCKS");
        AddZone(new Vector3(-147f, 0f, -20f), "OLD TOWN");
        AddZone(new Vector3(112f, 0f, -217f), "WORKS");

        (string Name, Vector3 Place)[] places =
        {
            ("South Gate|gate", new Vector3(0f, 0.2f, -56f)), ("Cloud Cup|cup", new Vector3(8.5f, 0.3f, -37f)),
            ("Third Rail Diner|food", new Vector3(-9f, 0.3f, -20f)), ("Observatory Annex|observatory", new Vector3(8.5f, 0.3f, -12f)),
            ("Arcade|arcade", new Vector3(9f, 0.3f, 26f)), ("Yun's Tea Cart|cup", new Vector3(-9f, 0.3f, 34f)),
            ("Civic Square|square", CityMap.CivicSquare + Vector3.back * 26f),
            ("Lantern Park|tree", CityMap.ParkGreen + Vector3.back * 25f),
            ("Old Town|house", CityMap.OldTownCourt + Vector3.right * 25f),
            ("Beacon Docks|anchor", CityMap.HarborYard + Vector3.left * 25f),
            ("Foundry Works|works", CityMap.BreachYard + Vector3.right * 27f),
            ("West Heights|villa", new Vector3(-289.5f + 11f, 0.3f, 40f))
        };
        for (int i = 0; i < places.Length; i++)
        {
            string[] entry = places[i].Name.Split('|');
            string label = entry[0];
            Vector3 position = places[i].Place;
            Button go = UITheme.MakeButton(content, i % 2 == 0 ? 142f : 396f, 208f - i / 2 * 62f, 244f, 50f,
                string.Empty, UITheme.Metal, () => FastTravel(label, position), 19);
            UITheme.Icon(go.transform, entry[1], -98f, 0f, 32f, UITheme.Brass);
            AddText(go.transform, 22f, 0f, 188f, 30f, 19, UITheme.White).text = label;

            Vector2 spot = ToMap(position);
            UITheme.At(UITheme.Box(content, UITheme.Diamond, UITheme.Lime), spot.x, spot.y, 24f, 24f);
            UITheme.At(UITheme.Box(content, UITheme.Diamond, UITheme.InkSolid), spot.x, spot.y, 17f, 17f);
        }

        if (quests == null) quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (CityMap.TryGetObjective(quests, out Vector3 goal))
        {
            Vector2 spot = ToMap(goal);
            UITheme.Lozenge(content, spot.x, spot.y, 34f, true, Color.Lerp(CurrentLook().Accent, CurrentLook().Bright, 0.3f));
            UITheme.Lozenge(content, 34f, -196f, 18f, true, Color.Lerp(CurrentLook().Accent, CurrentLook().Bright, 0.3f));
            AddText(content, 270f, -196f, 430f, 26f, 17, UITheme.White).text =
                quests.CurrentChapter.Title + "  -  " + quests.CurrentChapter.Objective;
        }

        if (player != null)
        {
            Vector2 here = ToMap(player.transform.position);
            Image self = UITheme.Box(content, UITheme.Arrow, UITheme.White);
            UITheme.At(self, here.x, here.y, 24f, 24f);
            self.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -player.transform.eulerAngles.y);
            Image legend = UITheme.Box(content, UITheme.Arrow, UITheme.White);
            UITheme.At(legend, 34f, -228f, 18f, 18f);
            AddText(content, 270f, -228f, 430f, 26f, 17, UITheme.Muted).text =
                "You are in " + CityMap.DistrictName(player.transform.position);
        }
    }

    private void AddZone(Vector3 world, string label)
    {
        Vector2 spot = ToMap(world);
        UITheme.At(UITheme.Shade(UITheme.Label(content, label, 18, UITheme.White)),
            spot.x, spot.y, 160f, 24f);
    }

    private static Vector2 ToMap(Vector3 world)
    {
        Vector2 uv = CityMap.ToUv(world);
        return new Vector2(MapX + (uv.x - 0.5f) * MapPixels, MapY + (uv.y - 0.5f) * MapPixels);
    }

    private void FastTravel(string label, Vector3 position)
    {
        foreach (Collider nearby in Physics.OverlapSphere(player.transform.position, 14f,
                     LayerMask.GetMask("Enemy")))
        {
            if (nearby.GetComponentInParent<IDamageable>() is Component threat && threat.CompareTag("Enemy"))
            {
                BuildMap("Can't travel while enemies are close.");
                return;
            }
        }

        CharacterController body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = position;
        body.enabled = true;
        ShowToast("Arrived at " + label);
        Close();
    }

    // ---------------------------------------------------------------- Arcade

    private void BuildArcadeIntro()
    {
        arcadeLeft = 0f;
        Prepare("CRANE DANCERS", UITheme.Gold, "Arrow keys or WASD. Chain hits for a bigger combo.");
        AddCentered(0f, 90f, 64, UITheme.White).text = "15 SECONDS";
        AddCentered(0f, 20f, 24, UITheme.Muted).text = "Match each arrow before time runs out.";
        UITheme.MakeButton(content, 0f, -120f, 300f, 70f, "START", UITheme.Lime, StartArcade, 30);
    }

    private void StartArcade()
    {
        arcadeLeft = ArcadeLength;
        arcadeScore = 0;
        arcadeCombo = 0;
        openedFrame = Time.frameCount;
        Prepare("CRANE DANCERS", UITheme.Gold, "Esc quits (no reward).");

        Image track = UITheme.Box(content, null, UITheme.Line);
        UITheme.At(track, 0f, 225f, 800f, 6f);
        arcadeTimer = UITheme.Box(track.transform, null, UITheme.Gold);
        UITheme.Stretch(arcadeTimer);

        Image badge = UITheme.Box(content, UITheme.Diamond, UITheme.InkSolid);
        UITheme.At(badge, 0f, 40f, 300f, 300f);
        UITheme.Stretch(UITheme.Box(badge.transform, UITheme.DiamondFrame, UITheme.Metal));
        arrowImage = UITheme.Box(badge.transform, UITheme.Arrow, UITheme.Cyan);
        UITheme.At(arrowImage, 0f, 0f, 180f, 180f);

        arcadeText = AddCentered(0f, -175f, 28, UITheme.White);
        arcadeTarget = UnityEngine.Random.Range(0, 4);
        ShowArcade();
    }

    private void ShowArcade()
    {
        arrowImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ArrowAngles[arcadeTarget]);
        arcadeTimer.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(arcadeLeft / ArcadeLength), 1f);
        arcadeText.text = Arrows[arcadeTarget] + "        SCORE " + arcadeScore + "        COMBO x" + arcadeCombo;
    }

    private void TickArcade(Keyboard keys)
    {
        if (arcadeLeft <= 0f) return;

        arcadeLeft -= Time.unscaledDeltaTime;
        int pressed = keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame ? 0
            : keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame ? 1
            : keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame ? 2
            : keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame ? 3 : -1;

        if (pressed == arcadeTarget)
        {
            arcadeCombo++;
            arcadeScore += 100 * Mathf.Min(arcadeCombo, 5);
            arcadeTarget = UnityEngine.Random.Range(0, 4);
        }
        else if (pressed >= 0)
        {
            arcadeCombo = 0;
        }

        if (arcadeLeft > 0f)
        {
            ShowArcade();
        }
        else
        {
            FinishArcade();
        }
    }

    private void FinishArcade()
    {
        // A real-time cooldown stops the arcade from being a money farm.
        bool rewarded = level != null && Time.unscaledTime >= arcadeReadyAt;
        int money = Mathf.Min(15, arcadeScore / 500);
        if (rewarded)
        {
            arcadeReadyAt = Time.unscaledTime + 60f;
            level.AddMoney(money);
            level.AddXp(Mathf.Min(40, arcadeScore / 200));
        }

        Prepare("CRANE DANCERS", UITheme.Gold, "Prizes recharge every 60 seconds.");
        AddCentered(0f, 120f, 28, UITheme.Muted).text = "TIME!";
        AddCentered(0f, 40f, 90, UITheme.White).text = arcadeScore.ToString();
        AddCentered(0f, -50f, 30, UITheme.Gold).text = rewarded ? "PRIZE  $" + money : "Prize still recharging";
        UITheme.MakeButton(content, 0f, -160f, 300f, 60f, "AGAIN", UITheme.Lime, StartArcade, 26);
    }

    // ---------------------------------------------------------------- Construction

    private void BuildInterface()
    {
        Transform root = UITheme.MakeCanvas(transform, "MenuCanvas", 150, true);
        BuildDock(root);
        BuildWindow(root);
        BuildDialog(root);
        BuildAnnouncements(root);
        window.SetActive(false);
        dialog.SetActive(false);
    }

    private void BuildDock(Transform root)
    {
        dock = UITheme.Group(root, "Dock").gameObject;
        string[] keys = { "P", "K", "J", "M", "B", "F1" };
        string[] pages = { "body", "skills", "bonds", "map", "beings", "settings" };
        string[] labels = { "BODY", "SKILLS", "BONDS", "MAP", "BEINGS", "UI" };
        Action[] actions = { OpenBody, OpenSkills, OpenRelationships, OpenMap, OpenRoster, OpenSettings };

        for (int i = 0; i < keys.Length; i++)
        {
            Image face = UITheme.Box(dock.transform, UITheme.Panel, Color.white);
            face.gameObject.AddComponent<UIGradient>().Set(new Color32(0x10, 0x0d, 0x0a, 0xe8), new Color32(0x24, 0x1d, 0x16, 0xe8), true);
            UITheme.Pin(face, new Vector2(1f, 0f), new Vector2(-32f - (keys.Length - 1 - i) * 74f, 32f),
                new Vector2(66f, 66f));
            face.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            face.rectTransform.anchoredPosition += new Vector2(-33f, 33f);   // Scales from the middle.

            Image edge = UITheme.Box(face.transform, UITheme.Frame, UITheme.Metal);
            UITheme.Stretch(edge);
            UITheme.Icon(face.transform, pages[i], 0f, 9f, 40f, UITheme.Brass);
            UITheme.At(UITheme.Label(face.transform, keys[i], 13, UITheme.Muted), 23f, 24f, 24f, 16f);
            UITheme.At(UITheme.Label(face.transform, labels[i], 13, UITheme.Muted),
                0f, -22f, 60f, 16f);
            UITheme.Clickable(face, edge, actions[i]);
        }

        Text hint = UITheme.Shade(UITheme.Label(root, "ESC  free cursor      F2  photo mode", 13, UITheme.Muted,
            TextAnchor.LowerRight));
        UITheme.Pin(hint, new Vector2(1f, 0f), new Vector2(-32f, 108f), new Vector2(360f, 18f));
        dockHint = hint.gameObject;
    }

    private void OpenRoster()
    {
        Resolve();
        if (dialMenu != null) dialMenu.OpenRoster();
    }

    private void BuildWindow(Transform root)
    {
        Image back = UITheme.Card(root, UITheme.InkSolid, false);
        UITheme.At(back, 0f, 0f, 1100f, 680f);
        back.raycastTarget = true;
        window = back.gameObject;
        windowGroup = window.AddComponent<CanvasGroup>();

        title = UITheme.Label(window.transform, string.Empty, 40, UITheme.White, TextAnchor.MiddleLeft);
        UITheme.At(title, -60f, 288f, 900f, 48f);
        UITheme.At(UITheme.Box(window.transform, null, UITheme.Line), 0f, 254f, 1040f, 1f);
        UITheme.At(UITheme.Box(window.transform, null, UITheme.Line), 0f, -270f, 1040f, 1f);
        footer = UITheme.Label(window.transform, string.Empty, 18, UITheme.Muted, TextAnchor.MiddleLeft);
        UITheme.At(footer, 0f, -299f, 1000f, 30f);

        content = UITheme.Group(window.transform, "Content");
        UITheme.MakeButton(window.transform, 480f, 295f, 84f, 40f, "ESC", UITheme.Muted, Close, 15);
        windowForge = UIForge.Window(window.transform, new Vector2(1100f, 680f));
        windowForge.transform.SetAsFirstSibling();           // What grows from the frame goes behind the words, never over them.
    }

    private void BuildDialog(Transform root)
    {
        Image back = UITheme.Card(root, UITheme.InkSolid, false);
        UITheme.At(back, 0f, -290f, 1100f, 200f);
        dialog = back.gameObject;

        speakerText = UITheme.Label(dialog.transform, string.Empty, 28, UITheme.Gold, TextAnchor.MiddleLeft);
        UITheme.At(speakerText, 0f, 62f, 1030f, 34f);

        dialogText = UITheme.Label(dialog.transform, string.Empty, 27, UITheme.White, TextAnchor.UpperLeft);
        dialogText.horizontalOverflow = HorizontalWrapMode.Wrap;
        dialogText.lineSpacing = 1.2f;
        UITheme.At(dialogText, 0f, -20f, 1030f, 100f);

        continueHint = UITheme.Label(dialog.transform, "CLICK  /  SPACE  /  ENTER", 13, UITheme.Lime,
            TextAnchor.MiddleRight, 2f);
        UITheme.At(continueHint, 0f, -76f, 1040f, 24f);
        dialogForge = UIForge.Window(dialog.transform, new Vector2(1100f, 200f));
        dialogForge.transform.SetAsFirstSibling();
    }

    private void BuildAnnouncements(Transform root)
    {
        Image card = UITheme.Card(root, UITheme.Ink);
        UITheme.At(card, 0f, -260f, 400f, 42f);
        toastCard = card.gameObject;
        toastGroup = toastCard.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastGroup.alpha = 0f;
        toast = UITheme.Label(toastCard.transform, string.Empty, 20, UITheme.Gold);
        UITheme.Stretch(toast);

        RectTransform group = UITheme.Group(root, "Banner");
        bannerGroup = group.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.blocksRaycasts = false;
        bannerGroup.alpha = 0f;
        banner = UITheme.Shade(UITheme.Label(group, string.Empty, 46, UITheme.White, TextAnchor.MiddleCenter, 16f));
        UITheme.At(banner, 0f, 190f, 1200f, 60f);
        UITheme.At(UITheme.Box(group, null, UITheme.Line), 0f, 152f, 420f, 1f);
        UITheme.Lozenge(group, 0f, 152f, 14f, true, UITheme.Gold);
    }

    // ---------------------------------------------------------------- Small widgets

    private Image AddRow(float y, float height)
    {
        Image row = UITheme.Box(content, null, Color.clear);
        UITheme.At(row, 0f, y, 1000f, height);
        // Only between rows: the line under the title already closes the top.
        if (rows++ > 0) UITheme.Pin(UITheme.Box(row.transform, null, UITheme.Line), new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(1000f, 1f));
        return row;
    }

    private static Image Surface(Transform parent) => UITheme.Card(parent, new Color(0.055f, 0.043f, 0.034f, 0.92f));

    private static Text AddText(Transform parent, float x, float y, float width, float height, int size,
        Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        Text text = UITheme.Label(parent, string.Empty, size, color, alignment);
        UITheme.At(text, x, y, width, height);
        return text;
    }

    private Text AddCentered(float x, float y, int size, Color color)
    {
        return AddText(content, x, y, 1000f, size + 12f, size, color, TextAnchor.MiddleCenter);
    }

    private static void AddPips(Transform parent, float x, int filled, int total, Color color)
    {
        for (int i = 0; i < total; i++) UITheme.Lozenge(parent, x + (i - (total - 1) * 0.5f) * 27f, 0f, 18f, i < filled, color);
    }
}
