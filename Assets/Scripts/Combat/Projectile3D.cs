using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Implement on anything that can be slowed or snared.</summary>
public interface ISlowable
{
    void ApplySlow(float speedMultiplier, float duration);
}

/// <summary>Everything a projectile needs to know.</summary>
[Serializable]
public struct ProjectileSpec
{
    public float Speed;
    [Tooltip("Downward acceleration. 0 flies straight.")]
    public float Gravity;
    public float Damage;
    public float PoiseDamage;
    public float Knockback;
    public bool IsHeavy;
    [Tooltip("If false the hit has no Source, so it can be guarded but not parried.")]
    public bool Parryable;
    public float Lifetime;
    public float Radius;
    public LayerMask HitMask;
    public LayerMask ObstacleMask;
    public float SplashRadius;
    public float SlowMultiplier;
    public float SlowDuration;
    public int Pierce;
    public Color Color;
    [Tooltip("What it is made of. Without one it is a plain glow.")]
    public FxStyle? Style;

    public static ProjectileSpec Create(float speed, float damage, LayerMask hitMask, Color color)
    {
        return new ProjectileSpec
        {
            Speed = speed,
            Damage = damage,
            PoiseDamage = damage,
            Knockback = 2f,
            Lifetime = 4f,
            Radius = 0.2f,
            HitMask = hitMask,
            ObstacleMask = 1,
            SlowMultiplier = 1f,
            Color = color
        };
    }
}

/// <summary>Pooled projectile with a procedural glowing fallback visual.</summary>
[DisallowMultipleComponent]
public sealed class Projectile3D : MonoBehaviour
{
    private sealed class HitOrder : IComparer<RaycastHit>
    {
        public static readonly HitOrder Instance = new HitOrder();

        public int Compare(RaycastHit a, RaycastHit b)
        {
            return a.distance.CompareTo(b.distance);
        }
    }

