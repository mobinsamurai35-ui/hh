using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[Serializable]
public sealed class FormDefinition
{
    public string id;
    public bool isUnlocked = true;
    public bool isInActiveDial = true;
    public Color color = new Color(0.3f, 1f, 0.35f);
    public FormSettings settings = new FormSettings();
    public bool hasUltimate;
    public FormSettings ultimateSettings = new FormSettings();

    public string DisplayName => settings.DisplayName;
}

/// <summary>
/// Three-step dial: open (Tab), cycle (wheel, arrows, A/D), confirm (LMB, Enter, F).
/// Esc or RMB cancels. T reverts to human. U or R toggles Ultimate.
/// Runs after the player so dial clicks never leak into attacks.
/// </summary>
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class UltimatrixFormManager : MonoBehaviour
{
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private List<FormDefinition> forms = CreateDefaultRoster();
    [SerializeField, Min(1)] private int maxActiveSlots = 10;

    [Header("Dial")]
    [SerializeField] private Key dialToggleKey = Key.Tab;
    [SerializeField] private bool useSlowMotion = true;
    [SerializeField, Range(0.05f, 1f)] private float dialTimeScale = 0.25f;

    [Header("Energy")]
    [SerializeField] private float maxEnergy = 100f;
    [SerializeField] private float drainPerSecond = 2.5f;
    [SerializeField] private float ultimateDrainPerSecond = 6f;
    [SerializeField] private float rechargePerSecond = 7f;
    [SerializeField] private float transformCost = 5f;
    [SerializeField] private float ultimateCost = 10f;
    [SerializeField] private float minimumToTransform = 10f;
    [SerializeField, Range(0f, 1f)] private float lowEnergyThreshold = 0.22f;

    public event Action<FormDefinition, int, int> PreviewChanged;   // (form, index, total)
    public event Action DialTicked;
    public event Action DialClosed;

    // Audio hooks.
    public event Action DialOpened;                                 // Activation pop-up.
    public event Action<bool> DialIdleLoopChanged;                  // True = loop the idle hum.
    public event Action<string, bool> FormTransformedAudio;         // (id, isUltimate)
    public event Action<bool> LowEnergyWarningChanged;              // True = loop the timeout beep.
    public event Action RevertedAudio;                              // De-transform.

    private bool lowEnergyWarning;
    public event Action<FormDefinition> FormChanged;                // Human slot when reverted.
    public event Action<Color, float> TransformFlashRequested;

    public bool IsDialOpen { get; private set; }
    public bool CapturesInput => IsDialOpen || dialClosedFrame == Time.frameCount;
    public bool IsTransformed => current != null;
    public bool IsUltimate { get; private set; }
    public FormDefinition CurrentForm => current ?? humanSlot;
    public float Energy => energy;
    public float EnergyNormalized => maxEnergy > 0f ? energy / maxEnergy : 0f;
    public bool IsLowEnergy => EnergyNormalized <= lowEnergyThreshold;

    public bool TryConsumeEnergy(float amount)
    {
        if (amount > energy)
        {
            return false;
        }

        energy -= Mathf.Max(0f, amount);
        return true;
    }

    private float baseMaxEnergy;
    private float rechargeScale = 1f;
    private float drainScale = 1f;
    private float ultimateDrainScale = 1f;

    /// <summary>Progression bonuses. Safe to call repeatedly with the same values.</summary>
    public void SetExternalStats(float bonusMaxEnergy, float recharge, float drain, float ultimateDrain)
    {
        rechargeScale = recharge;
        drainScale = drain;
        ultimateDrainScale = ultimateDrain;
        if (baseMaxEnergy <= 0f)
        {
            return;
        }

        float newMax = baseMaxEnergy + bonusMaxEnergy;
        energy = Mathf.Clamp(energy + Mathf.Max(0f, newMax - maxEnergy), 0f, newMax);
        maxEnergy = newMax;
    }

    public void AddEnergy(float amount)
    {
        energy = Mathf.Clamp(energy + amount, 0f, maxEnergy);
    }

    public int MaxActiveSlots => maxActiveSlots;

    public float GetDrainPerSecond(bool ultimate)
    {
        return ultimate ? ultimateDrainPerSecond : drainPerSecond;
    }

    /// <summary>Dial slot by index, wrapping around. Null if the dial was never opened.</summary>
    public FormDefinition GetDialForm(int index)
    {
        int count = dialForms.Count;
        return count == 0 ? null : dialForms[((index % count) + count) % count];
    }

    private static bool PointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private readonly List<FormDefinition> dialForms = new List<FormDefinition>();
    private readonly FormDefinition humanSlot = new FormDefinition
    {
        id = "human",
        color = Color.white,
        settings = new FormSettings { DisplayName = "Ben" }
    };

    private FormDefinition current;
    private FormDefinition lastChosen;
    private float energy;
    private float savedTimeScale;
    private float savedFixedDelta;
    private float slowedTimeScale;
    private bool slowed;
    private int previewIndex;
    private int dialClosedFrame = -1;

    private void Awake()
    {
        if (player == null)
        {
            player = GetComponent<ActionPlayerController>();
        }

        if (player == null)
        {
            Debug.LogError("UltimatrixFormManager needs an ActionPlayerController.", this);
            enabled = false;
            return;
        }

        baseMaxEnergy = maxEnergy;
        energy = maxEnergy;
        EnforceDialCap();
    }

    private void OnEnable()
    {
        if (player != null)
        {
            player.Died += OnPlayerDied;
        }
    }

    private void OnDisable()
    {
        CancelDial();
        SetLowEnergyWarning(false);
        if (player != null)
        {
            player.Died -= OnPlayerDied;
        }
    }

    private void OnValidate()
    {
        EnforceDialCap();
    }

    private void Update()
    {
        TickEnergy();
        SetLowEnergyWarning(IsTransformed && IsLowEnergy);

        Keyboard keys = Keyboard.current;
        if (keys == null || player.IsDead)
        {
            return;
        }

        if (IsDialOpen)
        {
            ReadDialInput(keys, Mouse.current);
        }
        else if (!player.InputBlocked && Time.timeScale > 0f)
        {
            ReadIdleInput(keys);
        }
    }

    private bool TogglePressed(Keyboard keys)
    {
        return dialToggleKey != Key.None && keys[dialToggleKey].wasPressedThisFrame;
    }

    private void ReadIdleInput(Keyboard keys)
    {
        if (TogglePressed(keys))
        {
            OpenDial();
        }
        else if (keys.tKey.wasPressedThisFrame)
        {
            RevertToHuman();
        }
        else if (keys.uKey.wasPressedThisFrame || keys.rKey.wasPressedThisFrame)
        {
            ToggleUltimate();
        }
    }

    private void ReadDialInput(Keyboard keys, Mouse mouse)
    {
        float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;

        if (TogglePressed(keys) || keys.escapeKey.wasPressedThisFrame ||
            (mouse != null && mouse.rightButton.wasPressedThisFrame))
        {
            CancelDial();
        }
        else if (keys.tKey.wasPressedThisFrame)
        {
            CancelDial();
            RevertToHuman();
        }
        else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame ||
                 keys.fKey.wasPressedThisFrame ||
                 (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverUI()))
        {
            ConfirmTransform();
        }
        else if (scroll < -0.01f || keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame)
        {
            CycleNext();
        }
        else if (scroll > 0.01f || keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame)
        {
            CyclePrevious();
        }
    }

    // ---------------------------------------------------------------- Dial

    public void OpenDial()
    {
        if (IsDialOpen || player.IsDead || player.InputBlocked || Time.timeScale <= 0f)
        {
            return;
        }

        dialForms.Clear();
        if (IsTransformed)
        {
            dialForms.Add(humanSlot);
        }

        dialForms.AddRange(GetAvailableForms());
        if (dialForms.Count == 0)
        {
            return;
        }

        previewIndex = Mathf.Max(0, dialForms.IndexOf(current ?? lastChosen));
        IsDialOpen = true;
        player.InputBlocked = true;

        if (useSlowMotion)
        {
            Hitstop.Cancel();   // Never save a freeze-frame as the normal time scale.
            savedTimeScale = Time.timeScale;
            savedFixedDelta = Time.fixedDeltaTime;
            slowedTimeScale = savedTimeScale * dialTimeScale;
            Time.timeScale = slowedTimeScale;
            Time.fixedDeltaTime = savedFixedDelta * dialTimeScale;
            slowed = true;
        }

        DialOpened?.Invoke();
        DialIdleLoopChanged?.Invoke(true);
        RaisePreview();
    }

    public void CycleNext()
    {
        SelectPreview(previewIndex + 1);
    }

    public void CyclePrevious()
    {
        SelectPreview(previewIndex - 1);
    }

    /// <summary>Highlights a dial slot (wraps around). Does not transform.</summary>
    public void SelectPreview(int index)
    {
        if (!IsDialOpen)
        {
            return;
        }

        int count = dialForms.Count;
        previewIndex = ((index % count) + count) % count;
        RaisePreview();
        DialTicked?.Invoke();
    }

    public bool ConfirmTransform()
    {
        if (!IsDialOpen)
        {
            return false;
        }

        FormDefinition choice = dialForms[previewIndex];
        if (choice == humanSlot)
        {
            CloseDial();
            RevertToHuman();
            return true;
        }

        if (choice == current)
        {
            CloseDial();
            return false;
        }

        if (energy < minimumToTransform)
        {
            DialTicked?.Invoke();   // Not enough charge: the dial stays open.
            return false;
        }

        CloseDial();
        energy = Mathf.Max(0f, energy - transformCost);
        lastChosen = choice;
        Apply(choice, false);
        return true;
    }

    public void CancelDial()
    {
        if (IsDialOpen)
        {
            CloseDial();
        }
    }

    private void RaisePreview()
    {
        PreviewChanged?.Invoke(dialForms[previewIndex], previewIndex, dialForms.Count);
    }

    private void CloseDial()
    {
        IsDialOpen = false;
        dialClosedFrame = Time.frameCount;
        player.InputBlocked = false;

        if (slowed)
        {
            // Leave the time scale alone if something else (a pause menu) changed it.
            if (Mathf.Approximately(Time.timeScale, slowedTimeScale))
            {
                Time.timeScale = savedTimeScale;
            }

            Time.fixedDeltaTime = savedFixedDelta;
            slowed = false;
        }

        DialIdleLoopChanged?.Invoke(false);
        DialClosed?.Invoke();
    }

    // ---------------------------------------------------------------- Forms

    public void RevertToHuman()
    {
        if (!IsTransformed)
        {
            return;
        }

        current = null;
        IsUltimate = false;
        player.SetForm(null);
        TransformFlashRequested?.Invoke(new Color(1f, 0.2f, 0.15f), 0.35f);
        FormChanged?.Invoke(humanSlot);
        RevertedAudio?.Invoke();
        SetLowEnergyWarning(false);
    }

    private void SetLowEnergyWarning(bool active)
    {
        if (active == lowEnergyWarning)
        {
            return;
        }

        lowEnergyWarning = active;
        LowEnergyWarningChanged?.Invoke(active);
    }

    public bool ToggleUltimate()
    {
        if (!IsTransformed || !current.hasUltimate || player.IsDead)
        {
            return false;
        }

        if (!IsUltimate)
        {
            if (energy <= ultimateCost)
            {
                return false;
            }

            energy -= ultimateCost;
        }

        Apply(current, !IsUltimate);
        return true;
    }

    private void Apply(FormDefinition definition, bool ultimate)
    {
        current = definition;
        IsUltimate = ultimate;
        FormSettings settings = ultimate ? definition.ultimateSettings : definition.settings;
        settings.IsUltimate = ultimate;
        if (settings.Prefab == null)
        {
            CharacterModel model = CharacterModelLibrary.Find(definition.id);
            if (model != null) settings.Prefab = model.prefab;
        }

        player.SetForm(settings);
        player.MotionColor = UIFormStyles.For(definition.id, ultimate).Bright;
        player.GrantInvulnerability(0.8f);
        TransformFlashRequested?.Invoke(ultimate ? Color.cyan : definition.color, 0.45f);
        FormChanged?.Invoke(definition);
        FormTransformedAudio?.Invoke(definition.id, ultimate);
    }

    private void TickEnergy()
    {
        if (!IsTransformed)
        {
            energy = Mathf.Min(maxEnergy, energy + rechargePerSecond * rechargeScale * Time.deltaTime);
            return;
        }

        float drain = IsUltimate
            ? ultimateDrainPerSecond * ultimateDrainScale
            : drainPerSecond * drainScale;
        energy = Mathf.Max(0f, energy - drain * Time.deltaTime);
        if (energy <= 0f)
        {
            RevertToHuman();
        }
    }

    private void OnPlayerDied()
    {
        CancelDial();
        RevertToHuman();
    }

    // ---------------------------------------------------------------- Playlist

    public IReadOnlyList<FormDefinition> GetAllForms()
    {
        return forms;
    }

    public List<FormDefinition> GetAvailableForms()
    {
        return forms.FindAll(form => form.isUnlocked && form.isInActiveDial);
    }

    public bool UnlockForm(string id)
    {
        FormDefinition form = forms.Find(candidate => candidate.id == id);
        if (form == null)
        {
            return false;
        }

        form.isUnlocked = true;
        return true;
    }

    /// <returns>False if the id is unknown, the form is locked, or the dial is full.</returns>
    public bool SetFormInActiveDial(string id, bool active)
    {
        FormDefinition form = forms.Find(candidate => candidate.id == id);
        if (form == null)
        {
            return false;
        }

        if (active && !form.isInActiveDial)
        {
            int used = forms.FindAll(candidate => candidate.isInActiveDial).Count;
            if (!form.isUnlocked || used >= maxActiveSlots)
            {
                return false;
            }
        }

        form.isInActiveDial = active;
        return true;
    }

    private void EnforceDialCap()
    {
        int used = 0;
        foreach (FormDefinition form in forms)
        {
            if (form.isInActiveDial && ++used > maxActiveSlots)
            {
                form.isInActiveDial = false;
            }
        }
    }

    private static List<FormDefinition> CreateDefaultRoster()
    {
        return new List<FormDefinition>
        {
            Make("heatblast", "Heatblast", 1.1f, 1f, 1.3f),
            Make("four_arms", "Four Arms", 1.4f, 0.9f, 1.6f),
            Make("xlr8", "XLR8", 1f, 1.8f, 0.9f),
            Make("diamondhead", "Diamondhead", 1.15f, 0.95f, 1.35f),
            Make("humungousaur", "Humungousaur", 1.8f, 0.85f, 1.8f, ultimate: true),
            Make("swampfire", "Swampfire", 1.2f, 1f, 1.3f, ultimate: true),
            Make("big_chill", "Big Chill", 1.2f, 1.1f, 1.1f, true, true, ultimate: true),
            Make("jetray", "Jetray", 1f, 1.4f, 1f, true, ultimate: true),
            Make("chromastone", "Chromastone", 1.2f, 1f, 1.2f, ultimate: true, inDial: false),
            Make("brainstorm", "Brainstorm", 0.8f, 0.95f, 1f, ultimate: true, inDial: false),
            Make("rath", "Rath", 1.35f, 1.15f, 1.5f, ultimate: true, inDial: false),
            Make("cannonbolt", "Cannonbolt", 1.3f, 1.1f, 1.2f, rollDamage: 25f, ultimate: true),
            Make("way_big", "Way Big", 3.1f, 0.8f, 3f),
            Make("echo_echo", "Echo Echo", 0.6f, 1.1f, 0.9f, ultimate: true, inDial: false),
            Make("spidermonkey", "Spidermonkey", 0.9f, 1.35f, 1f, ultimate: true, inDial: false),
            Make("grey_matter", "Grey Matter", 0.35f, 1.1f, 0.4f, inDial: false),

            // Original forms, designed for this game. Design sheets are in Tools/assets_specs.
            Make("tollwarden", "Tollwarden", 1.4f, 0.85f, 1.5f, inDial: false),
            Make("kitewright", "Kitewright", 1.15f, 1.3f, 0.95f, true, inDial: false),
            Make("reefbound", "Reefbound", 1.2f, 0.95f, 1.25f, inDial: false)
        };
    }

    private static FormDefinition Make(string id, string displayName, float scale, float speed,
        float damage, bool canFly = false, bool phase = false, float rollDamage = 0f,
        bool ultimate = false, bool inDial = true)
    {
        return new FormDefinition
        {
            id = id,
            isInActiveDial = inDial,
            hasUltimate = ultimate,
            settings = new FormSettings
            {
                DisplayName = displayName,
                Scale = scale,
                SpeedMultiplier = speed,
                DamageMultiplier = damage,
                CanFly = canFly,
                PhaseOnRoll = phase,
                RollDamage = rollDamage
            },
            ultimateSettings = new FormSettings
            {
                DisplayName = "Ultimate " + displayName,
                IsUltimate = true,
                Scale = scale * 1.1f,
                SpeedMultiplier = speed * 1.1f,
                DamageMultiplier = damage * 1.35f,
                CanFly = canFly,
                PhaseOnRoll = phase,
                RollDamage = rollDamage * 1.4f
            }
        };
    }
}
