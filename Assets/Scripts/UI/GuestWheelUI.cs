using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Dial carousel and playlist menu (B). Add it to an empty GameObject.</summary>
[DefaultExecutionOrder(300)]
public sealed class GuestWheelUI : MonoBehaviour
{
    private sealed class Card
    {
        public RectTransform Root;
        public Image Outline;
        public RawImage Face;
        public Text Name;
        public Text Drain;
        public UIForge Forge;
        public readonly List<Image> Chips = new List<Image>();
        public readonly List<Text> ChipLabels = new List<Text>();
    }

    [SerializeField] private GuestManager formManager;
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private TargetLockCamera cameraRig;
    [SerializeField] private bool pauseWhilePlaylistOpen = true;

    private static readonly Color Panel = UITheme.InkSolid;
    private static readonly Color Bright = UITheme.Gold;
    private static readonly Color Edge = UITheme.Metal;
    private static readonly Color Soft = UITheme.White;
    private static readonly Color Muted = UITheme.Muted;
    private static readonly Color Warning = UITheme.Danger;

    private Font font;
    private Sprite rounded;
    private Sprite outline;
    private Sprite circle;
    private GameObject dialHint;
    private GameObject playlistButton;
    private CanvasGroup carousel;
    private GameObject playlist;
    private RectTransform grid;
    private Text counter;
    private Text words;
    private Card previous;
    private Card center;
    private Card next;

    private readonly List<Image> slots = new List<Image>();
    private CursorLockMode savedLock;
    private bool savedCursorVisible;
    private bool cursorReleased;
    private bool closeRequested;
    private float savedTimeScale = 1f;
    private float fade;
    private float pop = 1f;
    private float slide;
    private float warningUntil;
    private int previewIndex;

    private bool PlaylistOpen => playlist.activeSelf;

    private void Awake()
    {
        if (formManager == null)
        {
            formManager = FindAnyObjectByType<GuestManager>();
        }

        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
        }

        if (cameraRig == null)
        {
            cameraRig = FindAnyObjectByType<TargetLockCamera>();
        }

