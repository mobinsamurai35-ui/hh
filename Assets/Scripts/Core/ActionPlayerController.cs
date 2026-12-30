using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Third-person action controller.
/// LMB attack, RMB guard/parry, LShift sprint, LCtrl roll (Space also rolls when grounded form),
/// MMB or right stick press lock-on, [ / ] or mouse flick to switch target, Space climbs and C descends when flying.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class ActionPlayerController : MonoBehaviour, IDamageable, IMotionSource
{
    private enum State { Locomotion, Attack, Roll, Guard, Stagger, Dead }

    [Header("References")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private LayerMask enemyMask = ~0;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] private string baseFormName = "Kian";

    [Header("Vitals")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaRegen = 30f;
    [SerializeField] private float staminaRegenDelay = 0.8f;
    [SerializeField] private float sprintDrain = 15f;
    [SerializeField] private float rollCost = 20f;
    [SerializeField] private float maxPoise = 40f;
    [SerializeField] private float postHitInvulnerability = 0.6f;

    [Header("Movement")]
    [Tooltip("What he does by himself when a key is held: an easy run.")]
    [SerializeField] private float walkSpeed = 4.7f;
    [SerializeField] private float sprintSpeed = 7.8f;
    [Tooltip("Left Alt: a real walk.")]
    [SerializeField] private float strollSpeed = 1.85f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float gravity = -25f;
    [SerializeField] private float flySpeed = 6f;
    [SerializeField] private float rollSpeed = 9f;
    [SerializeField] private float rollDuration = 0.55f;

    [Header("Combat")]
    [SerializeField] private float inputBuffer = 0.3f;
    [SerializeField] private float parryWindow = 0.18f;
    [SerializeField] private float parryRearm = 0.4f;
    [SerializeField, Range(0f, 1f)] private float guardReduction = 0.6f;
    [SerializeField] private float rollAttackWindow = 0.25f;

    [Header("Lock-On")]
    [SerializeField] private float lockRadius = 18f;
    [SerializeField] private float flickThreshold = 120f;

    public event Action<Transform, DamageInfo> HitLanded;
    public event Action<float, Vector3> DamageTaken;   // (damage, hit point)
    public event Action Died;
    public event Action Parried;
    public event Action BlowDodged;                   // Rolled through a hit that would have landed.
    public event Action<float> ComboFinished;         // The last swing connected. (damage)

    /// <summary>Asked once when a blow would kill. True leaves the hero on one health.</summary>
    public Func<bool> CheatDeath { get; set; }

    /// <summary>True while hands are busy with a sign. Rolling still works.</summary>
    public bool HoldStill { get; set; }

    private StyleInfo style = FightStyles.Get(StyleId.Brawler);
    private BodyMods mods = new BodyMods();
    private int comboLength = 3;

    /// <summary>The swings and bonuses of the current build.</summary>
    public void SetBody(StyleInfo newStyle, BodyMods newMods, int swings)
    {
        style = newStyle;
        mods = newMods;
        comboLength = Mathf.Clamp(swings, 1, newStyle.Combo.Length);
        if (comboIndex >= comboLength) comboIndex = comboLength - 1;
    }

    // ---- IMotionSource: read by CombatMotion.

    private CombatMotion motion;

    public MotionPhase Phase
    {
        get
        {
            switch (state)
            {
                case State.Attack:
                    return stateTime < attack.Startup ? MotionPhase.Windup
                        : stateTime < attack.Startup + attack.Active ? MotionPhase.Strike : MotionPhase.Recover;
                case State.Roll: return MotionPhase.Dodge;
                case State.Guard: return MotionPhase.Guard;
                case State.Stagger: return MotionPhase.Hit;
                case State.Dead: return MotionPhase.Dead;
                default: return MotionPhase.Move;
            }
        }
    }

    public float PhaseProgress
    {
        get
        {
            switch (Phase)
            {
                case MotionPhase.Windup: return Mathf.Clamp01(stateTime / attack.Startup);
                case MotionPhase.Strike: return Mathf.Clamp01((stateTime - attack.Startup) / attack.Active);
                case MotionPhase.Recover:
                    return Mathf.Clamp01((stateTime - attack.Startup - attack.Active) / attack.Recovery);
                case MotionPhase.Dodge: return Mathf.Clamp01(stateTime / rollDuration);
                case MotionPhase.Hit: return Mathf.Clamp01(stateTime / Mathf.Max(0.05f, staggerDuration));
                default: return 0f;
            }
        }
    }

    public bool IsHeavyMove => attack != null && attack.IsHeavy;
    public int MoveVariant => Mathf.Max(0, comboIndex);
    /// <summary>True for the blow out of a roll or a sprint, which belongs to no combo.</summary>
    public bool IsRush => attack != null && comboIndex < 0;

    /// <summary>The one the player moves.</summary>
    public static ActionPlayerController Current { get; private set; }

    public Transform MotionRoot => visualRoot;
    public Color MotionColor { get; set; } = new Color(1f, 0.62f, 0.30f);

    public bool CanUseAbility => state == State.Locomotion || state == State.Guard;

    public bool TrySpendStamina(float amount)
    {
        if (amount > stamina)
        {
            return false;
        }

        SpendStamina(amount);
        return true;
    }

    public void Heal(float amount)
    {
        if (!IsDead)
        {
            health = Mathf.Min(maxHealth, health + Mathf.Max(0f, amount));
        }
    }

    /// <summary>Absorbs up to amount damage before HP for duration seconds. Zero removes it.</summary>
    public void ApplyShield(float amount, float duration)
    {
        shieldHealth = Mathf.Max(0f, amount);
        shieldUntil = Time.time + Mathf.Max(0f, duration);
    }

    /// <summary>True while a shield still has time and absorb points left.</summary>
    public bool HasShield => shieldHealth > 0f && Time.time < shieldUntil;

    public void Launch(float upSpeed, Vector3 horizontal)
    {
        verticalVelocity = upSpeed;
        knockVelocity = horizontal;
    }

    private float shieldHealth;
    private float shieldUntil;

    public bool IsDead => state == State.Dead;
    public float FormScale => formScale;
    public string FormName => form != null ? form.DisplayName : baseFormName;
    public Transform VisualRoot => visualRoot;
    public Transform LockedTarget => lockedTarget;
    public float StaminaNormalized => maxStamina > 0f ? stamina / maxStamina : 0f;
    public float HealthNormalized => maxHealth > 0f ? health / maxHealth : 0f;

    public bool InputBlocked
    {
        get => inputBlocked;
        set
        {
            inputBlocked = value;
            if (value)
            {
                ClearBuffers();
            }
        }
    }

    private readonly Collider[] overlaps = new Collider[32];
    private readonly RaycastHit[] sightHits = new RaycastHit[16];
    private readonly HashSet<IDamageable> swingVictims = new HashSet<IDamageable>();
    private readonly HashSet<IDamageable> rollVictims = new HashSet<IDamageable>();
    private readonly HashSet<Collider> ignoredColliders = new HashSet<Collider>();
    private readonly List<GameObject> defaultVisuals = new List<GameObject>();

    private CharacterController controller;
    private Camera viewCamera;
    private FormSettings form;
    private GameObject formInstance;
    private Transform lockedTarget;
    private StrikeData attack;
    private readonly StrikeData scaled = new StrikeData(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
    private bool finisherLanded;
    private State state;

    private Vector3 baseCenter;
    private Vector3 baseVisualScale;
    private Vector3 rollDirection;
    private Vector3 knockVelocity;
    private float baseHeight;
    private float baseRadius;
    private float baseStepOffset;
    private float formScale = 1f;

    private float health;
    private float stamina;
    private float poiseTaken;
    private float verticalVelocity;
    private float stateTime;
    private float staggerDuration;
    private float invulnerableUntil;
    private float staminaResumeAt;
    private float poiseResetAt;
    private float nextDodgeAt;
    private float rollEndedAt = float.NegativeInfinity;

    // Input timestamps are all in unscaled time.
    private float attackPressedAt = float.NegativeInfinity;
    private float rollPressedAt = float.NegativeInfinity;
    private float guardPressedAt = float.NegativeInfinity;
    private float nextFlickAt;
    private float flickAccumulator;

    private int comboIndex = -1;
    private bool inputBlocked;
    private bool isSprinting;
    private bool exhausted;
    private bool parryArmed;

    private float SpeedMultiplier =>
        (form != null ? Mathf.Max(0.1f, form.SpeedMultiplier) : 1f) * externalSpeed;
    private float DamageMultiplier =>
        (form != null ? Mathf.Max(0f, form.DamageMultiplier) : 1f) * externalDamage;

    private float externalSpeed = 1f;
    private float externalDamage = 1f;
    private float baseMaxHealth;

    /// <summary>Progression bonuses. Safe to call repeatedly with the same values.</summary>
    public void SetExternalStats(float bonusMaxHealth, float speed, float damage)
    {
        externalSpeed = speed;
        externalDamage = damage;
        if (baseMaxHealth <= 0f)
        {
            return;
        }

        float newMax = baseMaxHealth + bonusMaxHealth;
        if (!IsDead)
        {
            health = Mathf.Clamp(health + Mathf.Max(0f, newMax - maxHealth), 0f, newMax);
        }

        maxHealth = newMax;
    }
    private bool CanFly => form != null && form.CanFly;
    private bool PhaseOnRoll => form != null && form.PhaseOnRoll;
    private float RollDamage => form != null ? form.RollDamage : 0f;
    private Vector3 Chest => transform.TransformPoint(controller.center);

    private void Awake()
    {
        Current = this;
        controller = GetComponent<CharacterController>();
        baseHeight = controller.height;
        baseRadius = controller.radius;
        baseCenter = controller.center;
        baseStepOffset = controller.stepOffset;

        if (visualRoot == null)
        {
            visualRoot = new GameObject("VisualRoot").transform;
            visualRoot.SetParent(transform, false);
        }

        baseVisualScale = visualRoot.localScale;
        foreach (Transform child in visualRoot)
        {
            defaultVisuals.Add(child.gameObject);
        }

        baseMaxHealth = maxHealth;
        health = maxHealth;
        stamina = maxStamina;
        viewCamera = Camera.main;
        motion = CombatMotion.Attach(gameObject);

        if (enemyMask.value == ~0)
        {
            Debug.LogWarning($"{name}: enemyMask is Everything. Assign an Enemy layer, " +
                             "or lock-on, attacks and roll phasing will affect unintended objects.", this);
        }

        if (CharacterModelLibrary.Find("human") != null) SetForm(null);   // Kian in his own coat, from the first frame.
    }

    private void OnDisable()
    {
        RestoreCollisions();
        ClearBuffers();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            ClearBuffers();
            return;
        }

        if (state == State.Dead)
        {
            ApplyMotion(Vector3.zero);
            return;
        }

        ReadInput();
        UpdateLockOn();
        RegenerateResources();
        stateTime += Time.deltaTime;

        Vector3 velocity = Vector3.zero;
        switch (state)
        {
            case State.Locomotion:
                velocity = TickLocomotion();
                break;
            case State.Attack:
                velocity = TickAttack();
                break;
            case State.Roll:
                velocity = TickRoll();
                break;
            case State.Guard:
                velocity = TickGuard();
                break;
            case State.Stagger:
                if (stateTime >= staggerDuration)
                {
                    ChangeState(State.Locomotion);
                }
                break;
        }

        ApplyMotion(velocity);
    }

    // ---------------------------------------------------------------- Input

    private void ReadInput()
    {
        if (inputBlocked)
        {
            return;
        }

        Keyboard keys = Keyboard.current;
        Mouse mouse = Mouse.current;
        float now = Time.unscaledTime;

        if (mouse != null)
        {
            // A click on a menu button with a free cursor is not an attack.
            bool overUI = Cursor.lockState != CursorLockMode.Locked && EventSystem.current != null &&
                          EventSystem.current.IsPointerOverGameObject();
            if (mouse.leftButton.wasPressedThisFrame && !overUI)
            {
                attackPressedAt = now;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                parryArmed = now - guardPressedAt >= parryRearm;   // Stops parry mashing.
                guardPressedAt = now;
            }
        }

        if (keys != null && (keys.leftCtrlKey.wasPressedThisFrame ||
                             (!CanFly && keys.spaceKey.wasPressedThisFrame)))
        {
            rollPressedAt = now;
        }
    }

    private Vector3 ReadMoveDirection()
    {
        Keyboard keys = Keyboard.current;
        if (inputBlocked || HoldStill || keys == null)
        {
            return Vector3.zero;
        }

        float x = (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
        float z = (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);

        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }

        Quaternion yaw = viewCamera != null
            ? Quaternion.Euler(0f, viewCamera.transform.eulerAngles.y, 0f)
            : Quaternion.identity;

        return yaw * Vector3.ClampMagnitude(new Vector3(x, 0f, z), 1f);
    }

    private bool IsBuffered(float pressedAt)
    {
        return Time.unscaledTime - pressedAt <= inputBuffer;
    }

    private bool GuardHeld()
    {
        return !inputBlocked && Mouse.current != null && Mouse.current.rightButton.isPressed;
    }

    private void ClearBuffers()
    {
        attackPressedAt = float.NegativeInfinity;
        rollPressedAt = float.NegativeInfinity;
        parryArmed = false;
        flickAccumulator = 0f;
    }

    // ---------------------------------------------------------------- States

    private void ChangeState(State next)
    {
        if (state == State.Roll)
        {
            RestoreCollisions();
            rollEndedAt = Time.time;
        }

        state = next;
        stateTime = 0f;

        if (next != State.Locomotion)
        {
            isSprinting = false;
        }

        if (next != State.Attack)
        {
            comboIndex = -1;
        }
    }

    private Vector3 TickLocomotion()
    {
        Vector3 move = ReadMoveDirection();

        if (TryStartRoll(move))
        {
            return Vector3.zero;
        }

        if (IsBuffered(attackPressedAt))
        {
            if (Time.time - rollEndedAt <= rollAttackWindow)
            {
                StartAttack(style.Roll, -1);
            }
            else if (isSprinting)
            {
                StartAttack(style.Sprint, -1);
            }
            else
            {
                StartAttack(style.Combo[0], 0);
            }

            return Vector3.zero;
        }

        if (GuardHeld())
        {
            ChangeState(State.Guard);
            return Vector3.zero;
        }

        bool wantsSprint = !inputBlocked && Keyboard.current != null &&
                           Keyboard.current.leftShiftKey.isPressed && move.sqrMagnitude > 0.01f;
        isSprinting = wantsSprint && !exhausted && stamina > 0f;

        if (isSprinting)
        {
            SpendStamina(sprintDrain * Time.deltaTime);
        }

        if (lockedTarget != null && !isSprinting)
        {
            Face(lockedTarget.position - transform.position);
        }
        else
        {
            Face(move);
        }

        if (Keyboard.current != null && !inputBlocked && Keyboard.current.leftAltKey.wasPressedThisFrame) strolling = !strolling;
        if (isSprinting || state == State.Attack) strolling = false;
        float speed = isSprinting ? sprintSpeed : strolling ? strollSpeed : walkSpeed;
        if (lockedTarget != null && !isSprinting && move.sqrMagnitude > 0.01f)
        {
            // Nobody is as quick backwards as forwards.
            float ahead = Vector3.Dot(transform.forward, move.normalized);
            speed *= ahead < 0f ? Mathf.Lerp(0.86f, 0.62f, -ahead) : Mathf.Lerp(0.86f, 1f, ahead);
        }

        return move * (speed * SpeedMultiplier);
    }

    private Vector3 TickGuard()
    {
        Vector3 move = ReadMoveDirection();

        if (TryStartRoll(move))
        {
            return Vector3.zero;
        }

        if (IsBuffered(attackPressedAt))
        {
            StartAttack(style.Combo[0], 0);
            return Vector3.zero;
        }

        // A quick tap still leaves the guard up for the whole parry window.
        if (!GuardHeld() && Time.unscaledTime - guardPressedAt > parryWindow + mods.ParryBonus)
        {
            ChangeState(State.Locomotion);
        }

        if (lockedTarget != null)
        {
            Face(lockedTarget.position - transform.position);
        }

        return move * (walkSpeed * 0.4f * SpeedMultiplier);
    }

    private void StartAttack(StrikeData data, int index)
    {
        attackPressedAt = float.NegativeInfinity;
        ChangeState(State.Attack);
        BodySystem build = BodySystem.Instance;
        scaled.Fill(data, build != null ? build.AttackSpeed : 1f, mods.Melee, mods.HeavyDamage, mods.Poise, mods.Reach);
        attack = scaled;
        finisherLanded = false;
        comboIndex = index;
        swingVictims.Clear();

        Vector3 aim = lockedTarget != null ? lockedTarget.position - transform.position : ReadMoveDirection();
        aim.y = 0f;
        if (aim.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(aim);
        }
    }

    private Vector3 TickAttack()
    {
        float activeEnd = attack.Startup + attack.Active;
        float previousTime = stateTime - Time.deltaTime;

        // Still scans once if a frame spike jumps past the active window.
        if (stateTime >= attack.Startup && previousTime < activeEnd)
        {
            ScanHits();
        }

        if (stateTime >= activeEnd)
        {
            if (TryStartRoll(ReadMoveDirection()))
            {
                return Vector3.zero;
            }

            bool canChain = comboIndex >= 0 && comboIndex < comboLength - 1;
            if (canChain && stateTime >= activeEnd + attack.Recovery * 0.3f && IsBuffered(attackPressedAt))
            {
                StartAttack(style.Combo[comboIndex + 1], comboIndex + 1);
                return Vector3.zero;
            }
        }

        if (stateTime >= attack.Total)
        {
            ChangeState(State.Locomotion);
            return Vector3.zero;
        }

        if (motion.TakeStep(out float metres))
        {
            // Into the reach of an enemy, never through him.
            Vector3 chest = transform.position + Vector3.up * (controller.height * 0.55f);
            bool blocked = metres > 0f && Physics.CheckSphere(chest + transform.forward * (controller.radius + 0.45f), 0.3f, enemyMask, QueryTriggerInteraction.Ignore);
            return blocked ? Vector3.zero : transform.forward * (metres / Mathf.Max(0.0001f, Time.deltaTime));
        }

        return stateTime < activeEnd ? transform.forward * (attack.Lunge * SpeedMultiplier) : Vector3.zero;
    }

    private bool TryStartRoll(Vector3 move)
    {
        if (!IsBuffered(rollPressedAt) || stamina <= 0f)
        {
            return false;
        }

        rollPressedAt = float.NegativeInfinity;
        SpendStamina(rollCost * mods.RollCost);
        ChangeState(State.Roll);
        rollDirection = move.sqrMagnitude > 0.01f ? move.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(rollDirection);
        rollVictims.Clear();
        return true;
    }

    private Vector3 TickRoll()
    {
        if (PhaseOnRoll || RollDamage > 0f)
        {
            IgnoreNearbyEnemies();
        }

        if (RollDamage > 0f)
        {
            ScanRollHits();
        }

        if (stateTime >= rollDuration)
        {
            ChangeState(State.Locomotion);   // A buffered attack becomes a roll attack next frame.
            return Vector3.zero;
        }

        return rollDirection * (rollSpeed * mods.RollSpeed * SpeedMultiplier);
    }

    // ---------------------------------------------------------------- Motion

#if UNITY_EDITOR
    /// <summary>The self test chooses what he watches.</summary>
    public void WatchForTest(Transform target) => lockedTarget = watchedForTest = target;
    private Transform watchedForTest;
#endif

    private bool strolling;
    private Vector3 gathered;                   // What his legs have really worked up to.

    /// <summary>
    /// Nobody goes from standing to running between two pictures. He gathers pace over the first steps and needs the last one to stop,
    /// which is also what lets the feet stay where they are put.
    /// </summary>
    private Vector3 Gather(Vector3 wanted)
    {
        if (state != State.Locomotion && state != State.Guard)
        {
            gathered = Vector3.zero;
            if (state == State.Roll || state == State.Attack) gathered = wanted * 0.5f;     // Out of a roll he is already moving.
            return wanted;
        }

        // The first step is slower than the second: the weight has to come over the foot before it can push.
        float going = gathered.magnitude, rate = wanted.sqrMagnitude < 0.01f ? 19f : Vector3.Dot(wanted, gathered) < 0f ? 26f : Mathf.Lerp(9.5f, 17f, Mathf.InverseLerp(0.4f, 2.4f, going));
        gathered = Vector3.MoveTowards(gathered, wanted, rate * Mathf.Max(1f, SpeedMultiplier) * Time.deltaTime);
        return gathered;
    }

    private void ApplyMotion(Vector3 horizontal)
    {
        horizontal = Gather(horizontal);
        if (CanFly && state != State.Dead)
        {
            verticalVelocity = 0f;
            Keyboard keys = Keyboard.current;
            if (!inputBlocked && keys != null && state != State.Stagger)
            {
                if (keys.spaceKey.isPressed)   // F is the interact key.
                {
                    verticalVelocity += flySpeed;
                }

                if (keys.cKey.isPressed)
                {
                    verticalVelocity -= flySpeed;
                }
            }
        }
        else if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        Vector3 velocity = horizontal + knockVelocity + Vector3.up * verticalVelocity;
        knockVelocity = Vector3.MoveTowards(knockVelocity, Vector3.zero, 25f * Time.deltaTime);

        if (controller.enabled)
        {
            controller.Move(velocity * Time.deltaTime);
        }
    }

    private void Face(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
        {
            return;
        }

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
    }

    // ---------------------------------------------------------------- Hits

    private float pendingFinisher;

    private void ScanHits()
    {
        ScanSwing();
        if (pendingFinisher <= 0f) return;

        float damage = pendingFinisher;
        pendingFinisher = 0f;
        ComboFinished?.Invoke(damage);
    }

    private void ScanSwing()
    {
        float reach = attack.Range * formScale;
        Vector3 origin = Chest;
        int count = Physics.OverlapSphereNonAlloc(origin + transform.forward * (reach * 0.5f),
            reach * 0.75f, overlaps, enemyMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider other = overlaps[i];
            if (!TryGetVictim(other, out IDamageable victim) || swingVictims.Contains(victim))
            {
                continue;
            }

            Vector3 toTarget = other.bounds.center - origin;
            toTarget.y = 0f;
            bool isClose = toTarget.magnitude <= controller.radius * 2f;
            if (!isClose && Vector3.Angle(transform.forward, toTarget) > 80f)
            {
                continue;
            }

            if (!HasLineOfSight(origin, other.bounds.center))
            {
                continue;
            }

            swingVictims.Add(victim);
            float blow = attack.Damage * DamageMultiplier *
                         (BodySystem.Instance != null ? BodySystem.Instance.BlowMultiplier : 1f);
            DealDamage(victim, other, blow, attack.Poise, attack.Knockback, attack.IsHeavy, transform.forward);
            if (comboIndex == comboLength - 1 && !finisherLanded)
            {
                finisherLanded = true;
                pendingFinisher = blow;   // Raised after the scan, which shares its buffer with area hits.
            }
        }
    }

    private void ScanRollHits()
    {
        int count = OverlapBody(controller.radius + 0.25f * formScale);

        for (int i = 0; i < count; i++)
        {
            Collider other = overlaps[i];
            if (!TryGetVictim(other, out IDamageable victim) || rollVictims.Contains(victim) ||
                !HasLineOfSight(Chest, other.bounds.center))
            {
                continue;
            }

            rollVictims.Add(victim);
            DealDamage(victim, other, RollDamage * DamageMultiplier, 15f, 3f, false, rollDirection);
        }
    }

    private void DealDamage(IDamageable victim, Collider other, float damage, float poise,
        float knockback, bool isHeavy, Vector3 direction)
    {
        DamageInfo info = new DamageInfo
        {
            Damage = damage,
            PoiseDamage = poise,
            Knockback = knockback,
            IsHeavy = isHeavy,
            Point = other.ClosestPointOnBounds(Chest),
            Direction = direction,
            Source = transform
        };

        Transform target = ((Component)victim).transform;
        if (victim.TakeDamage(info))
        {
            CombatVfxKit.Impact(info.Point, direction, isHeavy, MotionColor);
            Hitstop.Bite(transform, target, isHeavy ? 0.085f : 0.045f);
            HitLanded?.Invoke(target, info);
        }
    }

    private bool TryGetVictim(Collider other, out IDamageable victim)
    {
        victim = null;
        if (other == null || other.transform.IsChildOf(transform))
        {
            return false;
        }

        victim = other.GetComponentInParent<IDamageable>();
        return victim != null;
    }

    private bool HasLineOfSight(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        float distance = offset.magnitude;
        if (distance < 0.01f)
        {
            return true;
        }

        int count = Physics.RaycastNonAlloc(from, offset / distance, sightHits, distance,
            obstacleMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider blocker = sightHits[i].collider;
            bool isSelf = blocker.transform.IsChildOf(transform);
            if (!isSelf && blocker.GetComponentInParent<IDamageable>() == null)
            {
                return false;
            }
        }

        return true;
    }

    private int OverlapBody(float radius)
    {
        Vector3 half = Vector3.up * Mathf.Max(0f, controller.height * 0.5f - controller.radius);
        return Physics.OverlapCapsuleNonAlloc(Chest - half, Chest + half, radius, overlaps,
            enemyMask, QueryTriggerInteraction.Ignore);
    }

    private void IgnoreNearbyEnemies()
    {
        int count = OverlapBody(controller.radius + 1f * formScale);

        for (int i = 0; i < count; i++)
        {
            Collider other = overlaps[i];
            if (TryGetVictim(other, out _) && ignoredColliders.Add(other))
            {
                Physics.IgnoreCollision(controller, other, true);
            }
        }
    }

    private void RestoreCollisions()
    {
        foreach (Collider other in ignoredColliders)
        {
            if (other != null && other.enabled && other.gameObject.activeInHierarchy &&
                controller != null && controller.enabled)
            {
                Physics.IgnoreCollision(controller, other, false);
            }
        }

        ignoredColliders.Clear();
    }

    // ---------------------------------------------------------------- Damage

    public bool TakeDamage(DamageInfo info)
    {
        if (state == State.Dead || Time.time < invulnerableUntil)
        {
            return false;
        }

        if (state == State.Roll)
        {
            bool inRollFrames = stateTime >= 0.05f && stateTime <= rollDuration * 0.7f;
            if (PhaseOnRoll || inRollFrames)
            {
                if (Time.time >= nextDodgeAt)
                {
                    nextDodgeAt = Time.time + rollDuration;   // Once per roll.
                    BlowDodged?.Invoke();
                }

                return false;
            }
        }

        Vector3 incoming = info.Source != null ? transform.position - info.Source.position : info.Direction;
        incoming.y = 0f;
        incoming.Normalize();

        float damage = Mathf.Max(0f, info.Damage);
        bool guarded = state == State.Guard && Vector3.Dot(transform.forward, -incoming) > 0.25f;

        if (guarded && parryArmed && Time.unscaledTime - guardPressedAt <= parryWindow + mods.ParryBonus)
        {
            IParryable parryable = info.Source != null ? info.Source.GetComponentInParent<IParryable>() : null;
            if (parryable != null)
            {
                parryable.OnParried();
                Parried?.Invoke();
                GrantInvulnerability(0.25f);
                return false;
            }
        }

        if (guarded)
        {
            damage *= 1f - Mathf.Min(0.9f, guardReduction + mods.Guard);
        }

        if (Time.time < shieldUntil)
        {
            float absorbed = Mathf.Min(shieldHealth, damage);
            shieldHealth -= absorbed;
            damage -= absorbed;
        }

        health = Mathf.Max(0f, health - damage);
        DamageTaken?.Invoke(damage, info.Point);

        if (health <= 0f && CheatDeath != null && CheatDeath())
        {
            health = Mathf.Max(1f, maxHealth * 0.25f);
            GrantInvulnerability(1.5f);
        }

        if (health <= 0f)
        {
            Die();
            return true;
        }

        knockVelocity = incoming * (info.Knockback * (guarded ? 0.4f : 1f));

        if (!guarded)
        {
            poiseTaken += info.PoiseDamage;
            poiseResetAt = Time.time + 3f;
            bool broken = info.IsHeavy || poiseTaken >= maxPoise + mods.Toughness;
            if (broken)
            {
                poiseTaken = 0f;
            }

            if (!broken && state == State.Attack && mods.Has(BodyPerk.Steadfast))
            {
                return true;   // The blow hurts, the swing goes on.
            }

            ChangeState(State.Stagger);
            staggerDuration = broken ? 0.7f : 0.25f;
            ClearBuffers();
            GrantInvulnerability(postHitInvulnerability);
        }

        return true;
    }

    public void GrantInvulnerability(float duration)
    {
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);
    }

    private void Die()
    {
        ChangeState(State.Dead);
        lockedTarget = null;
        knockVelocity = Vector3.zero;
        ClearBuffers();
        Died?.Invoke();
    }

    /// <summary>Revives the player at the given pose with full health and stamina.</summary>
    public void Respawn(Vector3 position, Quaternion rotation)
    {
        ChangeState(State.Locomotion);

        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;

        health = maxHealth;
        stamina = maxStamina;
        shieldHealth = 0f;
        exhausted = false;
        poiseTaken = 0f;
        verticalVelocity = 0f;
        knockVelocity = Vector3.zero;
        lockedTarget = null;
        rollEndedAt = float.NegativeInfinity;
        ClearBuffers();
        GrantInvulnerability(2f);
    }

    // ---------------------------------------------------------------- Resources

    private void SpendStamina(float amount)
    {
        stamina = Mathf.Max(0f, stamina - amount);
        staminaResumeAt = Time.time + staminaRegenDelay;
        if (stamina <= 0f)
        {
            exhausted = true;
        }
    }

    private void RegenerateResources()
    {
        if (Time.time >= staminaResumeAt && !isSprinting)
        {
            stamina = Mathf.Min(maxStamina, stamina + staminaRegen * mods.StaminaRegen * Time.deltaTime);
        }

        if (exhausted && stamina >= maxStamina * 0.2f)
        {
            exhausted = false;
        }

        if (Time.time >= poiseResetAt)
        {
            poiseTaken = 0f;
        }
    }

    // ---------------------------------------------------------------- Forms

    /// <summary>His height as himself.</summary>
    public float OwnHeight => baseHeight;

    /// <summary>Applies a form. Pass null to return to the base form.</summary>
    public void SetForm(FormSettings settings)
    {
        if (controller == null)
        {
            Debug.LogError("SetForm was called before Awake. Call it from Start or later.", this);
            return;
        }

        RestoreCollisions();

        float previousScale = formScale;
        form = settings;
        formScale = settings != null && settings.Scale > 0f ? settings.Scale : 1f;

        // Keeps the feet planted for any pivot position.
        float baseBottom = baseCenter.y - baseHeight * 0.5f;
        float lift = (previousScale - formScale) * baseBottom * transform.lossyScale.y;

        controller.enabled = false;
        controller.stepOffset = 0f;
        controller.height = baseHeight * formScale;
        controller.radius = baseRadius * formScale;
        controller.center = baseCenter * formScale;
        controller.stepOffset = Mathf.Min(baseStepOffset * formScale, controller.height);
        transform.position += Vector3.up * lift;
        controller.enabled = true;

        if (formInstance != null)
        {
            formInstance.SetActive(false);
            Destroy(formInstance);
            formInstance = null;
        }

        // Without a borrowed shape Kian wears his own body, once it has been set up in the model library.
        GameObject wear = settings != null && settings.Prefab != null ? settings.Prefab : CharacterModelLibrary.Find("human")?.prefab;
        bool hasPrefab = wear != null;
        foreach (GameObject visual in defaultVisuals)
        {
            if (visual != null)
            {
                visual.SetActive(!hasPrefab);
            }
        }

        visualRoot.localScale = baseVisualScale * formScale;

        if (hasPrefab)
        {
            formInstance = Instantiate(wear, visualRoot, false);
            CharacterModel model = CharacterModelLibrary.Find(settings != null && settings.Prefab != null ? settings.BodyId : "human");
            CharacterModelLibrary.Move(formInstance, model != null && model.prefab == wear ? model : null);
            if (settings != null && !string.IsNullOrEmpty(settings.BodyId)) CharacterModelLibrary.Fit(formInstance.transform, settings.BodyId, baseHeight / baseVisualScale.y);
            foreach (Collider childCollider in formInstance.GetComponentsInChildren<Collider>())
            {
                childCollider.enabled = false;
            }
        }
    }

    // ---------------------------------------------------------------- Lock-On

    private void UpdateLockOn()
    {
        if (lockedTarget != null && !IsValidTarget(lockedTarget))
        {
            lockedTarget = null;
        }

        if (inputBlocked)
        {
            return;
        }

        Keyboard keys = Keyboard.current;
        Mouse mouse = Mouse.current;

        Gamepad pad = Gamepad.current;
        bool toggle = (mouse != null && mouse.middleButton.wasPressedThisFrame) ||
                      (pad != null && pad.rightStickButton.wasPressedThisFrame);   // Tab opens the dial.
        if (toggle)
        {
            lockedTarget = lockedTarget != null ? null : FindTarget(0);
            flickAccumulator = 0f;
            return;
        }

        if (lockedTarget == null)
        {
            return;
        }

        int side = 0;
        if (keys != null && keys.leftBracketKey.wasPressedThisFrame)
        {
            side = -1;
        }
        else if (keys != null && keys.rightBracketKey.wasPressedThisFrame)
        {
            side = 1;
        }
        else if (mouse != null)
        {
            flickAccumulator = Mathf.MoveTowards(flickAccumulator, 0f, 600f * Time.unscaledDeltaTime);
            flickAccumulator += mouse.delta.ReadValue().x;
            if (Mathf.Abs(flickAccumulator) >= flickThreshold && Time.unscaledTime >= nextFlickAt)
            {
                side = flickAccumulator > 0f ? 1 : -1;
            }
        }

        if (side == 0)
        {
            return;
        }

        flickAccumulator = 0f;
        nextFlickAt = Time.unscaledTime + 0.35f;

        Transform next = FindTarget(side);
        if (next != null)
        {
            lockedTarget = next;
        }
    }

    private bool IsValidTarget(Transform target)
    {
#if UNITY_EDITOR
        if (target == watchedForTest) return true;
#endif
        if (!target.gameObject.activeInHierarchy ||
            (target.position - transform.position).sqrMagnitude > lockRadius * lockRadius * 1.44f)
        {
            return false;
        }

        // Props (trash cans, crates, carts) can be damageable but are never lock-on targets.
        if (!target.CompareTag("Enemy") && target.GetComponent<StoryBossAI>() == null)
        {
            return false;
        }

        IHealthBarSource source = target.GetComponent<IHealthBarSource>();
        return source == null || source.HealthNormalized > 0f;
    }

    /// <param name="side">0 = closest to view centre, -1 = next left, 1 = next right.</param>
    private Transform FindTarget(int side)
    {
        Transform view = viewCamera != null ? viewCamera.transform : transform;
        Vector3 reference = side != 0 && lockedTarget != null ? lockedTarget.position - view.position : view.forward;
        reference.y = 0f;

        Transform best = null;
        float bestAngle = float.MaxValue;
        int count = Physics.OverlapSphereNonAlloc(transform.position, lockRadius, overlaps,
            enemyMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (!TryGetVictim(overlaps[i], out IDamageable victim))
            {
                continue;
            }

            Transform candidate = ((Component)victim).transform;
            if (candidate == lockedTarget || !IsValidTarget(candidate) ||
                !HasLineOfSight(Chest, overlaps[i].bounds.center))
            {
                continue;
            }

            Vector3 direction = candidate.position - view.position;
            direction.y = 0f;
            float angle = Vector3.SignedAngle(reference, direction, Vector3.up);
            if (side != 0 && angle * side <= 0f)
            {
                continue;
            }

            if (Mathf.Abs(angle) < bestAngle)
            {
                bestAngle = Mathf.Abs(angle);
                best = candidate;
            }
        }

        return best;
    }
}
