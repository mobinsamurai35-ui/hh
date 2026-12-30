using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Telegraphed melee test enemy. Tag it "Enemy" and put it on the Enemy layer.
/// Builds a placeholder raider from primitives if no model is assigned.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class TestEnemySouls : MonoBehaviour, IDamageable, IParryable, IHealthBarSource, IMotionSource
{
    private enum EnemyState { Idle, Chase, Windup, Attack, Recovery, Stagger, Dead }

    [Serializable]
    private sealed class EnemyAttack
    {
        [Min(0.05f)] public float windup;
        [Min(0.05f)] public float active;
        [Min(0.05f)] public float recovery;
        [Min(0f)] public float damage;
        [Min(0f)] public float reach;
        [Range(0f, 180f)] public float halfAngle;
        [Min(0f)] public float knockback;
        [Min(0f)] public float lunge;
        public bool isHeavy;
        public Color telegraph;
    }

    [Header("References")]
    [SerializeField] private ActionPlayerController player;
    [Tooltip("Child holding the model. Pivot at the feet. Created if empty.")]
    [SerializeField] private Transform visualHolder;

    [Header("Vitals")]
    [SerializeField, Min(1f)] private float maxHealth = 160f;
    [SerializeField, Min(1f)] private float maxPoise = 50f;
    [SerializeField, Min(0f)] private float poiseRegenDelay = 3f;
    [SerializeField, Min(0f)] private float poiseRegen = 25f;
    [SerializeField, Min(0f)] private float staggerDuration = 1.3f;
    [SerializeField, Min(0f)] private float parriedDuration = 1.8f;
    [SerializeField] private bool heavyAlwaysStaggers = true;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 3.1f;
    [SerializeField, Min(0f)] private float turnRate = 300f;
    [SerializeField, Min(0f)] private float aggroRange = 12f;
    [SerializeField, Min(0f)] private float leashRange = 22f;
    [SerializeField, Min(0f)] private float attackRange = 2f;
    [SerializeField, Min(0f)] private float knockbackFriction = 14f;
    [SerializeField] private float gravity = -24f;
    [Tooltip("Geometry that blocks swings. Default layer only, so enemies never block each other.")]
    [SerializeField] private LayerMask sightBlockers = 1;

    [Header("Attacks")]
    [SerializeField] private EnemyAttack slash = new EnemyAttack
    {
        windup = 0.65f, active = 0.15f, recovery = 0.7f, damage = 16f, reach = 2.3f,
        halfAngle = 65f, knockback = 3f, lunge = 0.8f, telegraph = new Color(1f, 0.55f, 0.05f)
    };
    [SerializeField] private EnemyAttack crush = new EnemyAttack
    {
        windup = 1.15f, active = 0.2f, recovery = 1.15f, damage = 32f, reach = 2.7f,
        halfAngle = 50f, knockback = 7f, lunge = 1.5f, isHeavy = true, telegraph = new Color(1f, 0.32f, 0.07f)
    };
    [SerializeField, Range(0f, 1f)] private float crushChance = 0.3f;
    [Tooltip("Stops turning this long before the swing, so a roll can beat it.")]
    [SerializeField, Min(0f)] private float trackingLockTime = 0.22f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.5f;

    [Header("Boss Bar (optional)")]
    [SerializeField] private bool showBossBar;
    [SerializeField] private LampHUD hud;
    [SerializeField] private string bossName = "COURT RAIDER";

    // ---- IMotionSource: read by CombatMotion.

    public MotionPhase Phase
    {
        get
        {
            switch (state)
            {
                case EnemyState.Windup: return MotionPhase.Windup;
                case EnemyState.Attack: return MotionPhase.Strike;
                case EnemyState.Recovery: return MotionPhase.Recover;
                case EnemyState.Stagger: return MotionPhase.Hit;
                case EnemyState.Dead: return MotionPhase.Dead;
                default: return MotionPhase.Move;
            }
        }
    }

    public float PhaseProgress
    {
        get
        {
            switch (state)
            {
                case EnemyState.Windup: return Mathf.Clamp01(stateTime / windup);
                case EnemyState.Attack: return Mathf.Clamp01(stateTime / attack.active);
                case EnemyState.Recovery: return Mathf.Clamp01(stateTime / attack.recovery);
                case EnemyState.Stagger: return Mathf.Clamp01(stateTime / Mathf.Max(0.05f, stateDuration));
                default: return 0f;
            }
        }
    }

    /// <summary>It has seen him and is on its way.</summary>
    public bool IsHunting => state != EnemyState.Idle && state != EnemyState.Dead;
    public bool IsHeavyMove => attack != null && attack.isHeavy;
    public int MoveVariant => swing;
    public Transform MotionRoot => visualHolder;
    public Color MotionColor => profile != null ? profile.Color : new Color(1f, 0.6f, 0.3f);

    private EnemyProfile profile;
    private CombatMotion motion;
    private Animator model;
    private float windup = 0.65f;
    private float hold;
    private int maxCombo = 1;
    private int comboLeft;
    private int swing;

    /// <summary>Turns this enemy into one from the roster. Call it before the object is activated.</summary>
    public void ApplyProfile(EnemyProfile next)
    {
        profile = next;
        maxHealth = next.Health;
        maxPoise = next.Poise;
        moveSpeed = next.Speed;
        turnRate = next.TurnRate;
        attackRange = next.Reach;
        crushChance = next.HeavyChance;
        maxCombo = Mathf.Max(1, next.MaxCombo);
        hold = next.Hold;
        if (next.Hunts)
        {
            aggroRange = 70f;
            leashRange = 100f;
        }

        heavyAlwaysStaggers = next.Poise < 100f;   // Heavies have to be worn down.
        slash.windup = next.LightWindup;
        slash.damage = next.LightDamage;
        slash.reach = next.Reach + 0.3f;
        crush.windup = next.HeavyWindup;
        crush.damage = next.HeavyDamage;
        crush.reach = next.Reach + 0.6f;
    }

    public event Action<float> HealthChanged;
    public event Action Died;

    public float HealthNormalized => health / maxHealth;
    public Vector3 HealthBarAnchor => transform.position + Vector3.up * (body.height + 0.35f);

    private CharacterController body;
    private readonly List<GlowSlot> glowSlots = new List<GlowSlot>();
    private MaterialPropertyBlock block;
    private bool glowing;
    private Light telegraphLight;

    private EnemyState state;
    private EnemyAttack attack;
    private float stateTime;
    private float stateDuration;
    private float health;
    private float poise;
    private float poiseHitAt;
    private float readyAt;
    private float flashUntil;
    private float verticalVelocity;
    private Vector3 knockbackVelocity;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private bool swingConnected;
    private CharacterModel dressed;
    private DamageInfo lastHit;
    private bool bossBarVisible;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private const string EmissionKeyword = "_EMISSION";

    /// <summary>One material slot and the glow it had before any feedback.</summary>
    private readonly struct GlowSlot
    {
        public readonly Renderer Renderer;
        public readonly int Index;
        public readonly Material Material;
        public readonly Color BaseEmission;

        public GlowSlot(Renderer renderer, int index, Material material, Color baseEmission)
        {
            Renderer = renderer;
            Index = index;
            Material = material;
            BaseEmission = baseEmission;
        }
    }

    private void Reset()
    {
        sightBlockers = LayerMask.GetMask("Default");

        CharacterController controller = GetComponent<CharacterController>();
        controller.height = 1.9f;
        controller.radius = 0.45f;
        controller.center = new Vector3(0f, 0.95f, 0f);
    }

    private void Awake()
    {
        body = GetComponent<CharacterController>();
        body.minMoveDistance = 0f;
        if (!CompareTag("Enemy")) Debug.LogWarning("Tag this object 'Enemy' or it cannot be hit.", this);

        block = new MaterialPropertyBlock();
        BuildVisuals();
        health = maxHealth;
        poise = maxPoise;
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        motion = CombatMotion.Attach(gameObject, dressed != null ? dressed.hitMoment : 0.42f);
    }

    private void Start()
    {
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (hud == null && showBossBar) hud = FindAnyObjectByType<LampHUD>();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || player == null) return;

        if (state == EnemyState.Dead)
        {
            // A model with a death clip falls by itself.
            if (model == null || model.runtimeAnimatorController == null)
            {
                visualHolder.localRotation = Quaternion.RotateTowards(
                    visualHolder.localRotation, Quaternion.Euler(-90f, 0f, 0f), 220f * dt);
            }

            UpdateFeedback();
            return;
        }

        stateTime += dt;
        if (Time.time - poiseHitAt > poiseRegenDelay) poise = Mathf.Min(maxPoise, poise + poiseRegen * dt);

        Vector3 toPlayer = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
        float distance = toPlayer.magnitude;
        Vector3 velocity = Vector3.zero;

        switch (state)
        {
            case EnemyState.Idle:
                if (!player.IsDead && distance <= aggroRange) Aggro();
                break;

            case EnemyState.Chase:
                if (player.IsDead || distance > leashRange)
                {
                    Enter(EnemyState.Idle);
                    SetBossBar(false);
                    break;
                }
                Face(toPlayer, dt);
                if (Time.time < staresUntil) break;            // It screams first.
                if (distance > attackRange * 0.9f) velocity = transform.forward * moveSpeed;
                else if (Time.time >= readyAt && Vector3.Angle(transform.forward, toPlayer) < 35f) StartAttack();
                break;

            case EnemyState.Windup:
                if (stateTime < windup - trackingLockTime) Face(toPlayer, dt);
                if (stateTime >= windup)
                {
                    swingConnected = false;
                    Enter(EnemyState.Attack);
                }
                break;

            case EnemyState.Attack:
                if (!motion.HasSteps && distance > 1.2f) velocity = transform.forward * (attack.lunge / attack.active);
                TryHitPlayer();
                // A parry inside TryHitPlayer may have already staggered us.
                if (state == EnemyState.Attack && stateTime >= attack.active) Enter(EnemyState.Recovery);
                break;

            case EnemyState.Recovery:
                // Mid-string: turn, then swing again early if the player is still in reach.
                if (comboLeft > 0 && stateTime >= attack.recovery * 0.3f && !player.IsDead)
                {
                    Face(toPlayer, dt * 1.5f);
                    if (stateTime >= attack.recovery * 0.45f && distance <= attack.reach + 0.8f)
                    {
                        comboLeft--;
                        BeginSwing(swing + 1, 0.72f);
                        break;
                    }
                }

                if (stateTime >= attack.recovery)
                {
                    readyAt = Time.time + attackCooldown;
                    Enter(EnemyState.Chase);
                }
                break;

            case EnemyState.Stagger:
                if (stateTime >= stateDuration)
                {
                    poise = maxPoise;
                    Enter(EnemyState.Chase);
                }
                break;
        }

        bool swinging = state == EnemyState.Windup || state == EnemyState.Attack || state == EnemyState.Recovery;
        if (swinging && motion.TakeStep(out float metres) && (metres < 0f || distance > 1.2f)) velocity = transform.forward * (metres / Mathf.Max(0.0001f, dt));
        Move(velocity, dt);
        UpdateFeedback();
    }

    // ---------------- Behaviour ----------------

    private void Enter(EnemyState next)
    {
        state = next;
        stateTime = 0f;
    }

    private float staresUntil;

    private void Aggro()
    {
        // Seen from afar it announces itself. Struck, or with him already in reach, it has no time for that.
        if (state == EnemyState.Idle && player != null && (player.transform.position - transform.position).sqrMagnitude > 36f)
        {
            float seconds = motion.Scream();
            staresUntil = Time.time + seconds;
            if (seconds > 0f) WorldSound.At("tell", transform.position + Vector3.up * 1.6f, 0.8f, UnityEngine.Random.Range(0.72f, 0.9f));
        }

        Enter(EnemyState.Chase);
        SetBossBar(true);
    }

    private void StartAttack()
    {
        comboLeft = UnityEngine.Random.Range(0, maxCombo);
        BeginSwing(0, 1f);
    }

    private void BeginSwing(int index, float pace)
    {
        swing = index;
        // A string ends on its heavy, so the last hit is the one worth punishing.
        bool heavy = UnityEngine.Random.value < crushChance && (comboLeft == 0 || index > 0);
        if (heavy) comboLeft = 0;
        attack = heavy ? crush : slash;
        windup = attack.windup * pace + (heavy ? UnityEngine.Random.value * hold : 0f);
        Enter(EnemyState.Windup);
    }

    private void Face(Vector3 direction, float dt)
    {
        if (direction.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(direction), turnRate * dt);
    }

    private void Move(Vector3 velocity, float dt)
    {
        verticalVelocity = body.isGrounded ? -4f : Mathf.Max(verticalVelocity + gravity * dt, -30f);
        body.Move((velocity + knockbackVelocity + Vector3.up * verticalVelocity) * dt);
        knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, knockbackFriction * dt);
    }

    private void TryHitPlayer()
    {
        if (swingConnected) return;

        Vector3 offset = player.transform.position - transform.position;
        Vector3 flat = Vector3.ProjectOnPlane(offset, Vector3.up);
        if (Mathf.Abs(offset.y) > 2f || flat.magnitude > attack.reach ||
            Vector3.Angle(transform.forward, flat) > attack.halfAngle) return;

        Vector3 eye = transform.position + Vector3.up * 1.3f;
        Vector3 chest = player.transform.position + Vector3.up * (1.1f * player.FormScale);
        if (Physics.Linecast(eye, chest, out RaycastHit wall, sightBlockers, QueryTriggerInteraction.Ignore) &&
            !wall.transform.IsChildOf(player.transform) && !wall.transform.IsChildOf(transform)) return;

        DamageInfo info = new DamageInfo
        {
            Damage = attack.damage,
            PoiseDamage = attack.isHeavy ? 100f : 10f,
            Knockback = attack.knockback,
            IsHeavy = attack.isHeavy,
            Point = Vector3.Lerp(eye, chest, 0.8f),
            Direction = flat.normalized,
            Source = transform
        };
        // Stays armed while the player is invulnerable: i-frames must cover the whole swing.
        if (player.TakeDamage(info))
        {
            swingConnected = true;
            CombatVfxKit.Impact(info.Point, info.Direction, attack.isHeavy, MotionColor);
        }
    }

    // ---------------- Damage ----------------

    public bool TakeDamage(DamageInfo info)
    {
        if (state == EnemyState.Dead) return false;

        health = Mathf.Max(0f, health - info.Damage);
        flashUntil = Time.unscaledTime + 0.1f;
        lastHit = info;
        knockbackVelocity = info.Direction * info.Knockback;
        HealthChanged?.Invoke(HealthNormalized);
        if (bossBarVisible) hud.SetBossHealth(health);

        if (health <= 0f)
        {
            Die();
            return true;
        }

        poise -= info.PoiseDamage;
        poiseHitAt = Time.time;

        staresUntil = 0f;
        if (state == EnemyState.Idle) Aggro();
        if (state != EnemyState.Stagger && (poise <= 0f || (info.IsHeavy && heavyAlwaysStaggers)))
            Stagger(staggerDuration);
        return true;
    }

    public void OnParried()
    {
        if (state != EnemyState.Dead) Stagger(parriedDuration);
    }

    private void Stagger(float duration)
    {
        poise = 0f;
        comboLeft = 0;
        stateDuration = duration;
        Enter(EnemyState.Stagger);
    }

    private void Die()
    {
        Enter(EnemyState.Dead);
        body.enabled = false; // also releases the player's lock-on
        SetBossBar(false);
        CombatVfxKit.Impact(lastHit.Point, lastHit.Direction, true, MotionColor);
        Hitstop.Request(0.12f);
        Died?.Invoke();
        Destroy(gameObject, 12f);   // Bodies used to stay, each with a light, for the whole session.
    }

    [ContextMenu("Test/Respawn")]
    public void Respawn()
    {
        if (!Application.isPlaying) return;
        if (state == EnemyState.Dead) return;   // The body is already on its way out.
        body.enabled = false;
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        body.enabled = true;
        visualHolder.localRotation = Quaternion.identity;
        health = maxHealth;
        poise = maxPoise;
        knockbackVelocity = Vector3.zero;
        SetBossBar(false);
        Enter(EnemyState.Idle);
        HealthChanged?.Invoke(1f);
    }

    private void SetBossBar(bool visible)
    {
        if (!showBossBar || hud == null || visible == bossBarVisible) return;
        bossBarVisible = visible;
        if (visible)
        {
            hud.ShowBoss(bossName, maxHealth);
            hud.SetBossHealth(health);
        }
        else hud.HideBoss();
    }

    // ---------------- Visuals ----------------

    private void BuildVisuals()
    {
        if (visualHolder == null)
        {
            visualHolder = new GameObject("Visual").transform;
            visualHolder.SetParent(transform, false);
        }

        if (profile != null)
        {
            dressed = CharacterModelLibrary.Dress(visualHolder, profile.Id, profile.Height);
            model = visualHolder.GetComponentInChildren<Animator>();
        }

        if (visualHolder.GetComponentInChildren<Renderer>() == null)
        {
            CreatePart(PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.85f, 0.95f, 0.85f));
            CreatePart(PrimitiveType.Cube, new Vector3(0.6f, 1.1f, 0.55f), new Vector3(0.09f, 0.09f, 1.3f));
            CreatePart(PrimitiveType.Cube, new Vector3(0f, 1.55f, 0.38f), new Vector3(0.5f, 0.1f, 0.12f));
            if (profile != null) visualHolder.localScale = new Vector3(profile.Radius / 0.42f, profile.Height / 1.9f, profile.Radius / 0.42f);
        }
        // Meshes added beside the holder (the slice builder does this) must pulse and fall too.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child != visualHolder && child.GetComponentInChildren<Renderer>() != null)
                child.SetParent(visualHolder, true);
        }
        CacheGlowSlots();

        GameObject glow = new GameObject("TelegraphLight");
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = new Vector3(0f, 1.5f, 0.8f);
        telegraphLight = glow.AddComponent<Light>();
        telegraphLight.type = LightType.Point;
        telegraphLight.range = 4f;
        telegraphLight.enabled = false;
    }

    private void CreatePart(PrimitiveType type, Vector3 position, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Collider partCollider = part.GetComponent<Collider>();
        partCollider.enabled = false;
        Destroy(partCollider);
        part.layer = gameObject.layer;
        part.transform.SetParent(visualHolder, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
    }

    private void CacheGlowSlots()
    {
        foreach (Renderer part in visualHolder.GetComponentsInChildren<Renderer>())
        {
            // Instances, so enabling emission never edits the shared material asset.
            Material[] materials = part.materials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (!material.HasProperty(EmissionId)) continue;

                Color baseEmission = material.IsKeywordEnabled(EmissionKeyword)
                    ? material.GetColor(EmissionId)
                    : Color.black;
                material.SetColor(EmissionId, baseEmission);
                material.EnableKeyword(EmissionKeyword);
                glowSlots.Add(new GlowSlot(part, i, material, baseEmission));
            }
        }
    }

    private void OnDestroy()
    {
        foreach (GlowSlot slot in glowSlots)
        {
            if (slot.Material != null) Destroy(slot.Material);
        }
    }

    private void UpdateFeedback()
    {
        // It has one light, and that light says everything: it swells before a blow, whitens for the parry, gutters when it
        // staggers. The body itself only warms for an instant where it is struck; it never turns into a coloured shape.
        bool flashing = Time.unscaledTime < flashUntil;
        bool winding = state == EnemyState.Windup;
        bool staggered = state == EnemyState.Stagger;
        float progress = winding ? Mathf.Clamp01(stateTime / windup) : 0f;
        bool finalBeat = winding && windup - stateTime <= 0.16f;   // The parry cue.
        float swell = winding ? (finalBeat ? 5f : Mathf.Lerp(1f, 3f, progress)) : staggered ? 0.35f + 0.25f * Mathf.Sin(stateTime * 23f) : 1f;

        telegraphLight.enabled = winding;
        if (winding)
        {
            telegraphLight.color = finalBeat ? new Color(1f, 0.86f, 0.62f) : attack.telegraph;
            telegraphLight.intensity = finalBeat ? 2.2f : Mathf.Lerp(0.3f, 1.4f, progress);      // Seen at once, but it must not hide the blow.
        }

        bool active = flashing || winding || staggered;
        if (!active && !glowing) return;
        glowing = active;

        Color struck = flashing ? new Color(0.16f, 0.10f, 0.055f) : Color.black;
        Color heat = attack != null && winding ? attack.telegraph * (finalBeat ? 0.35f : 0.12f * progress) : Color.black;
        foreach (GlowSlot slot in glowSlots)
        {
            if (!active)
            {
                slot.Renderer.SetPropertyBlock(null, slot.Index);
                continue;
            }

            bool light = slot.BaseEmission.maxColorComponent > 0.01f;
            block.SetColor(EmissionId, light ? slot.BaseEmission * swell : struck + (dressed == null ? heat : Color.black));
            slot.Renderer.SetPropertyBlock(block, slot.Index);
        }
    }
}
