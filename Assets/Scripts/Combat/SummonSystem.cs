using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Beings that fight beside the hero. The dial calls the one he picks; C calls as many as his Magic allows, the ones his style
/// has vowed to first, then those that trust him most, or sends them all away. Each one holds part of his light while it is here,
/// so three at his side leave him strong company and little for himself.
/// </summary>
[DisallowMultipleComponent]
public sealed class SummonSystem : MonoBehaviour
{
    public const float LightCost = 18f;
    public const float Held = 0.17f;         // Of all his light, for each being present.
    private const float Stay = 45f;
    private const float Rest = 12f;          // After leaving, before the same one can come again.

    private readonly List<BeingCompanion> company = new List<BeingCompanion>();
    private ActionPlayerController player;
    private GuestManager forms;
    private GuestAbilityController abilities;
    private readonly Dictionary<string, float> restUntil = new Dictionary<string, float>();
    private float nextLook;

    public event Action<string> Failed;

    public static SummonSystem Instance { get; private set; }

    public int Present => company.Count;

    public static int Seats(BodySystem build) => Mathf.Min(5, Magic.Beings + Mathf.Max(0, build.Mods.SummonSlots - 1));

    private float RestLeft(string id) => restUntil.TryGetValue(id, out float until) ? Mathf.Max(0f, until - Time.time) : 0f;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        for (int i = company.Count - 1; i >= 0; i--)
        {
            if (company[i] != null) continue;

            company.RemoveAt(i);
        }

        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.5f;
            if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
            if (forms == null) forms = FindAnyObjectByType<GuestManager>();
            if (abilities == null) abilities = FindAnyObjectByType<GuestAbilityController>();
        }

        Keyboard keys = Keyboard.current;
        if (forms != null) forms.Reserved = company.Count * Held;
        if (player == null || forms == null || keys == null) return;

        if (player.IsDead)
        {
            Dismiss();
            return;
        }

        if (player.InputBlocked || player.HoldStill || Time.timeScale <= 0f || !player.CanUseAbility || forms.IsDialOpen ||
            !keys.cKey.wasPressedThisFrame) return;

        if (company.Count > 0) Dismiss();
        else Call();
    }

    /// <summary>The being he picked in the dial. If every place is taken, the one that has been here longest makes room.</summary>
    public bool CallOne(string id)
    {
        BodySystem build = BodySystem.Instance;
        MassProgression growth = MassProgression.Instance;
        if (build == null || growth == null || player == null || !growth.IsBound(id)) return false;

        if (company.Exists(c => c != null && c.Id == id))
        {
            Send(company.Find(c => c.Id == id));
            return true;
        }

        if (RestLeft(id) > 0f)
        {
            Failed?.Invoke("It is resting: " + Mathf.CeilToInt(RestLeft(id)) + "s");
            return false;
        }

        if (!forms.TryConsumeEnergy(LightCost * build.Mods.Drain))
        {
            Failed?.Invoke("Not enough light");
            return false;
        }

        while (company.Count >= Seats(build)) Send(company[0]);
        Bring(id, build, growth);
        return true;
    }

    /// <summary>He becomes it: if it stands beside him it steps into him, and its place stays free.</summary>
    public void Take(string id)
    {
        BeingCompanion there = company.Find(c => c != null && c.Id == id);
        if (there == null) return;

        company.Remove(there);
        there.Leave();
    }

    private void Call()
    {
        BodySystem build = BodySystem.Instance;
        MassProgression growth = MassProgression.Instance;
        if (build == null || growth == null) return;

        int came = 0;
        string worn = forms.IsTransformed ? forms.CurrentForm.id : null;
        foreach (string id in Guests(build, growth))
        {
            if (id == worn || RestLeft(id) > 0f || company.Count >= Seats(build)) continue;
            if (!forms.TryConsumeEnergy(LightCost * build.Mods.Drain)) break;

            Bring(id, build, growth);
            came++;
        }

        if (came == 0) Failed?.Invoke(forms.Energy < LightCost ? "Not enough light" : "They are resting");
    }

    private void Bring(string id, BodySystem build, MassProgression growth)
    {
        Vector3 side = Quaternion.Euler(0f, 60f + company.Count * 100f, 0f) * player.transform.forward * 2.4f;
        float stay = Stay * build.Mods.SummonTime * (build.Teaches(StyleId.Choir, id) ? 1.5f : 1f);
        float power = build.Mods.SummonPower * growth.DamageMultiplier(id) * (1f + 0.04f * Magic.Rank) *
                      (abilities != null ? abilities.ExternalDamageMultiplier : 1f);
        company.Add(BeingCompanion.Spawn(id, player.transform.position + side, player, power, stay));
    }

    private void Send(BeingCompanion being)
    {
        company.Remove(being);
        if (being == null) return;

        restUntil[being.Id] = Time.time + Rest;
        being.Leave();
    }

    public static List<string> Guests(BodySystem build, MassProgression growth)
    {
        List<string> guests = new List<string>();
        foreach (string id in build.Vowed(build.Style.Id)) if (growth.IsBound(id)) guests.Add(id);

        List<BeingInfo> rest = new List<BeingInfo>(MassProgression.Beings);
        rest.Sort((a, b) => growth.Trust(b.Id) != growth.Trust(a.Id)
            ? growth.Trust(b.Id).CompareTo(growth.Trust(a.Id))
            : b.Depth.CompareTo(a.Depth));
        foreach (BeingInfo being in rest) if (growth.IsBound(being.Id) && !guests.Contains(being.Id)) guests.Add(being.Id);

        return guests;
    }

    private void Dismiss()
    {
        while (company.Count > 0) Send(company[0]);
    }
}

