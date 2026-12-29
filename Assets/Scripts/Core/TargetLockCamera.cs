using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>Third-person orbit and lock-on camera. Put it on the Main Camera.</summary>
public sealed class TargetLockCamera : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private UltimatrixFormManager formManager;

    [Header("Collision")]
    [Tooltip("Layers the camera passes through. Select Player and Enemy.")]
    [SerializeField] private LayerMask excludedLayers;
    [SerializeField] private float collisionRadius = 0.25f;

    [Header("Orbit")]
    [SerializeField] private float distance = 5.5f;
    [SerializeField] private float minDistance = 2.5f;
    [SerializeField] private float maxDistance = 9f;
    [SerializeField] private float zoomStep = 0.5f;
    [SerializeField] private float sensitivity = 0.12f;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 65f;
    [SerializeField] private float followSmoothTime = 0.08f;
    [SerializeField] private float lockSmoothTime = 0.14f;
    [SerializeField] private float largeFormDistance = 0.6f;
    [SerializeField] private bool autoWireImpacts = true;

    private readonly RaycastHit[] hits = new RaycastHit[16];

    private CharacterController body;
    private Vector3 pivot;
    private Vector3 pivotVelocity;
    private Vector3 punch;
    private float yaw;
    private float pitch = 15f;
    private float yawVelocity;
    private float pitchVelocity;
    private float currentDistance;
    private float distanceVelocity;
    private float scaleFactor = 1f;
    private float scaleVelocity;
    private float shakeStrength;
    private float shakeDuration;
    private float shakeEnd;
    private bool inputEnabled = true;

    private void Awake()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
        }

        if (formManager == null)
        {
            formManager = FindAnyObjectByType<UltimatrixFormManager>();
        }

        if (excludedLayers.value == 0)
        {
            excludedLayers = LayerMask.GetMask("Player", "Enemy");
        }

        if (player != null)
        {
            body = player.GetComponent<CharacterController>();
        }
    }

    private void OnEnable()
    {
        if (player != null && autoWireImpacts)
        {
            player.HitLanded += TriggerImpactShake;
            player.DamageTaken += OnPlayerDamaged;
        }
    }

    private void OnDisable()
    {
        if (player != null && autoWireImpacts)
        {
            player.HitLanded -= TriggerImpactShake;
            player.DamageTaken -= OnPlayerDamaged;
        }
    }

    private void Start()
    {
        if (player != null)
        {
            yaw = player.transform.eulerAngles.y;
            pivot = DesiredPivot();
        }

        currentDistance = distance;
        SetCursorLocked(true);
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        SetCursorLocked(enabled);
    }

    public void AddShake(float strength, float duration)
    {
        if (duration <= 0f || (Time.unscaledTime < shakeEnd && strength < shakeStrength))
        {
            return;
        }

        shakeStrength = strength;
        shakeDuration = duration;
        shakeEnd = Time.unscaledTime + duration;
    }

    /// <summary>Signature matches ActionPlayerController.HitLanded.</summary>
    public void TriggerImpactShake(Transform t, DamageInfo info)
    {
        AddShake(info.IsHeavy ? 0.16f : 0.06f, info.IsHeavy ? 0.25f : 0.12f);
        punch = info.Direction.normalized * (info.IsHeavy ? 0.25f : 0.1f);
    }

    private void OnPlayerDamaged(float damage, Vector3 point)
    {
        AddShake(Mathf.Clamp(damage * 0.008f, 0.05f, 0.25f), 0.2f);
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            return;
        }

        float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool dialActive = formManager != null && formManager.CapturesInput;

        Keyboard keys = Keyboard.current;
        if (inputEnabled && !dialActive && keys != null && keys.escapeKey.wasPressedThisFrame)
        {
            SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
        }

        // Click back into the game to capture the cursor again.
        Mouse click = Mouse.current;
        if (inputEnabled && !dialActive && Cursor.lockState != CursorLockMode.Locked && click != null &&
            click.leftButton.wasPressedThisFrame &&
            (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
        {
            SetCursorLocked(true);
        }

        UpdatePivot(delta);
        UpdateRotation(delta, dialActive);
        UpdatePosition(delta);
    }

    private Vector3 DesiredPivot()
    {
        // Follows the capsule, so every form size is framed correctly.
        float height = body != null ? body.center.y + body.height * 0.3f : 1.5f;
        return player.transform.position + Vector3.up * height;
    }

    private void UpdatePivot(float delta)
    {
        Vector3 target = DesiredPivot();
        if ((target - pivot).sqrMagnitude > 100f)
        {
            pivot = target;   // Snap after a respawn or teleport.
            pivotVelocity = Vector3.zero;
            return;
        }

        pivot = Vector3.SmoothDamp(pivot, target, ref pivotVelocity, followSmoothTime, Mathf.Infinity, delta);
    }

    private void UpdateRotation(float delta, bool dialActive)
    {
        Mouse mouse = Mouse.current;
        bool canLook = inputEnabled && mouse != null && Cursor.lockState == CursorLockMode.Locked;

        if (canLook && !dialActive)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * zoomStep, minDistance, maxDistance);
            }
        }

        Transform locked = player.LockedTarget;
        if (locked != null)
        {
            Vector3 toTarget = locked.position - pivot;
            if (new Vector2(toTarget.x, toTarget.z).sqrMagnitude > 0.25f)
            {
                Vector3 angles = Quaternion.LookRotation(toTarget).eulerAngles;
                float wantedPitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x) + 12f, minPitch, maxPitch);
                yaw = Mathf.SmoothDampAngle(yaw, angles.y, ref yawVelocity, lockSmoothTime, Mathf.Infinity, delta);
                pitch = Mathf.SmoothDampAngle(pitch, wantedPitch, ref pitchVelocity, lockSmoothTime,
                    Mathf.Infinity, delta);
            }
        }
        else if (canLook)
        {
            Vector2 look = mouse.delta.ReadValue() * sensitivity;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
        }
    }

    private void UpdatePosition(float delta)
    {
        float wantedScale = 1f + Mathf.Max(0f, player.FormScale - 1f) * largeFormDistance;
        scaleFactor = Mathf.SmoothDamp(scaleFactor, wantedScale, ref scaleVelocity, 0.35f, Mathf.Infinity, delta);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 back = rotation * Vector3.back;
        float clear = distance * scaleFactor;

        int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, back, hits, clear,
            ~excludedLayers.value, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.distance > 0f && hit.distance < clear && !hit.transform.IsChildOf(player.transform))
            {
                clear = hit.distance;
            }
        }

        // Pull in instantly at walls, ease back out.
        if (clear < currentDistance)
        {
            currentDistance = clear;
            distanceVelocity = 0f;
        }
        else
        {
            currentDistance = Mathf.SmoothDamp(currentDistance, clear, ref distanceVelocity, 0.2f,
                Mathf.Infinity, delta);
        }

        Vector3 shake = Vector3.zero;
        float now = Time.unscaledTime;
        if (now < shakeEnd)
        {
            float fade = (shakeEnd - now) / shakeDuration;
            Vector3 noise = new Vector3(Mathf.PerlinNoise(now * 25f, 0f) - 0.5f,
                Mathf.PerlinNoise(0f, now * 25f) - 0.5f, 0f);
            shake = rotation * noise * (2f * shakeStrength * fade);
        }

        punch = Vector3.Lerp(punch, Vector3.zero, 1f - Mathf.Exp(-14f * delta));
        transform.SetPositionAndRotation(pivot + back * currentDistance + shake + punch, rotation);
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
