using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum VehicleKind { MeridianGT, TramTug }

/// <summary>
/// Arcade car. WASD drive, Space handbrake, LShift nitro, L headlights, H horn.
/// Enter and exit through the InteractableScanner. Pivot is at ground level.
/// </summary>
[DefaultExecutionOrder(-50)]   // Seats the driver before the camera's LateUpdate.
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class ArcadeVehicleController : MonoBehaviour, IInteractable
{
    [SerializeField] private VehicleKind kind;

    [Header("Optional art (procedural car when Chassis is empty)")]
    [SerializeField] private Transform chassis;
    [SerializeField] private Transform[] frontSteerPivots = new Transform[0];
    [SerializeField] private Transform[] spinningWheels = new Transform[0];
    [SerializeField] private Light[] headlights = new Light[0];

    [Header("Driving")]
    [SerializeField] private float maxSpeed = 22f;
    [SerializeField] private float reverseSpeed = 8f;
    [SerializeField] private float acceleration = 13f;
    [SerializeField] private float brakeDeceleration = 30f;
    [SerializeField] private float coastDeceleration = 5f;
    [SerializeField] private float turnRate = 95f;
    [SerializeField, Range(0.1f, 1f)] private float highSpeedSteering = 0.5f;
    [SerializeField] private float grip = 9f;
    [SerializeField] private float driftGrip = 1.6f;
    [SerializeField] private float wheelRadius = 0.42f;

    [Header("Nitro")]
    [SerializeField] private float nitroSpeedBonus = 1.4f;
    [SerializeField] private float nitroAccelerationBonus = 1.8f;
    [SerializeField] private float nitroDrain = 0.35f;
    [SerializeField] private float nitroRecharge = 0.12f;

    [Header("Ramming and exit")]
    [SerializeField] private float ramMinSpeed = 6f;
    [SerializeField] private float ramDamagePerSpeed = 2.5f;
    [SerializeField] private float ramCooldown = 0.8f;
    [SerializeField] private float maxExitSpeed = 4f;
    [SerializeField] private Vector3 seatOffset = new Vector3(-0.4f, 0.5f, -0.2f);

    private static readonly Vector3[] GroundProbes =
    {
        Vector3.zero, new Vector3(-0.95f, 0f, 1.5f), new Vector3(0.95f, 0f, 1.5f),
        new Vector3(-0.95f, 0f, -1.5f), new Vector3(0.95f, 0f, -1.5f)
    };

    private static readonly Vector3[] ExitOffsets =
    {
        new Vector3(-2.1f, 0f, 0f), new Vector3(2.1f, 0f, 0f), new Vector3(-2.1f, 0f, -1.8f),
        new Vector3(2.1f, 0f, -1.8f), new Vector3(0f, 0f, -3.4f), new Vector3(0f, 0f, 3.4f)
    };

    public event Action<ArcadeVehicleController> Entered;
    public event Action<ArcadeVehicleController> Exited;
    public event Action<Transform> HornSounded;

    /// <summary>Set by GameDirector from Ilse's bond and the nitro reward.</summary>
    public float ExternalSpeedMultiplier { get; set; } = 1f;

    public bool IsOccupied => driver != null;
    public bool IsParked => parked;
    public float ForwardSpeed => forwardSpeed;
    public float NitroNormalized => nitro;
    public Transform Transform => transform;
    public string DisplayName => kind == VehicleKind.MeridianGT ? "Meridian GT" : "Ilse's Tram Tug";

    public string PromptText
    {
        get
        {
            if (driver != null)
            {
                return "Exit " + DisplayName;
            }

            if (forms != null && forms.IsTransformed)
            {
                return "Return to yourself (T) to drive";
            }

            if (player != null && player.LockedTarget != null)
            {
                return "Release lock-on (MMB) to drive";
            }

            return "Drive " + DisplayName;
        }
    }

    private readonly RaycastHit[] rayHits = new RaycastHit[8];
    private readonly Collider[] overlaps = new Collider[24];
    private readonly Dictionary<IDamageable, float> ramReady = new Dictionary<IDamageable, float>();
    private readonly List<(GameObject, int)> savedLayers = new List<(GameObject, int)>();

    private Rigidbody body;
    private AudioSource audioSource;
    private PhysicsMaterial slide;
    private ActionPlayerController player;
    private GuestManager forms;
    private ActionPlayerController driver;
    private CharacterController driverBody;
    private InteractableScanner driverScanner;

    private float throttle;
    private float steer;
    private bool handbrake;
    private bool boostHeld;
    private bool headlightsOn;
    private bool wasNight;
    private bool parked;
    private float nitro = 1f;
    private float forwardSpeed;
    private float yawDegreesPerSecond;
    private float targetPitch;
    private float targetRoll;
    private float pitch;
    private float roll;
    private float steerAngle;
    private float wheelSpin;

    /// <summary>Creates a procedural car. Position is on the ground.</summary>
    public static ArcadeVehicleController Spawn(VehicleKind vehicleKind, Vector3 position, Quaternion rotation)
    {
        GameObject go = new GameObject(vehicleKind.ToString());
        go.SetActive(false);   // Set the kind before Awake builds the art.
        go.transform.SetPositionAndRotation(position, rotation);
        ArcadeVehicleController car = go.AddComponent<ArcadeVehicleController>();
        car.kind = vehicleKind;
        go.SetActive(true);
        return car;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.mass = 1400f;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        if (chassis == null)
        {
            bool isCoupe = kind == VehicleKind.MeridianGT;
            CarRig rig = ProceduralCar.Build(transform, isCoupe ? "MeridianGT" : "TramTug",
                isCoupe ? new Color(0.09f, 0.25f, 0.31f) : new Color(0.075f, 0.08f, 0.088f));
            wheelRadius = rig.WheelRadius;
            chassis = rig.Chassis;
            frontSteerPivots = rig.FrontPivots;
            spinningWheels = rig.Wheels;
            headlights = rig.Headlights;
        }

        EnsureSolidBody();

        // The body never rests on the ground (rays hold it up), so walls should not grab it.
        slide = new PhysicsMaterial("CarSlide")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
        foreach (Collider part in GetComponentsInChildren<Collider>())
        {
            part.sharedMaterial = slide;
        }

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        SetHeadlights(false);
        SetParked(true);
    }

    /// <summary>
    /// Imported cars often arrive with trigger or concave mesh colliders. Neither can stop anything on a
    /// moving body, so the car always gets one solid box.
    /// </summary>
    private void EnsureSolidBody()
    {
        bool solid = false;
        foreach (Collider part in GetComponentsInChildren<Collider>())
        {
            if (part is MeshCollider mesh && !mesh.convex) part.enabled = false;
            else solid |= part.enabled && !part.isTrigger;
        }

        if (solid) return;

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = false;
        box.center = new Vector3(0f, 0.85f, 0f);
        box.size = new Vector3(2.1f, 1f, 4.4f);
    }

    /// <summary>A parked car is an immovable, solid obstacle. It only becomes dynamic while driven or rolling.</summary>
    private void SetParked(bool value)
    {
        parked = value;
        if (value)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            // Kinematic bodies only support speculative detection, so switch before and after.
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = true;
            forwardSpeed = 0f;
            yawDegreesPerSecond = 0f;
            targetPitch = 0f;
            targetRoll = 0f;
        }
        else
        {
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
    }

    private void Start()
    {
        player = FindAnyObjectByType<ActionPlayerController>();
        if (player != null)
        {
            forms = player.GetComponent<GuestManager>();
        }
    }

    private void OnDisable()
    {
        if (driver != null)
        {
            TryExit(true);
        }
    }

    private void OnDestroy()
    {
        Destroy(slide);
    }

    public void Interact(GameObject actor)
    {
        if (driver != null)
        {
            TryExit(false);
            return;
        }

        if (actor.TryGetComponent(out ActionPlayerController candidate))
        {
            TryEnter(candidate);
        }
    }

    public bool TryEnter(ActionPlayerController candidate)
    {
        forms = candidate.GetComponent<GuestManager>();
        if (driver != null || candidate.IsDead || candidate.LockedTarget != null ||
            (forms != null && forms.IsTransformed))
        {
            GameBridge.Notify(PromptText);
            return false;
        }

        player = candidate;
        driver = candidate;
        driverBody = candidate.GetComponent<CharacterController>();
        driverScanner = candidate.GetComponent<InteractableScanner>();

        driver.InputBlocked = true;
        driver.enabled = false;   // Stops gravity piling up and hides movement input from it.
        driverBody.enabled = false;
        if (driver.VisualRoot != null)
        {
            driver.VisualRoot.gameObject.SetActive(false);
        }

        SetParked(false);
        MoveToPlayerLayer();
        driver.Died += OnDriverDied;
        if (driverScanner != null)
        {
            driverScanner.Pin(this);
        }

        SetHeadlights(CityClock.IsNight);
        Entered?.Invoke(this);
        return true;
    }

    public bool TryExit(bool force)
    {
        if (driver == null)
        {
            return false;
        }

        if (!force && Mathf.Abs(forwardSpeed) > maxExitSpeed)
        {
            GameBridge.Notify("Slow down to get out");
            return false;
        }

        if (!TryFindExit(out Vector3 spot))
        {
            if (!force)
            {
                GameBridge.Notify("No room to get out here");
                return false;
            }

            spot = transform.position + Vector3.up * 2f;
        }

        driver.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        driverBody.enabled = true;
        Release();
        return true;
    }

    private void Release()
    {
        driver.Died -= OnDriverDied;
        foreach ((GameObject part, int layer) in savedLayers)
        {
            part.layer = layer;
        }

        savedLayers.Clear();
        if (driver.VisualRoot != null)
        {
            driver.VisualRoot.gameObject.SetActive(true);
        }

        driver.enabled = true;
        driver.InputBlocked = false;
        if (driverScanner != null)
        {
            driverScanner.Unpin(this);
        }

        driver = null;
        throttle = 0f;
        steer = 0f;
        boostHeld = false;
        Exited?.Invoke(this);
    }

    private void OnDriverDied()
    {
        TryExit(true);
    }

    /// <summary>The camera ignores the Player layer, so it will not clip against its own car.</summary>
    private void MoveToPlayerLayer()
    {
        int layer = LayerMask.NameToLayer("Player");
        if (layer < 0)
        {
            return;
        }

        foreach (Collider part in GetComponentsInChildren<Collider>())
        {
            savedLayers.Add((part.gameObject, part.gameObject.layer));
            part.gameObject.layer = layer;
        }
    }

    private bool TryFindExit(out Vector3 spot)
    {
        int mask = ~LayerMask.GetMask("Player");   // Excludes this car and its driver.
        float radius = driverBody.radius;
        float height = driverBody.height;
        Vector3 from = transform.position + Vector3.up * 1.2f;
        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        foreach (Vector3 offset in ExitOffsets)
        {
            Vector3 side = transform.position + yaw * offset;
            if (!Physics.Raycast(side + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 4f, mask,
                    QueryTriggerInteraction.Ignore) || ground.point.y > transform.position.y + 0.8f)
            {
                continue;
            }

            Vector3 feet = ground.point + Vector3.up * 0.05f;
            bool occupied = Physics.CheckCapsule(feet + Vector3.up * (radius + 0.05f),
                feet + Vector3.up * (height - radius), radius, mask, QueryTriggerInteraction.Ignore);

            // The linecast stops the hero stepping out on the far side of a thin wall.
            if (!occupied && !Physics.Linecast(from, feet + Vector3.up, mask, QueryTriggerInteraction.Ignore))
            {
                spot = feet;
                return true;
            }
        }

        spot = default;
        return false;
    }

    private void Update()
    {
        // Follow dusk and dawn while driving. [L] still overrides until the next change.
        if (wasNight != CityClock.IsNight)
        {
            wasNight = CityClock.IsNight;
            if (driver != null)
            {
                SetHeadlights(wasNight);
            }
        }

        Keyboard keys = Keyboard.current;
        if (driver == null || keys == null || Time.timeScale <= 0f)
        {
            throttle = 0f;
            steer = 0f;
            handbrake = false;
            boostHeld = false;
            return;
        }

        throttle = (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
        steer = (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
        handbrake = keys.spaceKey.isPressed;
        boostHeld = keys.leftShiftKey.isPressed;

        if (keys.lKey.wasPressedThisFrame)
        {
            SetHeadlights(!headlightsOn);
        }

        if (keys.hKey.wasPressedThisFrame)
        {
            Honk();
        }
    }

    public void Honk()
    {
        audioSource.PlayOneShot(ProceduralCar.HornClip);
        HornSounded?.Invoke(transform);
    }

    public void SetHeadlights(bool on)
    {
        headlightsOn = on;
        foreach (Light lamp in headlights)
        {
            if (lamp != null)
            {
                lamp.enabled = on;
            }
        }
    }

    private void FixedUpdate()
    {
        if (parked)
        {
            return;
        }

        float delta = Time.fixedDeltaTime;
        Quaternion yaw = Quaternion.Euler(0f, body.rotation.eulerAngles.y, 0f);
        Vector3 local = Quaternion.Inverse(yaw) * body.linearVelocity;
        float previous = forwardSpeed;
        float forward = local.z;
        float side = local.x;

        if (!TryGetGround(yaw, out float groundY))
        {
            body.linearVelocity += Vector3.down * (25f * delta);
            body.angularVelocity = Vector3.zero;
            forwardSpeed = forward;
            return;
        }

        // Left by its driver: hold still once it has stopped on the ground.
        if (driver == null && Mathf.Abs(forward) < 0.05f && Mathf.Abs(side) < 0.05f &&
            Mathf.Abs(groundY - body.position.y) < 0.03f)
        {
            SetParked(true);
            return;
        }

        bool boosting = boostHeld && throttle > 0f && nitro > 0f;
        nitro = boosting
            ? Mathf.Max(0f, nitro - nitroDrain * delta)
            : Mathf.Min(1f, nitro + nitroRecharge * delta);

        float top = maxSpeed * ExternalSpeedMultiplier * (boosting ? nitroSpeedBonus : 1f);
        float push = acceleration * ExternalSpeedMultiplier * (boosting ? nitroAccelerationBonus : 1f);

        if (driver == null)
        {
            forward = Mathf.MoveTowards(forward, 0f, brakeDeceleration * delta);
        }
        else if (throttle > 0f)
        {
            forward = forward < -0.5f
                ? Mathf.MoveTowards(forward, 0f, brakeDeceleration * delta)
                : Mathf.MoveTowards(forward, top, push * delta);
        }
        else if (throttle < 0f)
        {
            forward = forward > 0.5f
                ? Mathf.MoveTowards(forward, 0f, brakeDeceleration * delta)
                : Mathf.MoveTowards(forward, -reverseSpeed, push * 0.6f * delta);
        }
        else
        {
            forward = Mathf.MoveTowards(forward, 0f, coastDeceleration * delta);
        }

        if (handbrake)
        {
            forward = Mathf.MoveTowards(forward, 0f, brakeDeceleration * 0.3f * delta);
        }

        side *= Mathf.Exp(-(handbrake ? driftGrip : grip) * delta);

        float speedRatio = Mathf.Clamp01(Mathf.Abs(forward) / maxSpeed);
        float authority = Mathf.Clamp01(Mathf.Abs(forward) / 5f) * Mathf.Lerp(1f, highSpeedSteering, speedRatio);
        yawDegreesPerSecond = steer * turnRate * authority * Mathf.Sign(forward) * (handbrake ? 1.5f : 1f);

        float vertical = Mathf.Clamp((groundY - body.position.y) * 12f, -6f, 4f);
        body.linearVelocity = yaw * new Vector3(side, 0f, forward) + Vector3.up * vertical;
        body.angularVelocity = Vector3.up * (yawDegreesPerSecond * Mathf.Deg2Rad);

        forwardSpeed = forward;
        targetPitch = Mathf.Clamp(-(forward - previous) / delta * 0.18f, -4f, 4f);
        targetRoll = Mathf.Clamp(yawDegreesPerSecond * forward * 0.005f, -7f, 7f);
        Ram(yaw, forward);
    }

    private bool TryGetGround(Quaternion yaw, out float groundY)
    {
        groundY = float.MinValue;
        foreach (Vector3 offset in GroundProbes)
        {
            int count = Physics.RaycastNonAlloc(body.position + yaw * offset + Vector3.up, Vector3.down,
                rayHits, 1.6f, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = rayHits[i];
                if (!hit.transform.IsChildOf(transform) && hit.point.y <= body.position.y + 0.5f &&
                    hit.collider.GetComponentInParent<IDamageable>() == null)
                {
                    groundY = Mathf.Max(groundY, hit.point.y);
                }
            }
        }

        return groundY > float.MinValue;
    }

    private void Ram(Quaternion yaw, float speed)
    {
        if (driver == null || Mathf.Abs(speed) < ramMinSpeed)
        {
            return;
        }

        float sign = Mathf.Sign(speed);
        Vector3 center = body.position + yaw * new Vector3(0f, 0.9f, sign);
        int count = Physics.OverlapBoxNonAlloc(center, new Vector3(1.2f, 0.8f, 1.8f), overlaps, yaw,
            CombatUtility.EnemyMask(), QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider other = overlaps[i];
            IDamageable victim = other.GetComponentInParent<IDamageable>();
            if (victim == null || other.transform.IsChildOf(transform) ||
                other.transform.IsChildOf(driver.transform) ||
                (ramReady.TryGetValue(victim, out float ready) && Time.time < ready))
            {
                continue;
            }

            ramReady[victim] = Time.time + ramCooldown;
            DamageInfo info = new DamageInfo
            {
                Damage = Mathf.Abs(speed) * ramDamagePerSpeed,
                PoiseDamage = 40f,
                Knockback = Mathf.Abs(speed) * 0.6f,
                IsHeavy = true,
                Point = other.ClosestPointOnBounds(center),
                Direction = yaw * Vector3.forward * sign,
                Source = driver.transform
            };

            if (victim.TakeDamage(info))
            {
                CombatUtility.Shake(0.2f, 0.25f);
                body.linearVelocity *= 0.85f;
            }
        }
    }

    private void LateUpdate()
    {
        float delta = Time.deltaTime;
        pitch = Mathf.Lerp(pitch, targetPitch, 1f - Mathf.Exp(-6f * delta));
        roll = Mathf.Lerp(roll, targetRoll, 1f - Mathf.Exp(-6f * delta));
        chassis.localRotation = Quaternion.Euler(pitch, 0f, roll);

        steerAngle = Mathf.MoveTowards(steerAngle, steer * 30f, 160f * delta);
        wheelSpin = Mathf.Repeat(wheelSpin + forwardSpeed / wheelRadius * Mathf.Rad2Deg * delta, 360f);
        foreach (Transform pivot in frontSteerPivots)
        {
            pivot.localRotation = Quaternion.Euler(0f, steerAngle, 0f);
        }

        foreach (Transform wheel in spinningWheels)
        {
            wheel.localRotation = Quaternion.Euler(wheelSpin, 0f, 0f);
        }

        if (driver == null)
        {
            return;
        }

        if (driverBody.enabled)
        {
            Release();   // Something else moved the player (respawn, save load).
            return;
        }

        driver.InputBlocked = true;   // Re-assert in case a menu cleared it.
        driver.GrantInvulnerability(0.2f);
        driver.transform.SetPositionAndRotation(transform.TransformPoint(seatOffset),
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
    }
}

public sealed class CarRig
{
    public Transform Chassis;
    public Transform[] FrontPivots;
    public Transform[] Wheels;
    public Light[] Headlights;
    public float WheelRadius = 0.42f;
}

/// <summary>
/// Car art and horn sound, shared with traffic. The bodies are in Resources/Cars, built by Tools/build_car.py
/// with three levels of detail. If a model is missing, a plain stand-in is built from boxes.
/// </summary>
public static class ProceduralCar
{
    private static AudioClip horn;

    public static AudioClip HornClip
    {
        get
        {
            if (horn == null)
            {
                const int rate = 22050;
                float[] samples = new float[rate * 2 / 5];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = i / (float)rate;
                    float fade = Mathf.Clamp01(Mathf.Min(i, samples.Length - i) / 400f);
                    samples[i] = (Mathf.Sin(2f * Mathf.PI * 370f * t) + Mathf.Sin(2f * Mathf.PI * 466f * t)) *
                                 0.22f * fade;
                }

                horn = AudioClip.Create("Horn", samples.Length, 1, rate, false);
                horn.SetData(samples, 0);
            }

            return horn;
        }
    }

    // Base colour, metallic, smoothness and glow of everything on a car that is not painted.
    private static readonly Dictionary<string, (Color color, float metallic, float smoothness, float glow)> Finishes =
        new Dictionary<string, (Color, float, float, float)>
        {
            { "Accent", (new Color(0.76f, 0.48f, 0.29f), 0.9f, 0.75f, 0f) },
            { "Glass", (new Color(0.03f, 0.04f, 0.055f), 0.35f, 0.97f, 0f) },
            { "Trim", (new Color(0.075f, 0.078f, 0.085f), 0.2f, 0.55f, 0f) },
            { "Tyre", (new Color(0.065f, 0.065f, 0.068f), 0f, 0.18f, 0f) },
            { "Rim", (new Color(0.42f, 0.43f, 0.45f), 0.95f, 0.76f, 0f) },
            { "Disc", (new Color(0.6f, 0.6f, 0.61f), 1f, 0.66f, 0f) },
            { "Seam", (new Color(0.015f, 0.015f, 0.015f), 0f, 0.2f, 0f) },
            { "Lamp", (new Color(1f, 0.93f, 0.82f), 0f, 0.6f, 3.2f) },
            { "TailLamp", (new Color(1f, 0.1f, 0.08f), 0f, 0.6f, 2.4f) }
        };

    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
    private static readonly string[] Corners = { "FL", "FR", "RL", "RR" };
    private static readonly float[] LevelHeights = { 0.3f, 0.1f, 0.014f };

    /// <summary>Colours for the cars of ordinary people. Quiet ones, so the hero's car stands out.</summary>
    public static readonly Color[] StreetPaints =
    {
        new Color(0.13f, 0.135f, 0.145f), new Color(0.55f, 0.55f, 0.53f), new Color(0.2f, 0.27f, 0.35f), new Color(0.33f, 0.09f, 0.08f),
        new Color(0.42f, 0.36f, 0.27f), new Color(0.16f, 0.25f, 0.21f), new Color(0.05f, 0.052f, 0.06f)
    };

    private static Material Finish(string name, Color paint)
    {
        string key = name.StartsWith("Paint") ? "Paint " + ColorUtility.ToHtmlStringRGB(paint) : name;
        if (Materials.TryGetValue(key, out Material material) && material != null) return material;

        material = Finishes.TryGetValue(name, out (Color color, float metallic, float smoothness, float glow) finish)
            ? Prims.NewLit(key, finish.color, finish.metallic, finish.smoothness, finish.glow)
            : Prims.NewLit(key, paint, 0.45f, 0.93f);
        material.enableInstancing = true;
        Materials[key] = material;
        return material;
    }

    public static CarRig Build(Transform root, string model, Color paint)
    {
        GameObject prefab = Resources.Load<GameObject>("Cars/" + model);
        if (prefab == null) return BuildBoxes(root, paint, new Color(0.02f, 0.02f, 0.02f));

        Transform chassis = new GameObject("Chassis").transform;
        chassis.SetParent(root, false);
        chassis.localPosition = new Vector3(0f, 0.55f, 0f);   // The body leans around this point.

        GameObject art = UnityEngine.Object.Instantiate(prefab, root, false);
        art.transform.localPosition = Vector3.zero;
        foreach (LODGroup own in art.GetComponentsInChildren<LODGroup>()) UnityEngine.Object.DestroyImmediate(own);   // The importer adds one; ours replaces it.
        List<Renderer>[] levels = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        float front = 2.2f;
        foreach (MeshRenderer part in art.GetComponentsInChildren<MeshRenderer>())
        {
            Material[] slots = part.sharedMaterials;
            for (int i = 0; i < slots.Length; i++) slots[i] = Finish(slots[i] != null ? slots[i].name : "Paint", paint);
            part.sharedMaterials = slots;
            int level = Mathf.Clamp(part.name[part.name.Length - 1] - '0', 0, 2);
            levels[level].Add(part);
            if (level == 2) part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (part.name.StartsWith("Body")) front = part.GetComponent<MeshFilter>().sharedMesh.bounds.extents.z * part.transform.lossyScale.z;
        }

        List<Transform> pivots = new List<Transform>();
        List<Transform> wheels = new List<Transform>();
        float radius = 0.35f;
        foreach (string corner in Corners)
        {
            Transform pivot = new GameObject("WheelPivot " + corner).transform;
            Transform spin = new GameObject("Wheel " + corner).transform;
            pivot.SetParent(root, false);
            spin.SetParent(pivot, false);
            bool placed = false;
            foreach (Transform part in art.GetComponentsInChildren<Transform>())
            {
                if (!part.name.StartsWith("Wheel_" + corner)) continue;

                if (!placed)
                {
                    pivot.position = part.position;
                    radius = root.InverseTransformPoint(part.position).y;   // The tyre stands on the ground.
                    placed = true;
                }

                part.SetParent(spin, true);
            }

            wheels.Add(spin);
            if (corner[0] == 'F') pivots.Add(pivot);
        }

        art.transform.SetParent(chassis, true);
        LODGroup group = root.gameObject.AddComponent<LODGroup>();
        LOD[] lods = new LOD[levels.Length];
        for (int i = 0; i < lods.Length; i++) lods[i] = new LOD(LevelHeights[i], levels[i].ToArray());
        group.SetLODs(lods);
        group.RecalculateBounds();

        return new CarRig
        {
            Chassis = chassis, FrontPivots = pivots.ToArray(), Wheels = wheels.ToArray(), WheelRadius = Mathf.Max(0.2f, radius),
            Headlights = new[] { Headlight(chassis, -0.62f, front), Headlight(chassis, 0.62f, front) }
        };
    }

    private static Light Headlight(Transform chassis, float x, float front)
    {
        Light lamp = new GameObject("Headlight").AddComponent<Light>();
        lamp.transform.SetParent(chassis, false);
        lamp.transform.localPosition = new Vector3(x, 0.08f, front + 0.1f);
        lamp.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
        lamp.type = LightType.Spot;
        lamp.spotAngle = 60f;
        lamp.range = 28f;
        lamp.intensity = 40f;
        lamp.color = new Color(1f, 0.93f, 0.82f);
        lamp.enabled = false;
        return lamp;
    }

    private static CarRig BuildBoxes(Transform root, Color paint, Color stripe)
    {
        Transform chassis = new GameObject("Chassis").transform;
        chassis.SetParent(root, false);
        chassis.localPosition = new Vector3(0f, 0.55f, 0f);

        Color glass = new Color(0.08f, 0.14f, 0.2f);
        Prims.Part(chassis, "Cube", new Vector3(0f, 0.1f, 0f), new Vector3(2f, 0.55f, 4.4f), paint);
        Prims.Part(chassis, "Cube", new Vector3(0f, 0.6f, -0.35f), new Vector3(1.7f, 0.45f, 1.9f), glass);
        Prims.Part(chassis, "Cube", new Vector3(0f, 0.85f, -0.45f), new Vector3(1.75f, 0.08f, 1.4f), paint);
        Prims.Part(chassis, "Cube", new Vector3(0f, 0.5f, -2.05f), new Vector3(1.9f, 0.08f, 0.35f), paint);

        List<Light> lamps = new List<Light>();
        List<Transform> pivots = new List<Transform>();
        List<Transform> wheels = new List<Transform>();

        foreach (float side in new[] { -1f, 1f })
        {
            Prims.Part(chassis, "Cube", new Vector3(side * 0.35f, 0.39f, 1.3f),
                new Vector3(0.3f, 0.02f, 1.6f), stripe);
            Prims.Part(chassis, "Cube", new Vector3(side * 0.7f, 0.15f, 2.21f),
                new Vector3(0.4f, 0.16f, 0.04f), new Color(1f, 0.95f, 0.8f), 2f);
            Prims.Part(chassis, "Cube", new Vector3(side * 0.7f, 0.15f, -2.21f),
                new Vector3(0.45f, 0.14f, 0.04f), new Color(1f, 0.05f, 0.05f), 2f);

            lamps.Add(Headlight(chassis, side * 0.7f, 2.2f));

            foreach (float end in new[] { 1f, -1f })
            {
                Transform pivot = new GameObject("WheelPivot").transform;
                pivot.SetParent(root, false);
                pivot.localPosition = new Vector3(side * 1.05f, 0.42f, end * 1.45f);
                Transform spin = new GameObject("Wheel").transform;
                spin.SetParent(pivot, false);

                GameObject tyre = Prims.Part(spin, "Cylinder", Vector3.zero,
                    new Vector3(0.84f, 0.16f, 0.84f), new Color(0.02f, 0.02f, 0.02f));
                tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Prims.Part(spin, "Cube", new Vector3(side * 0.17f, 0f, 0f),
                    new Vector3(0.02f, 0.5f, 0.12f), new Color(0.7f, 0.72f, 0.75f));

                wheels.Add(spin);
                if (end > 0f)
                {
                    pivots.Add(pivot);
                }
            }
        }

        return new CarRig
        {
            Chassis = chassis,
            FrontPivots = pivots.ToArray(),
            Wheels = wheels.ToArray(),
            Headlights = lamps.ToArray()
        };
    }
}