/// <summary>A called being. It cannot be hurt; its time runs out instead. Same swing phases as everyone else.</summary>
[RequireComponent(typeof(CharacterController))]
public sealed class BeingCompanion : MonoBehaviour, IMotionSource
{
    private sealed class Manner
    {
        public float Height = 2f, Speed, Damage, Reach, Windup, Recovery;
        public bool Ranged;
        public float Splash;
    }

    private static readonly Dictionary<string, Manner> Manners = new Dictionary<string, Manner>
    {
        { "flicker", new Manner { Speed = 7.5f, Damage = 9f, Reach = 1.9f, Windup = 0.22f, Recovery = 0.4f } },
        { "kitewright", new Manner { Speed = 6f, Damage = 12f, Reach = 14f, Windup = 0.4f, Recovery = 0.8f, Ranged = true } },
        { "reefbound", new Manner { Speed = 4.4f, Damage = 18f, Reach = 2.6f, Windup = 0.5f, Recovery = 0.7f } },
        { "palimpsest", new Manner { Speed = 6.5f, Damage = 13f, Reach = 2.2f, Windup = 0.3f, Recovery = 0.45f } },
        { "tollwarden", new Manner { Speed = 3.6f, Damage = 34f, Reach = 3.2f, Windup = 0.8f, Recovery = 0.9f, Splash = 2.6f } },
        { "stillheron", new Manner { Speed = 5f, Damage = 30f, Reach = 18f, Windup = 0.9f, Recovery = 0.9f, Ranged = true } },
        { "orrery", new Manner { Speed = 4.5f, Damage = 28f, Reach = 16f, Windup = 0.8f, Recovery = 1f, Ranged = true, Splash = 2.5f } },
        { "oldnight", new Manner { Speed = 4f, Damage = 52f, Reach = 4f, Windup = 1f, Recovery = 1.1f, Splash = 4f } }
    };

    private string id;
    private Manner manner;
    private ActionPlayerController owner;
    private CharacterController body;
    private Transform visual;
    private Transform target;
    private LayerMask enemies;
    private MotionPhase phase = MotionPhase.Move;
    private float phaseTime;
    private float power;
    private float leaveAt;
    private float nextSearch;
    private float fall;
    private int swing;

    public string Id => id;
    public MotionPhase Phase => phase;
    public float PhaseProgress => phase == MotionPhase.Windup ? Mathf.Clamp01(phaseTime / manner.Windup)
        : phase == MotionPhase.Strike ? Mathf.Clamp01(phaseTime / 0.14f)
        : phase == MotionPhase.Recover ? Mathf.Clamp01(phaseTime / manner.Recovery) : 0f;
    /// <summary>The big ones swing twice, then bring everything down.</summary>
    public bool IsHeavyMove => manner.Splash > 0f && (manner.Ranged || swing % 3 == 0);
    public int MoveVariant => swing;
    public Transform MotionRoot => visual;
    public Color MotionColor { get; private set; }

