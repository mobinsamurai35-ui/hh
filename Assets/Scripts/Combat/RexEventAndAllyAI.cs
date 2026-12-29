using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Rex's Nanite Breach event. Locked until player level 5, then boss fight, truce and ally.
/// Put it on an empty object at the breach location.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class RexEventAndAllyAI : MonoBehaviour, IDamageable, IParryable, IHealthBarSource, ISlowable
{
    public enum RexState { Locked, Available, Hostile, Truce, Ally }

    private enum Move { Chase, Windup, Strike, Recover }

    public const int UnlockLevel = 5;

    [Header("Progression")]
    [Tooltip("Call SetPlayerLevel from your XP system. This is the starting value.")]
    [SerializeField, Min(1)] private int playerLevel = 1;
    [Tooltip("Each level above 1 adds 20% ally damage. Big Fat Sword unlocks at 2.")]
    [SerializeField, Range(1, 5)] private int rexBondLevel = 1;

    [Header("Boss Fight")]
    [SerializeField] private float maxHealth = 600f;
    [SerializeField] private float breachTriggerRadius = 4f;
    [SerializeField] private float truceDuration = 4f;
    [Tooltip("Turn off if your cutscene will call JoinAsAlly itself.")]
    [SerializeField] private bool autoJoinAfterTruce = true;

    [Header("Ally")]
    [SerializeField] private float followDistance = 4.5f;
    [SerializeField] private float targetRadius = 40f;
    [SerializeField] private float cannonDamage = 14f;
    [SerializeField] private float swordDamage = 22f;
    [SerializeField] private Key followToggleKey = Key.X;

    [Header("References (found automatically)")]
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private MinimalUltimatrixHUD hud;

    private const float TruceFloor = 0.35f;

    private static readonly Color Orange = new Color(1f, 0.45f, 0.05f);
    private static readonly Color Cyan = new Color(0.1f, 0.85f, 1f);

    private static readonly string[] Banter =
    {
        "So that watch does everything except come with instructions?",
        "I've got the big metal fists. You keep the glowy stuff.",
        "Next breach, lunch is on you.",
        "Still standing? Good. I hate doing this solo."
    };

    private CharacterController controller;
    private Renderer[] bodyRenderers;
    private Transform breach;
    private Light breachLight;
    private LineRenderer[] breachRings;
    private Transform[] shards;
    private Transform target;
    private GameObject telegraph;
    private Vector3 home;
    private Move move;
    private float health;
    private float moveTime;
    private float recoverTime;
    private float nextAttackAt;
    private float nextScanAt;
    private float nextBanterAt;
    private float joinAt;
    private float verticalVelocity;
    private float slowUntil;
    private float slowMultiplier = 1f;
    private int shotsFired;
    private bool useCannon;
    private bool struck;

    public event Action<RexState> StateChanged;
    public event Action TruceTriggered;
    public event Action<string> BanterSpoken;
    public event Action<bool> FollowModeChanged;     // true = holding position
    public event Action<Vector3> BigFatSwordSlashed;

    public RexState State { get; private set; }
    public bool IsHolding { get; private set; }
    public int RexBondLevel => rexBondLevel;
    public float HealthNormalized => maxHealth > 0f ? health / maxHealth : 0f;
    public Vector3 HealthBarAnchor => transform.position + Vector3.up * 2.5f;

    private float BondMultiplier => 1f + 0.2f * (rexBondLevel - 1);
    private float Pace => Time.time < slowUntil ? slowMultiplier : 1f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.45f;
        controller.center = Vector3.up;
        home = transform.position;
        health = maxHealth;

        if (GetComponentInChildren<Renderer>() == null)
        {
            // Rex Salazar art model (original stylized build); energy-orb stand-in only if the model is missing.
            if (CharacterArtLibrary.AttachNpcModel(transform, "Rex", Orange, 1f) == null)
            {
                GameObject torso = CombatVfx.CreateOrb(transform, Vector3.up, 1f, new Color(0.2f, 0.05f, 0.04f));
                torso.transform.localScale = new Vector3(0.8f, 2f, 0.65f);
                CombatVfx.CreateOrb(transform, new Vector3(-0.6f, 0.9f, 0.1f), 0.5f, Orange * 0.4f);
                CombatVfx.CreateOrb(transform, new Vector3(0.6f, 0.9f, 0.1f), 0.5f, Orange * 0.4f);
            }
        }

        bodyRenderers = GetComponentsInChildren<Renderer>(true);
        BuildBreach();
    }

    private void Start()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
        }

        if (hud == null)
        {
            hud = FindAnyObjectByType<MinimalUltimatrixHUD>();
        }

        if (player != null)
        {
            player.Died += OnPlayerDied;
        }

        SetState(playerLevel >= UnlockLevel ? RexState.Available : RexState.Locked);
        IsReady = true;
    }

    public bool IsReady { get; private set; }

    /// <summary>For save loading. An ally stays an ally only if the level lock is met.</summary>
    public void RestoreState(RexState saved, bool holding, int level)
    {
        if (!IsReady)
        {
            return;
        }

        playerLevel = Mathf.Max(1, level);
        health = maxHealth;
        bool unlocked = playerLevel >= UnlockLevel;
        bool wasAlly = unlocked && (saved == RexState.Ally || saved == RexState.Truce);
        IsHolding = wasAlly && holding;
        nextBanterAt = Time.time + 20f;

        if (hud != null && State == RexState.Hostile)
        {
            hud.HideBoss();
        }

        SetState(wasAlly ? RexState.Ally : unlocked ? RexState.Available : RexState.Locked);
    }

    private void OnDestroy()
    {
        if (player != null)
        {
            player.Died -= OnPlayerDied;
        }

        if (breach != null)
        {
            Destroy(breach.gameObject);
        }

        ClearTelegraph();
    }

    public void SetPlayerLevel(int level)
    {
        playerLevel = Mathf.Max(1, level);
        if (controller == null)
        {
            return;   // Called before Awake: Start applies the level.
        }

        if (State == RexState.Locked && playerLevel >= UnlockLevel)
        {
            SetState(RexState.Available);
        }
        else if (State == RexState.Available && playerLevel < UnlockLevel)
        {
            SetState(RexState.Locked);
        }
    }

    public void SetBondLevel(int level)
    {
        rexBondLevel = Mathf.Clamp(level, 1, 5);
    }

    public bool StartEncounter()
    {
        if (State != RexState.Available || playerLevel < UnlockLevel || player == null)
        {
            return false;
        }

        health = maxHealth;
        move = Move.Chase;
        nextAttackAt = Time.time + 1.5f;
        SetState(RexState.Hostile);
        if (hud != null)
        {
            hud.ShowBoss("REX", maxHealth);
        }

        return true;
    }

    /// <summary>Only valid after the truce, so the level lock cannot be skipped.</summary>
    public bool JoinAsAlly()
    {
        if (State != RexState.Truce)
        {
            return false;
        }

        nextBanterAt = Time.time + 12f;
        SetState(RexState.Ally);
        Say("Alright, truce. Try to keep up.");
        return true;
    }

    private void SetState(RexState next)
    {
        State = next;
        bool present = next == RexState.Hostile || next == RexState.Truce || next == RexState.Ally;
        controller.enabled = present;
        foreach (Renderer item in bodyRenderers)
        {
            if (item != null)
            {
                item.enabled = present;
            }
        }

        // Ally sits on the Player layer: no friendly fire and no camera collision.
        int layer = LayerMask.NameToLayer(next == RexState.Hostile ? "Enemy" : "Player");
        gameObject.layer = layer >= 0 ? layer : 0;

        // Tag scanners should only see Rex while he is hostile.
        try
        {
            gameObject.tag = next == RexState.Hostile ? "Enemy" : "Untagged";
        }
        catch (UnityException)
        {
            Debug.LogWarning("Add an 'Enemy' tag in Project Settings > Tags and Layers.", this);
        }

        if (present && next != RexState.Hostile && player != null)
        {
            CharacterController playerBody = player.GetComponent<CharacterController>();
            if (playerBody != null && playerBody.enabled)
            {
                Physics.IgnoreCollision(controller, playerBody, true);
            }
        }

        ClearTelegraph();
        ApplyBreachLook();
        StateChanged?.Invoke(next);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }

        AnimateBreach();
        if (player == null)
        {
            return;
        }

        Vector3 velocity = Vector3.zero;
        switch (State)
        {
            case RexState.Available:
                if (!player.IsDead &&
                    (player.transform.position - home).sqrMagnitude <= breachTriggerRadius * breachTriggerRadius)
                {
                    StartEncounter();
                }

                return;
            case RexState.Hostile:
                velocity = TickHostile();
                break;
            case RexState.Truce:
                if (autoJoinAfterTruce && Time.time >= joinAt)
                {
                    JoinAsAlly();
                }

                break;
            case RexState.Ally:
                velocity = TickAlly();
                break;
            default:
                return;
        }

        verticalVelocity = controller.isGrounded ? -2f : verticalVelocity - 20f * Time.deltaTime;
        if (controller.enabled)
        {
            controller.Move((velocity * Pace + Vector3.up * verticalVelocity) * Time.deltaTime);
        }
    }

    // ---------------------------------------------------------------- Hostile

    private Vector3 TickHostile()
    {
        moveTime += Time.deltaTime * Pace;
        Vector3 toPlayer = Flat(player.transform.position - transform.position);
        float distance = toPlayer.magnitude;

        switch (move)
        {
            case Move.Chase:
                Face(toPlayer);
                if (Time.time >= nextAttackAt)
                {
                    useCannon = distance > 7f || UnityEngine.Random.value < 0.35f;
                    SetMove(Move.Windup);
                    Color cue = useCannon ? Color.red : new Color(1f, 0.8f, 0.15f);
                    telegraph = CombatVfx.CreateOrb(transform, Vector3.up * 2.6f, 0.45f, cue);
                }

                return distance > 3f ? toPlayer.normalized * 5f : Vector3.zero;
            case Move.Windup:
                Face(toPlayer);
                if (moveTime >= (useCannon ? 0.8f : 0.6f))
                {
                    ClearTelegraph();
                    struck = false;
                    shotsFired = 0;
                    SetMove(Move.Strike);
                }

                break;
            case Move.Strike:
                if (useCannon)
                {
                    if (shotsFired < 3 && moveTime >= shotsFired * 0.25f)
                    {
                        shotsFired++;
                        FireCannon(player.transform, 14f, 1 << player.gameObject.layer, true);
                    }

                    if (moveTime >= 0.8f)
                    {
                        Recover(1f);
                    }

                    break;
                }

                if (!struck && distance <= 2.2f && Vector3.Angle(transform.forward, toPlayer) <= 70f)
                {
                    struck = true;
                    player.TakeDamage(new DamageInfo
                    {
                        Damage = 22f,
                        PoiseDamage = 30f,
                        Knockback = 9f,
                        IsHeavy = true,
                        Point = CombatUtility.Center(player.transform),
                        Direction = transform.forward,
                        Source = transform
                    });
                }

                if (move == Move.Strike && moveTime >= 0.4f)
                {
                    Recover(0.9f);
                }

                // A parry inside TakeDamage switches to Recover and stops the lunge.
                return move == Move.Strike && distance > 1.6f ? transform.forward * 15f : Vector3.zero;
            case Move.Recover:
                if (moveTime >= recoverTime)
                {
                    SetMove(Move.Chase);
                    nextAttackAt = Time.time + 1f;
                }

                break;
        }

        return Vector3.zero;
    }

    private void SetMove(Move next)
    {
        move = next;
        moveTime = 0f;
    }

    private void Recover(float duration)
    {
        recoverTime = duration;
        SetMove(Move.Recover);
    }

    public bool TakeDamage(DamageInfo info)
    {
        if (State != RexState.Hostile)
        {
            return false;
        }

        // Rex never drops below the truce threshold, so he cannot die.
        health = Mathf.Max(maxHealth * TruceFloor, health - Mathf.Max(0f, info.Damage));
        if (hud != null)
        {
            hud.SetBossHealth(health);
        }

        if (health <= maxHealth * TruceFloor)
        {
            joinAt = Time.time + truceDuration;
            SetState(RexState.Truce);
            if (hud != null)
            {
                hud.HideBoss();
            }

            Say("Okay, okay! You're not what did this. Truce?");
            TruceTriggered?.Invoke();
        }

        return true;
    }

    public void OnParried()
    {
        if (State == RexState.Hostile && move == Move.Strike && !useCannon)
        {
            Recover(1.8f);
            Hitstop.Request(0.1f);
        }
    }

    public void ApplySlow(float speedMultiplier, float duration)
    {
        slowMultiplier = Mathf.Clamp(speedMultiplier, 0.5f, 1f);
        slowUntil = Time.time + duration;
    }

    private void OnPlayerDied()
    {
        if (State != RexState.Hostile)
        {
            return;
        }

        SetState(RexState.Available);
        transform.position = home;
        health = maxHealth;
        if (hud != null)
        {
            hud.HideBoss();
        }
    }

    // ---------------------------------------------------------------- Ally

    private Vector3 TickAlly()
    {
        Keyboard keys = Keyboard.current;
        if (keys != null && followToggleKey != Key.None && !player.InputBlocked &&
            keys[followToggleKey].wasPressedThisFrame)
        {
            IsHolding = !IsHolding;
            FollowModeChanged?.Invoke(IsHolding);
            Say(IsHolding ? "Holding here." : "Right behind you.");
        }

        if (Time.time >= nextScanAt)
        {
            nextScanAt = Time.time + 0.5f;
            target = FindEnemy();
        }

        if (Time.time >= nextBanterAt)
        {
            nextBanterAt = Time.time + UnityEngine.Random.Range(20f, 35f);
            Say(Banter[UnityEngine.Random.Range(0, Banter.Length)]);
        }

        Vector3 toPlayer = Flat(player.transform.position - transform.position);
        if (!IsHolding && toPlayer.magnitude > 30f)
        {
            controller.enabled = false;
            transform.position = player.transform.position - player.transform.forward * 2f;
            controller.enabled = true;
            return Vector3.zero;
        }

        Vector3 velocity = !IsHolding && toPlayer.magnitude > followDistance
            ? toPlayer.normalized * (toPlayer.magnitude > 10f ? 9f : 6f)
            : Vector3.zero;

        if (target == null)
        {
            Face(velocity);
            return velocity;
        }

        Vector3 toTarget = Flat(target.position - transform.position);
        float distance = toTarget.magnitude;
        Face(toTarget);
        bool sword = rexBondLevel >= 2;

        // Close in for a sword swing only while staying near Ben.
        if (sword && !IsHolding && distance > 2.8f && distance < 8f && toPlayer.magnitude < 9f)
        {
            velocity = toTarget.normalized * 6f;
        }

        if (Time.time >= nextAttackAt)
        {
            if (sword && distance <= 3.5f)
            {
                SwingSword();
                nextAttackAt = Time.time + 1.4f;
            }
            else if (CombatUtility.HasLineOfSight(CombatUtility.Center(transform), CombatUtility.Center(target), 1))
            {
                FireCannon(target, cannonDamage * BondMultiplier, CombatUtility.EnemyMask(), false);
                nextAttackAt = Time.time + 1.8f;
            }
        }

        return velocity;
    }

    private Transform FindEnemy()
    {
        GameObject[] enemies;
        try
        {
            enemies = GameObject.FindGameObjectsWithTag("Enemy");
        }
        catch (UnityException)
        {
            return null;   // The tag has not been created yet.
        }

        Transform best = null;
        float bestDistance = targetRadius * targetRadius;
        foreach (GameObject enemy in enemies)
        {
            float distance = (enemy.transform.position - transform.position).sqrMagnitude;
            if (enemy == gameObject || distance >= bestDistance || enemy.GetComponent<IDamageable>() == null)
            {
                continue;
            }

            IHealthBarSource source = enemy.GetComponent<IHealthBarSource>();
            if (source == null || source.HealthNormalized > 0f)
            {
                best = enemy.transform;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void SwingSword()
    {
        Vector3 center = CombatUtility.Center(transform);
        DamageInfo info = new DamageInfo
        {
            Damage = swordDamage * BondMultiplier,
            PoiseDamage = 25f,
            Knockback = 6f,
            IsHeavy = true,
            Source = transform
        };
        CombatUtility.DamageArea(center, 3.5f, CombatUtility.EnemyMask(), 1, info, transform, null,
            transform.forward, 70f);

        Vector3 previous = center + Quaternion.Euler(0f, -70f, 0f) * transform.forward * 3f;
        for (int angle = -50; angle <= 70; angle += 20)
        {
            Vector3 point = center + Quaternion.Euler(0f, angle, 0f) * transform.forward * 3f;
            CombatVfx.Beam(previous, point, Cyan, 0.45f, 0.25f);
            previous = point;
        }

        BigFatSwordSlashed?.Invoke(center);
    }

    private void FireCannon(Transform victim, float damage, LayerMask mask, bool hostile)
    {
        Vector3 origin = transform.position + Vector3.up * 1.6f + transform.forward * 0.8f;
        Vector3 landing = CombatUtility.Center(victim);
        ProjectileSpec spec = ProjectileSpec.Create(20f, damage, mask, hostile ? Orange : Cyan);
        spec.Gravity = 10f;
        spec.Radius = 0.3f;
        spec.SplashRadius = 2f;
        Projectile3D shot = Projectile3D.Spawn(spec, origin, landing - origin, transform);
        shot.SetVelocity(Projectile3D.ArcVelocity(origin, landing, spec.Speed, spec.Gravity));
    }

    // ---------------------------------------------------------------- Helpers and breach

    private void Say(string line)
    {
        BanterSpoken?.Invoke(line);
    }

    private static Vector3 Flat(Vector3 vector)
    {
        vector.y = 0f;
        return vector;
    }

    private void Face(Vector3 direction)
    {
        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), 540f * Time.deltaTime);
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

    private void BuildBreach()
    {
        breach = new GameObject("NaniteBreach").transform;
        breach.position = home + Vector3.up * 2f;

        breachRings = new LineRenderer[3];
        for (int i = 0; i < breachRings.Length; i++)
        {
            breachRings[i] = CombatVfx.CreateCircle(breach, 1f + i * 0.35f, Orange, 0.1f);
        }

        shards = new Transform[24];
        for (int i = 0; i < shards.Length; i++)
        {
            shards[i] = CombatVfx.CreateOrb(breach, Vector3.zero, 0.14f, Cyan).transform;
        }

        breachLight = breach.gameObject.AddComponent<Light>();
        breachLight.type = LightType.Point;
        breachLight.range = 14f;
    }

    private void ApplyBreachLook()
    {
        bool visible = State == RexState.Locked || State == RexState.Available || State == RexState.Hostile;
        breach.gameObject.SetActive(visible);

        bool locked = State == RexState.Locked;
        breach.localScale = Vector3.one * (locked ? 0.35f : State == RexState.Available ? 1.5f : 0.8f);
        breachLight.color = Orange;
        breachLight.intensity = locked ? 1f : 30f;

        for (int i = 0; i < breachRings.Length; i++)
        {
            Color ring = locked ? new Color(0.05f, 0.09f, 0.11f) : i % 2 == 0 ? Orange : Cyan;
            breachRings[i].sharedMaterial = CombatVfx.GetMaterial(ring);
            breachRings[i].widthMultiplier = locked ? 0.03f : 0.14f;
        }

        foreach (Transform shard in shards)
        {
            shard.GetComponent<MeshRenderer>().sharedMaterial =
                CombatVfx.GetMaterial(locked ? new Color(0.06f, 0.1f, 0.12f) : Cyan);
        }
    }

    private void AnimateBreach()
    {
        if (!breach.gameObject.activeSelf)
        {
            return;
        }

        float speed = State == RexState.Locked ? 0.3f : 2.2f;
        float time = Time.time * speed;

        for (int i = 0; i < breachRings.Length; i++)
        {
            breachRings[i].transform.localRotation =
                Quaternion.Euler(70f + Mathf.Sin(time + i) * 25f, time * (40f + i * 25f), i * 30f);
        }

        for (int i = 0; i < shards.Length; i++)
        {
            float angle = time * (1f + i % 3 * 0.35f) + i * 0.8f;
            float radius = 0.5f + (i % 6) * 0.22f;
            shards[i].localPosition = new Vector3(Mathf.Cos(angle) * radius,
                Mathf.Sin(angle * 1.7f + i) * 0.8f, Mathf.Sin(angle) * radius);
        }
    }
}