    private static readonly Stack<Projectile3D> Pool = new Stack<Projectile3D>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Pool.Clear();
    }

    private readonly RaycastHit[] hits = new RaycastHit[24];
    private readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();

    private ProjectileSpec spec;
    private Transform source;
    private Vector3 velocity;
    private Transform core;
    private TrailRenderer trail;
    private object dress;
    private float owed;
    private int grown;                // The rank of the power it came from. Only for show.
    private float age;
    private int pierceLeft;
    private bool live;

    public event Action<Projectile3D, IDamageable> HitTarget;
    public event Action<Projectile3D, Vector3> Exploded;

    public static Projectile3D Spawn(ProjectileSpec spec, Vector3 position, Vector3 direction, Transform source)
    {
        Projectile3D projectile = null;
        while (Pool.Count > 0 && projectile == null)
        {
            projectile = Pool.Pop();   // Entries destroyed by a scene load are skipped.
        }

        if (projectile == null)
        {
            projectile = new GameObject("Projectile").AddComponent<Projectile3D>();
        }

        projectile.Setup(spec, position, direction.normalized * spec.Speed, source);
        return projectile;
    }

    /// <summary>Launch velocity that lands on a point under the given gravity.</summary>
    public static Vector3 ArcVelocity(Vector3 from, Vector3 to, float speed, float gravity)
    {
        float time = Mathf.Max(0.15f, Vector3.Distance(from, to) / Mathf.Max(0.1f, speed));
        return (to - from) / time + Vector3.up * (0.5f * gravity * time);
    }

    public void Setup(ProjectileSpec newSpec, Vector3 position, Vector3 launchVelocity, Transform owner)
    {
        spec = newSpec;
        grown = Elements.Rank;
        source = owner;
        velocity = launchVelocity;
        age = 0f;
        pierceLeft = spec.Pierce;
        live = true;
        struck.Clear();
        transform.position = position;
        gameObject.SetActive(true);
        BuildVisual();
    }

    public void SetVelocity(Vector3 newVelocity)
    {
        velocity = newVelocity;
    }

    private void BuildVisual()
    {
        if (spec.Style != null)
        {
            if (core != null)
            {
                core.gameObject.SetActive(false);
                trail.enabled = false;
            }

            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            float size = Mathf.Max(0.42f, spec.Radius * 2.2f) * (1f + 0.12f * spec.SplashRadius);
            dress = Elements.Fly(spec.Style.Value, transform, size);
            return;
        }

        Material material = CombatVfx.GetMaterial(spec.Color);
        if (core == null)
        {
            core = CombatVfx.CreateOrb(transform, Vector3.zero, 1f, spec.Color).transform;
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.endWidth = 0f;
        }

        core.gameObject.SetActive(true);
        trail.enabled = true;
        core.localScale = Vector3.one * (spec.Radius * 2f);
        core.GetComponent<MeshRenderer>().sharedMaterial = material;
        trail.sharedMaterial = material;
        trail.startWidth = spec.Radius * 1.6f;
        trail.Clear();
    }

    private void Update()
    {
        float delta = Time.deltaTime;
        if (!live || delta <= 0f)
        {
            return;
        }

        age += delta;
        if (age >= spec.Lifetime)
        {
            Finish(transform.position);
            return;
        }

        velocity += Vector3.down * (spec.Gravity * delta);
        Vector3 from = transform.position;
        Vector3 step = velocity * delta;
        float distance = step.magnitude;

        if (distance > 0.0001f)
        {
            int count = Physics.SphereCastNonAlloc(from, spec.Radius, step / distance, hits, distance,
                spec.HitMask | spec.ObstacleMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, count, HitOrder.Instance);

            for (int i = 0; i < count && live; i++)
            {
                HandleHit(hits[i], from);
            }
        }

        if (live)
        {
            transform.position = from + step;
            if (spec.Style != null)
            {
                if (step.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(step);
                using (Elements.Grown(grown)) Elements.Shed(spec.Style.Value, transform.position, velocity, Mathf.Max(0.34f, spec.Radius * 1.9f), delta, ref owed);
            }
        }
    }

    private void HandleHit(RaycastHit hit, Vector3 from)
    {
        Collider other = hit.collider;
        if (source != null && other.transform.IsChildOf(source))
        {
            return;
        }

        Vector3 point = hit.distance > 0f ? hit.point : from;
        IDamageable target = other.GetComponentInParent<IDamageable>();
        int bit = 1 << other.gameObject.layer;

        if (target == null)
        {
            if ((spec.ObstacleMask.value & bit) != 0)
            {
                Finish(point - velocity.normalized * 0.2f);
            }

            return;
        }

        if ((spec.HitMask.value & bit) == 0 || !struck.Add(target))
        {
            return;
        }

        if (spec.SplashRadius > 0f)
        {
            Finish(point);
            return;
        }

        DamageInfo info = BuildInfo(point, velocity.normalized);
        if (!target.TakeDamage(info))
        {
            return;   // Dodged: the shot flies on.
        }

        ApplyEffects(target);
        if (spec.Style != null) using (Elements.Grown(grown)) Elements.Burst(spec.Style.Value, point, velocity.normalized, 0.5f);
        if (pierceLeft-- <= 0)
        {
            Release();
        }
    }

    private DamageInfo BuildInfo(Vector3 point, Vector3 direction)
    {
        return new DamageInfo
        {
            Damage = spec.Damage,
            PoiseDamage = spec.PoiseDamage,
            Knockback = spec.Knockback,
            IsHeavy = spec.IsHeavy,
            Point = point,
            Direction = direction,
            Source = spec.Parryable ? source : null
        };
    }

    private void ApplyEffects(IDamageable target)
    {
        if (spec.SlowDuration > 0f && target is ISlowable slowable)
        {
            slowable.ApplySlow(spec.SlowMultiplier, spec.SlowDuration);
        }

        HitTarget?.Invoke(this, target);
    }

    private void Finish(Vector3 point)
    {
        live = false;
        if (spec.SplashRadius > 0f)
        {
            CombatUtility.DamageArea(point, spec.SplashRadius, spec.HitMask, spec.ObstacleMask,
                BuildInfo(point, velocity.normalized), source, ApplyEffects);
            if (spec.Style == null) CombatVfx.Ripple(point, 0.3f, spec.SplashRadius, spec.Color, 0.3f);
            Exploded?.Invoke(this, point);
        }

        if (spec.Style != null) using (Elements.Grown(grown)) Elements.Burst(spec.Style.Value, point, -velocity.normalized * 0.4f, Mathf.Max(0.5f, spec.SplashRadius));

        Release();
    }

    private void Release()
    {
        live = false;
        Elements.Drop(dress);
        dress = null;
        HitTarget = null;   // Never carry subscribers into the next use.
        Exploded = null;
        source = null;
        gameObject.SetActive(false);
        Pool.Push(this);
    }
}

