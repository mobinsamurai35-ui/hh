using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Souls-style story boss. Set bossId to auctioneer, latch, appraiser or king.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class StoryBossAI : MonoBehaviour, IDamageable, IParryable, IHealthBarSource, ISlowable, IMotionSource
{
    private enum State { Idle, Chase, Windup, Strike, Recover, Stagger, Transition, Dead }

    private enum Kind { Swipe, Lunge, Bolt, Spread, Slam }

    private sealed class Attack
    {
        public string Name;
        public Kind Kind;
        public float Windup;
        public float Active;
        public float Recovery;
        public float Damage;
        public float MinRange;
        public float MaxRange;

        public bool Parryable => Kind == Kind.Swipe || Kind == Kind.Lunge;
    }

    [Header("Identity")]
    [Tooltip("auctioneer, latch, appraiser or king")]
    [SerializeField] private string bossId = "appraiser";

    [Header("Combat")]
    [Tooltip("Distance at which the fight starts and the boss bar appears.")]
    [SerializeField] private float aggroRange = 18f;
    [Tooltip("The boss gives up and goes home when the player is this far from its spawn point.")]
    [SerializeField] private float leashRange = 65f;
    [SerializeField] private float maxPoise = 90f;
    [SerializeField] private float poiseStaggerTime = 2.5f;
    [SerializeField] private float parryStaggerTime = 1.8f;
    [SerializeField] private float hoverHeight = 1f;

    [Header("References (found automatically)")]
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private LampHUD hud;

    private readonly List<Attack> attacks = new List<Attack>();

    private CharacterController controller;
    private Attack current;
    private GameObject telegraph;
    private State state;
    private Color color;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private float maxHealth;
    private float health;
    private float moveSpeed;
    private float poise;
    private float poiseResetAt;
    private float stateTime;
    private float staggerTime;
    private float nextAttackAt;
    private float verticalVelocity;
    private float slowMultiplier = 1f;
    private float slowUntil;
    private float shockRadius = -1f;
    private float shockDamage;
    private bool struck;
    private bool phaseTwo;
    private int shotsFired;

    public event Action PhaseTwoTriggered;
    public event Action<StoryBossAI> BossDefeated;
    public event Action<string, float, bool> AttackTelegraphed;   // (name, windup, parryable)
    public event Action<Vector3, float> ShockwaveFired;           // (center, max radius)

    public string DisplayName { get; private set; }
    public float HealthNormalized => maxHealth > 0f ? health / maxHealth : 0f;
    public Vector3 HealthBarAnchor => transform.position + Vector3.up * (controller != null
        ? controller.center.y + controller.height * 0.5f + 0.4f
        : 3.4f);

    // ---- IMotionSource: read by CombatMotion.

    public MotionPhase Phase
    {
        get
        {
            switch (state)
            {
                case State.Windup: return MotionPhase.Windup;
                case State.Strike: return MotionPhase.Strike;
                case State.Recover: return MotionPhase.Recover;
                case State.Stagger: return MotionPhase.Hit;
                case State.Transition: return MotionPhase.Guard;
                case State.Dead: return MotionPhase.Dead;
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
                case State.Windup: return Mathf.Clamp01(stateTime / current.Windup);
                case State.Strike: return Mathf.Clamp01(stateTime / current.Active);
                case State.Recover: return Mathf.Clamp01(stateTime / current.Recovery);
                case State.Stagger: return Mathf.Clamp01(stateTime / Mathf.Max(0.05f, staggerTime));
                default: return 0f;
            }
        }
    }

    public bool IsHeavyMove => current != null && (current.Kind == Kind.Lunge || current.Kind == Kind.Slam);
    public int MoveVariant => attackCount;
    public Transform MotionRoot => visual;
    public Color MotionColor => color;

    private Transform visual;
    private int attackCount;

    private float Pace => (phaseTwo ? 1.3f : 1f) * (Time.time < slowUntil ? slowMultiplier : 1f);

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0)
        {
            gameObject.layer = enemyLayer;
        }

        Configure(bossId);
        BuildFallbackVisual();
    }

    private void Start()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
        }

        if (hud == null)
        {
            hud = FindAnyObjectByType<LampHUD>();
        }

        if (player != null)
        {
            player.Died += ResetFight;
        }
    }

    private void OnDestroy()
    {
        if (player != null)
        {
            player.Died -= ResetFight;
        }

        ClearTelegraph();
    }

    /// <summary>Chooses the boss profile and restores full health.</summary>
    public void Configure(string id)
    {
        bossId = string.IsNullOrEmpty(id) ? "appraiser" : id.ToLowerInvariant();
        attacks.Clear();
        Add("Swipe", Kind.Swipe, 0.65f, 0.2f, 0.8f, 18f, 0f, 3.5f);

        if (bossId == "auctioneer")
        {
            DisplayName = "THE AUCTIONEER";
            maxHealth = 450f;
            moveSpeed = 3.5f;
            color = new Color(0.95f, 0.75f, 0.3f);
            Add("Opening Bid", Kind.Bolt, 0.8f, 0.5f, 0.8f, 16f, 4f, 20f);
            Add("Sold", Kind.Slam, 1.1f, 0.3f, 1.2f, 22f, 0f, 6f);
        }
        else if (bossId == "latch")
        {
            DisplayName = "MADAME LATCH";
            maxHealth = 620f;
            moveSpeed = 5.5f;
            color = new Color(0.74f, 0.70f, 0.62f);
            Add("Snap Shut", Kind.Lunge, 0.55f, 0.35f, 0.9f, 22f, 3f, 10f);
            Add("Three Keys", Kind.Bolt, 0.6f, 0.6f, 0.7f, 11f, 5f, 22f);
        }
        else if (bossId == "king")
        {
            // The most dark matter ever carried by one body. Slow, because everything he does is heavy.
            DisplayName = "THE HEAVIEST KING";
            maxHealth = 1500f;
            moveSpeed = 3.6f;
            color = new Color(0.72f, 0.20f, 0.12f);
            Add("Kneel", Kind.Slam, 1.15f, 0.3f, 1.3f, 32f, 0f, 9f);
            Add("Royal Weight", Kind.Lunge, 0.85f, 0.35f, 1.1f, 30f, 4f, 12f);
            Add("Black Tithe", Kind.Spread, 0.9f, 0.25f, 0.9f, 17f, 6f, 26f);
        }
        else
        {
            DisplayName = "THE APPRAISER";
            maxHealth = 850f;
            moveSpeed = 4f;
            color = new Color(0.6f, 0.45f, 1f);
            Add("Fine Print", Kind.Lunge, 0.75f, 0.35f, 1f, 24f, 3f, 10f);
            Add("Valuation", Kind.Bolt, 0.75f, 0.2f, 0.8f, 16f, 5f, 22f);
        }

        health = maxHealth;
    }

    private void Add(string attackName, Kind kind, float windup, float active, float recovery, float damage,
        float minRange, float maxRange)
    {
        attacks.Add(new Attack
        {
            Name = attackName,
            Kind = kind,
            Windup = windup,
            Active = active,
            Recovery = recovery,
            Damage = damage,
            MinRange = minRange,
            MaxRange = maxRange
        });
    }

    private void BuildFallbackVisual()
    {
        bool placedByHand = GetComponentInChildren<Renderer>() != null;
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.gameObject.layer = gameObject.layer;
        if (placedByHand)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child != visual) child.SetParent(visual, true);
            }

            CombatMotion.Attach(gameObject);
            return;
        }

        controller.height = 3f;
        controller.radius = 0.7f;
        controller.center = Vector3.up * 1.5f;

        CharacterModel model = CharacterModelLibrary.Dress(visual, bossId, 3f);
        CombatMotion.Attach(gameObject, model != null ? model.hitMoment : 0.42f);
        if (model != null) return;

        GameObject torso = CombatVfx.CreateOrb(visual, Vector3.up * 1.5f, 1f, color * 0.25f);
        torso.transform.localScale = new Vector3(1.4f, 3f, 1.1f);
        CombatVfx.CreateOrb(visual, new Vector3(0f, 2.4f, 0.55f), 0.3f, Color.white * 0.6f);
    }

    private void Update()
    {
        if (state == State.Dead || player == null || Time.timeScale <= 0f)
        {
            return;
        }

        stateTime += Time.deltaTime * Pace;
        if (Time.time >= poiseResetAt)
        {
            poise = 0f;
        }

        Vector3 toPlayer = player.transform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        Vector3 velocity = Vector3.zero;

        if (state != State.Idle && (player.transform.position - spawnPosition).sqrMagnitude > leashRange * leashRange)
        {
            ResetFight();
            return;
        }

        switch (state)
        {
            case State.Idle:
                if (!player.IsDead && distance <= aggroRange)
                {
                    Engage();
                }

                break;
            case State.Chase:
                Face(toPlayer, 360f);
                if (distance > 2.5f)
                {
                    velocity = toPlayer.normalized * (moveSpeed * Pace);
                }

                if (Time.time >= nextAttackAt && !player.IsDead)
                {
                    ChooseAttack(distance);
                }

                break;
            case State.Windup:
                if (stateTime < current.Windup * 0.75f)
                {
                    Face(toPlayer, 300f);   // Tracking stops late so a dodge can work.
                }

                if (telegraph != null)
                {
                    telegraph.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 0.9f, stateTime / current.Windup);
                }

                if (stateTime >= current.Windup)
                {
                    BeginStrike();
                }

                break;
            case State.Strike:
                velocity = TickStrike(distance, toPlayer);
                break;
            case State.Recover:
                if (stateTime >= current.Recovery)
                {
                    Enter(State.Chase);
                    nextAttackAt = Time.time + (phaseTwo ? 0.4f : 1f);
                }

                break;
            case State.Stagger:
                if (stateTime >= staggerTime)
                {
                    Enter(State.Chase);
                }

                break;
            case State.Transition:
                if (stateTime >= 2f)
                {
                    Enter(State.Chase);
                }

                break;
        }

        Move(velocity);
        TickShockwave();
    }

    private void Engage()
    {
        Enter(State.Chase);
        nextAttackAt = Time.time + 1f;
        if (hud != null)
        {
            hud.ShowBoss(DisplayName, maxHealth);
            hud.SetBossHealth(health);
        }
    }

    private void Enter(State next)
    {
        state = next;
        stateTime = 0f;
        if (next != State.Windup)
        {
            ClearTelegraph();
        }
    }

    private void ChooseAttack(float distance)
    {
        List<Attack> usable = attacks.FindAll(a => distance >= a.MinRange && distance <= a.MaxRange);
        if (usable.Count == 0)
        {
            return;
        }

        current = usable[UnityEngine.Random.Range(0, usable.Count)];
        Enter(State.Windup);

        // Gold can be parried. Red must be dodged.
        Color cue = current.Parryable ? new Color(1f, 0.8f, 0.15f) : new Color(1f, 0.32f, 0.07f);
        telegraph = CombatVfx.CreateOrb(transform, Vector3.up * (controller.height + 0.6f), 0.2f, cue);
        CombatVfx.Ripple(transform.position + Vector3.up * 0.15f, 3.5f, 0.8f, cue, current.Windup / Pace);
        AttackTelegraphed?.Invoke(current.Name, current.Windup / Pace, current.Parryable);
    }

    private void BeginStrike()
    {
        Enter(State.Strike);
        struck = false;
        shotsFired = 0;
        attackCount++;

        if (current.Kind == Kind.Spread)
        {
            for (int angle = -18; angle <= 18; angle += 18)
            {
                FireBolt(Quaternion.Euler(0f, angle, 0f));
            }
        }
        else if (current.Kind == Kind.Slam)
        {
            float maxRadius = phaseTwo ? 14f : 8f;
            shockRadius = 0.5f;
            shockDamage = current.Damage;
            CombatVfx.Ripple(transform.position + Vector3.up * 0.2f, 0.5f, maxRadius, color, (maxRadius - 0.5f) / 12f);
            CombatVfxKit.Slam(transform.position + Vector3.up * 0.1f, maxRadius * 0.6f, color);
            CombatUtility.Shake(0.25f, 0.35f);
            ShockwaveFired?.Invoke(transform.position, maxRadius);
        }
    }

    private Vector3 TickStrike(float distance, Vector3 toPlayer)
    {
        Vector3 velocity = Vector3.zero;
        if (current.Kind == Kind.Lunge && distance > 1.6f)
        {
            velocity = transform.forward * 16f;
        }

        if (current.Parryable && !struck && distance <= (current.Kind == Kind.Lunge ? 2.2f : 3.5f) &&
            Vector3.Angle(transform.forward, toPlayer) <= 70f &&
            CombatUtility.HasLineOfSight(CombatUtility.Center(transform), CombatUtility.Center(player.transform), 1))
        {
            struck = true;
            HitPlayer(current.Damage, current.Kind == Kind.Lunge, transform.forward, transform);
        }

        // A parry inside HitPlayer may already have changed the state.
        if (state != State.Strike)
        {
            return Vector3.zero;
        }

        if (current.Kind == Kind.Bolt && shotsFired < (bossId == "latch" ? 3 : 1) &&
            stateTime >= shotsFired * 0.2f)
        {
            shotsFired++;
            FireBolt(Quaternion.identity);
        }

        if (stateTime >= current.Active)
        {
            Enter(State.Recover);
        }

        return velocity;
    }

    private void HitPlayer(float damage, bool heavy, Vector3 direction, Transform source)
    {
        player.TakeDamage(new DamageInfo
        {
            Damage = damage,
            PoiseDamage = damage,
            Knockback = heavy ? 9f : 4f,
            IsHeavy = heavy,
            Point = CombatUtility.Center(player.transform),
            Direction = direction,
            Source = source
        });
    }

    private void FireBolt(Quaternion spread)
    {
        Vector3 origin = CombatUtility.Center(transform) + transform.forward * (controller.radius + 0.4f);
        Vector3 direction = CombatUtility.Center(player.transform) - origin;
        ProjectileSpec spec = ProjectileSpec.Create(18f, current.Damage, 1 << player.gameObject.layer, color);
        spec.Radius = 0.3f;
        Projectile3D.Spawn(spec, origin, spread * direction, transform);
    }

    private void TickShockwave()
    {
        if (shockRadius < 0f)
        {
            return;
        }

        float previous = shockRadius;
        shockRadius += 12f * Time.deltaTime;

        Vector3 offset = player.transform.position - transform.position;
        float height = offset.y;
        offset.y = 0f;
        float distance = offset.magnitude;

        if (distance > previous - 0.5f && distance <= shockRadius && Mathf.Abs(height) < 2f)
        {
            shockRadius = -1f;
            HitPlayer(shockDamage, true, offset.normalized, null);
            return;
        }

        if (shockRadius >= (phaseTwo ? 14f : 8f))
        {
            shockRadius = -1f;
        }
    }

    private void Face(Vector3 direction, float speed)
    {
        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), speed * Time.deltaTime);
        }
    }

    private void Move(Vector3 velocity)
    {
        // Awakened form hovers, then drops while recovering or staggered to leave an opening.
        bool hovering = phaseTwo && state != State.Stagger && state != State.Recover;
        if (hovering && Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down,
                out RaycastHit ground, 20f, 1, QueryTriggerInteraction.Ignore))
        {
            verticalVelocity = (ground.point.y + hoverHeight - transform.position.y) * 4f;
        }
        else
        {
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity - 20f * Time.deltaTime;
        }

        if (controller.enabled)
        {
            controller.Move((velocity + Vector3.up * verticalVelocity) * Time.deltaTime);
        }
    }

    public bool TakeDamage(DamageInfo info)
    {
        if (state == State.Dead || state == State.Transition)
        {
            return false;
        }

        if (state == State.Idle)
        {
            Engage();
        }

        float damage = Mathf.Max(0f, info.Damage) * (state == State.Stagger ? 1.25f : 1f);
        health = Mathf.Max(0f, health - damage);
        if (hud != null)
        {
            hud.SetBossHealth(health);
        }

        if (health <= 0f)
        {
            Die();
            return true;
        }

        if (!phaseTwo && (bossId == "appraiser" || bossId == "king") && health <= maxHealth * 0.5f)
        {
            StartPhaseTwo();
            return true;
        }

        if (state != State.Stagger)
        {
            poise += info.PoiseDamage;
            poiseResetAt = Time.time + 4f;
            if (poise >= maxPoise)
            {
                Stagger(poiseStaggerTime);
            }
        }

        return true;
    }

    public void OnParried()
    {
        if (state == State.Strike && current != null && current.Parryable)
        {
            Stagger(parryStaggerTime);
        }
    }

    public void ApplySlow(float speedMultiplier, float duration)
    {
        slowMultiplier = Mathf.Clamp(speedMultiplier, 0.5f, 1f);   // Bosses resist snares.
        slowUntil = Time.time + duration;
    }

    private void Stagger(float duration)
    {
        poise = 0f;
        staggerTime = duration;
        Enter(State.Stagger);
        CombatVfx.Ripple(HealthBarAnchor, 1.5f, 0.2f, Color.white, 0.4f);
        Hitstop.Request(0.1f);
    }

    private void StartPhaseTwo()
    {
        phaseTwo = true;
        poise = 0f;
        shockRadius = -1f;
        bool isKing = bossId == "king";
        DisplayName = isKing ? "THE KING, UNWEIGHED" : "THE APPRAISER, UNPRICED";
        Enter(State.Transition);
        Add(isKing ? "Eclipse" : "Counter-Offer", Kind.Spread, 0.8f, 0.2f, 0.7f, 15f, 4f, 24f);
        Add(isKing ? "The City Falls In" : "Final Notice", Kind.Slam, 1f, 0.3f, 1.1f, 28f, 0f, 9f);

        if (hud != null)
        {
            hud.ShowBoss(DisplayName, maxHealth);
            hud.SetBossHealth(health);
        }

        CombatVfx.Ripple(transform.position + Vector3.up * 0.2f, 0.5f, 10f, color, 1.2f);
        CombatVfxKit.Slam(transform.position + Vector3.up * 0.1f, 8f, color);
        CombatUtility.Shake(0.3f, 0.8f);
        PhaseTwoTriggered?.Invoke();
    }

    private void Die()
    {
        Enter(State.Dead);
        shockRadius = -1f;
        controller.enabled = false;
        if (hud != null)
        {
            hud.HideBoss();
        }

        BossDefeated?.Invoke(this);
        Destroy(gameObject, 3f);
    }

    private void ResetFight()
    {
        if (state == State.Dead || state == State.Idle)
        {
            return;
        }

        controller.enabled = false;
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        controller.enabled = true;
        phaseTwo = false;
        poise = 0f;
        shockRadius = -1f;
        Configure(bossId);
        Enter(State.Idle);
        if (hud != null)
        {
            hud.HideBoss();
        }
    }

    private void ClearTelegraph()
    {
        if (telegraph != null)
        {
            Destroy(telegraph);
            telegraph = null;
        }
    }
}
