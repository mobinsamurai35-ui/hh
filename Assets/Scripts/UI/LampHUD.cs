using UnityEngine;
using UnityEngine.UI;

/// <summary>Self-building HUD: one forged piece for energy and vitals, boss and target bars. Add it to an empty GameObject.</summary>
[DefaultExecutionOrder(200)]
public sealed class LampHUD : MonoBehaviour
{
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private GuestManager formManager;

    private Texture2D vignetteTexture;

    private UIForge forge;
    private UIForge bossForge;
    private UILiquidBar targetBar;
    private Text energyLabel;
    private int shownEnergy = -1;

    private Text formLabel;
    private Text bossLabel;
    private Text dialName;
    private Text dialInfo;
    private GameObject bossRoot;
    private GameObject dialRoot;
    private RectTransform lockMarker;
    private RawImage vignette;
    private Image flash;

    private Transform trackedTarget;
    private IHealthBarSource trackedSource;
    private Collider trackedCollider;
    private Camera viewCamera;
    private Color flashColor;
    private string shownFormName;
    private string shownStyle;
    private float flashStart;
    private float flashDuration;
    private float bossMax = 1f;
    private float bossHealth;
    private bool bossActive;
    private bool built;

    private void Awake()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
        }

        if (formManager == null)
        {
            formManager = FindAnyObjectByType<GuestManager>();
        }

        EnsureBuilt();
    }

    private void OnEnable()
    {
        if (formManager != null)
        {
            formManager.TransformFlashRequested += ShowTransformFlash;
            formManager.PreviewChanged += OnPreviewChanged;
            formManager.DialClosed += OnDialClosed;
        }
    }

    private void OnDisable()
    {
        if (formManager != null)
        {
            formManager.TransformFlashRequested -= ShowTransformFlash;
            formManager.PreviewChanged -= OnPreviewChanged;
            formManager.DialClosed -= OnDialClosed;
        }
    }

    private void OnDestroy()
    {
        Destroy(vignetteTexture);
    }

    // ---------------------------------------------------------------- Public API

    public void ShowBoss(string name, float maxHealth)
    {
        EnsureBuilt();
        bossMax = Mathf.Max(1f, maxHealth);
        bossHealth = bossMax;
        bossLabel.text = name;
        bossActive = true;
        bossForge.Snap(1f);
        bossForge.Paint(UIFormStyles.Boss);
    }

    public void SetBossHealth(float health)
    {
        bossHealth = Mathf.Clamp(health, 0f, bossMax);
    }

    public void HideBoss()
    {
        EnsureBuilt();
        bossActive = false;
        bossRoot.SetActive(false);
    }

    public void ShowTransformFlash(Color color, float duration)
    {
        EnsureBuilt();
        flashColor = color;
        flashStart = Time.unscaledTime;
        flashDuration = Mathf.Max(0.01f, duration);
    }

    // ---------------------------------------------------------------- Updates

    private void LateUpdate()
    {
        bool vitals = player != null && UISettings.IsVisible(UIElement.Vitals);
        forge.gameObject.SetActive(vitals);
        energyLabel.enabled = vitals && formManager != null && formManager.IsLowEnergy && UISettings.IsVisible(UIElement.EnergyRing);   // The bar says it; a number only when it runs out.
        formLabel.enabled = UISettings.IsVisible(UIElement.FormName);

        if (player != null)
        {
            UpdateVitals();
            UpdateLockMarker();
        }

        if (formManager != null)
        {
            UpdateEnergy();
        }

        bossRoot.SetActive(bossActive && UISettings.IsVisible(UIElement.BossBar));
        if (bossRoot.activeSelf)
        {
            bossForge.SetHealth(bossHealth / bossMax);
        }

        float t = flashDuration > 0f ? (Time.unscaledTime - flashStart) / flashDuration : 1f;
        flash.enabled = t < 1f && UISettings.IsVisible(UIElement.TransformFlash);
        if (flash.enabled)
        {
            flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, 0.5f * (1f - t));
        }
    }

    private void UpdateVitals()
    {
        float health = player.HealthNormalized;
        forge.SetHealth(health);
        forge.SetStamina(player.StaminaNormalized);

        if (shownFormName != player.FormName)
        {
            shownFormName = player.FormName;
            formLabel.text = UITheme.Calm(shownFormName);
        }

        vignette.enabled = health < 0.3f && UISettings.IsVisible(UIElement.DamageVignette);
        if (vignette.enabled)
        {
            float alpha = Mathf.Lerp(0.55f, 0.25f, health / 0.3f) + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f;
            vignette.color = new Color(UITheme.Danger.r * 0.7f, 0f, 0.05f, alpha);
        }
    }

    private void UpdateEnergy()
    {
        FormDefinition form = formManager.CurrentForm;
        bool low = formManager.IsLowEnergy;
        string key = form.id + (formManager.IsAwakened ? "+" : string.Empty) + (low ? "!" : string.Empty);
        if (key != shownStyle)
        {
            shownStyle = key;
            FxStyle style = UIFormStyles.For(form.id, formManager.IsAwakened);
            formLabel.color = Color.Lerp(style.Bright, Color.white, 0.55f);
            forge.Paint(style, formManager.IsAwakened);
            energyLabel.color = low ? UITheme.Danger : UITheme.White;
        }

        forge.SetEnergy(formManager.EnergyNormalized);
        int percent = Mathf.RoundToInt(formManager.EnergyNormalized * 100f);
        if (percent != shownEnergy)
        {
            shownEnergy = percent;
            energyLabel.text = percent.ToString();
        }
    }

    private void UpdateLockMarker()
    {
        Transform target = player.LockedTarget;
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }

        bool changed = target != trackedTarget;
        if (changed)
        {
            trackedTarget = target;
            trackedSource = target != null ? target.GetComponent<IHealthBarSource>() : null;
            trackedCollider = target != null ? target.GetComponentInChildren<Collider>() : null;
        }

        if (target == null || viewCamera == null)
        {
            lockMarker.gameObject.SetActive(false);
            targetBar.Root.gameObject.SetActive(false);
            return;
        }

        Vector3 center = trackedCollider != null ? trackedCollider.bounds.center : target.position + Vector3.up;
        Place(lockMarker, center, 0f, UISettings.IsVisible(UIElement.LockMarker));
        lockMarker.localScale *= 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f);

        if (trackedSource == null)
        {
            targetBar.Root.gameObject.SetActive(false);
            return;
        }

        if (changed)
        {
            targetBar.Snap(trackedSource.HealthNormalized);
        }

        Place(targetBar.Root, trackedSource.HealthBarAnchor, 10f, UISettings.IsVisible(UIElement.TargetHealth));
        targetBar.Set(trackedSource.HealthNormalized);
    }

    private void Place(RectTransform rect, Vector3 world, float lift, bool visible)
    {
        Vector3 screen = viewCamera.WorldToScreenPoint(world);
        rect.gameObject.SetActive(visible && screen.z > 0f);
        float scale = Mathf.Clamp(10f / Mathf.Max(0.1f, screen.z), 0.6f, 1.3f);
        rect.position = new Vector3(screen.x, screen.y + lift, 0f);
        rect.localScale = Vector3.one * scale;
    }

    /// <summary>Set by GuestWheelUI, which draws its own carousel.</summary>
    public bool SuppressDialPreview { get; set; }

    private void OnPreviewChanged(FormDefinition form, int index, int total)
    {
        if (SuppressDialPreview)
        {
            return;
        }

        dialRoot.SetActive(true);
        dialName.text = "<  " + form.DisplayName + "  >";
        dialName.color = form.color;
        dialInfo.text = (index + 1) + " / " + total + "    LMB confirm    RMB cancel";
    }

    private void OnDialClosed()
    {
        dialRoot.SetActive(false);
    }

    // ---------------------------------------------------------------- Construction

    private void EnsureBuilt()
    {
        if (built)
        {
            return;
        }

        built = true;
        vignetteTexture = CreateVignetteTexture(128);
        Transform root = UITheme.MakeCanvas(transform, "HUDCanvas", 100, false);

        vignette = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        vignette.transform.SetParent(root, false);
        vignette.texture = vignetteTexture;
        vignette.raycastTarget = false;
        vignette.enabled = false;
        UITheme.Stretch(vignette);

        forge = UIForge.Vitals(root, Vector2.zero, new Vector2(122f, 124f));
        forge.Paint(UIFormStyles.For(null));

        formLabel = UITheme.Shade(UITheme.Label(root, string.Empty, 32, UITheme.White, TextAnchor.LowerLeft));
        UITheme.Pin(formLabel, Vector2.zero, new Vector2(232f, 176f), new Vector2(360f, 32f));
        energyLabel = UITheme.Shade(UITheme.Label(root, string.Empty, 22, UITheme.White, TextAnchor.LowerRight));
        UITheme.Pin(energyLabel, Vector2.zero, new Vector2(486f, 176f), new Vector2(70f, 28f));

        BuildBossBar(root);

        dialRoot = UITheme.Group(root, "Dial").gameObject;
        Vector2 bottom = new Vector2(0.5f, 0f);
        dialName = UITheme.Shade(UITheme.Label(dialRoot.transform, string.Empty, 36, UITheme.White));
        UITheme.Pin(dialName, bottom, new Vector2(0f, 190f), new Vector2(900f, 50f));
        dialInfo = UITheme.Shade(UITheme.Label(dialRoot.transform, string.Empty, 18, UITheme.Muted));
        UITheme.Pin(dialInfo, bottom, new Vector2(0f, 160f), new Vector2(900f, 28f));
        dialRoot.SetActive(false);

        targetBar = CreateBar(root, "TargetHealth", Vector2.zero, Vector2.zero, new Vector2(110f, 11f),
            UIFormStyles.Health, 1, 0);
        targetBar.Root.pivot = new Vector2(0.5f, 0.5f);
        targetBar.Root.gameObject.SetActive(false);

        Image marker = UITheme.Box(root, UITheme.DiamondFrame, UITheme.Gold);
        lockMarker = UITheme.Pin(marker, Vector2.zero, Vector2.zero, new Vector2(46f, 46f));
        lockMarker.pivot = new Vector2(0.5f, 0.5f);
        UITheme.At(UITheme.Box(lockMarker, UITheme.Diamond, UITheme.Gold), 0f, 0f, 7f, 7f);
        lockMarker.gameObject.SetActive(false);

        flash = UITheme.Box(root, null, Color.clear);
        UITheme.Stretch(flash);
        flash.enabled = false;
    }

    private void BuildBossBar(Transform root)
    {
        bossRoot = UITheme.Group(root, "Boss").gameObject;
        Vector2 top = new Vector2(0.5f, 1f);
        bossLabel = UITheme.Shade(UITheme.Label(bossRoot.transform, string.Empty, 28, UITheme.White,
            TextAnchor.MiddleCenter));
        UITheme.Pin(bossLabel, top, new Vector2(0f, -28f), new Vector2(900f, 32f));
        bossForge = UIForge.Boss(bossRoot.transform, top, new Vector2(0f, -100f), 760f);
        bossForge.Paint(UIFormStyles.Boss);
        bossLabel.transform.SetAsLastSibling();
        bossRoot.SetActive(false);
    }

    private static UILiquidBar CreateBar(Transform parent, string barName, Vector2 anchor, Vector2 position,
        Vector2 size, FxStyle style, int segments, int particles)
    {
        UILiquidBar bar = UILiquidBar.Create(parent, barName, size.x, size.y, segments, particles);
        UITheme.Pin(bar, anchor, position, size);
        bar.Paint(style);
        return bar;
    }

    private static Texture2D CreateVignetteTexture(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 uv = new Vector2(x / (size - 1f), y / (size - 1f)) * 2f - Vector2.one;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1.35f, uv.magnitude));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        return texture;
    }
}