/// <summary>Shared queries used by abilities, bosses and allies.</summary>
public static class CombatUtility
{
    private static TargetLockCamera cameraRig;

    public static LayerMask EnemyMask()
    {
        int mask = LayerMask.GetMask("Enemy");
        return mask != 0 ? mask : ~0;
    }

    public static Vector3 Center(Transform target)
    {
        Collider body = target.GetComponentInChildren<Collider>();
        return body != null && body.enabled ? body.bounds.center : target.position + Vector3.up;
    }

    public static void Shake(float strength, float duration)
    {
        if (cameraRig == null)
        {
            cameraRig = UnityEngine.Object.FindAnyObjectByType<TargetLockCamera>();
        }

        if (cameraRig != null)
        {
            cameraRig.AddShake(strength, duration);
        }
    }

    public static bool HasLineOfSight(Vector3 from, Vector3 to, LayerMask obstacles)
    {
        Vector3 offset = to - from;
        foreach (RaycastHit hit in Physics.RaycastAll(from, offset.normalized, offset.magnitude,
                     obstacles, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<IDamageable>() == null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Hits each target once in a sphere, or in a cone when halfAngle is under 180.</summary>
    public static int DamageArea(Vector3 center, float radius, LayerMask targets, LayerMask obstacles,
        DamageInfo template, Transform ignore, Action<IDamageable> onHit = null,
        Vector3 forward = default, float halfAngle = 180f)
    {
        HashSet<IDamageable> done = new HashSet<IDamageable>();
        int applied = 0;

        foreach (Collider other in Physics.OverlapSphere(center, radius, targets, QueryTriggerInteraction.Ignore))
        {
            IDamageable target = other.GetComponentInParent<IDamageable>();
            if (target == null || (ignore != null && other.transform.IsChildOf(ignore)) || !done.Add(target))
            {
                continue;
            }

            Vector3 toTarget = other.bounds.center - center;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            if (halfAngle < 180f && Vector3.Angle(forward, flat) > halfAngle)
            {
                continue;
            }

            if (!HasLineOfSight(center, other.bounds.center, obstacles))
            {
                continue;
            }

            DamageInfo info = template;
            info.Point = other.ClosestPointOnBounds(center);
            info.Direction = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.forward;
            if (target.TakeDamage(info))
            {
                applied++;
                onHit?.Invoke(target);
            }
        }

        return applied;
    }

    public static bool TryFindTarget(Vector3 origin, Vector3 forward, float range, float halfAngle,
        LayerMask targets, Transform ignore, out Transform result, HashSet<Transform> exclude = null)
    {
        result = null;
        float best = float.MaxValue;

        foreach (Collider other in Physics.OverlapSphere(origin, range, targets, QueryTriggerInteraction.Ignore))
        {
            IDamageable target = other.GetComponentInParent<IDamageable>();
            if (target == null || (ignore != null && other.transform.IsChildOf(ignore)))
            {
                continue;
            }

            Transform candidate = ((Component)target).transform;
            if ((exclude != null && exclude.Contains(candidate)) ||
                (target is IHealthBarSource health && health.HealthNormalized <= 0f))
            {
                continue;
            }

            Vector3 offset = other.bounds.center - origin;
            float distance = offset.magnitude;
            if (distance >= best || (halfAngle < 180f && Vector3.Angle(forward, offset) > halfAngle) ||
                !HasLineOfSight(origin, other.bounds.center, 1))
            {
                continue;
            }

            best = distance;
            result = candidate;
        }

        return result != null;
    }
}

/// <summary>Procedural glow effects, so nothing depends on imported art.</summary>
public static class CombatVfx
{
    private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
    private static Mesh sphere;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Materials.Clear();
        sphere = null;
    }

    public static Material GetMaterial(Color color)
    {
        if (Materials.TryGetValue(color, out Material material) && material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        material = new Material(shader) { color = color * 2.5f };
        Materials[color] = material;
        return material;
    }

    public static GameObject CreateOrb(Transform parent, Vector3 localPosition, float size, Color color)
    {
        if (sphere == null)
        {
            sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        }

        GameObject orb = new GameObject("Orb", typeof(MeshFilter), typeof(MeshRenderer));
        orb.transform.SetParent(parent, false);
        orb.transform.localPosition = localPosition;
        orb.transform.localScale = Vector3.one * size;
        orb.GetComponent<MeshFilter>().sharedMesh = sphere;
        orb.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(color);
        return orb;
    }

    public static void Beam(Vector3 from, Vector3 to, Color color, float width, float duration)
    {
        LineRenderer line = CreateLine(color, width);
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.gameObject.AddComponent<TransientVfx>().Begin(line, duration);
    }

    /// <summary>A ripple of dust and embers over the ground. It runs inward when the end radius is the smaller one.</summary>
    public static void Ripple(Vector3 center, float startRadius, float endRadius, Color color, float duration)
    {
        CombatVfxKit.Ripple(center, startRadius, endRadius, color, duration);
    }

    private static LineRenderer CreateLine(Color color, float width)
    {
        LineRenderer line = new GameObject("Line").AddComponent<LineRenderer>();
        line.sharedMaterial = GetMaterial(color);
        line.widthMultiplier = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return line;
    }
}

/// <summary>Thins a beam out, then destroys it.</summary>
public sealed class TransientVfx : MonoBehaviour
{
    private LineRenderer line;
    private float duration;
    private float width;
    private float age;

    public void Begin(LineRenderer target, float life)
    {
        line = target;
        duration = Mathf.Max(0.01f, life);
        width = target.widthMultiplier;
        Update();
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / duration);
        line.widthMultiplier = width * (1f - t * 0.8f);
        if (age >= duration)
        {
            Destroy(gameObject);
        }
    }
}

/// <summary>Brief freeze-frame that never fights the dial slow-motion or a pause menu.</summary>
public sealed class Hitstop : MonoBehaviour
{
    private const float Slow = 0.05f;
    private static Hitstop instance;
    private float until;
    private bool active;

    /// <summary>
    /// The whole game used to stand still for 45 to 120 ms at every blow that landed. In a fight that is felt as a picture that stutters,
    /// so it is off unless the player asks for it. Weight comes from Bite: only the two bodies that meet feel it.
    /// </summary>
    public static bool Whole
    {
        get => whole ??= PlayerPrefs.GetInt("lamplit.play.hitpause", 0) == 1;
        set
        {
            whole = value;
            PlayerPrefs.SetInt("lamplit.play.hitpause", value ? 1 : 0);
        }
    }

    private static bool? whole;

    public static void Bite(Transform striker, Transform victim, float seconds)
    {
        if (striker != null && striker.TryGetComponent(out CombatMotion hand)) hand.Bite(seconds, 0f);
        if (victim != null && victim.TryGetComponent(out CombatMotion body)) body.Bite(seconds * 1.6f, seconds);
        Request(seconds);
    }

    public static void Request(float duration)
    {
        if (duration <= 0f || !Whole)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("Hitstop").AddComponent<Hitstop>();
        }

        if (!instance.active && !Mathf.Approximately(Time.timeScale, 1f))
        {
            return;
        }

        instance.active = true;
        instance.until = Time.unscaledTime + duration;
        Time.timeScale = Slow;
    }

    public static void Cancel()
    {
        if (instance == null || !instance.active)
        {
            return;
        }

        instance.active = false;
        if (Mathf.Approximately(Time.timeScale, Slow))
        {
            Time.timeScale = 1f;
        }
    }

    private void Update()
    {
        if (active && Time.unscaledTime >= until)
        {
            Cancel();
        }
    }

    private void OnDestroy()
    {
        if (active)
        {
            Time.timeScale = 1f;
        }
    }
}