        Build();
    }

    private void Start()
    {
        if (cameraRig == null)
        {
            cameraRig = FindAnyObjectByType<TargetLockCamera>();
        }

        LampHUD hud = FindAnyObjectByType<LampHUD>();
        if (hud != null)
        {
            hud.SuppressDialPreview = true;
        }
    }

    private void OnEnable()
    {
        if (formManager != null)
        {
            formManager.PreviewChanged += OnPreviewChanged;
            formManager.DialClosed += OnDialClosed;
        }
    }

    private void OnDisable()
    {
        if (formManager != null)
        {
            formManager.PreviewChanged -= OnPreviewChanged;
            formManager.DialClosed -= OnDialClosed;
        }

        if (playlist != null && PlaylistOpen)
        {
            CloseRoster();
        }

        OnDialClosed();
    }

    private void Update()
    {
        if (formManager == null || player == null)
        {
            return;
        }

        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (PlaylistOpen)
            {
                closeRequested |= keys.bKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame;
            }
            else if (keys.bKey.wasPressedThisFrame)
            {
                OpenRoster();
            }
        }

        Animate();

        if (PlaylistOpen)
        {
            RefreshCounterColor();
        }
    }

    private void LateUpdate()
    {
        // Closing after the camera's LateUpdate stops Esc from also toggling the cursor.
        if (closeRequested)
        {
            closeRequested = false;
            CloseRoster();
        }
    }

    // ---------------------------------------------------------------- Carousel

    private void OnPreviewChanged(FormDefinition form, int index, int total)
    {
        if (!cursorReleased)
        {
            savedLock = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cursorReleased = true;
            slide = 0f;
        }
        else
        {
            slide = index == (previewIndex + 1) % total ? 50f : -50f;
        }

        previewIndex = index;
        pop = 0f;

        Fill(center, form);
        FillRail(index, total);
        previous.Root.gameObject.SetActive(total > 1);
        next.Root.gameObject.SetActive(total > 1);
        Fill(previous, formManager.GetDialForm(index - 1));
        Fill(next, formManager.GetDialForm(index + 1));
    }

    private static string Hint() => "Click   call it to your side        F   become it" + (Magic.CanBecome ? string.Empty : "  (Magic " + Magic.Become + ")") + "        Scroll   another        Esc   not now";

    private void OnDialClosed()
    {
        if (!cursorReleased)
        {
            return;
        }

        cursorReleased = false;
        Cursor.lockState = savedLock;
        Cursor.visible = savedCursorVisible;
    }

    private void Animate()
    {
        float delta = Time.unscaledDeltaTime;
        bool open = formManager.IsDialOpen;
        fade = Mathf.MoveTowards(fade, open ? 1f : 0f, delta / 0.14f);
        pop = Mathf.MoveTowards(pop, 1f, delta / 0.18f);
        float eased = 1f - Mathf.Pow(1f - pop, 3f);

        if (open) dialHint.GetComponent<Text>().text = Hint();
        dialHint.SetActive(UISettings.IsVisible(UIElement.ControlHints));
        playlistButton.SetActive(UISettings.IsVisible(UIElement.QuickDock));
        carousel.alpha = fade;
        carousel.interactable = open;
        carousel.blocksRaycasts = open;
        carousel.transform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, fade);

        center.Root.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, eased);
        center.Root.anchoredPosition = new Vector2(slide * (1f - eased), 10f);
        previous.Root.localScale = Vector3.one * Mathf.Lerp(0.93f, 1f, eased);
        next.Root.localScale = previous.Root.localScale;
    }

    private void Fill(Card card, FormDefinition form)
    {
        if (form == null)
        {
            return;
        }

        FormSettings settings = form.settings;
        bool human = form.id == "human";

        card.Face.texture = Portrait(form.id);
        card.Name.text = form.DisplayName;
        card.Outline.color = form == formManager.CurrentForm ? Edge : Bright;

        if (card.Drain == null)
        {
            return;
        }

        card.Forge.Paint(UIFormStyles.For(form.id));

        float drain = formManager.GetDrainPerSecond(false);
        card.Drain.text = human
            ? "Rests and gathers light"
            : "Costs " + drain.ToString("0.#") + " light a second";
        card.Drain.color = !human && formManager.IsLowEnergy ? Warning : Muted;

        List<string> tags = new List<string>();
        if (human) tags.Add("KIAN");
        if (settings.CanFly) tags.Add("FLY");
        if (settings.PhaseOnRoll) tags.Add("PHASE");
        if (settings.RollDamage > 0f) tags.Add("ROLL");
        if (settings.Scale >= 1.7f) tags.Add("GIANT");
        if (form.hasAwakened) tags.Add("CAN AWAKEN");

        const float width = 84f;
        for (int i = 0; i < card.Chips.Count; i++)
        {
            bool used = i < tags.Count;
            card.Chips[i].gameObject.SetActive(used);
            if (used)
            {
                card.ChipLabels[i].text = tags[i];
                card.ChipLabels[i].color = tags[i] == "CAN AWAKEN" ? Edge : Bright;
                card.Chips[i].rectTransform.anchoredPosition =
                    new Vector2((i - (tags.Count - 1) * 0.5f) * (width + 6f), -150f);
            }
        }
    }

    /// <summary>One lit stud per dial slot, so the whole playlist is visible while cycling.</summary>
    private void FillRail(int index, int total)
    {
        const float gap = 34f;
        for (int i = 0; i < slots.Count; i++)
        {
            FormDefinition form = i < total ? formManager.GetDialForm(i) : null;
            slots[i].gameObject.SetActive(form != null);
            if (form == null) continue;

            Color color = UIFormStyles.For(form.id).Bright;
            bool chosen = i == index;
            slots[i].color = chosen ? color : color * new Color(0.6f, 0.6f, 0.7f, 0.75f);
            slots[i].rectTransform.sizeDelta = Vector2.one * (chosen ? 26f : 15f);
            slots[i].rectTransform.anchoredPosition = new Vector2((i - (total - 1) * 0.5f) * gap, 262f);
        }
    }

    private static readonly Dictionary<string, Texture2D> Portraits = new Dictionary<string, Texture2D>();

    private static Texture2D Portrait(string id)
    {
        if (!Portraits.TryGetValue(id, out Texture2D picture) || picture == null) Portraits[id] = picture = Resources.Load<Texture2D>("Beings/" + id);
        return picture;
    }

    /// <summary>The being itself in a tall plate, its name standing in the dark at the foot.</summary>
    private RawImage CreatePortrait(Transform parent, Vector2 position, Vector2 size)
    {
        RawImage face = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        face.transform.SetParent(parent, false);
        face.raycastTarget = false;
        UITheme.At(face, position.x, position.y, size.x, size.y);
        float wide = size.x / size.y / 0.6f;                          // The pictures are three to five.
        face.uvRect = wide > 1f ? new Rect(0f, 1f - 1f / wide, 1f, 1f / wide) : new Rect(0.5f - wide * 0.5f, 0f, wide, 1f);
        Image foot = UITheme.Box(face.transform, null, Color.white);
        foot.gameObject.AddComponent<UIGradient>().Set(new Color(0.04f, 0.03f, 0.025f, 1f), new Color(0.04f, 0.03f, 0.025f, 0f), true);
        UITheme.Pin(foot, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size.x, size.y * 0.42f));
        return face;
    }


    // ---------------------------------------------------------------- Playlist

    public void OpenRoster()
    {
        if (player == null || formManager == null || PlaylistOpen || player.IsDead)
        {
            return;
        }

        if (formManager.IsDialOpen)
        {
            formManager.CancelDial();
        }
        else if (player.InputBlocked || Time.timeScale <= 0f)
        {
            return;   // Another menu owns the input.
        }

        player.InputBlocked = true;
        if (cameraRig != null)
        {
            cameraRig.SetInputEnabled(false);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseWhilePlaylistOpen)
        {
            Hitstop.Cancel();
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        playlist.SetActive(true);
        UISettings.WindowOpen = true;
        RefreshGrid();
    }

    private void CloseRoster()
    {
        UISettings.WindowOpen = false;
        playlist.SetActive(false);

        if (pauseWhilePlaylistOpen)
        {
            Time.timeScale = savedTimeScale;
        }

        if (player != null)
        {
            player.InputBlocked = false;
        }

        if (cameraRig != null)
        {
            cameraRig.SetInputEnabled(true);
        }
    }

    private void RefreshGrid()
    {
        foreach (Transform child in grid)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        int equipped = 0;
        foreach (FormDefinition form in formManager.GetAllForms())
        {
            if (form.isInActiveDial)
            {
                equipped++;
            }

            bool active = form.isUnlocked && form.isInActiveDial;
            Color light = UIFormStyles.For(form.id).Bright;
            Image tile = CreatePanel(grid, Vector2.zero, new Vector2(156f, 300f), UITheme.InkSolid, active ? light : UITheme.Metal, out Image border);
            RawImage face = CreatePortrait(tile.transform, Vector2.zero, new Vector2(154f, 298f));
            face.texture = Portrait(form.id);
            face.color = form.isUnlocked ? Color.white : new Color(0.62f, 0.62f, 0.68f);
            if (active)
            {
                Image rise = UIArt.Light(tile.transform, null, Color.white);
                rise.gameObject.AddComponent<UIGradient>().Set(light * new Color(1f, 1f, 1f, 0.55f), light * new Color(1f, 1f, 1f, 0f), true);
                UITheme.Pin(rise, new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(150f, 90f));
            }

            border.transform.SetAsLastSibling();
            CreateText(tile.transform, new Vector2(0f, -108f), new Vector2(150f, 28f), 22, form.isUnlocked ? Soft : Muted).text = form.DisplayName;
            CreateText(tile.transform, new Vector2(0f, -132f), new Vector2(150f, 22f), 15, active ? Bright : Muted).text =
                !form.isUnlocked ? "Not bound yet" : active ? "In the dial" : "Waiting";

            string id = form.id;
            bool equip = !form.isInActiveDial;
            Button button = AddButton(tile, border, () => Toggle(id, equip));
            BeingInfo about = System.Array.Find(MassProgression.Beings, b => b.Id == id);
            if (about != null) tile.gameObject.AddComponent<UIPeek>().Entered = () => words.text = form.DisplayName + ".  " + about.Nature;
            button.interactable = form.isUnlocked;
        }

        counter.text = equipped + " / " + formManager.MaxActiveSlots + " in the dial";
        RefreshCounterColor();
    }

    private void Toggle(string id, bool equip)
    {
        if (!formManager.SetFormInActiveDial(id, equip))
        {
            warningUntil = Time.unscaledTime + 0.8f;
        }

        RefreshGrid();
    }

    private void RefreshCounterColor()
    {
        counter.color = Time.unscaledTime < warningUntil ? Warning : Bright;
    }

    // ---------------------------------------------------------------- Construction

    private void Build()
    {
        font = UITheme.Typeface;
        rounded = UITheme.Panel;
        outline = UITheme.Frame;
        circle = UITheme.Diamond;

        Transform canvas = UITheme.MakeCanvas(transform, "DialCanvas", 200, true);
        BuildCarousel(canvas);
        BuildPlaylist(canvas);
    }

    private void BuildCarousel(Transform parent)
    {
        Image strip = CreatePanel(parent, Vector2.zero, new Vector2(960f, 520f),
            Color.clear, Color.clear, out _);
        RectTransform rect = strip.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 400f);
        carousel = strip.gameObject.AddComponent<CanvasGroup>();
        carousel.alpha = 0f;
        carousel.blocksRaycasts = false;

        previous = CreateCard(strip.transform, -290f, false);
        next = CreateCard(strip.transform, 290f, false);
        center = CreateCard(strip.transform, 0f, true);

        // The human slot can sit beside a full dial, hence one extra.
        for (int i = 0; i < (formManager != null ? formManager.MaxActiveSlots : 10) + 1; i++)
        {
            slots.Add(CreateImage(strip.transform, UITheme.Diamond, Color.white, Vector2.zero, Vector2.one * 15f));
        }

        Text hint = CreateText(strip.transform, new Vector2(0f, -262f), new Vector2(940f, 24f), 18, Muted);
        dialHint = hint.gameObject;
        hint.text =
            Hint();

        Image button = CreatePanel(strip.transform, new Vector2(450f, 262f), new Vector2(150f, 40f),
            Panel, Edge, out Image border);
        CreateText(button.transform, Vector2.zero, new Vector2(140f, 30f), 16, Edge).text = "Beings";
        AddButton(button, border, OpenRoster);
        playlistButton = button.gameObject;
    }

    private Card CreateCard(Transform parent, float x, bool large)
    {
        Vector2 size = large ? new Vector2(300f, 440f) : new Vector2(190f, 300f);
        Image fill = CreatePanel(parent, new Vector2(x, large ? 10f : -10f), size, Panel, Bright,
            out Image border);

        Card card = new Card { Root = fill.rectTransform, Outline = border };
        card.Face = CreatePortrait(fill.transform, Vector2.zero, size - Vector2.one * 4f);
        card.Name = CreateText(fill.transform, new Vector2(0f, large ? -112f : -118f),
            new Vector2(size.x - 16f, 40f), large ? 36 : 23, Soft);

        if (large)
        {
            for (int i = 0; i < 4; i++)
            {
                Image chip = CreateImage(fill.transform, rounded, new Color(0.21f, 0.115f, 0.085f, 0.95f),
                    Vector2.zero, new Vector2(84f, 24f));
                card.Chips.Add(chip);
                card.ChipLabels.Add(CreateText(chip.transform, Vector2.zero, new Vector2(82f, 22f), 13, Bright));
            }

            card.Forge = UIForge.Window(fill.transform, size);
            card.Drain = CreateText(fill.transform, new Vector2(0f, -186f), new Vector2(290f, 24f), 17, Muted);
            AddButton(fill, border, () => formManager.ConfirmCall());
        }
        else
        {
            fill.gameObject.AddComponent<CanvasGroup>().alpha = 0.65f;
            int step = x < 0f ? -1 : 1;
            AddButton(fill, border, () => formManager.SelectPreview(previewIndex + step));
        }

        return card;
    }

    private void BuildPlaylist(Transform parent)
    {
        Image shade = CreateImage(parent, null, new Color(0.012f, 0.007f, 0.009f, 0.84f), Vector2.zero, Vector2.zero);
        shade.raycastTarget = true;
        RectTransform shadeRect = shade.rectTransform;
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.sizeDelta = Vector2.zero;
        playlist = shade.gameObject;

        Image window = CreatePanel(shade.transform, Vector2.zero, new Vector2(1420f, 600f), Panel, Color.clear, out _);
        Text heading = CreateText(window.transform, new Vector2(0f, 242f), new Vector2(700f, 50f), 42, Bright);
        heading.text = "Beings";
        counter = CreateText(window.transform, new Vector2(0f, 200f), new Vector2(600f, 30f), 20, Muted);

        Image close = CreatePanel(window.transform, new Vector2(590f, 240f), new Vector2(140f, 44f),
            Panel, Edge, out Image border);
        CreateText(close.transform, Vector2.zero, new Vector2(130f, 32f), 18, Soft).text = "Close  (B)";
        AddButton(close, border, () => closeRequested = true);

        Image viewport = CreateImage(window.transform, null, Color.clear, new Vector2(0f, -22f),
            new Vector2(1330f, 340f));
        viewport.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        GameObject content = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup),
            typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        grid = (RectTransform)content.transform;
        grid.anchorMin = new Vector2(0f, 1f);
        grid.anchorMax = Vector2.one;
        grid.pivot = new Vector2(0.5f, 1f);
        grid.sizeDelta = Vector2.zero;

        GridLayoutGroup layout = content.GetComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(156f, 300f);
        layout.spacing = new Vector2(10f, 14f);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 8;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        words = CreateText(window.transform, new Vector2(0f, -236f), new Vector2(1300f, 30f), 22, Muted);
        words.text = "Every being is a shade of black with one light in it.";

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = grid;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        UIForge frame = UIForge.Window(window.transform, new Vector2(1420f, 600f));
        frame.Paint(UIFormStyles.For(null));
        frame.transform.SetAsFirstSibling();
        playlist.SetActive(false);
    }

    private Button AddButton(Image fill, Image border, System.Action onClick)
    {
        fill.raycastTarget = true;
        Button button = fill.gameObject.AddComponent<Button>();
        button.targetGraphic = border;

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0.7f);
        colors.selectedColor = colors.normalColor;
        colors.highlightedColor = Color.white;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        button.onClick.AddListener(() =>
        {
            // A selected button would otherwise be re-triggered by Enter.
            EventSystem.current.SetSelectedGameObject(null);
            onClick();
        });
        return button;
    }

    private Image CreatePanel(Transform parent, Vector2 position, Vector2 size, Color fill, Color edge,
        out Image border)
    {
        Image panel = CreateImage(parent, rounded, fill, position, size);
        border = CreateImage(panel.transform, outline, edge, Vector2.zero, size);
        border.rectTransform.anchorMin = Vector2.zero;
        border.rectTransform.anchorMax = Vector2.one;
        border.rectTransform.sizeDelta = Vector2.zero;
        return panel;
    }

    private Image CreateImage(Transform parent, Sprite sprite, Color color, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject("Image", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        return image;
    }

    private Text CreateText(Transform parent, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.color = color;
        text.raycastTarget = false;
        text.rectTransform.anchoredPosition = position;
        text.rectTransform.sizeDelta = size;
        return text;
    }
}