    public static BeingCompanion Spawn(string id, Vector3 at, ActionPlayerController owner, float power, float stay)
    {
        GameObject go = new GameObject("Called " + id);
        go.SetActive(false);   // Configure before Awake runs.
        int layer = LayerMask.NameToLayer("Player");
        if (layer >= 0) go.layer = layer;
        go.transform.SetPositionAndRotation(at + Vector3.up * 0.1f, owner.transform.rotation);

        BeingCompanion being = go.AddComponent<BeingCompanion>();
        being.id = id;
        being.manner = Manners[id];
        being.manner.Height = CharacterModelLibrary.HeightOf(id, 2f);
        being.owner = owner;
        being.power = power;
        being.leaveAt = Time.time + stay;
        being.MotionColor = UIFormStyles.For(id).Bright;
        CharacterController body = go.GetComponent<CharacterController>();
        body.height = being.manner.Height;
        body.radius = Mathf.Clamp(being.manner.Height * 0.2f, 0.3f, 0.6f);
        body.center = Vector3.up * (being.manner.Height * 0.5f);
        go.SetActive(true);
        return being;
    }

    private void Awake()
    {
        body = GetComponent<CharacterController>();
        enemies = CombatUtility.EnemyMask();
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.gameObject.layer = gameObject.layer;
        CharacterModel model = CharacterModelLibrary.Dress(visual, id, manner.Height);
        if (model == null) StandIn();
        BeingSoul.Bind(visual, id);
        CombatMotion.Attach(gameObject, model != null ? model.hitMoment : 0.42f);

        // Called beings and the hero never push each other around.
        CharacterController hero = owner.GetComponent<CharacterController>();
        if (hero != null) Physics.IgnoreCollision(body, hero, true);
        CombatVfx.Ripple(transform.position + Vector3.up * 0.1f, 0.2f, 2f, MotionColor, 0.5f);
        CombatVfxKit.Embers(transform.position + Vector3.up, manner.Height * 0.5f, MotionColor, 24);
    }

    /// <summary>Black shape, one light. Until the sculpted model is linked.</summary>
    private void StandIn()
    {
        float h = manner.Height;
        Color black = new Color(0.015f, 0.014f, 0.018f);
        Prims.Part(visual, "Capsule", new Vector3(0f, h * 0.42f, 0f), new Vector3(h * 0.34f, h * 0.36f, h * 0.3f), black);
        Prims.Part(visual, "Sphere", new Vector3(0f, h * 0.86f, h * 0.05f), Vector3.one * (h * 0.2f), black);
        foreach (int side in new[] { -1, 1 })
        {
            Prims.Part(visual, "Capsule", new Vector3(side * h * 0.23f, h * 0.46f, h * 0.05f), new Vector3(h * 0.1f, h * 0.22f, h * 0.1f), black);
            Vector3 socket = new Vector3(side * h * 0.045f, h * 0.88f, h * 0.135f);
            Prims.Part(visual, "Sphere", socket, new Vector3(h * 0.03f, h * 0.014f, h * 0.025f), MotionColor * 0.7f, 3f).name = "Hollow_Eye";

            // The real eye: a dark ball, an iris and a pupil, turned by BeingSoul.
            Transform eye = new GameObject("Awake_Eye").transform;
            eye.SetParent(visual, false);
            eye.localPosition = socket;
            Prims.Part(eye, "Sphere", Vector3.zero, Vector3.one * (h * 0.034f), black);
            Prims.Part(eye, "Sphere", new Vector3(0f, 0f, h * 0.0125f), new Vector3(h * 0.019f, h * 0.019f, h * 0.011f), MotionColor, 3f);
            Prims.Part(eye, "Sphere", new Vector3(0f, 0f, h * 0.0165f), new Vector3(h * 0.008f, h * 0.008f, h * 0.006f), Color.black);
        }

        Prims.Part(visual, "Sphere", new Vector3(0f, h * 0.55f, h * 0.12f), Vector3.one * (h * 0.1f), MotionColor, 4f).name = "Heart";
    }

    public void Leave()
    {
        CombatVfxKit.Embers(transform.position + Vector3.up, manner.Height * 0.5f, MotionColor, 18);
        Destroy(gameObject);
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f) return;

        if (owner == null || (Time.time >= leaveAt && phase == MotionPhase.Move))
        {
            Leave();
            return;
        }

