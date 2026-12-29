using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Telegraphed melee test enemy. Tag it "Enemy" and put it on the Enemy layer.
/// Builds a placeholder knight from primitives if no model is assigned.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class TestEnemySouls : MonoBehaviour, IDamageable, IParryable, IHealthBarSource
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
        halfAngle = 50f, knockback = 7f, lunge = 1.5f, isHeavy = true, telegraph = new Color(1f, 0.08f, 0.05f)
    };
    [SerializeField, Range(0f, 1f)] private float crushChance = 0.3f;
    [Tooltip("Stops turning this long before the swing, so a roll can beat it.")]
    [SerializeField, Min(0f)] private float trackingLockTime = 0.22f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.5f;

    [Header("Boss Bar (optional)")]
    [SerializeField] private bool showBossBar;
    [SerializeField] private MinimalUltimatrixHUD hud;
    [SerializeField] private string bossName = "AGGREGOR";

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
    }

    private void Start()
    {
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (hud == null && showBossBar) hud = FindAnyObjectByType<MinimalUltimatrixHUD>();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || player == null) return;

        if (state == EnemyState.Dead)
        {
            visualHolder.localRotation = Quaternion.RotateTowards(
                visualHolder.localRotation, Quaternion.Euler(-90f, 0f, 0f), 220f * dt);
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
                if (distance > attackRange * 0.9f) velocity = transform.forward * moveSpeed;
                else if (Time.time >= readyAt && Vector3.Angle(transform.forward, toPlayer) < 35f) StartAttack();
                break;

            case EnemyState.Windup:
                if (stateTime < attack.windup - trackingLockTime) Face(toPlayer, dt);
                if (stateTime >= attack.windup)
                {
                    swingConnected = false;
                    Enter(EnemyState.Attack);
                }
                break;

            case EnemyState.Attack:
                if (distance > 1.2f) velocity = transform.forward * (attack.lunge / attack.active);
                TryHitPlayer();
                // A parry inside TryHitPlayer may have already staggered us.
                if (state == EnemyState.Attack && stateTime >= attack.active) Enter(EnemyState.Recovery);
                break;

            case EnemyState.Recovery:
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

        Move(velocity, dt);
        UpdateFeedback();
    }

    // ---------------- Behaviour ----------------

    private void Enter(EnemyState next)
    {
        state = next;
        stateTime = 0f;
    }

    private void Aggro()
    {
        Enter(EnemyState.Chase);
        SetBossBar(true);
    }

    private void StartAttack()
    {
        attack = UnityEngine.Random.value < crushChance ? crush : slash;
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
        if (player.TakeDamage(info)) swingConnected = true;
    }

    // ---------------- Damage ----------------

    public bool TakeDamage(DamageInfo info)
    {
        if (state == EnemyState.Dead) return false;

        health = Mathf.Max(0f, health - info.Damage);
        flashUntil = Time.unscaledTime + 0.1f;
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
        stateDuration = duration;
        Enter(EnemyState.Stagger);
    }

    private void Die()
    {
        Enter(EnemyState.Dead);
        body.enabled = false; // also releases the player's lock-on
        SetBossBar(false);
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

        if (visualHolder.GetComponentInChildren<Renderer>() == null)
        {
            CreatePart(PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.85f, 0.95f, 0.85f));
            CreatePart(PrimitiveType.Cube, new Vector3(0.6f, 1.1f, 0.55f), new Vector3(0.09f, 0.09f, 1.3f));
            CreatePart(PrimitiveType.Cube, new Vector3(0f, 1.55f, 0.38f), new Vector3(0.5f, 0.1f, 0.12f));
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
        bool flashing = Time.unscaledTime < flashUntil;
        bool winding = state == EnemyState.Windup;
        Color glow = Color.black;

        telegraphLight.enabled = winding;
        if (winding)
        {
            float progress = Mathf.Clamp01(stateTime / attack.windup);
            bool finalBeat = attack.windup - stateTime <= 0.16f; // the parry cue
            Color tint = finalBeat ? Color.white : attack.telegraph;
            float pulse = 0.75f + 0.25f * Mathf.Sin(stateTime * 18f);
            glow = tint * (finalBeat ? 0.9f : Mathf.Lerp(0.1f, 0.5f, progress) * pulse);
            telegraphLight.color = tint;
            telegraphLight.intensity = finalBeat ? 10f : Mathf.Lerp(1f, 6f, progress);
        }
        else if (state == EnemyState.Stagger)
        {
            float pulse = 0.6f + 0.4f * Mathf.Sin(stateTime * 7f);
            glow = new Color(0.12f, 0.2f, 0.55f) * pulse;
        }

        if (flashing) glow = Color.white * 0.8f;

        bool active = flashing || winding || state == EnemyState.Stagger;
        if (!active && !glowing) return;
        glowing = active;

        foreach (GlowSlot slot in glowSlots)
        {
            if (!active)
            {
                slot.Renderer.SetPropertyBlock(null, slot.Index);
                continue;
            }
            block.SetColor(EmissionId, slot.BaseEmission + glow);
            slot.Renderer.SetPropertyBlock(block, slot.Index);
        }
    }
}
