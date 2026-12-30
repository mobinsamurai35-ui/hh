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
    public FormSettings settings = new FormSettings();
    public bool hasAwakened;
    public FormSettings awakenedSettings = new FormSettings();

    public string DisplayName => settings.DisplayName;
}

/// <summary>
/// Three-step dial: open (Tab), cycle (wheel, arrows, A/D), confirm (LMB, Enter, F).
/// Esc or RMB cancels. T reverts to human. U or R toggles Awakened.
/// Runs after the player so dial clicks never leak into attacks.
/// </summary>
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class GuestManager : MonoBehaviour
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
    [SerializeField] private float drainPerSecond = 4f;
    [SerializeField] private float awakenedDrainPerSecond = 6f;
    [SerializeField] private float rechargePerSecond = 7f;
    [SerializeField] private float transformCost = 20f;
    [SerializeField] private float awakenedCost = 10f;
    [SerializeField] private float minimumToTransform = 30f;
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

    public bool IsDialOpen { get; private set; }
    public bool CapturesInput => IsDialOpen || dialClosedFrame == Time.frameCount;
    public bool IsTransformed => current != null;
    public bool IsAwakened { get; private set; }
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
    private float awakenedDrainScale = 1f;

    /// <summary>Progression bonuses. Safe to call repeatedly with the same values.</summary>
    public void SetExternalStats(float bonusMaxEnergy, float recharge, float drain, float awakenedDrain)
    {
        rechargeScale = recharge;
        drainScale = drain;
        awakenedDrainScale = awakenedDrain;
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

    public float GetDrainPerSecond(bool awakened)
    {
        return awakened ? awakenedDrainPerSecond : drainPerSecond;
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
        settings = new FormSettings { DisplayName = "Kian" }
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
            Debug.LogError("GuestManager needs an ActionPlayerController.", this);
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
            ToggleAwakened();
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
                 (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverUI()))
        {
            ConfirmCall();
        }
        else if (keys.fKey.wasPressedThisFrame)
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

    /// <summary>Why the dial did not do what was asked.</summary>
    public event Action<string> Refused;

    /// <summary>Share of the light the beings at his side are holding. He cannot use it while they are here.</summary>
    public float Reserved { get; set; }

    private float Ceiling => maxEnergy * (1f - Mathf.Clamp01(Reserved));

    /// <summary>The first thing the dial does: the chosen being comes to fight beside him.</summary>
    public bool ConfirmCall()
    {
        if (!IsDialOpen) return false;

        FormDefinition choice = dialForms[previewIndex];
        if (choice == humanSlot) return ConfirmTransform();

        CloseDial();
        lastChosen = choice;
        return SummonSystem.Instance != null && SummonSystem.Instance.CallOne(choice.id);
    }

    /// <summary>The second, much later: he becomes it himself. If it was standing beside him, it steps into him.</summary>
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

        if (!Magic.CanBecome)
        {
            Refused?.Invoke("Magic " + Magic.Become + ": become one of them");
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
        if (SummonSystem.Instance != null) SummonSystem.Instance.Take(choice.id);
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
        IsAwakened = false;
        player.SetForm(null);
        BeingSoul.Bind(player.VisualRoot, null);
        CombatVfxKit.Embers(player.transform.position + Vector3.up, 0.9f, UIFormStyles.For(null).Bright, 26);   // The being leaves him; only his own lamp is left.
        player.MotionColor = UIFormStyles.For(null).Bright;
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

    public bool ToggleAwakened()
    {
        if (!IsTransformed || !current.hasAwakened || player.IsDead ||
            (!IsAwakened && !Magic.CanAwaken) || (!IsAwakened && MassProgression.Instance != null && !MassProgression.Instance.CanAwaken(current.id)))
        {
            return false;
        }

        if (!IsAwakened)
        {
            if (energy <= awakenedCost)
            {
                return false;
            }

            energy -= awakenedCost;
        }

        Apply(current, !IsAwakened);
        return true;
    }

    private void Apply(FormDefinition definition, bool awakened)
    {
        current = definition;
        IsAwakened = awakened;
        FormSettings settings = awakened ? definition.awakenedSettings : definition.settings;
        settings.IsAwakened = awakened;
        if (settings.Prefab == null)
        {
            CharacterModel model = CharacterModelLibrary.Find(definition.id);
            if (model != null) settings.Prefab = model.prefab;
        }

        settings.BodyId = definition.id;
        settings.Scale = CharacterModelLibrary.HeightOf(definition.id, 1.8f) / player.OwnHeight * (awakened ? 1.1f : 1f);

        player.SetForm(settings);
        BeingSoul.Bind(player.VisualRoot, definition.id);
        player.MotionColor = UIFormStyles.For(definition.id, awakened).Bright;
        player.GrantInvulnerability(0.8f);
        CombatVfxKit.Embers(player.transform.position + Vector3.up, 1.3f, player.MotionColor, awakened ? 60 : 38);
        FormChanged?.Invoke(definition);
        FormTransformedAudio?.Invoke(definition.id, awakened);
    }

    private void TickEnergy()
    {
        if (!IsTransformed)
        {
            energy = Mathf.Min(Ceiling, energy + rechargePerSecond * rechargeScale * Time.deltaTime);
            return;
        }

        float drain = IsAwakened
            ? awakenedDrainPerSecond * awakenedDrainScale
            : drainPerSecond * drainScale;
        if (MassProgression.Instance != null) drain *= MassProgression.Instance.DrainMultiplier(current.id);
        energy = Mathf.Min(Ceiling, Mathf.Max(0f, energy - drain * Time.deltaTime));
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
        // Every being is a shade of black with one light in it. Only Flicker is awake at the start;
        // MassProgression wakes the rest.
        return new List<FormDefinition>
        {
            Make("flicker", "Flicker", 0.95f, 1.45f, 0.85f, unlocked: true),
            Make("kitewright", "Kitewright", 1.15f, 1.3f, 0.95f, canFly: true),
            Make("reefbound", "Reefbound", 1.2f, 0.95f, 1.3f),
            Make("palimpsest", "Palimpsest", 1.1f, 1.15f, 1.15f, phase: true),
            Make("tollwarden", "Tollwarden", 1.4f, 0.85f, 1.65f),
            Make("stillheron", "Stillheron", 1.35f, 1.25f, 1.5f, phase: true),
            Make("orrery", "Orrery", 1.3f, 1f, 1.8f, canFly: true),
            Make("oldnight", "Old Night", 2.6f, 0.85f, 2.8f)
        };
    }

    private static FormDefinition Make(string id, string displayName, float scale, float speed, float damage,
        bool canFly = false, bool phase = false, float rollDamage = 0f, bool unlocked = false)
    {
        return new FormDefinition
        {
            id = id,
            isUnlocked = unlocked,
            isInActiveDial = true,
            hasAwakened = true,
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
            awakenedSettings = new FormSettings
            {
                DisplayName = "Awakened " + displayName,
                IsAwakened = true,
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