        phaseTime += Time.deltaTime;
        FindTarget();
        Vector3 toOwner = Flat(owner.transform.position - transform.position);
        if (toOwner.sqrMagnitude > 35f * 35f)
        {
            body.enabled = false;
            transform.position = owner.transform.position - owner.transform.forward * 2f + Vector3.up * 0.2f;
            body.enabled = true;
        }

        Vector3 move = Vector3.zero;
        Vector3 toTarget = target != null ? Flat(target.position - transform.position) : Vector3.zero;
        switch (phase)
        {
            case MotionPhase.Windup:
                Face(toTarget);
                if (phaseTime >= manner.Windup)
                {
                    Enter(MotionPhase.Strike);
                    Strike();
                }

                break;
            case MotionPhase.Strike:
                if (phaseTime >= 0.14f) Enter(MotionPhase.Recover);
                break;
            case MotionPhase.Recover:
                if (phaseTime >= manner.Recovery) Enter(MotionPhase.Move);
                break;
            default:
                if (target != null)
                {
                    Face(toTarget);
                    if (toTarget.magnitude > manner.Reach * 0.85f) move = toTarget.normalized * manner.Speed;
                    else if (Vector3.Angle(transform.forward, toTarget) < 25f)
                    {
                        swing++;
                        Enter(MotionPhase.Windup);
                    }
                }
                else if (toOwner.magnitude > 4f)
                {
                    Face(toOwner);
                    move = toOwner.normalized * manner.Speed;
                }

                break;
        }

        fall = body.isGrounded ? -3f : Mathf.Max(-25f, fall - 24f * Time.deltaTime);
        body.Move((move + Vector3.up * fall) * Time.deltaTime);
    }

    private void Enter(MotionPhase next)
    {
        phase = next;
        phaseTime = 0f;
    }

    private void FindTarget()
    {
        if (target != null && target.GetComponent<IHealthBarSource>() is IHealthBarSource alive && alive.HealthNormalized > 0f &&
            (target.position - owner.transform.position).sqrMagnitude < 30f * 30f) return;

        target = null;
        if (Time.time < nextSearch) return;

        nextSearch = Time.time + 0.3f;
        if (owner.LockedTarget != null)
        {
            target = owner.LockedTarget;
            return;
        }

        float best = 18f * 18f;
        foreach (Collider near in Physics.OverlapSphere(owner.transform.position, 18f, enemies, QueryTriggerInteraction.Ignore))
        {
            if (!(near.GetComponentInParent<IHealthBarSource>() is Component source) || !source.CompareTag("Enemy") ||
                ((IHealthBarSource)source).HealthNormalized <= 0f) continue;

            float distance = (source.transform.position - transform.position).sqrMagnitude;
            if (distance >= best) continue;

            best = distance;
            target = source.transform;
        }
    }

    private void Strike()
    {
        Vector3 chest = transform.position + Vector3.up * (manner.Height * 0.55f);
        float damage = manner.Damage * power * (manner.Splash > 0f && !IsHeavyMove ? 0.75f : 1f);
        if (manner.Ranged)
        {
            if (target == null) return;

            ProjectileSpec spec = ProjectileSpec.Create(30f, damage, enemies, MotionColor);
            spec.PoiseDamage = manner.Damage;
            spec.SplashRadius = manner.Splash;
            Vector3 from = chest + transform.forward * (body.radius + 0.4f);
            Projectile3D.Spawn(spec, from, CombatUtility.Center(target) - from, owner.transform);
            return;
        }

        DamageInfo info = new DamageInfo
        {
            Damage = damage, PoiseDamage = manner.Damage, Knockback = IsHeavyMove ? 6f : 2f, IsHeavy = IsHeavyMove, Source = transform
        };
        float radius = IsHeavyMove ? Mathf.Max(manner.Reach * 0.7f, manner.Splash) : manner.Reach * 0.7f;
        int hits = CombatUtility.DamageArea(chest + transform.forward * (manner.Reach * 0.5f), radius, enemies, 1, info, transform);
        if (hits > 0 && MassProgression.Instance != null) MassProgression.Instance.AddTrustTo(id, 1);
        if (IsHeavyMove) CombatVfxKit.Slam(transform.position + transform.forward * manner.Reach * 0.6f + Vector3.up * 0.1f, radius * 0.7f, MotionColor);
    }

    private void Face(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.01f) return;

        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 540f * Time.deltaTime);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
